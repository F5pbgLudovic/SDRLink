using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace SDRLink
{
    // Écoute des ordres parlés (1.90, repris de HamRadioLink) : programme à part (« SDRLink.exe --ecoute »), lancé et arrêté par SDRLink, en priorité basse, pour ne jamais ralentir le programme.
    // Il dort tant que l'opérateur ne tient pas la touche d'écoute, et n'ouvre le micro que pendant ce temps. Le son reste en mémoire : ni fichier, ni Internet.
    // Dialogue avec SDRLink par lignes de texte, mots séparés par des tabulations, sur deux tubes nommés (EarLink). Le tube se ferme = SDRLink est arrêté : il s'arrête aussi. n : numéro de l'écoute, rendu dans chaque réponse.
    //   reçoit : ordres <fichier>, reponses <fichier> (phrases attendues ; le fichier est effacé), ouvre <n> <oui 0|1> <micro ou vide> <entrées interdites, séparées par |>, ferme, annule
    //   répond : pret <langue>, absent <raison>, charge <numéro>, ecoute <n> <ms>, niveau <n> <0 à 100>, refus <n> <raison>, dit <n> <ms> <durée du son> <crête> <phrases…>, rien <n> <pourquoi>, erreur <raison>
    public static class VoiceEar
    {
        public const string Arg = "--ecoute"; public const int MaxMs = 10000, Tail = 150;      // Tail : la fin du dernier mot, quand la touche est lâchée un peu tôt
        const int Answers = 0, Orders = 1;
        static readonly string Fake = Environment.GetEnvironmentVariable("SDRLINK_TEST_MICRO");      // essais : ce fichier WAV tient lieu de micro, aucun micro n'est ouvert

        public static void Run(string pipe, string code) { Thread t = new Thread((ThreadStart)delegate { Work(pipe, code); }); t.SetApartmentState(ApartmentState.MTA); t.IsBackground = true; t.Start(); t.Join(); }

        // ------------------------------------------------------------ dialogue
        static NamedPipeClientStream si, so; static readonly Queue<string> inbox = new Queue<string>(); static readonly AutoResetEvent wake = new AutoResetEvent(false); static volatile bool quit;
        static void Tell(params object[] a) { byte[] b = Encoding.UTF8.GetBytes(string.Join("\t", a).Replace("\r", " ").Replace("\n", " ") + "\n"); try { lock (so) so.Write(b, 0, b.Length); } catch { quit = true; } }
        static void Reader()
        {
            try { using (StreamReader r = new StreamReader(si, new UTF8Encoding(false))) { string l; while ((l = r.ReadLine()) != null) { lock (inbox) inbox.Enqueue(l); wake.Set(); } } } catch { }
            quit = true; wake.Set(); Thread.Sleep(3000); Environment.Exit(0);      // SDRLink est arrêté ; trois secondes au plus pour refermer le micro
        }
        // ligne suivante ; null = rien pendant ce temps, ou fin
        static string Next(int ms) { int t0 = Environment.TickCount; while (!quit) { lock (inbox) if (inbox.Count > 0) return inbox.Dequeue(); int left = ms < 0 ? -1 : ms - unchecked(Environment.TickCount - t0); if (ms >= 0 && left <= 0) return null; wake.WaitOne(left); } return null; }

        static VoiceEngine eng;
        static void Work(string pipe, string code)
        {
            try { si = new NamedPipeClientStream(".", pipe + "-o", PipeDirection.In); so = new NamedPipeClientStream(".", pipe + "-r", PipeDirection.Out); si.Connect(5000); so.Connect(5000); } catch { return; }
            try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
            Thread rd = new Thread(Reader); rd.IsBackground = true; rd.Start(); string lang, why, tok = VoiceEngine.Find(code, out lang, out why); if (tok == null) { Tell("absent", why); so.WaitForPipeDrain(); return; }
            try { eng = new VoiceEngine(tok); } catch (Exception ex) { Tell("absent", ex.Message); so.WaitForPipeDrain(); return; } Tell("pret", lang); bool warm = false;
            while (!quit)
            {
                string l = Next(-1); if (l == null) continue; string[] p = l.Split('\t');
                try
                {
                    switch (p[0])
                    {
                        case "ordres": case "reponses": Load(p[0] == "ordres" ? Orders : Answers, p[1]); if (!warm && p[0] == "ordres") { warm = true; Hear("0", new short[4800], false, false); } break;      // un premier passage à vide : la première phrase n'attend pas la mise en mémoire du moteur
                        case "ouvre": Session(p[1], p[2] == "1", p[3], p[4].Length > 0 ? p[4].Split('|') : new string[0]); break;
                        case "ferme": case "annule": break;      // écoute déjà finie (durée maximale)
                    }
                }
                catch (Exception ex) { Tell("erreur", ex.Message); }
            }
            eng.Close();
        }
        static void Load(int slot, string file) { try { eng.Load(slot, file); } finally { try { File.Delete(file); } catch { } } Tell("charge", slot); }

        // ------------------------------------------------------------ une écoute : du moment où la touche est enfoncée à celui où elle est lâchée. La liste des ordres peut arriver pendant ce temps (le poste a changé de mode).
        static void Session(string n, bool answers, string micId, string[] forbidden)
        {
            Stopwatch q = Stopwatch.StartNew(); VoiceMic m = null; if (Fake == null) { m = new VoiceMic(); string no = m.Open(micId, forbidden); if (no != null) { Tell("refus", n, no); return; } }
            Tell("ecoute", n, q.ElapsedMilliseconds); q.Restart(); bool keep = true; string l;
            while (!quit && q.ElapsedMilliseconds < MaxMs) { l = Next(100); if (l == "ferme") break; if (l == "annule") { keep = false; break; } if (l != null && l.StartsWith("ordres\t")) Load(Orders, l.Substring(7)); if (m != null) Tell("niveau", n, m.Level * 100 / 32768); }
            if (keep && !quit && m != null) Thread.Sleep(Tail); short[] pcm = m != null ? m.Close() : keep ? Wav(Fake) : null; if (!keep || quit) { Tell("rien", n, "annule"); return; } Hear(n, pcm, answers, true);
        }
        static void Hear(string n, short[] pcm, bool answers, bool tell)
        {
            int peak = 0; foreach (short v in pcm) peak = Math.Max(peak, Math.Abs((int)v)); if (tell && pcm.Length < VoiceMic.Rate / 5) { Tell("rien", n, "court"); return; } if (tell && peak < 40) { Tell("rien", n, "muet"); return; } if (tell && !Speech(pcm)) { Tell("rien", n, "silence"); return; }
            eng.Use(Orders, true); eng.Use(Answers, answers); VoiceEngine.Result r = eng.Listen(Pad(To16(pcm)), 8000); if (!tell) return; if (r.Error != null) throw new IOException(r.Error);
            StringBuilder b = new StringBuilder("dit\t" + n + "\t" + r.Ms + "\t" + pcm.Length * 1000L / VoiceMic.Rate + "\t" + peak); foreach (VoiceEngine.Heard h in r.Phrases) b.Append("\t" + (h.Rejected ? "?" : "") + (h.Conf > 0 ? Math.Max(0.5, h.Score) : h.Score).ToString("0.000", CultureInfo.InvariantCulture) + " " + h.Text); foreach (VoiceEngine.Heard h in r.Others) b.Append("\t|" + h.Score.ToString("0.000", CultureInfo.InvariantCulture) + " " + h.Text); Tell(b.ToString());
        }
        // quelqu'un a-t-il parlé ? Le niveau, par tranches de 10 ms, doit dépasser nettement le bruit de fond au moins un dixième de seconde
        public static bool Speech(short[] s)
        {
            int t = VoiceMic.Rate / 100, n = s.Length / t; if (n < 10) return false; double[] e = new double[n]; for (int i = 0; i < n; i++) { double p = 0; for (int k = 0; k < t; k++) { double v = s[i * t + k]; p += v * v; } e[i] = Math.Sqrt(p / t); }
            double[] o = (double[])e.Clone(); Array.Sort(o); double floor = Math.Max(4, o[n / 10]); int loud = 0; foreach (double v in e) if (v > floor * 3) loud++; return loud >= 10;
        }
        // 48 kHz -> 16 kHz : filtre passe-bas, puis une valeur sur trois
        public static short[] To16(short[] s)
        {
            const int L = 48; double[] h = new double[2 * L + 1]; double t = 0; for (int i = -L; i <= L; i++) { double x = i / 3.0 * 0.94, w = 0.54 + 0.46 * Math.Cos(Math.PI * i / L); h[i + L] = (i == 0 ? 1 : Math.Sin(Math.PI * x) / (Math.PI * x)) * w; t += h[i + L]; }
            short[] r = new short[s.Length / 3]; for (int i = 0; i < r.Length; i++) { double v = 0; for (int k = -L; k <= L; k++) { int j = i * 3 + k; if (j >= 0 && j < s.Length) v += s[j] * h[k + L]; } r[i] = (short)Math.Max(-32768, Math.Min(32767, v / t)); } return r;
        }
        // une demi-seconde de calme avant, 0,8 s après : le moteur attend un silence pour conclure
        public static short[] Pad(short[] s) { Random q = new Random(1); short[] r = new short[8000 + s.Length + 12800]; for (int i = 0; i < r.Length; i++) r[i] = (short)q.Next(-6, 7); Array.Copy(s, 0, r, 8000, s.Length); return r; }
        static short[] Wav(string file) { byte[] b = File.ReadAllBytes(file); short[] s = new short[Math.Max(0, b.Length - 44) / 2]; Buffer.BlockCopy(b, 44, s, 0, s.Length * 2); return s; }      // essais : 48 kHz, 16 bits, mono
    }

    // Micro du PC, 48 kHz, 16 bits, mono. Ouvert seulement pendant que l'opérateur tient la touche d'écoute.
    public class VoiceMic
    {
        public const int Rate = 48000; const int Count = 10, Frames = Rate / 25;      // dix tampons de 40 ms
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Format { public ushort Tag, Ch; public uint Rate, Bytes; public ushort Align, Bits, Cb; }
        [StructLayout(LayoutKind.Sequential)] struct Hdr { public IntPtr Data; public uint Len, Rec; public IntPtr User; public uint Flags, Loops; public IntPtr Next, Res; }
        [DllImport("winmm.dll")] static extern uint waveInOpen(out IntPtr h, uint dev, ref Format f, IntPtr cb, IntPtr inst, uint flags);
        [DllImport("winmm.dll")] static extern uint waveInPrepareHeader(IntPtr h, IntPtr hdr, uint size);
        [DllImport("winmm.dll")] static extern uint waveInUnprepareHeader(IntPtr h, IntPtr hdr, uint size);
        [DllImport("winmm.dll")] static extern uint waveInAddBuffer(IntPtr h, IntPtr hdr, uint size);
        [DllImport("winmm.dll")] static extern uint waveInStart(IntPtr h);
        [DllImport("winmm.dll")] static extern uint waveInReset(IntPtr h);
        [DllImport("winmm.dll")] static extern uint waveInClose(IntPtr h);
        [DllImport("winmm.dll")] static extern uint waveInGetNumDevs();
        [DllImport("winmm.dll", EntryPoint = "waveInMessage")] static extern uint Ask(IntPtr h, uint m, out uint a, out uint b);
        [DllImport("winmm.dll", EntryPoint = "waveInMessage")] static extern uint AskSize(IntPtr h, uint m, out uint size, IntPtr zero);
        [DllImport("winmm.dll", EntryPoint = "waveInMessage")] static extern uint AskId(IntPtr h, uint m, IntPtr buf, IntPtr size);

        // identifiant Windows de l'entrée son n° i (le même que dans les listes de cartes son de SDRLink) ; lu sans l'ouvrir
        public static string IdOf(uint i)
        {
            uint n; IntPtr h = new IntPtr(i); if (AskSize(h, 2066, out n, IntPtr.Zero) != 0 || n < 4 || n > 2000) return ""; IntPtr p = Marshal.AllocHGlobal((int)n + 2); try { return AskId(h, 2065, p, new IntPtr(n)) == 0 ? Marshal.PtrToStringUni(p) : ""; } finally { Marshal.FreeHGlobal(p); }
        }
        public static List<string> Ids() { List<string> l = new List<string>(); uint n = waveInGetNumDevs(); for (uint i = 0; i < n; i++) l.Add(IdOf(i)); return l; }
        // numéro de l'entrée par défaut de Windows ; -1 = aucune
        public static int Default() { uint n, f; return Ask(new IntPtr(-1), 0x2015, out n, out f) != 0 || n == uint.MaxValue ? -1 : (int)n; }

        IntPtr h; readonly IntPtr[] hd = new IntPtr[Count], mem = new IntPtr[Count]; AutoResetEvent ev; Thread th; volatile bool run; volatile int level; int next; readonly List<short[]> got = new List<short[]>();
        static readonly uint Hs = (uint)Marshal.SizeOf(typeof(Hdr)); static readonly int FlagsAt = (int)Marshal.OffsetOf(typeof(Hdr), "Flags"), RecAt = (int)Marshal.OffsetOf(typeof(Hdr), "Rec");
        public int Level { get { return level; } }

        // ouvre l'entrée demandée ("" = celle de Windows par défaut) ; rend null, ou la raison du refus
        public string Open(string id, string[] forbidden)
        {
            List<string> ids = Ids(); int dev = id.Length > 0 ? ids.IndexOf(id) : Default(); if (dev < 0 || dev >= ids.Count) return id.Length > 0 ? Lang.T("carte son débranchée ou désactivée", "sound card unplugged or disabled") : Lang.T("aucun micro dans Windows", "no microphone in Windows");
            if (Array.IndexOf(forbidden, ids[dev]) >= 0) return Lang.T("ce micro est le son reçu du poste : choisissez un autre micro", "this microphone is the sound received from the rig: choose another microphone");
            Format f = new Format(); f.Tag = 1; f.Ch = 1; f.Rate = Rate; f.Bits = 16; f.Align = 2; f.Bytes = Rate * 2; ev = new AutoResetEvent(false);
            uint r = waveInOpen(out h, (uint)dev, ref f, ev.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, 0x50000); if (r != 0) { h = IntPtr.Zero; ev.Close(); return Lang.F("micro impossible à ouvrir (erreur {0}) : vérifiez Paramètres de Windows > Confidentialité > Microphone", "the microphone cannot be opened (error {0}): check Windows Settings > Privacy > Microphone", r); }
            for (int i = 0; i < Count; i++) { mem[i] = Marshal.AllocHGlobal(Frames * 2); hd[i] = Marshal.AllocHGlobal((int)Hs); Hdr x = new Hdr(); x.Data = mem[i]; x.Len = Frames * 2; Marshal.StructureToPtr(x, hd[i], false); waveInPrepareHeader(h, hd[i], Hs); waveInAddBuffer(h, hd[i], Hs); }
            run = true; th = new Thread(Loop); th.IsBackground = true; th.Priority = ThreadPriority.Highest; th.Name = "Micro"; th.Start(); waveInStart(h); return null;
        }
        void Loop() { int k = 0; while (run) { ev.WaitOne(100); while (Take(k, true)) k = (k + 1) % Count; } next = k; }
        bool Take(int i, bool again)
        {
            if ((Marshal.ReadInt32(hd[i], FlagsAt) & 1) == 0) return false; int n = Marshal.ReadInt32(hd[i], RecAt) / 2;
            if (n > 0) { short[] s = new short[n]; Marshal.Copy(mem[i], s, 0, n); lock (got) got.Add(s); int m = 0; foreach (short v in s) m = Math.Max(m, Math.Abs((int)v)); level = m; }
            Marshal.WriteInt32(hd[i], FlagsAt, Marshal.ReadInt32(hd[i], FlagsAt) & ~1); if (again) waveInAddBuffer(h, hd[i], Hs); return true;
        }
        // referme le micro et rend tout le son pris
        public short[] Close()
        {
            if (h == IntPtr.Zero) return new short[0]; run = false; ev.Set(); th.Join(1000); waveInReset(h); for (int k = 0; k < Count; k++) Take((next + k) % Count, false);
            for (int i = 0; i < Count; i++) { waveInUnprepareHeader(h, hd[i], Hs); Marshal.FreeHGlobal(hd[i]); Marshal.FreeHGlobal(mem[i]); } waveInClose(h); h = IntPtr.Zero; ev.Close(); level = 0;
            List<short> r = new List<short>(); lock (got) { foreach (short[] s in got) r.AddRange(s); got.Clear(); } return r.ToArray();
        }
    }
}
