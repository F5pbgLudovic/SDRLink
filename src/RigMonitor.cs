using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace SDRLink
{
    // Écoute du poste sur le PC (clic droit sur Mute TX) : le son de l'entrée de la carte son du poste (celle choisie au
    // clic droit sur REC) est rejoué sur la sortie par défaut de Windows (haut-parleurs), en WASAPI partagé, avec peu de
    // retard (50 à 120 ms). Muted : la carte reste ouverte mais rien n'est joué (Mute TX actif, émission), pour repartir
    // tout de suite.
    public class RigMonitor
    {
        const int AUDCLNT_SHAREMODE_SHARED = 0, AUDCLNT_BUFFERFLAGS_SILENT = 2;
        const long BufferHns = 1000000;   // 100 ms de tampon de chaque côté
        static readonly Guid FloatFormat = new Guid("00000003-0000-0010-8000-00aa00389b71");

        public readonly string CaptureId;
        // Micro du PC vers le poste (1.51) : sortie choisie (carte son d'émission du poste) au lieu de la sortie par défaut,
        // son brut (ni notch ni DNR) et retard plus court.
        public readonly string OutputId;
        readonly bool raw;
        readonly string label;
        public volatile bool Muted;
        // « Volume TX sur PC » (1.45) : seulement le son rejoué dans les haut-parleurs. REC, la diversité et les décodeurs
        // ouvrent leur propre capture de la carte : ce volume, même à 0, ne leur enlève rien.
        public volatile float Gain = 1f;
        // Renfort du son (1.81, +10 ou +20 dB dans Gain) : écrêtage doux au-dessus de 0,7 au lieu d'une saturation brutale.
        public volatile bool SoftClip;
        // Son du WebSDR joué sur une autre carte (1.81) : arrive par blocs de ~40 ms, donc matelas et retard admis plus grands.
        bool relaxed;
        // Problème d'ouverture ou de lecture (appelé depuis le fil audio, une fois par message différent) ; null = tout va bien.
        public event Action<string> Problem;
        public string CardName { get; private set; }
        public string OutputName { get; private set; }

        readonly Thread thread;
        volatile bool stopping;
        string lastProblem = "";

        AudioRecorder.IAudioClient inClient, outClient;
        AudioRecorder.IAudioCaptureClient capture;
        IAudioRenderClient render;
        Fmt inFmt, outFmt;
        int outBuffer;

        // Son en attente, stéréo à la fréquence de la sortie.
        float[] ring = new float[0];
        int head, count;          // en trames (2 valeurs)
        bool waiting = true;      // après un manque de son : on attend un petit matelas avant de rejouer
        double step, t, lastL, lastR;
        bool haveLast;
        byte[] inBytes = new byte[0], outBytes = new byte[0];
        // DNR du poste (1.48) : même type et même niveau que celui du WebSDR, si la case du menu DNR le demande.
        readonly NoiseReducer nr = new NoiseReducer();
        readonly RigNotch nf = new RigNotch();   // notch du poste (1.50), avant le DNR comme sur la page
        readonly FxChain fx;
        // Serveur TCI (1.71) : sink = son capturé rendu au serveur (stéréo flottant à sinkRate, pas de sortie Windows) ;
        // feed = son venu d'un client TCI (mono flottant à feedRate) au lieu d'une entrée Windows. Ni notch, ni DNR, ni effets.
        readonly Action<float[], int> sink;
        readonly int sinkRate;
        readonly Func<float[], int> feed;
        readonly int feedRate;   // 1.54 : micro vers le poste = noise gate, égaliseur, compresseur, limiteur (réglages émission) ; écoute du poste = égaliseur de réception, comme le WebSDR
        float[] mono = new float[0];

        struct Fmt { public int Rate, Channels, Bits; public bool Float; public int Align { get { return Bits / 8 * Channels; } } }

        public RigMonitor(string captureId, bool muted) : this(captureId, null, muted, false, "Écoute du poste") { }

        public RigMonitor(string captureId, string outputId, bool muted, bool raw, string label)
        {
            CaptureId = captureId;
            OutputId = outputId;
            this.raw = raw;
            fx = label == null ? null : new FxChain(raw);   // micro : chaîne d'émission ; écoute du poste : égaliseur de réception (1.54)
            this.label = label;
            Muted = muted;
            thread = new Thread(Run);
            thread.IsBackground = true;
            thread.Name = label ?? "TCI audio";
            this.label = label ?? "Serveur TCI";
            if (label != null) thread.Start();
        }

        // Constructeurs du serveur TCI : le fil démarre une fois sink / feed en place.
        public void Begin() { thread.Start(); }

        public void Stop()
        {
            stopping = true;
            thread.Join(3000);
        }

        // Capture seule (serveur TCI) : le son de la carte captureId, rééchantillonné à rate, est donné à sink (trames stéréo).
        public RigMonitor(string captureId, int rate, Action<float[], int> sink) : this(captureId, null, false, true, null)
        {
            this.sink = sink;
            sinkRate = rate;
        }

        // Son d'un client TCI joué sur outputId : feed remplit le tableau (mono) et rend le nombre de valeurs (0 = rien).
        // Son du WebSDR sur une autre carte (1.81) : comme ci-dessus, avec un retard admis plus grand ; le fil démarre aussitôt.
        public RigMonitor(Func<float[], int> feed, int rate, string outputId, bool start) : this(feed, rate, outputId)
        {
            relaxed = true;
            if (start) Begin();
        }

        public RigMonitor(Func<float[], int> feed, int rate, string outputId) : this(null, outputId, false, true, null)
        {
            this.feed = feed;
            feedRate = rate;
        }

        void Run()
        {
            while (!stopping)
            {
                if (!opened)
                {
                    try { Open(); Report(null); }
                    catch (Exception ex) { Report(ex.Message); Close(); Sleep(1000); continue; }
                }
                try { Pump(); }
                catch (Exception ex) { Report(ex.Message); Close(); Sleep(500); continue; }
                Thread.Sleep(5);
            }
            Close();
        }

        void Sleep(int ms) { for (int i = 0; i < ms / 50 && !stopping; i++) Thread.Sleep(50); }

        void Report(string message)
        {
            if ((message ?? "") == lastProblem) return;
            lastProblem = message ?? "";
            Action<string> h = Problem;
            if (h != null) h(message);
        }

        static AudioRecorder.IAudioClient Activate(string id, out string name)
        {
            IntPtr p = id == null ? AudioEndpoints.ActivateDefaultOutput(typeof(AudioRecorder.IAudioClient).GUID, out name)
                : AudioEndpoints.ActivateDevice(id, typeof(AudioRecorder.IAudioClient).GUID, out name);
            try { return (AudioRecorder.IAudioClient)Marshal.GetObjectForIUnknown(p); }
            finally { Marshal.Release(p); }
        }

        static Fmt Init(AudioRecorder.IAudioClient c)
        {
            IntPtr wf;
            Marshal.ThrowExceptionForHR(c.GetMixFormat(out wf));
            try
            {
                Fmt f = new Fmt();
                int tag = Marshal.ReadInt16(wf, 0) & 0xFFFF;
                f.Channels = Marshal.ReadInt16(wf, 2);
                f.Rate = Marshal.ReadInt32(wf, 4);
                f.Bits = Marshal.ReadInt16(wf, 14);
                f.Float = tag == 3;
                if (tag == 0xFFFE)
                {
                    byte[] g = new byte[16];
                    Marshal.Copy(new IntPtr(wf.ToInt64() + 24), g, 0, 16);
                    f.Float = new Guid(g) == FloatFormat;
                }
                if (f.Channels < 1 || f.Rate < 8000 || (f.Float ? f.Bits != 32 : f.Bits != 16 && f.Bits != 24 && f.Bits != 32))
                    throw new IOException(Lang.F("format audio non pris en charge ({0} bits, {1} Hz)", "unsupported audio format ({0} bits, {1} Hz)", f.Bits, f.Rate));
                Marshal.ThrowExceptionForHR(c.Initialize(AUDCLNT_SHAREMODE_SHARED, 0, BufferHns, 0, wf, IntPtr.Zero));
                return f;
            }
            finally { Marshal.FreeCoTaskMem(wf); }
        }

        static T Service<T>(AudioRecorder.IAudioClient c)
        {
            Guid iid = typeof(T).GUID;
            IntPtr p;
            Marshal.ThrowExceptionForHR(c.GetService(ref iid, out p));
            try { return (T)Marshal.GetObjectForIUnknown(p); }
            finally { Marshal.Release(p); }
        }

        // Son du poste par TCI (1.68) : pas d'entrée de Windows, le son arrive par la file TCI (mono flottant).
        TciAudioQueue tci;
        float[] tciBuf = new float[0];
        bool opened;

        void Open()
        {
            string name;
            if (feed != null)
            {
                CardName = "TCI";
                inFmt = new Fmt { Rate = feedRate, Channels = 1, Bits = 32, Float = true };
            }
            else if (RigTci.Is(CaptureId))
            {
                tci = new TciAudioQueue(RigTci.Name);
                tci.Problem += Report;
                CardName = "TCI " + RigTci.Host() + ":" + RigTci.Port();
                inFmt = new Fmt { Rate = tci.Rate, Channels = 1, Bits = 32, Float = true };
            }
            else
            {
                inClient = Activate(CaptureId, out name);
                CardName = name ?? "?";
                inFmt = Init(inClient);
                capture = Service<AudioRecorder.IAudioCaptureClient>(inClient);
            }
            if (sink != null)
            {
                OutputName = "TCI";
                outFmt = new Fmt { Rate = sinkRate, Channels = 2, Bits = 32, Float = true };
            }
            else
            {
                outClient = Activate(OutputId, out name);
                OutputName = name ?? "?";
                outFmt = Init(outClient);
                render = Service<IAudioRenderClient>(outClient);
                Marshal.ThrowExceptionForHR(outClient.GetBufferSize(out outBuffer));
            }
            ring = new float[outFmt.Rate * 2];   // 1 s au plus
            head = count = 0;
            waiting = true;
            step = (double)inFmt.Rate / outFmt.Rate;
            t = 0;
            haveLast = false;
            if (inClient != null) Marshal.ThrowExceptionForHR(inClient.Start());
            if (outClient != null) Marshal.ThrowExceptionForHR(outClient.Start());
            opened = true;
            Log.Write(label + " : « " + CardName + " » (" + inFmt.Rate + " Hz) rejouée sur « " + OutputName + " » (" + outFmt.Rate + " Hz, " + outFmt.Channels + " voies)");
        }

        void Close()
        {
            opened = false;
            if (tci != null) { tci.Stop(); tci = null; }
            if (inClient != null) { try { inClient.Stop(); } catch { } }
            if (outClient != null) { try { outClient.Stop(); } catch { } }
            if (capture != null) { Marshal.ReleaseComObject(capture); capture = null; }
            if (render != null) { Marshal.ReleaseComObject(render); render = null; }
            if (inClient != null) { Marshal.ReleaseComObject(inClient); inClient = null; }
            if (outClient != null) { Marshal.ReleaseComObject(outClient); outClient = null; }
        }

        void Pump()
        {
            // Entrée : tout ce que la carte a donné, rééchantillonné à la fréquence de la sortie.
            if (feed != null)
            {
                if (tciBuf.Length == 0) tciBuf = new float[9600];
                int n;
                while ((n = feed(tciBuf)) > 0)
                {
                    if (inBytes.Length < n * 4) inBytes = new byte[n * 4];
                    Buffer.BlockCopy(tciBuf, 0, inBytes, 0, n * 4);
                    TakeBytes(n, false);
                }
            }
            else if (tci != null)
            {
                if (tciBuf.Length == 0) tciBuf = new float[9600];
                int n;
                while ((n = tci.Read(tciBuf)) > 0)
                {
                    if (Muted) continue;
                    if (tci.Rate != inFmt.Rate) { inFmt.Rate = tci.Rate; step = (double)inFmt.Rate / outFmt.Rate; }
                    if (inBytes.Length < n * 4) inBytes = new byte[n * 4];
                    Buffer.BlockCopy(tciBuf, 0, inBytes, 0, n * 4);
                    TakeBytes(n, false);
                }
            }
            else while (true)
            {
                int n;
                Marshal.ThrowExceptionForHR(capture.GetNextPacketSize(out n));
                if (n == 0) break;
                IntPtr data;
                int frames, flags;
                long pos, qpc;
                Marshal.ThrowExceptionForHR(capture.GetBuffer(out data, out frames, out flags, out pos, out qpc));
                try { if (!Muted) Take(data, frames, (flags & AUDCLNT_BUFFERFLAGS_SILENT) != 0); }
                finally { capture.ReleaseBuffer(frames); }
            }
            if (Muted) { count = 0; waiting = true; return; }
            if (sink != null) { Drain(); return; }
            Play();
        }

        // Écrêtage doux (1.81) : linéaire jusqu'à 0,7, puis courbe qui tend vers 1 sans jamais le dépasser.
        public static float Clip(float x)
        {
            float a = Math.Abs(x);
            if (a <= 0.7f) return x;
            float y = 0.7f + 0.3f * (float)Math.Tanh((a - 0.7f) / 0.3f);
            return x < 0 ? -y : y;
        }

        // Sortie : le son en attente est donné aux haut-parleurs, autant qu'ils en acceptent.
        void Play()
        {
            // Retard limité : au-delà de 120 ms en attente, on saute pour revenir à 50 ms (micro : 60 ms, retour à 25 ms).
            int rate = outFmt.Rate;
            if (relaxed) { if (count > rate / 4) Drop(count - rate / 10); }   // WebSDR sur une autre carte : 250 ms, retour à 100 ms
            else if (raw) { if (count > rate * 6 / 100) Drop(count - rate * 25 / 1000); }
            else if (count > rate * 12 / 100) Drop(count - rate * 5 / 100);

            int padding;
            Marshal.ThrowExceptionForHR(outClient.GetCurrentPadding(out padding));
            if (waiting)
            {
                if (count < rate * (relaxed ? 60 : raw ? 15 : 30) / 1000) return;   // matelas de 30 ms (micro : 15 ms) avant de (re)commencer
                waiting = false;
            }
            int free = outBuffer - padding, todo = Math.Min(free, count);
            if (count == 0 && padding == 0) { waiting = true; return; }
            if (todo <= 0) return;
            IntPtr buf;
            Marshal.ThrowExceptionForHR(render.GetBuffer(todo, out buf));
            int size = todo * outFmt.Align;
            if (outBytes.Length < size) outBytes = new byte[size];
            int o = 0, bytes = outFmt.Bits / 8;
            float g = Gain;
            bool clip = SoftClip;
            for (int i = 0; i < todo; i++)
            {
                int k = (head + i) % (ring.Length / 2) * 2;
                float l = ring[k] * g, r = ring[k + 1] * g;
                if (clip) { l = Clip(l); r = Clip(r); }
                for (int c = 0; c < outFmt.Channels; c++)
                {
                    float v = outFmt.Channels == 1 ? (l + r) * 0.5f : c % 2 == 0 ? l : r;
                    Put(v, o, bytes);
                    o += bytes;
                }
            }
            Marshal.Copy(outBytes, 0, buf, size);
            Marshal.ThrowExceptionForHR(render.ReleaseBuffer(todo, 0));
            Drop(todo);
        }

        // Capture seule : tout le son en attente part au serveur TCI.
        void Drain()
        {
            if (count == 0) return;
            float[] o = new float[count * 2];
            int cap = ring.Length / 2;
            for (int i = 0; i < count; i++)
            {
                int k = (head + i) % cap * 2;
                o[i * 2] = ring[k];
                o[i * 2 + 1] = ring[k + 1];
            }
            int n = count;
            Drop(n);
            sink(o, n);
        }

        void Drop(int frames)
        {
            frames = Math.Min(frames, count);
            head = (head + frames) % (ring.Length / 2);
            count -= frames;
        }

        void Put(float v, int o, int bytes)
        {
            if (outFmt.Float) { byte[] b = BitConverter.GetBytes(v); Buffer.BlockCopy(b, 0, outBytes, o, 4); return; }
            double d = Math.Max(-1.0, Math.Min(1.0, v));
            if (bytes == 2) { int s = (int)Math.Round(d * 32767); outBytes[o] = (byte)s; outBytes[o + 1] = (byte)(s >> 8); }
            else if (bytes == 3) { int s = (int)Math.Round(d * 8388607); outBytes[o] = (byte)s; outBytes[o + 1] = (byte)(s >> 8); outBytes[o + 2] = (byte)(s >> 16); }
            else { int s = (int)Math.Round(d * 2147483647.0); outBytes[o] = (byte)s; outBytes[o + 1] = (byte)(s >> 8); outBytes[o + 2] = (byte)(s >> 16); outBytes[o + 3] = (byte)(s >> 24); }
        }

        void Take(IntPtr data, int frames, bool silent)
        {
            int bytes = inFmt.Bits / 8, align = inFmt.Align, size = frames * align;
            if (!silent)
            {
                if (inBytes.Length < size) inBytes = new byte[size];
                Marshal.Copy(data, inBytes, 0, size);
            }
            TakeBytes(frames, silent);
        }

        // Le son est dans inBytes, au format inFmt.
        void TakeBytes(int frames, bool silent)
        {
            int bytes = inFmt.Bits / 8, align = inFmt.Align;
            // Notch (1.50) et DNR : le son du poste (mono, moyenne des voies) passe par le notch puis le réducteur de bruit, puis va
            // dans les deux voies.
            bool notchOn = !raw && RigNotch.Active, dnr = !raw && NoiseReducer.Active || notchOn;
            if (dnr)
            {
                if (mono.Length < frames) mono = new float[frames];
                for (int i = 0; i < frames; i++)
                    mono[i] = silent ? 0f : (float)(inFmt.Channels > 1 ? (Sample(i * align, bytes) + Sample(i * align + bytes, bytes)) * 0.5 : Sample(i * align, bytes));
                nf.Process(inFmt.Rate, mono, frames);
                nr.Process(inFmt.Rate, mono, frames);
            }
            int cap = ring.Length / 2;
            for (int i = 0; i < frames; i++)
            {
                double l = 0, r = 0;
                if (!silent)
                {
                    l = Sample(i * align, bytes);
                    r = inFmt.Channels > 1 ? Sample(i * align + bytes, bytes) : l;
                }
                if (dnr) { l = mono[i]; r = l; }
                if (fx != null) fx.Process(inFmt.Rate, ref l, ref r);
                if (!haveLast) { lastL = l; lastR = r; haveLast = true; }
                while (t < 1.0)
                {
                    if (count == cap) Drop(1);
                    int k = (head + count) % cap * 2;
                    ring[k] = (float)(lastL + (l - lastL) * t);
                    ring[k + 1] = (float)(lastR + (r - lastR) * t);
                    count++;
                    t += step;
                }
                t -= 1.0;
                lastL = l;
                lastR = r;
            }
        }

        double Sample(int o, int bytes)
        {
            if (inFmt.Float) return BitConverter.ToSingle(inBytes, o);
            if (bytes == 2) return BitConverter.ToInt16(inBytes, o) / 32768.0;
            if (bytes == 3) return ((inBytes[o] << 8 | inBytes[o + 1] << 16 | inBytes[o + 2] << 24) >> 8) / 8388608.0;
            return BitConverter.ToInt32(inBytes, o) / 2147483648.0;
        }

        [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface IAudioRenderClient
        {
            [PreserveSig] int GetBuffer(int frames, out IntPtr data);
            [PreserveSig] int ReleaseBuffer(int frames, int flags);
        }
    }
}
