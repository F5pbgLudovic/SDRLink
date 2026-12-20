using System;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SDRLink
{
    // 1.86 : au démarrage, le journal reçoit l'ordinateur et la configuration utile pour comprendre un problème à distance,
    // et l'heure de chaque étape du démarrage (secondes depuis le lancement du processus).
    // Rien de personnel : ni indicatif, ni position, ni clé, ni chemin contenant le nom de l'utilisateur.
    static class StartLog
    {
        static readonly DateTime started = ProcessStart();
        static readonly System.Collections.Generic.HashSet<string> done = new System.Collections.Generic.HashSet<string>();

        static DateTime ProcessStart()
        {
            try { return Process.GetCurrentProcess().StartTime; } catch { return DateTime.Now; }
        }

        public static string Since()
        {
            return (DateTime.Now - started).TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s";
        }

        // Étape du démarrage, notée une seule fois.
        public static void Mark(string step)
        {
            lock (done) { if (!done.Add(step)) return; }
            Log.Write("Démarrage : " + step + " (" + Since() + " après le lancement)");
        }

        public static void Header()
        {
            Log.Write("SDRLink V" + Program.Version + " : démarrage, processus lancé à " + started.ToString("HH:mm:ss.fff") + " (" + Since() + " avant ce journal)");
            Log.Write("Ordinateur : " + Os() + " ; " + (Environment.Is64BitOperatingSystem ? "64 bits" : "32 bits") + " ; .NET " + DotNet()
                + " ; processeur " + Cpu() + ", " + Environment.ProcessorCount + " cœurs logiques ; mémoire " + RamText()
                + " ; langue de Windows " + CultureInfo.CurrentUICulture.Name);
            try
            {
                StringBuilder sb = new StringBuilder();
                foreach (Screen s in Screen.AllScreens)
                    sb.Append(sb.Length > 0 ? ", " : "").Append(s.Bounds.Width + "x" + s.Bounds.Height + (s.Primary ? " (principal)" : ""));
                using (System.Drawing.Graphics g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero))
                    sb.Append(" ; échelle " + Math.Round(g.DpiX * 100 / 96) + " %");
                Log.Write("Écrans : " + sb);
            }
            catch { }
            Log.Write("Données : " + (Environment.GetEnvironmentVariable("SDRLINK_DATA") != null ? "dossier d'essai (SDRLINK_DATA)" : "dossier habituel (AppData\\SDRLink)")
                + (Program.JustUpdated ? " ; démarré par la mise à jour automatique" : ""));
        }

        static string Reg(string key, string name)
        {
            try
            {
                foreach (RegistryView v in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                    using (RegistryKey b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, v))
                    using (RegistryKey k = b.OpenSubKey(key))
                    {
                        object o = k == null ? null : k.GetValue(name);
                        if (o != null) return o.ToString();
                    }
            }
            catch { }
            return "";
        }

        static string Os()
        {
            const string k = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
            string name = Reg(k, "ProductName"), disp = Reg(k, "DisplayVersion"), build = Reg(k, "CurrentBuild"), ubr = Reg(k, "UBR");
            int b;
            if (int.TryParse(build, out b) && b >= 22000) name = name.Replace("Windows 10", "Windows 11");   // Windows 11 se dit encore « Windows 10 »
            if (name == "") name = Environment.OSVersion.VersionString;
            return name + (disp != "" ? " " + disp : "") + (build != "" ? " (build " + build + (ubr != "" ? "." + ubr : "") + ")" : "");
        }

        static string DotNet()
        {
            string r = Reg(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full", "Release");
            int n;
            if (!int.TryParse(r, out n)) return Environment.Version.ToString();
            string v = n >= 533320 ? "4.8.1" : n >= 528040 ? "4.8" : n >= 461808 ? "4.7.2" : n >= 461308 ? "4.7.1" : n >= 460798 ? "4.7" : n >= 394802 ? "4.6.2" : "< 4.6.2";
            return v + " (" + n + ")";
        }

        static string Cpu()
        {
            string c = Reg(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString").Trim();
            while (c.Contains("  ")) c = c.Replace("  ", " ");
            return c == "" ? "?" : c;
        }

        [StructLayout(LayoutKind.Sequential)]
        class MemStatus
        {
            public uint Length = (uint)Marshal.SizeOf(typeof(MemStatus));
            public uint Load;
            public ulong Total, Avail, TotalPage, AvailPage, TotalVirtual, AvailVirtual, AvailExtended;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GlobalMemoryStatusEx([In, Out] MemStatus m);

        static string RamText()
        {
            try
            {
                MemStatus m = new MemStatus();
                if (!GlobalMemoryStatusEx(m)) return "?";
                return (m.Total / 1073741824.0).ToString("0.0", CultureInfo.InvariantCulture) + " Go, "
                     + (m.Avail / 1073741824.0).ToString("0.0", CultureInfo.InvariantCulture) + " Go libres";
            }
            catch { return "?"; }
        }
    }

    public partial class MainForm
    {
        static string OnOff(bool b) { return b ? "oui" : "non"; }

        // Réglages en vigueur, écrits une fois la fenêtre affichée (listes et cases déjà remplies).
        void LogStartConfig()
        {
            try
            {
                Settings s = settings;
                string iface = cbInterface.SelectedItem != null ? cbInterface.Text : "?";
                string link;
                switch (s.Interface)
                {
                    case 0: link = s.Port + ", " + s.Baud + " bauds, " + s.StopBits + " bit(s) de stop" + (s.Brand == "Icom" ? ", CI-V " + s.Civ : "") + ", RTS " + OnOff(s.Rts) + ", DTR " + OnOff(s.Dtr); break;
                    case 1: link = "Rig" + s.OmniRigNumber + " d'OmniRig"; break;
                    case 2: link = s.TciHost + ":" + s.TciPort; break;
                    case 3: link = s.HrdHost + ":" + s.HrdPort + ", détection émission " + s.HrdTxDetect; break;
                    case 4: link = s.HamlibHost + ":" + s.HamlibPort + (s.HamlibLaunch ? ", rigctld lancé par SDRLink (" + s.Port + ", " + s.Baud + " bauds)" : "") + (s.HamlibModel > 0 ? ", modèle Hamlib " + s.HamlibModel : ""); break;
                    case 5: link = s.WfviewHost + ":" + s.WfviewPort; break;
                    default: link = "?"; break;
                }
                bool usesModel = s.Interface == 0 || (s.Interface == 4 && s.HamlibLaunch);   // modèle choisi dans SDRLink utilisé seulement là
                Log.Write("Config poste : " + iface + " ; " + (usesModel ? s.Brand + " " + s.Model + " ; " : "") + link + " ; connexion au démarrage " + OnOff(s.AutoConnect)
                    + " ; VFO " + (s.RigVfoOnB ? "B" : "A"));
                Log.Write("Config synchro : " + cbDirection.Text + " ; mode synchronisé " + OnOff(s.SyncMode) + " ; décalage " + s.OffsetHz + " Hz");
                string[] rx = { "WebSDR", "poste", "ExpertSDR", "HDSDR" };
                StringBuilder cut = new StringBuilder();
                for (int i = 0; i < SwapCount; i++) if (MuteOnTxFor(i)) cut.Append(cut.Length > 0 ? ", " : "").Append(rx[i]);
                Log.Write("Config émission : couper le son en émission " + OnOff(chkMute.Checked) + " (" + cut + "), rétabli après " + numUnmute.Value + " ms"
                    + " ; délai de sécurité PTT " + (s.PttTimeoutSec > 0 ? s.PttTimeoutSec + " s" : "non") + " ; touche PTT flottante " + OnOff(s.PttFloat)
                    + " ; Tune par VOX " + OnOff(s.TuneVox) + " ; micro du PC vers le poste " + OnOff(s.MicRoute));
                Log.Write("Config son : volume WebSDR " + sdrVolume + " % (couplé à la page " + OnOff(s.VolumeCouple) + ")"
                    + " ; sortie WebSDR " + (s.WebOutId.Length > 0 ? "« " + s.WebOutName + " »" : "par défaut") + (s.WebBoost > 0 ? " +" + s.WebBoost + " dB" : "")
                    + " ; écoute du poste sur le PC " + OnOff(s.RigMonitor) + (s.RigMonitor ? " (sortie " + (s.RigOutId.Length > 0 ? "« " + s.RigOutName + " »" : "par défaut") + (s.RigBoost > 0 ? " +" + s.RigBoost + " dB" : "")
                        + ", MONI éteint " + OnOff(s.RigMonitorMoniOff) + ", BF du poste à 0 " + OnOff(s.RigMonitorMuteRig) + ")" : "")
                    + " ; Mute/Volume TX par TCI " + OnOff(s.RigAfTci)
                    + " ; mélangeur SDRLink " + s.MixerVolume + " %" + (s.MixerMute ? " muet" : "")
                    + " ; câble SDRLINK " + (s.CableEnabled ? (s.CableDevice.Length > 0 ? "« " + s.CableDevice + " »" : "auto") : "non")
                    + " ; lossless UberSDR " + OnOff(s.WebLossless));
                Log.Write("Config traitements : notch " + OnOff(s.AutoNotch) + " (type " + s.NotchAlgo + ") ; DNR " + OnOff(s.Dnr) + " (type " + s.DnrAlgo + ")"
                    + " ; FreeDV auto " + OnOff(s.FreeDvAuto) + " ; décodeur " + (s.SstvAuto ? s.DigiMode : "arrêté")
                    + " ; diversité source " + s.DiversitySource + " ; Réinit auto " + (s.AutoReinit ? s.AutoReinitSec + " s" : "non"));
                Log.Write("Config divers : serveur TCI " + (s.TciSrv ? "port " + s.TciSrvPort + (s.TciSrvLan ? " (réseau local)" : "") : "non")
                    + " ; port COM virtuel " + (s.ShareCom.Length > 0 ? s.ShareCom : "non")
                    + " ; langue " + s.Language + " ; affichage " + (s.PageOnly ? "page seule" : s.ViewMode == 1 ? "réduit" : s.ViewMode == 2 ? "mini" : "normal")
                    + " ; mode sombre " + OnOff(s.DarkMode) + " ; texte " + s.FontScale + " % ; avant-plan " + OnOff(s.TopMost)
                    + " ; écran sans veille " + OnOff(s.KeepAwake) + " ; mises à jour " + OnOff(s.CheckUpdates));
                Log.Write("Config WebSDR : " + WebSdrHost(s.LastUrl) + " ; " + s.Favorites.Count + " favoris, " + s.Memories.Items.Count + " mémoires");
            }
            catch (Exception ex) { Log.Write("Config : lecture incomplète (" + ex.Message + ")"); }
        }

        // Nom du site seulement (l'adresse complète peut contenir un paramètre propre à l'utilisateur).
        static string WebSdrHost(string url)
        {
            Uri u;
            return Uri.TryCreate(url, UriKind.Absolute, out u) ? u.Host + (u.IsDefaultPort ? "" : ":" + u.Port) : "?";
        }
    }
}
