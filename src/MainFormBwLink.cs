using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace SDRLink
{
    // ---------------------------------------------------------------- Bande passante envoyée aux autres réceptions (1.72)
    // La largeur choisie dans la liste BP (par mode : cw, ssb, am, fm, digi) part aussi, au plus proche possible, vers :
    //  - le poste (CAT direct, TCI, Hamlib, wfview : voir IRigBandwidth), seulement si son mode est de la même famille ;
    //  - ExpertSDR par TCI (rx_filter_band) ;
    //  - ColibrinanoLink (1.35 et suivantes) par un message Windows WM_COPYDATA (aucun port, aucun effet sur son son).
    // HDSDR n'a aucune commande extérieure de bande passante : il n'est pas réglé.
    // Rien n'est envoyé pour « Filtre d'origine ». Clic droit sur la liste : chaque destination se coupe.
    public partial class MainForm
    {
        readonly HashSet<int> colibriBwServed = new HashSet<int>();   // ColibrinanoLink déjà réglés (pid) depuis leur lancement
        object esdrBwServed;                                            // liaison TCI d'ExpertSDR déjà réglée

        void BuildBwMenu()
        {
            ContextMenuStrip m = new ContextMenuStrip();
            ToolStripMenuItem rig = new ToolStripMenuItem(), esdr = new ToolStripMenuItem(), col = new ToolStripMenuItem();
            ToolStripMenuItem note = new ToolStripMenuItem { Enabled = false };
            m.Items.AddRange(new ToolStripItem[] { rig, esdr, col, new ToolStripSeparator(), note });
            m.Opening += delegate
            {
                rig.Text = Lang.T("Régler aussi la bande passante du poste", "Also set the rig's bandwidth");
                esdr.Text = Lang.T("Régler aussi la bande passante d'ExpertSDR (TCI)", "Also set ExpertSDR's bandwidth (TCI)");
                col.Text = Lang.T("Régler aussi la bande passante de ColibrinanoLink", "Also set ColibrinanoLink's bandwidth");
                note.Text = Lang.T("HDSDR : pas de commande extérieure de bande passante", "HDSDR: no external bandwidth command");
                rig.Checked = settings.BwToRig; esdr.Checked = settings.BwToEsdr; col.Checked = settings.BwToColibri;
            };
            rig.Click += delegate { settings.BwToRig = !settings.BwToRig; settings.Save(); if (settings.BwToRig) PushBwOthers(true); };
            esdr.Click += delegate { settings.BwToEsdr = !settings.BwToEsdr; settings.Save(); if (settings.BwToEsdr) PushBwOthers(true); };
            col.Click += delegate { settings.BwToColibri = !settings.BwToColibri; settings.Save(); if (settings.BwToColibri) PushBwOthers(true); };
            cbBw.ContextMenuStrip = m;
            // Essais (copie isolée seulement) : SDRLINK_TEST_BW = largeurs en Hz séparées par des virgules, choisies une à une
            // toutes les 4 s à partir de 10 s après l'ouverture (comme un choix dans la liste BP).
            string test = Environment.GetEnvironmentVariable("SDRLINK_TEST_BW");
            if (Environment.GetEnvironmentVariable("SDRLINK_DATA") != null && !string.IsNullOrEmpty(test))
            {
                Queue<int> q = new Queue<int>();
                foreach (string p in test.Split(',')) { int v; if (int.TryParse(p.Trim(), out v)) q.Enqueue(v); }
                Timer t = new Timer { Interval = 10000 };
                t.Tick += delegate
                {
                    t.Interval = 4000;
                    if (q.Count == 0) { t.Stop(); return; }
                    if (modeKeyShown == null) OnModeKeyChanged("usb");
                    int v = q.Dequeue();
                    Log.Write("Essai : bande passante " + v + " Hz (mode " + modeKeyShown + ")");
                    SetBw(v);
                };
                Shown += delegate { t.Start(); };
            }
        }

        // Famille (cw, ssb, am, fm, digi) d'un mode du poste.
        static string BwKeyOf(string rigMode) { return string.IsNullOrEmpty(rigMode) ? null : StepKey(ModeKey(rigMode)); }

        // Bande latérale à utiliser pour ExpertSDR : celle du poste s'il est de la même famille, sinon celle du WebSDR.
        bool BwLowerSide(string k)
        {
            if (rigOnline && BwKeyOf(rigM) == k) return rigM == Modes.LSB || rigM == Modes.DATAL || rigM == Modes.RTTY || rigM == Modes.CWR;
            return Modes.SdrFamily(sdrM) == "lsb";
        }

        // Envoi de la bande passante du mode affiché ; all = false : seulement aux réceptions pas encore réglées.
        void PushBwOthers(bool all)
        {
            string k = modeKeyShown;
            if (k == null) return;
            int hz = BwFor(k);
            if (hz <= 0) return;
            if (all && settings.BwToRig && worker != null && rigOnline && BwKeyOf(rigM) == k)
                worker.SetBandwidth(hz, rigM);
            if (settings.BwToEsdr && esdrPids.Count > 0 && (all || esdrBwServed != (object)esdrTci))
                SendEsdrBw(k, hz);
            if (settings.BwToColibri)
            {
                if (all) colibriBwServed.Clear();
                foreach (int pid in colibriPids.Keys)
                    if (!colibriBwServed.Contains(pid) && SendColibriBw(pid, k, hz)) colibriBwServed.Add(pid);
            }
        }

        // Toutes les 3 s : un ColibrinanoLink ou une liaison ExpertSDR apparus reçoivent la largeur en cours.
        void BwLinkTick()
        {
            colibriBwServed.IntersectWith(colibriPids.Keys);
            PushBwOthers(false);
        }

        // ExpertSDR : rx_filter_band:récepteur,bas,haut; (Hz, négatifs en LSB) par la liaison TCI (Mute / Volume) si elle
        // existe, sinon par une liaison d'un instant sur le même port.
        void SendEsdrBw(string k, int hz)
        {
            int lo, hi;
            if (k == "ssb" || k == "digi")
            {
                lo = 100; hi = 100 + hz;
                if (BwLowerSide(k)) { int t = lo; lo = -hi; hi = -t; }
            }
            else { lo = -hz / 2; hi = hz - hz / 2; }
            ExpertSdrTci link = esdrTci != null && esdrTci.Connected ? esdrTci : null;
            esdrBwServed = esdrTci;
            int port = settings.EsdrTciPort;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (link != null) { link.SetFilter(lo, hi); return; }
                    using (ExpertSdrTci once = ExpertSdrTci.TryConnect("127.0.0.1", port)) if (once != null) once.SetFilter(lo, hi);
                }
                catch (Exception ex) { Log.Write("ExpertSDR : bande passante non envoyée (" + ex.Message + ")"); }
            });
            Log.Write("ExpertSDR : bande passante " + lo + " / " + hi + " Hz");
        }

        // ColibrinanoLink : fenêtre « ColibrinanoLinkWnd » du processus, texte « famille largeur » (dwData 'SDBW').
        // 1.73 : envoyé en arrière-plan, une seule fois par réglage. Avant, une réponse en plus de 0,5 s (ColibrinanoLink 1.35 à 1.38
        // enregistraient alors leurs réglages, ~2 s) faisait renvoyer le message toutes les 3 s : ColibrinanoLink figé en boucle.
        bool SendColibriBw(int pid, string k, int hz)
        {
            IntPtr h = BwFindWindow(pid, "ColibrinanoLinkWnd");
            if (h == IntPtr.Zero) return false;
            IntPtr me = Handle;
            string name = ModeKeyName(k);
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                byte[] b = Encoding.ASCII.GetBytes(k + " " + hz);
                IntPtr mem = Marshal.AllocHGlobal(b.Length);
                try
                {
                    Marshal.Copy(b, 0, mem, b.Length);
                    CopyData cd = new CopyData { dwData = (IntPtr)0x53444257, cbData = b.Length, lpData = mem };
                    IntPtr r;
                    IntPtr ok = SendMessageTimeout(h, 0x004A, me, ref cd, 0x0002, 10000, out r);   // WM_COPYDATA, SMTO_ABORTIFHUNG
                    Log.Write("ColibrinanoLink : bande passante " + name + " " + hz + " Hz" + (ok == IntPtr.Zero ? " (pas de réponse en 10 s)"
                        : r == IntPtr.Zero ? " (non prise : version antérieure à la 1.35 ou WFM)" : ""));
                }
                catch (Exception ex) { Log.Write("ColibrinanoLink : bande passante non envoyée (" + ex.Message + ")"); }
                finally { Marshal.FreeHGlobal(mem); }
            });
            return true;
        }

        // 1.73 : Mute partagé avec ColibrinanoLink 1.39 (dwData 'SDMU', texte « 1 » couper, « 0 » rétablir, « ? » demander).
        // Réponse : 1 son actif, 2 coupé, 0 = pas de réponse (version antérieure : SDRLink garde alors le mélangeur de Windows).
        bool colibriMsg;   // au moins un ColibrinanoLink répond : sa touche Mute et celle de SDRLink ne font qu'une
        // ColibrinanoLink qui ont déjà répondu une fois : une réponse manquée (ColibrinanoLink occupé) ne fait pas repasser
        // Mute par le mélangeur de Windows (sinon le bouton revenait tout seul).
        readonly HashSet<int> colibriMsgPids = new HashSet<int>();

        // Envoi du message (n'importe quel fil : pas de propriété de la fenêtre utilisée). Réponse 1 ou 2, 0 = sans Mute partagé,
        // -1 = pas de réponse à temps. ColibrinanoLink peut rester occupé plusieurs secondes (affichage) : jamais dans le fil de la fenêtre.
        static int ColibriMute(int pid, char c, uint timeoutMs, IntPtr from)
        {
            IntPtr h = BwFindWindow(pid, "ColibrinanoLinkWnd");
            if (h == IntPtr.Zero) return 0;
            IntPtr mem = Marshal.AllocHGlobal(1);
            try
            {
                Marshal.WriteByte(mem, (byte)c);
                CopyData cd = new CopyData { dwData = (IntPtr)0x53444D55, cbData = 1, lpData = mem };
                IntPtr r;
                if (SendMessageTimeout(h, 0x004A, from, ref cd, 0x0002, timeoutMs, out r) == IntPtr.Zero) return -1;
                int v = (int)r;
                return v == 1 || v == 2 ? v : 0;
            }
            finally { Marshal.FreeHGlobal(mem); }
        }

        volatile bool colibriPollBusy;
        int colibriClickSeq;            // numéro du dernier clic sur Mute : une lecture commencée avant un clic est ignorée
        DateTime colibriClickUntil;     // après un clic, l'état lu n'est pas affiché tant que l'envoi n'est pas fini (5 s au plus)

        // Chaque seconde : état du Mute de ColibrinanoLink (changé dans ColibrinanoLink aussi), lu en arrière-plan.
        void PollColibriMute()
        {
            colibriMsgPids.IntersectWith(colibriPids.Keys);
            colibriMsg = colibriMsgPids.Count > 0;
            if (colibriPollBusy || colibriPids.Count == 0) return;
            colibriPollBusy = true;
            List<int> pids = new List<int>(colibriPids.Keys);
            IntPtr me = Handle;
            int seq = colibriClickSeq;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                int[] res = new int[pids.Count];
                for (int k = 0; k < pids.Count; k++) res[k] = ColibriMute(pids[k], '?', 3000, me);
                try { BeginInvoke((Action)delegate { colibriPollBusy = false; ApplyColibriPoll(pids, res, seq); }); }
                catch (InvalidOperationException) { colibriPollBusy = false; }   // fenêtre fermée
            });
        }

        void ApplyColibriPoll(List<int> pids, int[] res, int seq)
        {
            bool answered = false, muted = false;
            for (int k = 0; k < pids.Count; k++)
            {
                if (!colibriPids.ContainsKey(pids[k])) continue;
                if (res[k] > 0) { answered = true; colibriMsgPids.Add(pids[k]); if (res[k] == 2) muted = true; }
                else if (res[k] == 0) colibriMsgPids.Remove(pids[k]);   // répond, mais sans le Mute partagé (version antérieure à la 1.39)
            }
            bool was = colibriMsg;
            colibriMsg = colibriMsgPids.Count > 0;
            if (!answered || seq != colibriClickSeq || DateTime.UtcNow < colibriClickUntil) { if (was != colibriMsg) UpdateEsdrControls(); return; }
            if (!was) Log.Write("ColibrinanoLink : Mute partagé (message Windows), son " + (muted ? "coupé" : "actif"));
            else if (muted != colibriLastMuted) Log.Write("ColibrinanoLink : Mute " + (muted ? "coupé" : "rétabli") + " (vu dans ColibrinanoLink)");
            colibriLastMuted = muted;
            if (esdrPids.Count == 0 && !divEsdrSilenced) esdrMuted = muted;
            UpdateEsdrControls();
        }

        bool colibriLastMuted;

        // Coupe ou rétablit tous les ColibrinanoLink à Mute partagé, en arrière-plan ; vrai s'il y en a au moins un.
        bool SetColibriMute(bool mute)
        {
            if (colibriMsgPids.Count == 0) return false;
            List<int> pids = new List<int>(colibriMsgPids);
            IntPtr me = Handle;
            colibriClickSeq++;
            colibriClickUntil = DateTime.UtcNow.AddSeconds(5);
            colibriLastMuted = mute;
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                int late = 0;
                foreach (int pid in pids) if (ColibriMute(pid, mute ? '1' : '0', 5000, me) < 0) late++;
                try { BeginInvoke((Action)delegate { colibriClickUntil = DateTime.MinValue; if (late > 0) Log.Write("ColibrinanoLink : Mute non confirmé (pas de réponse en 5 s)"); }); }
                catch (InvalidOperationException) { }
            });
            return true;
        }

        bool IsExpertSdrOnly(int pid) { return esdrPids.ContainsKey(pid); }

        static IntPtr BwFindWindow(int pid, string cls)
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows(delegate(IntPtr w, IntPtr l)
            {
                uint p;
                GetWindowThreadProcessId(w, out p);
                if (p != (uint)pid) return true;
                StringBuilder sb = new StringBuilder(64);
                GetClassName(w, sb, sb.Capacity);
                if (sb.ToString() != cls) return true;
                found = w;
                return false;
            }, IntPtr.Zero);
            return found;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct CopyData { public IntPtr dwData; public int cbData; public IntPtr lpData; }
        delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, ref CopyData lParam, uint flags, uint timeout, out IntPtr result);
    }
}
