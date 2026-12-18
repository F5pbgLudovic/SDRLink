using System;
using System.Drawing;
using System.Windows.Forms;

namespace SDRLink
{
    // ---------------------------------------------------------------- Serveur TCI embarqué (1.71)
    public partial class MainForm
    {
        Button btnTci;
        TciServer tciServer;
        int tciClients;

        void BuildTciButton(FlowLayoutPanel p)
        {
            btnTci = Btn("Serveur TCI…", "TCI server…", delegate { ShowTciDialog(); });
            Tr(delegate
            {
                UpdateTciButton();
                tips.SetToolTip(btnTci, Lang.T("Serveur TCI : d'autres logiciels (journal, JTDX, MSHV…) pilotent le poste par SDRLink comme avec ExpertSDR ou Thetis : fréquence, mode, PTT, son. Désactivé par défaut (clic droit : couleurs du bouton)",
                    "TCI server: other programs (logbook, JTDX, MSHV…) control the rig through SDRLink as with ExpertSDR or Thetis: frequency, mode, PTT, audio. Off by default (right-click: button colours)"));
            });
            p.Controls.Add(btnTci);
            Load += delegate { ApplyTciServer(); };   // fenêtre prête (barre d'état) avant un éventuel message
            // Essais (copie isolée seulement) : fenêtre du serveur ouverte au démarrage, pour la capture d'écran.
            if (Environment.GetEnvironmentVariable("SDRLINK_DATA") != null && Environment.GetEnvironmentVariable("SDRLINK_TEST_TCIDLG") != null)
                Shown += delegate { BeginInvoke((Action)ShowTciDialog); };
            // 1.84, essai : copie isolée seulement, ouvre la fenêtre du port COM virtuel (partage du poste).
            if (Environment.GetEnvironmentVariable("SDRLINK_DATA") != null && Environment.GetEnvironmentVariable("SDRLINK_TEST_SHAREDLG") != null)
                Shown += delegate { BeginInvoke((Action)ShowShareDialog); };
            // 1.80, essai : copie isolée seulement, fausse V9.99 pour voir l'avis de la barre d'état et la fenêtre de mise à jour.
            // Adresse de téléchargement vide : un clic sur « Mettre à jour » échouerait sans rien remplacer.
            if (Environment.GetEnvironmentVariable("SDRLINK_DATA") != null && Environment.GetEnvironmentVariable("SDRLINK_TEST_UPDWIN") != null)
                Shown += delegate
                {
                    BeginInvoke((Action)delegate
                    {
                        updateVersion = "9.99";
                        updateUrl = ReleasesUrl;
                        updateAsset = new Updater.Asset { Url = "", Size = 1 };
                        lblUpdate.Text = Lang.F("⚠ Mise à jour V{0} disponible : cliquez pour la télécharger", "⚠ Update V{0} available: click to download it", updateVersion);
                        lblUpdate.Visible = true;
                        StyleUpdateLabel();
                        ShowUpdateWindow(updateVersion, updateUrl, updateAsset);
                    });
                };
            // 1.81, essai : copie isolée seulement, ouvre le clic droit de Mute WebSDR (websdr) ou de Mute TX (rig) avec le
            // sous-menu des cartes (card) ou du renfort (boost) déroulé, pour une capture d'écran.
            string tm = Environment.GetEnvironmentVariable("SDRLINK_DATA") != null ? Environment.GetEnvironmentVariable("SDRLINK_TEST_MENU") : null;
            if (!string.IsNullOrEmpty(tm))
                Shown += delegate
                {
                    Timer t = new Timer { Interval = 4000 };
                    t.Tick += delegate
                    {
                        t.Stop();
                        ContextMenuStrip m = tm.StartsWith("rig") ? btnMuteRig.ContextMenuStrip : btnMuteSdr.ContextMenuStrip;
                        m.Show(btnMuteSdr, new System.Drawing.Point(0, btnMuteSdr.Height));
                        foreach (ToolStripItem it in m.Items)
                        {
                            ToolStripMenuItem mi = it as ToolStripMenuItem;
                            if (mi == null || mi.DropDownItems.Count == 0) continue;
                            bool boostItem = mi.DropDownItems.Count == 3 && mi.DropDownItems[0].Text.StartsWith("0 dB");
                            if (tm.EndsWith("boost") == boostItem) { mi.ShowDropDown(); break; }
                        }
                    };
                    t.Start();
                };
        }

        void UpdateTciButton()
        {
            if (btnTci == null) return;
            bool on = tciServer != null;
            btnTci.Text = !on ? Lang.T("Serveur TCI…", "TCI server…")
                : tciClients > 0 ? Lang.F("Serveur TCI : {0} ({1})", "TCI server: {0} ({1})", tciServer.Port, tciClients)
                : Lang.F("Serveur TCI : {0}", "TCI server: {0}", tciServer.Port);
            if (on) { int c = ColorOf("TciOn"); PaintCustom(btnTci, c >= 0 ? c : 0x00964B); }
            else PaintKeyed(btnTci, "TciOff");
        }

        // Démarre, arrête ou redémarre le serveur selon les réglages ; met à jour les autorisations.
        void ApplyTciServer()
        {
            bool want = settings.TciSrv;
            if (!want) tciRetries = 0;
            if (tciServer != null && (!want || tciServer.Port != settings.TciSrvPort || tciLan != settings.TciSrvLan)) StopTciServer();
            if (want && tciServer == null)
            {
                TciServer s = new TciServer(settings.TciSrvPort, settings.TciSrvLan);
                s.RxCard = delegate { return settings.RecCardId ?? ""; };
                s.TxCard = delegate { return settings.TuneCardId ?? ""; };
                s.FreqRequested += f => BeginInvokeSafe(delegate { if (tciServer == s) OnTciFreq(f); });
                s.ModeRequested += m => BeginInvokeSafe(delegate { if (tciServer == s) OnTciMode(m); });
                s.PttRequested += on => BeginInvokeSafe(delegate { if (tciServer == s) OnTciPtt(on); });
                s.TuneRequested += on => BeginInvokeSafe(delegate { if (tciServer == s) OnTciTune(on); });
                s.DriveRequested += pct => BeginInvokeSafe(delegate { if (tciServer == s) OnTciDrive(pct); });
                s.VolumeRequested += pct => BeginInvokeSafe(delegate { if (tciServer == s) OnTciVolume(pct); });
                s.ClientsChanged += n => BeginInvokeSafe(delegate { if (tciServer == s) { tciClients = n; UpdateTciButton(); } });
                s.Problem += msg => BeginInvokeSafe(delegate { ShowStatus(msg); });
                try
                {
                    s.Start();
                    tciServer = s;
                    tciLan = settings.TciSrvLan;
                    tciClients = 0;
                    if (rigF > 0) s.SetRigState(rigF, rigM);
                    s.SetTx(Transmitting, tuneTone != null);
                    if (tciRetries > 0) Log.Write("Serveur TCI : port ouvert au nouvel essai " + tciRetries);
                    tciRetries = 0;
                }
                catch (Exception ex)
                {
                    s.Dispose();
                    Log.Write("Serveur TCI : port " + settings.TciSrvPort + " impossible à ouvrir : " + ex.Message);
                    int inherited = TciServer.CloseInheritedListeners(settings.TciSrvPort);
                    if (inherited > 0 && tciRetries == 0)
                    {
                        // Écoute héritée de l'ancienne version (mise à jour depuis la 1.77 ou avant) : fermée, on rouvre aussitôt.
                        Log.Write("Serveur TCI : " + inherited + " écoute(s) héritée(s) de l'ancienne version fermée(s)");
                        tciRetries = 1;
                        ApplyTciServer();
                        return;
                    }
                    // 1.78 : le port peut se libérer quelques secondes plus tard (ancienne version qui se ferme après une
                    // mise à jour, autre logiciel qui le rend) : nouvel essai toutes les 2 s pendant 30 s avant le message.
                    if (tciRetries < 15)
                    {
                        tciRetries++;
                        ShowStatus(Lang.F("Serveur TCI : le port {0} n'est pas encore libre, nouvel essai…", "TCI server: port {0} is not free yet, trying again…", settings.TciSrvPort));
                        Timer t = new Timer { Interval = 2000 };
                        t.Tick += delegate { t.Stop(); t.Dispose(); if (!IsDisposed && settings.TciSrv && tciServer == null) ApplyTciServer(); };
                        t.Start();
                        UpdateTciButton();
                        return;
                    }
                    tciRetries = 0;
                    ShowStatus(Lang.F("Serveur TCI : le port {0} est déjà pris ou interdit ({1})", "TCI server: port {0} is already in use or not allowed ({1})", settings.TciSrvPort, ex.Message));
                }
            }
            if (tciServer != null)
            {
                tciServer.AllowTuning = settings.TciSrvTuning;
                tciServer.AllowPtt = settings.TciSrvPtt;
                tciServer.AllowPower = settings.TciSrvPower;
                tciServer.AllowVolume = settings.TciSrvVolume;
                tciServer.AllowRxAudio = settings.TciSrvRxAudio;
                tciServer.AllowTxAudio = settings.TciSrvTxAudio;
            }
            UpdateTciButton();
        }

        bool tciLan;
        int tciRetries;

        void StopTciServer()
        {
            if (tciServer == null) return;
            TciServer s = tciServer;
            tciServer = null;
            tciClients = 0;
            s.Dispose();
            UpdateTciButton();
        }

        // ---- État du poste annoncé aux clients.

        void TciRigState()
        {
            if (tciServer != null && rigF > 0) tciServer.SetRigState(rigF, rigM);
        }

        void TciTxState()
        {
            if (tciServer != null) tciServer.SetTx(Transmitting, tuneTone != null);
        }

        bool TciRigReady()
        {
            if (worker != null && rigOnline) return true;
            ShowStatus(Lang.T("Serveur TCI : commande reçue, mais le poste n'est pas connecté", "TCI server: command received, but the rig is not connected"));
            return false;
        }

        // ---- Demandes des clients.

        void OnTciFreq(long f)
        {
            if (!TciRigReady()) { TciRigState(); return; }
            worker.SetFreq(f);   // relu ensuite par le poste : le WebSDR suit comme si le VFO avait été tourné
        }

        void OnTciMode(string m)
        {
            if (!TciRigReady()) { TciRigState(); return; }
            worker.SetMode(m);
        }

        void OnTciPtt(bool on)
        {
            if (on != pttActive) SetPttButton(on);
            TciTxState();
        }

        void OnTciTune(bool on)
        {
            if (on && tuneTone == null) StartTune();
            else if (!on && tuneTone != null) StopTune(Lang.T("Tune arrêté", "Tune stopped"));
            TciTxState();
        }

        void OnTciDrive(int pct)
        {
            if (!TciRigReady()) return;
            if (rigPower == null) { ShowStatus(Lang.T("Serveur TCI : puissance non pilotable sur ce poste / cette interface", "TCI server: power cannot be set on this rig / interface")); return; }
            int w = Math.Max(rigPower.MinW, (int)Math.Round(rigPower.MaxW * pct / 100.0));
            worker.SetPower(Math.Min(w, Powers.Limit));
        }

        void OnTciVolume(int pct)
        {
            if (worker == null) return;
            int v = Math.Max(trkRigVolume.Minimum, Math.Min(trkRigVolume.Maximum, pct));
            if (trkRigVolume.Value != v) trkRigVolume.Value = v;
        }

        // ---- Fenêtre de réglage.

        void ShowTciDialog()
        {
            using (Form f = new Form())
            {
                f.Text = Lang.T("Serveur TCI", "TCI server");
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = f.MinimizeBox = false;
                f.StartPosition = FormStartPosition.CenterParent;
                f.AutoSize = true;
                f.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                f.Font = Font;
                f.TopMost = TopMost;
                f.ShowInTaskbar = false;
                FlowLayoutPanel col = new FlowLayoutPanel();
                col.FlowDirection = FlowDirection.TopDown;
                col.AutoSize = true;
                col.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                col.Padding = new Padding(10);
                col.WrapContents = false;
                f.Controls.Add(col);

                Label help = new Label();
                help.AutoSize = true;
                help.MaximumSize = new Size(560, 0);
                help.Text = Lang.T("SDRLink garde la liaison avec le poste (quelle que soit l'interface) et la présente à d'autres logiciels comme un serveur TCI d'ExpertSDR ou de Thetis. Dans votre autre logiciel : TCI, adresse 127.0.0.1 (ou l'adresse de ce PC) et le port ci-dessous.",
                    "SDRLink keeps the link with the rig (whatever the interface) and offers it to other programs as an ExpertSDR or Thetis TCI server. In your other program: TCI, address 127.0.0.1 (or this PC's address) and the port below.");
                col.Controls.Add(help);

                CheckBox on = new CheckBox();
                on.AutoSize = true;
                on.Margin = new Padding(3, 10, 3, 3);
                on.Text = Lang.T("Activer le serveur TCI", "Turn on the TCI server");
                on.Checked = settings.TciSrv;
                col.Controls.Add(on);

                FlowLayoutPanel portRow = new FlowLayoutPanel();
                portRow.AutoSize = true;
                portRow.Margin = new Padding(20, 0, 0, 0);
                Label lp = new Label();
                lp.AutoSize = true;
                lp.Anchor = AnchorStyles.Left;
                lp.Margin = new Padding(3, 6, 3, 3);
                lp.Text = Lang.T("Port :", "Port:");
                portRow.Controls.Add(lp);
                NumericUpDown port = new NumericUpDown();
                port.Minimum = 1024;
                port.Maximum = 65535;
                port.Width = 80;
                port.Value = Math.Max(1024, Math.Min(65535, settings.TciSrvPort));
                portRow.Controls.Add(port);
                col.Controls.Add(portRow);

                Func<string, bool, CheckBox> box = delegate(string text, bool value)
                {
                    CheckBox c = new CheckBox();
                    c.AutoSize = true;
                    c.Margin = new Padding(23, 2, 3, 2);
                    c.Text = text;
                    c.Checked = value;
                    col.Controls.Add(c);
                    return c;
                };
                CheckBox lan = box(Lang.T("Accepter les autres ordinateurs du réseau local (sinon : ce PC seulement)", "Accept other computers on the local network (otherwise: this PC only)"), settings.TciSrvLan);
                Label allow = new Label();
                allow.AutoSize = true;
                allow.Margin = new Padding(20, 10, 3, 3);
                allow.Text = Lang.T("Les logiciels connectés peuvent :", "Connected programs may:");
                col.Controls.Add(allow);
                CheckBox tuning = box(Lang.T("changer la fréquence et le mode", "change the frequency and mode"), settings.TciSrvTuning);
                CheckBox ptt = box(Lang.T("passer en émission (PTT, Tune)", "transmit (PTT, Tune)"), settings.TciSrvPtt);
                CheckBox power = box(Lang.T("régler la puissance (sous le plafond de SDRLink)", "set the power (below SDRLink's ceiling)"), settings.TciSrvPower);
                CheckBox volume = box(Lang.T("régler le volume du poste", "set the rig's volume"), settings.TciSrvVolume);
                CheckBox rxa = box(Lang.T("recevoir le son du poste (carte son de REC)", "receive the rig's audio (REC sound card)"), settings.TciSrvRxAudio);
                CheckBox txa = box(Lang.T("envoyer leur son d'émission au poste (carte son de Tune)", "send their transmit audio to the rig (Tune sound card)"), settings.TciSrvTxAudio);

                Label state = new Label();
                state.AutoSize = true;
                state.MaximumSize = new Size(560, 0);
                state.Margin = new Padding(3, 10, 3, 3);
                state.Text = tciServer == null ? Lang.T("État : arrêté", "State: stopped")
                    : Lang.F("État : en service sur le port {0}, {1} logiciel(s) connecté(s)", "State: running on port {0}, {1} program(s) connected", tciServer.Port, tciClients);
                col.Controls.Add(state);

                Action enable = delegate
                {
                    foreach (Control c in new Control[] { port, lan, tuning, ptt, power, volume, rxa, txa }) c.Enabled = on.Checked;
                };
                on.CheckedChanged += delegate { enable(); };
                enable();

                FlowLayoutPanel btns = new FlowLayoutPanel();
                btns.AutoSize = true;
                btns.Margin = new Padding(0, 10, 0, 0);
                Button ok = new Button(), cancel = new Button();
                ok.Text = "OK";
                cancel.Text = Lang.T("Annuler", "Cancel");
                ok.DialogResult = DialogResult.OK;
                cancel.DialogResult = DialogResult.Cancel;
                btns.Controls.Add(ok);
                btns.Controls.Add(cancel);
                col.Controls.Add(btns);
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                Theme.Apply(f);
                if (f.ShowDialog(this) != DialogResult.OK) return;

                settings.TciSrv = on.Checked;
                settings.TciSrvPort = (int)port.Value;
                settings.TciSrvLan = lan.Checked;
                settings.TciSrvTuning = tuning.Checked;
                settings.TciSrvPtt = ptt.Checked;
                settings.TciSrvPower = power.Checked;
                settings.TciSrvVolume = volume.Checked;
                settings.TciSrvRxAudio = rxa.Checked;
                settings.TciSrvTxAudio = txa.Checked;
                settings.Save();
                Log.Write("Serveur TCI : " + (on.Checked ? "activé, port " + settings.TciSrvPort + (settings.TciSrvLan ? ", réseau local" : "") : "désactivé"));
                ApplyTciServer();
                if (on.Checked && tciServer != null)
                    ShowStatus(Lang.F("Serveur TCI en service : adresse 127.0.0.1, port {0}", "TCI server running: address 127.0.0.1, port {0}", tciServer.Port));
                else if (!on.Checked) ShowStatus(Lang.T("Serveur TCI arrêté", "TCI server stopped"));
            }
        }
    }
}
