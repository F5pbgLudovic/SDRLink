using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using Microsoft.Win32;

namespace SDRLink
{
    // Ordres parlés (1.90, repris de HamRadioLink) : reconnaissance vocale de Windows 10 et 11 (installée avec la langue ; français et cinq autres langues), chargée dans le programme d'écoute (VoiceEar).
    // Elle reçoit du son en mémoire et n'ouvre elle-même aucun micro. Tout se passe sur ce PC : rien ne part sur Internet.
    public class VoiceEngine
    {
        public class Heard { public string Text = ""; public double Score; public int Conf; public bool Rejected; }      // Score : 0 à 1 ; Rejected : le moteur lui-même n'y croit pas
        public class Result { public List<Heard> Phrases = new List<Heard>(), Others = new List<Heard>(); public int Ms; public string Error; }

        // ------------------------------------------------------------ moteur installé
        const string Tokens = @"SOFTWARE\Microsoft\Speech_OneCore\Recognizers\Tokens";
        static readonly int[] Ids = { 0x0C, 0x09, 0x07, 0x0A, 0x10, 0x16 };      // français, anglais, allemand, espagnol, italien, portugais, dans la numérotation de Windows
        public static string None(string code) { return Lang.F("aucune reconnaissance vocale en {0} dans Windows : Paramètres de Windows > Heure et langue > Langue > Options > Reconnaissance vocale", "no speech recognition in {0} in Windows: Windows Settings > Time & language > Language > Options > Speech recognition", Lang.Names[Math.Max(0, Array.IndexOf(Lang.Codes, code))] + (code == "pt" ? " (Brasil)" : "")); }
        // clé du moteur d'une langue (« fr », « en »…) et son nom complet (« fr-FR », « fr-CA »…) ; null = aucun, why dit pourquoi
        public static string Find(string code, out string lang, out string why)
        {
            lang = null; why = None(code); int main = Ids[Math.Max(0, Array.IndexOf(VoiceOrders.Langs, code))]; string best = null; int mine = CultureInfo.CurrentUICulture.LCID;
            try
            {
                using (RegistryKey h = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32)) using (RegistryKey k = h.OpenSubKey(Tokens))
                {
                    if (k == null) return null;
                    foreach (string n in k.GetSubKeyNames()) using (RegistryKey a = k.OpenSubKey(n + @"\Attributes"))
                    {
                        int id; string l = a != null ? a.GetValue("Language") as string : null; if (l == null || !int.TryParse(l.Split(';')[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out id) || (id & 0x3FF) != main) continue;
                        if (best == null || id == mine) { best = @"HKEY_LOCAL_MACHINE\" + Tokens + @"\" + n; lang = CultureInfo.GetCultureInfo(id).Name; }
                    }
                }
            }
            catch (Exception ex) { why = ex.Message; return null; }
            if (best != null) why = null; return best;
        }

        // ------------------------------------------------------------ mise en route
        ISpRecognizer rec; ISpRecoContext ctx; readonly Dictionary<int, ISpRecoGrammar> gram = new Dictionary<int, ISpRecoGrammar>(); readonly IntPtr fmt; static readonly Guid Wfx = new Guid("C31ADBAE-527F-4FF5-A230-F62BB61FF70C");
        static object New(string clsid) { return Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid(clsid), true)); }
        static void Ok(int hr, string what) { if (hr < 0) throw new InvalidOperationException(what + " (0x" + hr.ToString("X8") + ")"); }
        static ulong Flag(int e) { return (1UL << e) | (1UL << 30) | (1UL << 33); }
        const int EvStart = 37, EvReco = 38, EvFalse = 43;      // début d'une phrase, phrase reconnue, phrase rejetée
        // fil sans file de messages (MTA) obligatoire
        public VoiceEngine(string token)
        {
            rec = (ISpRecognizer)New("8A44FFB7-8140-432F-BEC5-1B5FF725BAC8"); ISpObjectToken t = (ISpObjectToken)New("9FF65B15-F7B4-4858-BFE6-DB2083DEDF68"); Ok(t.SetId(null, token, false), "moteur introuvable"); Ok(rec.SetRecognizer(t), "moteur refusé par Windows"); Marshal.ReleaseComObject(t);
            fmt = Marshal.AllocHGlobal(18); byte[] w = new byte[18]; Buffer.BlockCopy(new short[] { 1, 1 }, 0, w, 0, 4); Buffer.BlockCopy(new int[] { 16000, 32000 }, 0, w, 4, 8); Buffer.BlockCopy(new short[] { 2, 16, 0 }, 0, w, 12, 6); Marshal.Copy(w, 0, fmt, 18);      // 16 kHz, 16 bits, mono
            Ok(rec.CreateRecoContext(out ctx), "contexte"); Ok(ctx.SetNotifyWin32Event(), "évènement"); ulong i = Flag(EvStart) | Flag(EvReco) | Flag(EvFalse); Ok(ctx.SetInterest(i, i), "évènements"); Ok(ctx.SetMaxAlternates(4), "autres lectures");
        }
        public int Prop(string name, int v) { return rec.SetPropertyNum(name, v); }
        public int Prop(string name) { int v; return rec.GetPropertyNum(name, out v) == 0 ? v : -1; }
        // liste de phrases n° slot (norme SRGS, dans un fichier) ; remplace celle qui portait ce numéro
        public void Load(int slot, string file)
        {
            ISpRecoGrammar g, old; Ok(ctx.CreateGrammar((ulong)slot + 1, out g), "liste des ordres"); int hr = g.LoadCmdFromFile(file, 0); if (hr < 0) { Marshal.ReleaseComObject(g); Ok(hr, "liste des ordres refusée"); }
            if (gram.TryGetValue(slot, out old)) { old.SetRuleIdState(0, 0); Marshal.ReleaseComObject(old); } gram[slot] = g;
        }
        // avant de quitter : sinon Windows attend deux secondes que le moteur se libère
        public void Close() { foreach (ISpRecoGrammar g in gram.Values) Marshal.ReleaseComObject(g); gram.Clear(); Marshal.ReleaseComObject(ctx); Marshal.ReleaseComObject(rec); }
        public bool Has(int slot) { return gram.ContainsKey(slot); }
        public void Use(int slot, bool on) { ISpRecoGrammar g; if (gram.TryGetValue(slot, out g)) Ok(g.SetRuleIdState(0, on ? 1 : 0), "activation"); }

        // ------------------------------------------------------------ une phrase : du son à 16 kHz, et ce que le moteur y reconnaît
        // Windows numérote chaque son qu'il analyse. Une réponse porte ce numéro : celle d'une phrase précédente, arrivée en retard, n'est jamais prise pour la réponse à celle-ci.
        uint seen;
        public Result Listen(short[] pcm, int maxMs)
        {
            Result r = new Result(); Stopwatch q = Stopwatch.StartNew(); ISpStream s = (ISpStream)New("0DD1B55E-2EB8-42E2-B8D0-F11594A29477"); Guid f = Wfx; IntPtr ev = Marshal.AllocHGlobal(32 * 8 + 160), st = new IntPtr(ev.ToInt64() + 32 * 8);      // 32 : place d'un évènement en 64 bits, 24 en 32 bits
            try
            {
                Ok(s.SetBaseStream(new Sound(pcm), ref f, fmt), "son"); Ok(rec.SetInput(s, true), "entrée"); Ok(rec.SetRecoState(1), "départ"); int open = 0; bool done = false;
                while (!done && q.ElapsedMilliseconds < maxMs)
                {
                    ctx.WaitForNotifyEvent(20); done = At(st) >= pcm.Length * 2L && open == 0; Events(ev, r, ref open); if (done && open > 0) done = false;      // tout le son est analysé et aucune phrase n'est en cours
                }
                if (!done) r.Error = "la reconnaissance de Windows ne répond pas";
            }
            catch (Exception ex) { r.Error = ex.Message; }
            finally { rec.SetRecoState(3); rec.SetInput(null, true); if (rec.GetStatus(st) >= 0) seen = Math.Max(seen, (uint)Marshal.ReadInt32(st, 48)); s.Close(); Marshal.FreeHGlobal(ev); Marshal.ReleaseComObject(s); }
            r.Ms = (int)q.ElapsedMilliseconds; return r;
        }
        // jusqu'où le moteur a analysé le son donné, en octets ; -1 = il ne l'a pas commencé
        long At(IntPtr st) { return rec.GetStatus(st) >= 0 && (uint)Marshal.ReadInt32(st, 48) > seen ? Marshal.ReadInt64(st, 40) : -1; }
        void Events(IntPtr ev, Result r, ref int open)
        {
            uint n; while (ctx.GetEvents(8, ev, out n) >= 0 && n > 0) for (int k = 0; k < n; k++)
            {
                IntPtr e = new IntPtr(ev.ToInt64() + (16 + 2 * IntPtr.Size) * k); int id = Marshal.ReadInt16(e), ty = Marshal.ReadInt16(e, 2); IntPtr lp = Marshal.ReadIntPtr(e, 16 + IntPtr.Size);
                if ((uint)Marshal.ReadInt32(e, 4) > seen) { if (id == EvStart) open++; else if ((id == EvReco || id == EvFalse) && lp != IntPtr.Zero) { open = 0; Take(r, lp, id == EvFalse); } }
                if (lp != IntPtr.Zero && (ty == 1 || ty == 2)) Marshal.Release(lp); else if (lp != IntPtr.Zero && (ty == 3 || ty == 4)) Marshal.FreeCoTaskMem(lp);
            }
        }
        static readonly int ConfAt = IntPtr.Size == 8 ? 88 : 68;      // note de la phrase dans SPPHRASE.Rule (SREngineConfidence), selon la taille des adresses
        static Heard Read(ISpPhrase x, bool no)
        {
            IntPtr p, t; if (x.GetPhrase(out p) < 0) return null; x.GetText(0, uint.MaxValue, true, out t, IntPtr.Zero); Heard h = new Heard(); h.Rejected = no; h.Text = t != IntPtr.Zero ? Marshal.PtrToStringUni(t) ?? "" : ""; h.Score = BitConverter.ToSingle(BitConverter.GetBytes(Marshal.ReadInt32(p, ConfAt)), 0); h.Conf = (sbyte)Marshal.ReadByte(p, ConfAt + 4);
            Marshal.FreeCoTaskMem(p); if (t != IntPtr.Zero) Marshal.FreeCoTaskMem(t); return h;
        }
        static void Take(Result r, IntPtr lp, bool no)
        {
            object o = Marshal.GetObjectForIUnknown(lp); Heard h = Read((ISpPhrase)o, no); if (h != null) r.Phrases.Add(h);
            try { object[] a = new object[4]; uint n; if (((ISpRecoResult)o).GetAlternates(0, uint.MaxValue, 4, a, out n) >= 0) for (int i = 0; i < n; i++) { ISpPhrase y = a[i] as ISpPhrase; Heard z = y != null ? Read(y, no) : null; if (z != null && h != null && z.Text != h.Text) r.Others.Add(z); } } catch { }
        }

        // son en mémoire, lu par le moteur ; ensuite du silence, jusqu'à ce qu'on l'arrête : à la fin d'un son, le moteur de Windows le relirait en boucle
        class Sound : IStream
        {
            readonly byte[] b; long pos; public Sound(short[] s) { b = new byte[s.Length * 2]; Buffer.BlockCopy(s, 0, b, 0, b.Length); }
            public void Read(byte[] pv, int cb, IntPtr n) { int k = (int)Math.Max(0, Math.Min(cb, b.Length - pos)); if (k > 0) Array.Copy(b, pos, pv, 0, k); if (k < cb) Array.Clear(pv, k, cb - k); pos += cb; if (n != IntPtr.Zero) Marshal.WriteInt32(n, cb); }
            public void Seek(long d, int o, IntPtr n) { pos = o == 0 ? d : o == 1 ? pos + d : b.Length + d; if (n != IntPtr.Zero) Marshal.WriteInt64(n, pos); }
            public void Stat(out System.Runtime.InteropServices.ComTypes.STATSTG s, int f) { s = new System.Runtime.InteropServices.ComTypes.STATSTG(); s.type = 2; s.cbSize = b.Length; }
            public void Write(byte[] pv, int cb, IntPtr n) { throw new COMException("", unchecked((int)0x80030005)); } public void SetSize(long l) { } public void CopyTo(IStream s, long cb, IntPtr r, IntPtr w) { throw new NotImplementedException(); } public void Commit(int f) { } public void Revert() { } public void LockRegion(long o, long c, int t) { } public void UnlockRegion(long o, long c, int t) { } public void Clone(out IStream s) { throw new NotImplementedException(); }
        }

        // ------------------------------------------------------------ interfaces de la reconnaissance vocale de Windows (sapi.h) : seules les méthodes utiles sont décrites, les autres gardent leur place
        [ComImport, Guid("14056589-E16C-11D2-BB90-00C04F8EE6C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISpObjectToken { void a0(); void a1(); void a2(); void a3(); void a4(); void a5(); void a6(); void a7(); void a8(); void a9(); void a10(); void a11(); [PreserveSig] int SetId([MarshalAs(UnmanagedType.LPWStr)] string cat, [MarshalAs(UnmanagedType.LPWStr)] string id, [MarshalAs(UnmanagedType.Bool)] bool create); }
        [ComImport, Guid("12E3CCA9-7518-44C5-A5E7-BA5A79CB929E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISpStream { void Read(); void Write(); void Seek(); void SetSize(); void CopyTo(); void Commit(); void Revert(); void Lock(); void Unlock(); void Stat(); void Clone(); void GetFormat(); [PreserveSig] int SetBaseStream(IStream s, ref Guid fmt, IntPtr wfx); void GetBaseStream(); void BindToFile(); [PreserveSig] int Close(); }
        [ComImport, Guid("C2B5F241-DAA0-4507-9E16-5A1EAA2B7A5C"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISpRecognizer
        {
            [PreserveSig] int SetPropertyNum([MarshalAs(UnmanagedType.LPWStr)] string n, int v); [PreserveSig] int GetPropertyNum([MarshalAs(UnmanagedType.LPWStr)] string n, out int v); void p2(); void p3();
            [PreserveSig] int SetRecognizer(ISpObjectToken t); void r1(); [PreserveSig] int SetInput([MarshalAs(UnmanagedType.IUnknown)] object o, [MarshalAs(UnmanagedType.Bool)] bool changes); void r3(); void r4(); [PreserveSig] int CreateRecoContext(out ISpRecoContext c); void r6(); void r7(); void r8(); void r9(); [PreserveSig] int SetRecoState(int s); [PreserveSig] int GetStatus(IntPtr st);
        }
        [ComImport, Guid("F740A62F-7C15-489E-8234-940A33D9272D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISpRecoContext
        {
            void n0(); void n1(); void n2(); void n3(); [PreserveSig] int SetNotifyWin32Event(); [PreserveSig] int WaitForNotifyEvent(uint ms); void n6(); [PreserveSig] int SetInterest(ulong a, ulong b); [PreserveSig] int GetEvents(uint n, IntPtr ev, out uint got); void e2();
            void c0(); [PreserveSig] int CreateGrammar(ulong id, out ISpRecoGrammar g); void c2(); void c3(); [PreserveSig] int SetMaxAlternates(uint n);
        }
        [ComImport, Guid("2177DB29-7F45-47D0-8554-067E91C80502"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISpRecoGrammar
        {
            void b0(); void b1(); void b2(); void b3(); void b4(); void b5(); void b6(); void b7();
            void g0(); void g1(); [PreserveSig] int LoadCmdFromFile([MarshalAs(UnmanagedType.LPWStr)] string f, int opt); void g3(); void g4(); void g5(); void g6(); void g7(); [PreserveSig] int SetRuleIdState(uint id, int st);
        }
        [ComImport, Guid("20B053BE-E235-43CD-9A2A-8D17A48B7842"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISpRecoResult { void p0(); void p1(); void p2(); void p3(); void r0(); [PreserveSig] int GetAlternates(uint a, uint n, uint want, [Out, MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.IUnknown, SizeParamIndex = 2)] object[] alt, out uint got); }
        [ComImport, Guid("1A5C0354-B621-4B5A-8791-D306ED379E53"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISpPhrase { [PreserveSig] int GetPhrase(out IntPtr p); void p1(); [PreserveSig] int GetText(uint a, uint n, [MarshalAs(UnmanagedType.Bool)] bool rep, out IntPtr t, IntPtr attr); }
    }
}
