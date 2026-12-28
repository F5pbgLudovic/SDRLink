using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

namespace SDRLink
{
    // Voix (1.90, reprise de HamRadioLink) : SDRLink dit à voix haute la fréquence, le mode, ses messages… pour être utilisable sans regarder l'écran.
    // Désactivée par défaut ; tout se règle dans la fenêtre du bouton « Voix » (MainFormVoice). La phrase est fabriquée en mémoire par une voix déjà installée dans Windows, dans la langue de SDRLink, ou, en français,
    // à partir des mots enregistrés par F5PBG (VoiceWords), puis jouée sur la sortie choisie. Jamais sur la carte son d'émission du poste ni dans le câble audio virtuel : la voix partirait sur l'air ou dans le décodeur.
    public static class Voice
    {
        public const int Info = 0, Ask = 1, Alert = 2;      // annonce spontanée, réponse à une touche, alerte
        // réglages, tenus à jour par MainFormVoice (la voix parle sur son propre fil)
        public static volatile bool On, Headset;                      // Headset, écoute au casque : le micro ne peut pas reprendre la voix, elle parle donc aussi pendant l'émission
        public static volatile string Id = "", OutId = "", TxCardId = "", CableName = "";
        public static volatile int Speed = 1, Volume = 80;
        public static string VoiceId { get { string id = Id ?? ""; return Lang.Code != "fr" ? (VoiceWords.Is(id) ? "" : id) : VoiceWords.Is(id) || !Lacking ? VoiceWords.Real(id) : VoiceWords.First; } }
        // Windows n'a aucune voix française : la voix fournie avec le programme parle à sa place
        static volatile int french = -1; static bool Lacking { get { if (french < 0) try { french = Tokens("fr").Count; } catch { french = 0; } return french == 0; } }      // -1 : pas encore cherché
        static readonly bool noWindows = Environment.GetEnvironmentVariable("SDRLINK_TEST_VOICE_NONE") != null;      // essais : un Windows sans aucune voix

        // Le poste émet : tenu à jour par MainFormVoice. La voix se tait, sauf au casque.
        public static volatile bool OnAir;
        public static bool Muted { get { return Hold || (OnAir && !Headset); } }
        public static volatile bool Hold;                             // l'opérateur donne un ordre parlé : silence complet tant que le micro écoute
        // bip court : « le micro écoute, parlez ». Hors file d'attente ; jamais pendant une émission
        public static void Beep()
        {
            if (OnAir && !Headset) return; if (ToFile != null) File.AppendAllText(ToFile, DateTime.Now.ToString("HH:mm:ss.fff") + "  (bip)\r\n"); string dev = OutId; float g = Volume / 100f;
            ThreadPool.QueueUserWorkItem(delegate { string e = PlayWith(dev, bip, 22050, g, delegate { return OnAir && !Headset; }); if (e != null) Log.Write("Voix : bip : " + e); });
        }
        static readonly short[] bip = MakeBip(); static short[] MakeBip() { int n = 22050 * 70 / 1000; short[] s = new short[n]; for (int i = 0; i < n; i++) s[i] = (short)(5000 * Math.Sin(2 * Math.PI * 880 * i / 22050.0) * Math.Min(1, Math.Min(i, n - i) / 200.0)); return s; }
        // ------------------------------------------------------------ file d'attente
        class Msg { public string Text, Key; public int Prio, At; public bool Twin; }
        static readonly List<Msg> queue = new List<Msg>(); static readonly AutoResetEvent wake = new AutoResetEvent(false);
        static Thread th; static volatile bool cut; static volatile int nowPrio = -1; static string nowKey;
        public static volatile string Last = "";                      // dernière phrase dite (touche « Répéter »)
        public static volatile string Error;                          // dernier problème, montré dans la fenêtre « Voix » (null = tout va bien)
        public static volatile string Dropped;                        // dernière phrase abandonnée parce qu'elle avait trop attendu (journal, essais)
        public delegate string PlayFn(string deviceId, short[] pcm, int rate, float gain, Func<bool> stop);
        // copie d'essai (SDRLINK_DATA) : les phrases vont dans voix.txt du dossier de données, rien ne sort des haut-parleurs
        static readonly string ToFile = Environment.GetEnvironmentVariable("SDRLINK_DATA") != null ? Path.Combine(Log.DataDir, "voix.txt") : null;
        static readonly PlayFn PlayWith = ToFile == null ? new PlayFn(Player.Play) : Environment.GetEnvironmentVariable("SDRLINK_TEST_VOICE_PLAY") == null ? delegate { return null; } : new PlayFn(delegate(string d, short[] pcm, int rate, float gain, Func<bool> stop) { return Player.Play(d, pcm, rate, 0, stop); });      // SDRLINK_TEST_VOICE_PLAY : essai de la sortie son avec un son nul
        public static int OpenMs, PlayedMs, CloseMs, Gaps;            // dernière lecture : sortie ouverte, phrase finie, sortie refermée, trous dans le son (journal, essais)
        static readonly int[] MaxAge = { 8000, 30000, 600000 };        // une annonce qui a trop attendu n'est plus dite ; une réponse demandée attend la fin d'une alerte ; une alerte attend la fin de l'émission

        // text : phrase dans la langue de SDRLink. key : une annonce plus récente de même clé remplace celle qui attend (seule la dernière fréquence compte)
        // twin : HamRadioLink, sur le même poste, va annoncer la même chose (fréquence, mode) ; il a la parole, même si c'est une réponse
        public static void Say(string text, int prio, string key, bool twin = false)
        {
            if (string.IsNullOrEmpty(text) || (!On && prio != Ask) || (prio != Alert && Muted)) return;
            lock (queue)
            {
                if (prio == Ask) queue.RemoveAll(delegate(Msg m) { return m.Prio != Alert; }); else if (key != null) queue.RemoveAll(delegate(Msg m) { return m.Key == key; });
                Msg n = new Msg(); n.Text = text; n.Key = key; n.Prio = prio; n.Twin = twin; n.At = Environment.TickCount; int i = 0; while (i < queue.Count && queue[i].Prio >= prio) i++; queue.Insert(i, n);
                if (queue.Count > 12) queue.RemoveRange(12, queue.Count - 12);
                if (nowPrio >= 0 && nowPrio < Alert && prio > Info) cut = true;      // une réponse ou une alerte coupe la phrase en cours (jamais une alerte)
                if (th == null) { th = new Thread(Loop); th.IsBackground = true; th.Name = "Voix"; th.Priority = ThreadPriority.AboveNormal; th.SetApartmentState(ApartmentState.STA); th.Start(); }
            }
            wake.Set();
        }
        public static void Stop() { lock (queue) queue.Clear(); cut = true; }
        // l'opérateur vient d'appuyer sur une touche : ce qui se dit ne l'intéresse plus ; les alertes restent (most = Info : les réponses aussi)
        public static void Hush(int most = Ask) { lock (queue) { queue.RemoveAll(delegate(Msg m) { return m.Prio <= most; }); if (nowPrio >= 0 && nowPrio <= most) cut = true; } }
        // l'annonce de cette clé n'est plus vraie : elle s'arrête, ou n'est pas dite
        public static void Drop(string key) { lock (queue) { queue.RemoveAll(delegate(Msg m) { return m.Key == key; }); if (nowPrio >= 0 && nowKey == key) cut = true; } }
        public static bool Busy { get { lock (queue) return nowPrio >= 0 || queue.Count > 0; } }

        // HamRadioLink parle-t-il ? Il lève cet événement Windows tant qu'il a quelque chose à dire. Rouvert à chaque fois : il disparaît avec HamRadioLink. here : HamRadioLink sait faire ce signal.
        static readonly string OtherName = Environment.GetEnvironmentVariable("SDRLINK_DATA") == null ? "HamRadioLink-parle" : Environment.GetEnvironmentVariable("SDRLINK_TEST_PARLE") ?? "";      // copie d'essai : seulement le faux signal demandé
        static bool OtherSpeaks(out bool here)
        {
            here = false; if (OtherName.Length == 0) return false; EventWaitHandle e;
            try { if (!EventWaitHandle.TryOpenExisting(OtherName, System.Security.AccessControl.EventWaitHandleRights.Synchronize, out e)) return false; } catch { return false; }
            using (e) { here = true; return e.WaitOne(0); }
        }
        static bool OtherSpeaks() { bool here; return OtherSpeaks(out here); }
        // annonce spontanée (fréquence, mode, message…) : elle lui laisse la parole. Ce que l'opérateur vient de demander ou de choisir au clavier est toujours dit ; une alerte attend.
        static bool Yields(Msg m) { return m.Twin || m.Prio == Info && m.Key != "tab" && m.Key != "fenetre"; }
        // la même nouvelle arrive aux deux programmes presque en même temps : un court instant pour voir s'il la dit
        const int TwinWait = 1600; static int twinMiss;
        static bool LeftToOther(Msg m)
        {
            bool here; if (!Yields(m)) return false; if (OtherSpeaks(out here)) return true; if (!here) return false;
            // Twin : il relit le poste, puis attend 0,6 s que rien ne bouge ; s'il s'est tu deux fois de suite (annonce décochée, autre poste), on ne l'attend plus autant
            int most = m.Twin && twinMiss < 2 ? TwinWait : 300, t0 = Environment.TickCount;
            while (!cut && unchecked(Environment.TickCount - t0) < most) { Thread.Sleep(20); if (OtherSpeaks()) { twinMiss = 0; return true; } }
            if (m.Twin && !cut && twinMiss < 2) twinMiss++;
            return false;
        }

        static void Loop()
        {
            while (true)
            {
                int wait; lock (queue) wait = queue.Count > 0 ? 100 : Timeout.Infinite; wake.WaitOne(wait);      // une alerte attend la fin de l'émission ; sinon le fil dort
                while (true)
                {
                    Msg m = null; int now = Environment.TickCount; string late = null;
                    lock (queue)
                    {
                        queue.RemoveAll(delegate(Msg x) { int age = unchecked(now - x.At); if (age <= MaxAge[x.Prio]) return false; late += "non dite, a attendu " + age / 1000 + " s : " + x.Text + " "; return true; });
                        if (queue.Count > 0 && !Muted && !(queue[0].Prio == Alert && OtherSpeaks())) { m = queue[0]; queue.RemoveAt(0); nowPrio = m.Prio; nowKey = m.Key; cut = false; }
                    }
                    if (late != null) { Dropped = late.TrimEnd(); Log.Write("Voix : " + Dropped); } if (m == null) break;
                    try
                    {
                        if (LeftToOther(m)) { if (m.Twin) Last = m.Text; Log.Write("Voix : laissée à HamRadioLink : " + m.Text); continue; } if (cut) continue;
                        bool yields = Yields(m), gave = false; Stopwatch sw = Stopwatch.StartNew(); int rate; string said = m.Text; short[] pcm = Make(said, VoiceId, Speed, out rate); if (m.Key != "fenetre") Last = m.Text; if (pcm == null) continue;
                        long made = sw.ElapsedMilliseconds; OpenMs = Gaps = 0; if (ToFile != null) File.AppendAllText(ToFile, DateTime.Now.ToString("HH:mm:ss.fff") + "  " + said + "\r\n");
                        ScreenReader.Start(); string err = PlayWith(OutId, pcm, rate, Volume / 100f, delegate { ScreenReader.Again(); if (yields && OtherSpeaks()) { if (m.Twin) twinMiss = 0; gave = true; } return cut || Muted || gave; }); SetError(err); if (err == null) Log.Write("Voix : " + said + "  (prête en " + made + " ms, sortie ouverte en " + OpenMs + " ms, " + (pcm.Length / (double)rate).ToString("0.0") + " s" + (Gaps > 0 ? ", " + Gaps + " trous" : "") + (gave ? ", coupée : HamRadioLink parle" : cut || Muted ? ", coupée" : "") + (VoiceWords.Is(VoiceId) && VoiceWords.Missing != null ? ", voix de Windows : « " + VoiceWords.Missing + " » n'est pas enregistré" : "") + ")");
                        if (m.Prio == Alert && Muted && !cut) lock (queue) queue.Insert(0, m);      // alerte coupée par l'émission : redite en entier après
                    }
                    catch (Exception ex) { SetError(Plain(ex)); }
                    finally { nowPrio = -1; }
                }
            }
        }
        static void SetError(string e) { if (e != Error) { Error = e; if (e != null) Log.Write("Voix : " + e); } }

        // ------------------------------------------------------------ voix de Windows (SAPI) : les voix classiques et les plus récentes, dans la langue choisie seulement
        // Appels par réflexion et non par « dynamic » : première phrase prête en 0,35 s au lieu de 1 à 2 s, les suivantes en 10 ms (mesuré le 2026-12-26).
        public class Installed { public string Id, Name; }
        static readonly string[] Cats = { @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Speech_OneCore\Voices", @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Speech\Voices" };
        static object New(string progId) { Type t = Type.GetTypeFromProgID(progId); if (t == null) throw new IOException(Lang.T("la synthèse vocale de Windows est absente", "Windows speech synthesis is missing")); return Activator.CreateInstance(t); }
        static object Call(object o, string name, params object[] a) { return o.GetType().InvokeMember(name, BindingFlags.InvokeMethod, null, o, a); }
        static object Get(object o, string name) { return o.GetType().InvokeMember(name, BindingFlags.GetProperty, null, o, null); }
        static void Put(object o, string name, object v) { o.GetType().InvokeMember(name, v is ValueType ? BindingFlags.PutDispProperty : BindingFlags.PutRefDispProperty, null, o, new object[] { v }); }
        static string Attr(object token, string name) { try { return Call(token, "GetAttribute", name) as string; } catch { return null; } }
        static bool Speaks(string lang, int id)
        {   // « 40C », « 40C;C »… : langue principale 0x0C = français (France, Canada, Belgique, Suisse)
            foreach (string p in (lang ?? "").Split(';')) { int v; if (int.TryParse(p.Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v) && (v & 0x3FF) == id) return true; }
            return false;
        }
        // langue principale de chaque langue de SDRLink, dans la numérotation de Windows
        static readonly int[] Primary = { 0x0C, 0x09, 0x07, 0x0A, 0x10, 0x13, 0x16, 0x15, 0x05, 0x1B, 0x24, 0x1A, 0x0E, 0x18, 0x02, 0x08, 0x1D, 0x06, 0x14, 0x0B, 0x25, 0x26, 0x27 };
        static List<object> Tokens(string code)
        {
            List<object> r = new List<object>(); int id = Primary[Math.Max(0, Array.IndexOf(Lang.Codes, code))]; if (noWindows) return r;
            foreach (string cat in Cats)
            {
                object c = New("SAPI.SpObjectTokenCategory"), l; int n; try { Call(c, "SetId", cat, false); l = Call(c, "EnumerateTokens", "", ""); n = (int)Get(l, "Count"); } catch { continue; }      // catégorie absente de ce Windows
                for (int i = 0; i < n; i++) { object t = Call(l, "Item", i); if (Speaks(Attr(t, "Language"), id)) r.Add(t); }
            }
            return r;
        }
        // voix que l'on peut choisir dans la langue de la voix
        public static List<Installed> Voices()
        {
            List<Installed> r = new List<Installed>(); string code = Lang.Code;
            try { foreach (object t in Tokens(code)) { Installed v = new Installed(); v.Id = (string)Get(t, "Id"); v.Name = Attr(t, "Name"); if (string.IsNullOrEmpty(v.Name)) v.Name = Call(t, "GetDescription", 0) as string ?? v.Id; r.Add(v); } }
            catch (Exception ex) { SetError(Plain(ex)); }
            if (code == "fr") { french = r.Count; r.AddRange(VoiceWords.List()); } return r;
        }
        public static string NoVoice { get { return Lang.F("aucune voix de Windows en {0} : Paramètres de Windows > Heure et langue > Voix > Ajouter des voix", "no Windows voice in {0}: Windows Settings > Time & language > Speech > Add voices", Lang.Names[Math.Max(0, Array.IndexOf(Lang.Codes, Lang.Code))]); } }
        static string Plain(Exception ex) { return (ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex).Message; }

        [ThreadStatic] static object sp; [ThreadStatic] static string spId;      // voix en mémoire : langue et identifiant
        // phrase -> son 16 bits, mono, en mémoire : 22 kHz pour une voix de Windows, fréquence des enregistrements pour une voix enregistrée (null = texte vide)
        public static short[] Make(string text, string voiceId, int speed, out int rate)
        {
            rate = 22050; if (string.IsNullOrEmpty(text)) return null; if (VoiceWords.Is(voiceId)) { short[] w = VoiceWords.Make(text, voiceId, speed, out rate); if (w != null) return w; rate = 22050; voiceId = ""; }      // un mot n'est pas enregistré : phrase entière par une voix de Windows
            if (sp == null) { sp = New("SAPI.SpVoice"); spId = null; } string code = Lang.Code, id = code + voiceId;
            if (spId == null || spId != id)
            {
                List<object> l = Tokens(code); if (l.Count == 0) throw new IOException(NoVoice); object want = l[0]; string here = CultureInfo.CurrentUICulture.LCID.ToString("X");
                if (code != "fr") foreach (object t in l) if (Attr(t, "Language") == here) { want = t; break; }      // plusieurs pays pour une langue (anglais, portugais…) : d'abord celui de Windows
                foreach (object t in l) if ((string)Get(t, "Id") == voiceId) { want = t; break; } Put(sp, "Voice", want); spId = id;
            }
            object fm = New("SAPI.SpAudioFormat"), ms = New("SAPI.SpMemoryStream"); Put(fm, "Type", 22); Put(ms, "Format", fm); Put(sp, "AudioOutputStream", ms);      // 22 = 22 kHz 16 bits mono
            Put(sp, "Rate", speed); Put(sp, "Volume", 100); Call(sp, "Speak", text, 16);      // 16 : le texte n'est pas du XML
            byte[] b = (byte[])Call(ms, "GetData"); Marshal.ReleaseComObject(ms); Marshal.ReleaseComObject(fm);
            short[] s = new short[b.Length / 2]; Buffer.BlockCopy(b, 0, s, 0, s.Length * 2); return Trim(s, rate);
        }
        // silences retirés au début et à la fin (la réponse vient plus vite) ; 20 ms gardées au début, 60 ms à la fin
        static short[] Trim(short[] s, int rate)
        {
            int a = 0, z = s.Length - 1; while (a < s.Length && Math.Abs((int)s[a]) < 200) a++; while (z > a && Math.Abs((int)s[z]) < 200) z--; if (a >= s.Length) return s;
            a = Math.Max(0, a - rate / 50); z = Math.Min(s.Length - 1, z + rate * 6 / 100); short[] r = new short[z - a + 1]; Array.Copy(s, a, r, 0, r.Length); return r;
        }

        // ------------------------------------------------------------ sortie son : jamais une carte d'émission
        // la carte son d'émission du poste (Tune, micro vers le poste) et le câble audio virtuel qui reçoit le son du WebSDR
        public static bool IsTxCard(string id) { return !string.IsNullOrEmpty(id) && id == TxCardId; }
        // CableName : nom donné par l'ancienne interface son de Windows, coupé à 31 caractères
        public static bool IsCable(string fullName) { string c = CableName ?? ""; return c.Length > 0 && (fullName ?? "").StartsWith(c, StringComparison.OrdinalIgnoreCase); }

        static class Player
        {
            // joue le son en entier ou jusqu'à ce que stop réponde vrai ; rend null, ou la raison d'un refus ou d'un échec
            public static string Play(string deviceId, short[] pcm, int rate, float gain, Func<bool> stop)
            {
                string id = deviceId.Length > 0 ? deviceId : AudioEndpoints.DefaultOutputId() ?? "";
                if (IsTxCard(id)) return Lang.T("la sortie choisie est la carte son d'émission du poste : la voix partirait sur l'air. Choisissez une autre sortie.", "the chosen output is the rig's transmit sound card: the voice would go on the air. Choose another output.");
                AudioRecorder.IAudioClient client = null; RigMonitor.IAudioRenderClient render = null; Stopwatch sw = Stopwatch.StartNew();
                try
                {
                    string name; IntPtr p = deviceId.Length > 0 ? AudioEndpoints.ActivateDevice(deviceId, typeof(AudioRecorder.IAudioClient).GUID, out name) : AudioEndpoints.ActivateDefaultOutput(typeof(AudioRecorder.IAudioClient).GUID, out name);
                    try { client = (AudioRecorder.IAudioClient)Marshal.GetObjectForIUnknown(p); } finally { Marshal.Release(p); }
                    if (IsCable(name)) return Lang.T("la sortie choisie est le câble audio virtuel : la voix irait dans le logiciel de décodage. Choisissez une autre sortie.", "the chosen output is the virtual audio cable: the voice would go into the decoding software. Choose another output.");
                    IntPtr wf; Marshal.ThrowExceptionForHR(client.GetMixFormat(out wf)); int ch, sr, bits; bool flt;
                    try
                    {
                        int tag = Marshal.ReadInt16(wf, 0) & 0xFFFF; ch = Marshal.ReadInt16(wf, 2); sr = Marshal.ReadInt32(wf, 4); bits = Marshal.ReadInt16(wf, 14); flt = tag == 3;
                        if (tag == 0xFFFE) { byte[] g = new byte[16]; Marshal.Copy(new IntPtr(wf.ToInt64() + 24), g, 0, 16); flt = new Guid(g) == new Guid("00000003-0000-0010-8000-00aa00389b71"); }
                        if (ch < 1 || sr < 8000 || (flt ? bits != 32 : bits != 16 && bits != 24 && bits != 32)) return Lang.F("format audio non pris en charge ({0} bits, {1} Hz)", "unsupported audio format ({0} bits, {1} Hz)", bits, sr);
                        // partagé, une seconde de son d'avance : la phrase reste continue quand le PC est très chargé (diffusion vidéo, décodage FT8…) ; une coupure arrête la sortie d'un coup, sans attendre la fin de cette réserve
                        Marshal.ThrowExceptionForHR(client.Initialize(0, 0, 10000000, 0, wf, IntPtr.Zero));
                    }
                    finally { Marshal.FreeCoTaskMem(wf); }
                    Guid iid = typeof(RigMonitor.IAudioRenderClient).GUID; IntPtr r; Marshal.ThrowExceptionForHR(client.GetService(ref iid, out r));
                    try { render = (RigMonitor.IAudioRenderClient)Marshal.GetObjectForIUnknown(r); } finally { Marshal.Release(r); }
                    int size; Marshal.ThrowExceptionForHR(client.GetBufferSize(out size)); int bpp = bits / 8; float[] of = flt ? new float[size * ch] : null; byte[] ob = flt ? null : new byte[size * bpp * ch];
                    long total = (long)pcm.Length * sr / rate, done = -(sr / 25), limit = sw.ElapsedMilliseconds + pcm.Length * 1000L / rate + 10000; double step = rate / (double)sr; bool started = false;      // 40 ms de silence d'abord : la première syllabe n'est pas mangée par l'ouverture de la sortie
                    while (!stop())
                    {
                        int pad; Marshal.ThrowExceptionForHR(client.GetCurrentPadding(out pad)); if (pad == 0 && started) { if (done >= total) break; Gaps++; }
                        if (sw.ElapsedMilliseconds > limit) return Lang.T("la sortie son ne répond plus", "the sound output is no longer responding");
                        int todo = (int)Math.Min(size - pad, total - done);
                        if (todo > 0)
                        {
                            IntPtr buf; Marshal.ThrowExceptionForHR(render.GetBuffer(todo, out buf)); int k = 0;
                            for (int i = 0; i < todo; i++, done++)
                            {
                                double v = 0; if (done >= 0) { double t = done * step; int j = (int)t; double f = t - j; if (j < pcm.Length) v = (pcm[j] * (1 - f) + (j + 1 < pcm.Length ? pcm[j + 1] : 0) * f) / 32768.0 * gain; }
                                if (flt) for (int c = 0; c < ch; c++) of[k++] = (float)v;
                                else { int s = (int)Math.Round(v * (bpp == 2 ? 32767 : bpp == 3 ? 8388607 : 2147483647.0)); for (int c = 0; c < ch; c++) for (int q = 0; q < bpp; q++) ob[k++] = (byte)(s >> (8 * q)); }
                            }
                            if (flt) Marshal.Copy(of, 0, buf, k); else Marshal.Copy(ob, 0, buf, k); Marshal.ThrowExceptionForHR(render.ReleaseBuffer(todo, 0)); if (!started) { Marshal.ThrowExceptionForHR(client.Start()); started = true; OpenMs = (int)sw.ElapsedMilliseconds; }
                        }
                        Thread.Sleep(10);
                    }
                    PlayedMs = (int)sw.ElapsedMilliseconds;
                    return null;
                }
                catch (Exception ex) { return Lang.F("sortie son impossible : {0}", "sound output not possible: {0}", ex.Message); }
                finally { if (client != null) { try { client.Stop(); } catch { } } if (render != null) Marshal.ReleaseComObject(render); if (client != null) Marshal.ReleaseComObject(client); CloseMs = (int)sw.ElapsedMilliseconds; }
            }
        }
    }
}
