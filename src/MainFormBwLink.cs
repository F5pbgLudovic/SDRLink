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
        bool SendColibriBw(int pid, string k, int hz)
        {
            IntPtr h = BwFindWindow(pid, "ColibrinanoLinkWnd");
            if (h == IntPtr.Zero) return false;
            byte[] b = Encoding.ASCII.GetBytes(k + " " + hz);
            IntPtr mem = Marshal.AllocHGlobal(b.Length);
            try
            {
                Marshal.Copy(b, 0, mem, b.Length);
                CopyData cd = new CopyData { dwData = (IntPtr)0x53444257, cbData = b.Length, lpData = mem };
                IntPtr r;
                IntPtr ok = SendMessageTimeout(h, 0x004A, Handle, ref cd, 0x0002, 500, out r);   // WM_COPYDATA, SMTO_ABORTIFHUNG
                if (ok == IntPtr.Zero) return false;
                Log.Write("ColibrinanoLink : bande passante " + ModeKeyName(k) + " " + hz + " Hz" + (r == IntPtr.Zero ? " (non prise : version antérieure à la 1.35 ou WFM)" : ""));
                return true;
            }
            finally { Marshal.FreeHGlobal(mem); }
        }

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
