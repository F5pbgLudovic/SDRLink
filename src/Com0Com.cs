using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Ports;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace SDRLink
{
    // com0com (paires de ports COM virtuels reliés entre eux, licence GPL, https://sourceforge.net/projects/com0com/) :
    // détection, liste des paires, création d'une paire, et installation silencieuse à partir de l'installateur signé
    // embarqué dans SDRLink (vendor\com0com). Windows demande seulement l'autorisation d'administrateur. (1.49)
    public static class Com0Com
    {
        public class Pair
        {
            public int N;
            public string A, B;        // SDRLink ouvre A ; l'autre logiciel ouvre B
            public bool Busy;          // A déjà ouvert par un autre programme
            public override string ToString()
            {
                return Lang.F("SDRLink : {0}  ↔  votre logiciel : {1}", "SDRLink: {0}  ↔  your program: {1}", A, B) +
                       (Busy ? Lang.T("   (occupée par un autre programme)", "   (in use by another program)") : "");
            }
        }

        const string Hash64 = "26486b28604b49a9008c54feb11b9ece0008a8287ee5caf0bcf2a62f4317128f",
                     Hash86 = "de917425e022839f6374b509e3d34f3f9e9773915a44996194442337eadf4a5a";

        public static string SetupC()
        {
            foreach (string pf in new string[] { Environment.GetEnvironmentVariable("ProgramFiles(x86)"), Environment.GetEnvironmentVariable("ProgramFiles"), Environment.GetEnvironmentVariable("ProgramW6432") })
            {
                if (string.IsNullOrEmpty(pf)) continue;
                string p = Path.Combine(pf, "com0com\\setupc.exe");
                if (File.Exists(p)) return p;
            }
            return null;
        }

        public static bool Installed { get { return SetupC() != null || Pairs().Count > 0; } }

        // Paires déclarées dans le registre (lecture seule, sans droits d'administrateur).
        public static List<Pair> Pairs()
        {
            List<Pair> l = new List<Pair>();
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\COM0COM\PORT"))
                {
                    if (k == null) return l;
                    foreach (string n in k.GetSubKeyNames())
                    {
                        Match m = Regex.Match(n, @"^CNCA(\d+)$", RegexOptions.IgnoreCase);
                        if (!m.Success) continue;
                        string a = PortName(k, n), b = PortName(k, "CNCB" + m.Groups[1].Value);
                        if (a != null && b != null) { Pair p = new Pair(); p.N = int.Parse(m.Groups[1].Value); p.A = a; p.B = b; l.Add(p); }
                    }
                }
            }
            catch { }
            l.Sort(delegate(Pair x, Pair y) { return x.N.CompareTo(y.N); });
            return l;
        }

        static string PortName(RegistryKey k, string sub)
        {
            try { using (RegistryKey d = k.OpenSubKey(sub + @"\Device Parameters")) { return d == null ? null : d.GetValue("PortName") as string; } }
            catch { return null; }
        }

        public static bool IsComName(string s) { return s != null && Regex.IsMatch(s, @"^COM\d+$", RegexOptions.IgnoreCase); }
        public static string[] PortsNow() { try { return SerialPort.GetPortNames(); } catch { return new string[0]; } }

        // Paires utilisables : deux vrais noms COMn présents dans Windows, sans rapport avec le port du poste.
        // keep = port déjà choisi par SDRLink (tenu ouvert par lui : jamais marqué occupé).
        public static List<Pair> Usable(string rigPort, string keep)
        {
            List<Pair> l = new List<Pair>();
            HashSet<string> present = new HashSet<string>(PortsNow(), StringComparer.OrdinalIgnoreCase);
            foreach (Pair p in Pairs())
            {
                if (!IsComName(p.A) || !IsComName(p.B) || !present.Contains(p.A) || !present.Contains(p.B)) continue;
                if (rigPort != null && (rigPort.Equals(p.A, StringComparison.OrdinalIgnoreCase) || rigPort.Equals(p.B, StringComparison.OrdinalIgnoreCase))) continue;
                if (!p.A.Equals(keep ?? "", StringComparison.OrdinalIgnoreCase)) p.Busy = !CanOpen(p.A);
                l.Add(p);
            }
            return l;
        }

        // L'autre bout de la paire dont SDRLink tient com (null : inconnu).
        public static string OtherEnd(string com)
        {
            foreach (Pair p in Pairs())
            {
                if (p.A.Equals(com, StringComparison.OrdinalIgnoreCase)) return p.B;
                if (p.B.Equals(com, StringComparison.OrdinalIgnoreCase)) return p.A;
            }
            return null;
        }

        static bool CanOpen(string port)
        {
            try { using (SerialPort s = new SerialPort(port)) { s.Open(); s.Close(); } return true; }
            catch { return false; }
        }

        // Numéros COM déjà pris : présents dans Windows ou dans une paire com0com.
        static HashSet<int> UsedNumbers()
        {
            HashSet<int> used = new HashSet<int>();
            foreach (string s in PortsNow()) { Match m = Regex.Match(s, @"^COM(\d+)$", RegexOptions.IgnoreCase); if (m.Success) used.Add(int.Parse(m.Groups[1].Value)); }
            foreach (Pair p in Pairs()) foreach (string s in new string[] { p.A, p.B }) { Match m = Regex.Match(s ?? "", @"(\d+)$"); if (m.Success) used.Add(int.Parse(m.Groups[1].Value)); }
            return used;
        }

        // Numéros COM libres de 1 à 60 (OmniRig ne se connecte que jusqu'à COM20).
        public static List<int> FreeList()
        {
            HashSet<int> used = UsedNumbers();
            List<int> l = new List<int>();
            for (int n = 1; n <= 60; n++) if (!used.Contains(n)) l.Add(n);
            return l;
        }

        // Deux numéros consécutifs libres, de préférence jusqu'à COM20 (en partant de COM19), sinon au-delà.
        public static int[] FreeNumbers()
        {
            HashSet<int> used = UsedNumbers();
            for (int n = 19; n >= 1; n--) if (!used.Contains(n) && !used.Contains(n + 1)) return new int[] { n, n + 1 };
            for (int n = 21; n < 250; n++) if (!used.Contains(n) && !used.Contains(n + 1)) return new int[] { n, n + 1 };
            return new int[] { 100, 101 };
        }

        // Windows 11 (mise à jour d'avril 2026) ne fait plus confiance aux anciens pilotes à signature croisée, dont
        // com0com 3.0.0.0 : le pilote reste arrêté (code 52) et les ports des paires n'existent pas. (1.84, comme PartageCOM 1.06)
        public const string CrossSignedPolicy = "{8F9CB695-5D48-48D6-A329-7202B44607E3}";

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern int CM_Locate_DevNodeW(out uint devInst, string id, uint flags);
        [DllImport("cfgmgr32.dll")]
        static extern int CM_Get_DevNode_Status(out uint status, out uint problem, uint devInst, uint flags);

        // Code d'erreur Windows du pilote com0com s'il est refusé (37, 38, 39 ou 52), sinon 0. Sans droits d'administrateur.
        public static int Blocked()
        {
            // Essai (copie isolée seulement) : simule le refus de Windows 11 avec le code donné.
            int fake;
            if (Environment.GetEnvironmentVariable("SDRLINK_DATA") != null && int.TryParse(Environment.GetEnvironmentVariable("SDRLINK_TEST_C0CBLOCK"), out fake)) return fake;
            foreach (string root in new string[] { @"ROOT\COM0COM", @"COM0COM\PORT" })
            {
                try
                {
                    using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\" + root))
                    {
                        if (k == null) continue;
                        foreach (string n in k.GetSubKeyNames())
                        {
                            uint dev, st, pb;
                            if (CM_Locate_DevNodeW(out dev, root + "\\" + n, 0) != 0) continue;   // absent (ancienne trace)
                            if (CM_Get_DevNode_Status(out st, out pb, dev, 0) != 0) continue;
                            if ((st & 0x400) != 0 && (pb == 37 || pb == 38 || pb == 39 || pb == 52))
                            {
                                Log.Write("com0com : périphérique " + root + "\\" + n + " refusé par Windows, code " + pb);
                                return (int)pb;
                            }
                        }
                    }
                }
                catch { }
            }
            return 0;
        }

        static string CiToolPath()
        {
            string w = Environment.GetEnvironmentVariable("windir") ?? @"C:\Windows";
            string a = Path.Combine(w, @"Sysnative\CiTool.exe"), b = Path.Combine(w, @"System32\CiTool.exe");
            return File.Exists(a) ? a : File.Exists(b) ? b : null;
        }

        public static bool CiToolPresent { get { return CiToolPath() != null; } }

        // Retire la SEULE politique Windows des pilotes à signature croisée (Secure Boot et intégrité de la mémoire
        // restent actifs). Windows demande l'autorisation d'administrateur ; un redémarrage est ensuite nécessaire.
        public static bool AllowDriver(out string err)
        {
            err = null;
            if (!CiToolPresent) { err = Lang.T("CiTool.exe est absent de ce Windows.", "CiTool.exe is missing from this Windows."); return false; }
            string dir = Path.Combine(Path.GetTempPath(), "SDRLink-com0com");
            Directory.CreateDirectory(dir);
            string cmdf = Path.Combine(dir, "autoriser.cmd"), log = Path.Combine(dir, "citool-sortie.txt");
            try { File.Delete(log); } catch { }
            // cmd.exe élevé est un processus 64 bits : Sysnative n'existe que pour un processus 32 bits, d'où le choix dans le script.
            File.WriteAllText(cmdf, "@echo off\r\nset \"P=%windir%\\System32\\CiTool.exe\"\r\n" +
                "if exist \"%windir%\\Sysnative\\CiTool.exe\" set \"P=%windir%\\Sysnative\\CiTool.exe\"\r\n" +
                "cd /d \"%~dp0\"\r\n\"%P%\" --remove-policy \"" + CrossSignedPolicy + "\" < nul > citool-sortie.txt 2>&1\r\nexit %errorlevel%\r\n");
            Log.Write("com0com : retrait demandé de la politique Windows " + CrossSignedPolicy + " (CiTool)");
            int code;
            bool ok = RunAdmin(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/c \"" + cmdf + "\"", dir, 120000, out err, out code);
            string outp = "";
            try { if (File.Exists(log)) outp = File.ReadAllText(log).Trim(); } catch { }
            if (outp.Length > 0) Log.Write("com0com : CiTool : " + outp.Replace("\r", " ").Replace("\n", " | "));
            if (!ok) { Log.Write("com0com : autorisation refusée : " + err); return false; }
            Log.Write("com0com : CiTool, code de sortie " + code);
            if (code != 0)
            {
                err = Lang.F("CiTool a répondu par le code {0}", "CiTool returned code {0}", code) + (outp.Length > 0 ? " — " + (outp.Length > 300 ? outp.Substring(0, 300) : outp) : "");
                return false;
            }
            return true;
        }

        // Installation silencieuse (installateur signé embarqué, vérifié par son empreinte). Windows demande l'autorisation.
        public static bool Install(out string err)
        {
            err = null;
            try
            {
                bool x64 = Environment.Is64BitOperatingSystem;
                string res = x64 ? "com0com-x64.exe" : "com0com-x86.exe", want = x64 ? Hash64 : Hash86;
                string dir = Path.Combine(Path.GetTempPath(), "SDRLink-com0com");
                Directory.CreateDirectory(dir);
                string exe = Path.Combine(dir, res);
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(res))
                {
                    if (s == null) { err = Lang.T("installateur com0com absent de cette version", "com0com installer missing from this version"); return false; }
                    using (FileStream f = File.Create(exe)) s.CopyTo(f);
                }
                string h;
                using (SHA256 sha = SHA256.Create()) using (FileStream f = File.OpenRead(exe)) h = BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
                if (h != want)
                {
                    err = Lang.T("installateur com0com altéré (empreinte différente)", "com0com installer altered (different fingerprint)");
                    try { File.Delete(exe); } catch { }
                    return false;
                }
                Log.Write("com0com : installation demandée");
                if (!RunAdmin(exe, "/S", dir, 300000, out err)) { Log.Write("com0com : installation refusée : " + err); return false; }
                for (int i = 0; i < 40 && SetupC() == null; i++) System.Threading.Thread.Sleep(500);
                if (SetupC() == null) { err = Lang.T("l'installation n'a pas abouti (setupc.exe introuvable)", "the installation did not complete (setupc.exe not found)"); return false; }
                Log.Write("com0com : installé");
                return true;
            }
            catch (Exception ex) { err = ex.Message; return false; }
        }

        // Crée la paire a ↔ b (noms COMn), EmuBR : vitesse imitée comme un vrai port.
        public static bool CreatePair(string a, string b, out string err)
        {
            err = null;
            string sc = SetupC();
            if (sc == null) { err = Lang.T("com0com n'est pas installé", "com0com is not installed"); return false; }
            if (!IsComName(a) || !IsComName(b) || a.Equals(b, StringComparison.OrdinalIgnoreCase)) { err = Lang.T("noms de ports invalides", "invalid port names"); return false; }
            Log.Write("com0com : création demandée de la paire " + a + " <-> " + b);
            // setupc cherche com0com.inf dans le dossier courant, qu'un lancement en administrateur peut ramener à System32 :
            // on passe par cmd avec « cd » vers son dossier, et sa réponse est gardée pour le message d'erreur.
            string log = Path.Combine(Path.GetTempPath(), "SDRLink-com0com-sortie.txt");
            try { File.Delete(log); } catch { }
            if (!RunSetupC(sc, "--silent install PortName=" + a + ",EmuBR=yes PortName=" + b + ",EmuBR=yes", log, out err))
            {
                Log.Write("com0com : création refusée : " + err);
                return false;
            }
            string outp = "";
            try { if (File.Exists(log)) outp = File.ReadAllText(log).Trim(); } catch { }
            if (outp.Length > 0) Log.Write("com0com : sortie de setupc : " + outp.Replace("\r", " ").Replace("\n", " | "));
            for (int i = 0; i < 50; i++)
            {
                foreach (Pair p in Pairs())
                    if (p.A.Equals(a, StringComparison.OrdinalIgnoreCase) && p.B.Equals(b, StringComparison.OrdinalIgnoreCase))
                    {
                        for (int j = 0; j < 20; j++)
                        {
                            foreach (string s in PortsNow()) if (s.Equals(a, StringComparison.OrdinalIgnoreCase)) return true;
                            System.Threading.Thread.Sleep(300);
                        }
                        return true;
                    }
                System.Threading.Thread.Sleep(500);
            }
            err = Lang.T("la paire n'est pas apparue (autorisation refusée ou pilote non confirmé ?)", "the pair did not appear (permission refused or driver not confirmed?)");
            if (outp.Length > 0) err += " — com0com : " + (outp.Length > 300 ? outp.Substring(0, 300) : outp);
            return false;
        }

        // Supprime la paire n° p.N (CNCAn / CNCBn) : seulement une paire listée dans la fenêtre, après confirmation.
        public static bool RemovePair(Pair p, out string err)
        {
            err = null;
            string sc = SetupC();
            if (sc == null) { err = Lang.T("com0com n'est pas installé", "com0com is not installed"); return false; }
            Log.Write("com0com : suppression demandée de la paire " + p.A + " <-> " + p.B + " (n° " + p.N + ")");
            if (!RunSetupC(sc, "--silent remove " + p.N, null, out err))
            {
                Log.Write("com0com : suppression refusée : " + err);
                return false;
            }
            for (int i = 0; i < 50; i++)
            {
                bool still = false;
                foreach (Pair q in Pairs()) if (q.N == p.N) still = true;
                if (!still) { Log.Write("com0com : paire " + p.A + " <-> " + p.B + " supprimée"); return true; }
                System.Threading.Thread.Sleep(500);
            }
            err = Lang.T("la paire est toujours là (autorisation refusée, ou port encore ouvert par un logiciel ?)", "the pair is still there (permission refused, or port still open in a program?)");
            return false;
        }

        // setupc lancé en administrateur depuis son propre dossier (sortie écrite dans log si donné).
        static bool RunSetupC(string sc, string args, string log, out string err)
        {
            string dir = Path.GetDirectoryName(sc);
            string cmd = "/c \"cd /d \"" + dir + "\" && \"" + sc + "\" " + args + (log != null ? " > \"" + log + "\" 2>&1" : "") + "\"";
            return RunAdmin(Path.Combine(Environment.SystemDirectory, "cmd.exe"), cmd, dir, 60000, out err);
        }

        static bool RunAdmin(string exe, string args, string workDir, int timeoutMs, out string err)
        {
            int code;
            return RunAdmin(exe, args, workDir, timeoutMs, out err, out code);
        }

        static bool RunAdmin(string exe, string args, string workDir, int timeoutMs, out string err, out int code)
        {
            err = null;
            code = -1;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(exe, args);
                psi.Verb = "runas";
                psi.UseShellExecute = true;
                psi.WorkingDirectory = workDir;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                using (Process p = Process.Start(psi))
                {
                    if (p == null) { err = Lang.T("démarrage impossible", "cannot start"); return false; }
                    if (!p.WaitForExit(timeoutMs)) { err = Lang.T("délai dépassé", "timed out"); return false; }
                    try { code = p.ExitCode; } catch { }
                }
                return true;
            }
            catch (Win32Exception ex) { err = ex.NativeErrorCode == 1223 ? Lang.T("autorisation administrateur refusée", "administrator permission refused") : ex.Message; return false; }
            catch (Exception ex) { err = ex.Message; return false; }
        }
    }
}
