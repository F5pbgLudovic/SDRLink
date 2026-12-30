using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Ports;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace SDRLink
{
    public partial class MainForm : Form
    {
        const long Tolerance = 10;        // Hz : écart en dessous duquel on considère les fréquences égales
        const int EchoIgnoreMs = 800;
        const int SettleMs = 8000;          // après le chargement d'une page ou la connexion du poste : pas de WebSDR → poste     // durée pendant laquelle on ignore le retour d'un ordre qu'on vient d'envoyer

        enum Direction { Both, RigToSdr, SdrToRig, Off }

        readonly Settings settings;
        bool loading;
        // Mise à jour des textes de l'interface quand on change de langue.
        readonly List<Action> translators = new List<Action>();

        ComboBox cbInterface, cbBrand, cbModel, cbPort, cbBaud, cbStop, cbOmni, cbDirection, cbUrl, cbHrdTx, cbLang;
        TextBox txtCiv, txtHost;
        NumericUpDown numNetPort, numOffset, numUnmute;
        CheckBox chkRts, chkDtr, chkMode, chkAuto, chkMute, chkMini, chkReduced, chkTop, chkDark, chkPttView;
        TrackBar trkVolume, trkRigVolume, trkMonVolume;
        Label lblVolume, lblRigVolume, lblMonVolume, lblMonVolumeCaption, lblVolumeCaption;
        // Curseur « Volume WebSDR » (1.45) : il règle le WebSDR (sdrVolume), sauf pendant la parole FreeDV où il règle le
        // volume FreeDV (settings.FreeDvVolume) ; volumeShowsFdv dit lequel il montre.
        int sdrVolume = 100;
        bool volumeShowsFdv;
        PaletteButton btnPalette;
        ComboBox cbFavList;
        UrlSuggest urlSuggest;
        Button btnCable;
        CheckButton chkNotch;
        ContextMenuStrip notchColorMenu;   // couleurs du bouton du notch, ouvertes depuis sa fenêtre (1.48)
        FlowLayoutPanel pnlHamlib;
        CheckBox chkHamlibLaunch;
        CheckButton chkUpdates;
        Button btnCallsign;   // pseudo/indicatif donné aux WebSDR qui en demandent un (clic : le changer)
        string identityScript;   // script de pseudo installé dans WebView2 (remplacé quand le pseudo change)
        ToolStripStatusLabel lblUpdate;   // nouvelle version disponible (clic : page de téléchargement)
        string updateVersion, updateUrl;
        Updater.Asset updateAsset;        // SDRLink.exe de la nouvelle version (mise à jour automatique), null si absent
        TextBox txtRigctld;
        NumericUpDown numHamlibModel;
        Button btnMuteSdr, btnMuteRig, btnMuteSwap, btnMuteEsdr, btnMuteHdsdr;
        Button btnMemRecent, btnScan, btnRec, btnReinit;
        bool hdsdrMuted, hdsdrMutedByUs;   // son de HDSDR coupé, et coupé par SDRLink
        bool hdsdrRunning, hdsdrWin;       // HDSDR lancé ; il a une session dans le mélangeur de Windows
        bool hdsdrVolumeLoading;
        Label lblHdsdrVolumeCaption, lblHdsdrVolume;
        TrackBar trkHdsdrVolume;
        bool? audioShownHdsdr, audioShownSwap;
        bool sdrMuted, rigMuted;
        bool esdrMuted, esdrMutedByUs;   // son d'ExpertSDR coupé, et coupé par SDRLink
        bool esdrRunning, esdrWin;       // ExpertSDR lancé ; il joue par le son de Windows (sinon : liaison TCI)
        ExpertSdrTci esdrTci;            // liaison TCI permanente avec ExpertSDR (mute, volume)
        DateTime esdrTciRetry;
        bool esdrConnecting, esdrVolumeLoading;
        int esdrPoll;
        Label lblRigVolumeCaption, lblEsdrVolumeCaption, lblEsdrVolume;
        TrackBar trkEsdrVolume;
        FlowLayoutPanel audioRow;
        Control[] audioOrder;
        bool? audioShownRig, audioShownRigBtn, audioShownEsdr, audioShownMon;   // ce qui est affiché sur la ligne de son (null : pas encore réglé)
        bool esdrUnreachableShown;             // message « ExpertSDR ne répond pas » déjà donné pour ce lancement
        readonly ToolTip tips = new ToolTip();
        int rigAfSupported = -1;    // -1 inconnu (pas connecté), 0 non pris en charge, 1 disponible
        bool rigVolumeLoading;
        Favorite currentFav;        // favori correspondant à la page affichée (porte son volume), null sinon
        bool volumeLoading;
        FlowLayoutPanel pnlModel, pnlCom, pnlOmni, pnlNet, pnlHrdTx, rowDisplay, rowUrl, rowConn, rowParams, rowHamlib;
        Button btnConnect, btnPtt;
        Label lblRig, lblSdr;
        StatusStrip strip;
        ToolStripStatusLabel status;
        WebView2 web;
        readonly Timer unmuteTimer = new Timer();
        readonly Timer syncTimer = new Timer();
        DateTime divergedSince = DateTime.MinValue;   // depuis quand le WebSDR n'est plus sur la fréquence du poste
        DateTime pttSince;                            // début de l'émission lancée par le bouton PTT
        bool rigTx;
        int rigTxReported = -1;   // dernier état émission/réception signalé par le poste
        DateTime rigTxIgnoreUntil = DateTime.MinValue;   // 1.74 : lectures « émission » ignorées juste après le retour en réception
        bool pttActive;   // émission lancée par le bouton PTT de SDRLink

        ComboBox cbStep, cbFreq;
        Button[] modeButtons;
        static readonly string[] ModeButtonModes = { Modes.USB, Modes.LSB, Modes.AM, Modes.FM, Modes.DATAU, Modes.CW };
        // DIGI et CW : un nouveau clic sur le bouton déjà actif passe de la bande latérale haute à la basse et inversement.
        string digiMode = Modes.DATAU, cwMode = Modes.CW;
        bool digiActive;            // bouton DIGI choisi (sert quand aucun poste n'indique son mode)
        bool tapShown;              // recopie du son demandée à la page
        AudioSink cableSink;        // sortie Windows (câble virtuel) recevant le son du WebSDR
        string shownModeFamily;     // mode mis en surbrillance sur les boutons
        static readonly long[] Steps = { 10, 25, 50, 100, 250, 500, 1000, 2500, 5000, 10000 };
        long wheelTarget;           // fréquence poste visée par la molette
        DateTime wheelLast, wheelActiveUntil;
        int wheelRemainder;         // molettes "haute résolution" : fractions de cran accumulées
        // Affichages : 0 normal, 1 réduit (à partir de la ligne Synchro, page comprise), 2 mini (de Synchro au volume).
        int viewShown;              // affichage en place
        Size normalSize;            // taille de la fenêtre en affichage normal (pour y revenir)
        Size reducedSize;           // taille en affichage réduit (pour y revenir)
        int topRowsHeight;          // hauteur des lignes masquées par les affichages réduit et mini
        bool compactPending;
        bool wasMaximized;          // plein écran en affichage normal, à rétablir en y revenant
        FlowLayoutPanel rowSync;
        TableLayoutPanel mainTable;

        RigWorker worker;
        bool rigOnline;
        long rigF; string rigM;
        long sdrF; string sdrM; string sdrKind = "";
        long lastRigF; string lastRigFam;
        long lastSdrF; string lastSdrFam;
        DateTime ignoreRigUntil, ignoreSdrUntil;
        DateTime syncSettleUntil;   // jusqu'à cette heure, le WebSDR ne commande pas le poste (mise en place)
        bool firstPage = true;      // première page depuis le lancement de SDRLink
        // Fréquence et famille de mode du dernier WebSDR quitté : reprises par le WebSDR suivant (ou celui retrouvé par ◀ Retour)
        // quand le poste ne l'impose pas (poste déconnecté, synchro désactivée ou dans le sens WebSDR → Radio).
        long carryF; string carryFam = "";
        // Réinit WebSDR au clic droit : la page rouverte part de zéro, sans reprendre la fréquence du WebSDR quitté.
        bool resetPending;
        // Réinit WebSDR au clic : la page rouverte remet ses réglages (message « kept »), signalé dans la barre d'état.
        bool reinitPending;

        public MainForm()
        {
            StartLog.Mark("construction de la fenêtre");
            settings = Settings.Load();
            StartLog.Mark("réglages lus");
            Lang.Code = settings.Language;
            Text = "SDRLink V" + Program.Version + " @F5PBG 2026 - WebSDR ⇄ Transceiver";
            // Icône « SDR / LINK » (barre des tâches, titre) : toutes les tailles de l'ico, chacune dessinée pour sa taille.
            try
            {
                using (Stream ico = typeof(MainForm).Assembly.GetManifestResourceStream("SDRLink.ico"))
                    if (ico != null) Icon = new Icon(ico);
            }
            catch (Exception ex) { Log.Write("Icône : " + ex.Message); }
            Size = DefaultWindowSize();
            StartPosition = FormStartPosition.CenterScreen;
            RestoreWindowBounds();
            Font = new Font("Segoe UI", 9f);
            buildingUi = true;
            try { BuildUi(); }
            finally { buildingUi = false; }
            StartLog.Mark("boutons et listes créés (BuildUi)");
            unmuteTimer.Tick += delegate
            {
                unmuteTimer.Stop();
                if (!Transmitting) RestoreAfterTx();
            };
            // Surveillance de la synchro (toutes les secondes) et délai de sécurité du PTT.
            syncTimer.Interval = 1000;
            syncTimer.Tick += delegate { CheckSync(); CheckPttTimeout(); UpdateDisplays(); if (++esdrPoll % 3 == 0) { FindSoundPrograms(); CheckExpertSdr(); CheckHdsdr(); BwLinkTick(); } else RefreshExpertSdr(); };
            InitSources();
            syncTimer.Start();
            scanTimer.Tick += delegate { ScanNext(); };
            // 1.86 : mise en page suspendue dans toute la fenêtre pendant la pose des réglages, des textes et des couleurs,
            // puis faite une seule fois (avant : chaque texte ou couleur relançait la mise en page de sa ligne, ~5 s au démarrage).
            List<Control> held = SuspendAllLayouts(this);
            try
            {
                foreach (Action a in translators) a();   // textes repoussés pendant BuildUi (Tr)
                LoadSettingsIntoUi();
            }
            finally { ResumeAllLayouts(held); }
            StartLog.Mark("réglages appliqués à la fenêtre (langue, couleurs)");
            Load += delegate
            {
                firstRunHold = !settings.FirstSearchDone;   // 1.83 : page ouverte seulement après la création de la liste
                InitWebView();
                StartWindowGuard();   // 1.65 : fenêtres jamais bloquantes
                ShareLink.Listen(delegate(string l)
                {
                    // 1.80 : second lancement (même dossier de données) : cette fenêtre vient devant à sa place.
                    if (l == ShareLink.ShowRequest) BeginInvokeSafe(BringToFront2);
                    else BeginInvokeSafe(delegate { OpenShareText(l); });
                });
                if (settings.AutoConnect)
                {
                    Connect();
                    // 1.65 : sans réponse du poste au premier contrôle (15 s), SDRLink passe en déconnecté pour cette session.
                    startupConnect = worker != null;
                }
            };
            Shown += delegate
            {
                StartLog.Mark("fenêtre affichée");
                LogStartConfig();   // 1.86 : configuration au journal
                ApplyView(); ApplyPageOnly(); InitProportions(); if (settings.KeepAwake) ApplyKeepAwake(true); UpdateMicRoute(); FirstRunSearch(); if (settings.CheckUpdates) CheckForUpdate(); UpdateFreeDv();
                if (Program.JustUpdated)
                {
                    Log.Write("Mise à jour automatique : V" + Program.Version + " démarrée");
                    // Depuis la 1.30, l'ancienne version est supprimée du disque (Updater.AfterUpdate).
                    ShowStatus(!File.Exists(Updater.PreviousPath(Application.ExecutablePath))
                        ? Lang.F("SDRLink a été mis à jour en V{0} ; l'ancienne version a été supprimée.", "SDRLink has been updated to V{0}; the old version has been deleted.", Program.Version)
                        : Lang.F("SDRLink a été mis à jour en V{0} ; l'ancienne version sera supprimée au prochain démarrage.", "SDRLink has been updated to V{0}; the old version will be deleted at the next start.", Program.Version));
                }
            };
            Application.AddMessageFilter(new WheelFilter(this));
            Resize += delegate { PageSleep(); if (compactPending && WindowState != FormWindowState.Minimized) ApplyView(); };
            FormClosing += delegate
            {
                if (!SourcesBusy) KeepSources();
                syncTimer.Stop();   // plus de surveillance pendant et après la fermeture (contrôles en cours de destruction)
                StopMixerGrouping();
                voiceTimer.Stop();
                OrdersStop();
                Voice.Stop();
                Voice.On = false;
                // Enregistrement en cours : arrêté, et le fichier est proposé avant de quitter.
                if (recorder != null) StopRecording(true);
                // Affichage ptt : on revient d'abord à l'affichage d'avant, celui qui est enregistré.
                if (pttView) SetPttView(false);
                // 1.65 : plus aucune question à poser ; si la suite reste bloquée (pilote du poste), arrêt forcé au bout de 15 s.
                closingApp = true;
                StartExitWatchdog();
                ApplyKeepAwake(false);   // 1.66 : veille de l'écran rendue à Windows comme avant
                StopDiversity(null);   // sons rendus à chaque réception avant de fermer
                Disconnect();
                StopRigMonitor();
                StopWebOut();
                StopMicRoute();
                StopTciServer();
                CloseScan();
                if (probe != null) StopProbe(null, null);
                StopDecoders();
                StopTranslator();
                CloseDigiWin();
                if (cableSink != null) { cableSink.Dispose(); cableSink = null; }
                // ExpertSDR coupé par SDRLink : son rétabli (Windows garde la coupure d'un logiciel d'une fois sur l'autre).
                try { if (esdrMutedByUs) SetExpertSdrMute(false); } catch { }
                try { if (hdsdrMutedByUs) AudioEndpoints.ProcessMute(IsHdsdr, false); } catch { }
                if (esdrTci != null) { esdrTci.Dispose(); esdrTci = null; }
                settings.RigAfBack = 0;   // volume du poste rendu par Disconnect
                SaveUiToSettings();
                SaveWindowBounds();
                settings.Save();
            };
        }

        static Size DefaultWindowSize()
        {
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            return new Size(Math.Min(1400, area.Width), Math.Min(900, area.Height));
        }

        // Reprend la taille et la position de la fenêtre en affichage normal enregistrées à la fermeture.
        // Elles servent aussi au retour de l'affichage réduit si l'application a été fermée en mode réduit.
        void RestoreWindowBounds()
        {
            if (settings.WinW < 300 || settings.WinH < 150) return;
            Rectangle r = new Rectangle(settings.WinX, settings.WinY, settings.WinW, settings.WinH);
            normalSize = r.Size;
            Size = r.Size;
            if (settings.RedW >= 300 && settings.RedH >= 100) reducedSize = new Size(settings.RedW, settings.RedH);
            // Position reprise seulement si la fenêtre reste visible (écran débranché depuis, par exemple).
            foreach (Screen s in Screen.AllScreens)
            {
                Rectangle seen = Rectangle.Intersect(s.WorkingArea, r);
                if (seen.Width >= 200 && seen.Height >= 100)
                {
                    StartPosition = FormStartPosition.Manual;
                    Location = r.Location;
                    break;
                }
            }
            // Plein écran à la fermeture : rétabli tout de suite, ou au retour de l'affichage réduit.
            if (settings.WinMax)
            {
                if (settings.ViewMode != 0) wasMaximized = true;
                else WindowState = FormWindowState.Maximized;
            }
        }

        void SaveWindowBounds()
        {
            Rectangle b = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            // Hors affichage normal, la taille à retenir est celle de l'affichage normal ; de même pour le réduit.
            Size normal = viewShown != 0 ? (normalSize.IsEmpty ? DefaultWindowSize() : normalSize) : b.Size;
            Size reduced = viewShown == 1 ? b.Size : reducedSize;
            settings.WinX = b.X;
            settings.WinY = b.Y;
            settings.WinW = normal.Width;
            settings.WinH = normal.Height;
            settings.RedW = reduced.Width;
            settings.RedH = reduced.Height;
            settings.WinMax = viewShown == 0 ? WindowState == FormWindowState.Maximized : wasMaximized;
        }

        // ---------------------------------------------------------------- Interface

        void BuildUi()
        {
            TableLayoutPanel table = mainTable = new TableLayoutPanel();
            table.Dock = DockStyle.Fill;
            table.ColumnCount = 1;
            table.RowCount = 7;
            for (int i = 0; i < 6; i++) table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            // Ligne 1 : interface, marque, modèle, connexion
            FlowLayoutPanel row1 = rowConn = Row();
            // « HamRadioLink » (1.68) : même protocole que Ham Radio Deluxe (serveur de commande, port 7809) ; nommé à part
            // pour que chacun sache quoi choisir. Dans la liste, il est 5e : IfaceSel ramène les places au numéro d'interface.
            cbInterface = Combo(170, new[] { "Port COM (CAT direct)", "OmniRig", "TCI", "Ham Radio Deluxe", "HamRadioLink", "Hamlib (rigctld)", "wfview Client" },
                                     new[] { "COM port (direct CAT)", "OmniRig", "TCI", "Ham Radio Deluxe", "HamRadioLink", "Hamlib (rigctld)", "wfview Client" });
            cbInterface.SelectedIndexChanged += delegate { UpdateInterfacePanels(); };
            row1.Controls.Add(Lbl("Interface :", "Interface:"));
            row1.Controls.Add(cbInterface);

            pnlModel = SubRow();
            cbBrand = Combo(90, RigCatalog.Brands);
            cbBrand.SelectedIndexChanged += delegate { FillModels(); };
            cbModel = Combo(130);
            cbModel.DropDownWidth = 180;   // « FT-1000MP Mark-V Field »
            cbModel.SelectedIndexChanged += delegate { ApplyModelDefaults(); };
            pnlModel.Controls.Add(Lbl("Marque :", "Brand:"));
            pnlModel.Controls.Add(cbBrand);
            pnlModel.Controls.Add(Lbl("Modèle :", "Model:"));
            pnlModel.Controls.Add(cbModel);
            row1.Controls.Add(pnlModel);

            btnConnect = new Button();
            btnConnect.Width = 110;
            btnConnect.Height = 27;
            btnConnect.Click += delegate { if (worker == null) Connect(); else Disconnect(); };
            Tr(delegate { tips.SetToolTip(btnConnect, Lang.T("Connecter : lance la liaison avec le poste. « Connexion... » : le poste ne répond pas encore (clic : arrêter). « Déconnecter » : le poste répond ; la liaison est contrôlée chaque minute (clic droit : couleurs du bouton)", "Connect: starts the link with the rig. “Connecting...”: the rig is not answering yet (click: stop). “Disconnect”: the rig answers; the link is checked every minute (right-click: button colours)")); });
            row1.Controls.Add(btnConnect);
            chkAuto = Check("Connexion auto au démarrage", "Auto-connect at startup");
            row1.Controls.Add(chkAuto);
            BuildShareButton(row1);   // port COM virtuel (1.49 ; 1re ligne depuis la 1.70)
            BuildTciButton(row1);     // serveur TCI embarqué (1.71)
            row1.Controls.Add(Colorable("Log", Btn("Ouvrir le journal", "Open log", delegate
            {
                try { System.Diagnostics.Process.Start("notepad.exe", "\"" + Log.FilePath + "\""); }
                catch (Exception ex) { MessageBox.Show(Lang.T("Impossible d'ouvrir le journal : ", "Cannot open the log: ") + ex.Message); }
            })));
            chkDark = Check("Mode sombre", "Dark mode");
            chkDark.CheckedChanged += delegate { if (!loading) ApplyTheme(); };
            row1.Controls.Add(chkDark);
            btnPalette = new PaletteButton();
            btnPalette.Click += delegate { ShowPalette(); };
            row1.Controls.Add(btnPalette);
            // Look (depuis la 1.33) : allure des boutons, au choix dans un menu ; les boutons gardent leur taille.
            Button btnLook = Btn("Look ▾", "Look ▾", null);
            ContextMenuStrip lookMenu = new ContextMenuStrip();
            for (int i = 0; i < Looks.Count; i++)
            {
                int look = i;
                ToolStripMenuItem it = new ToolStripMenuItem();
                it.Click += delegate { SetLook(look); };
                lookMenu.Items.Add(it);
            }
            lookMenu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem propItem = new ToolStripMenuItem();
            propItem.Click += delegate { SetKeepProportions(!settings.KeepProportions); };
            lookMenu.Items.Add(propItem);
            ToolStripMenuItem awakeItem = new ToolStripMenuItem();
            awakeItem.Click += delegate { SetKeepAwake(!settings.KeepAwake); };
            lookMenu.Items.Add(awakeItem);
            lookMenu.Opening += delegate
            {
                propItem.Text = Lang.T("Redimensionner en conservant les proportions", "Resize keeping the proportions");
                propItem.Checked = settings.KeepProportions;
                awakeItem.Text = Lang.T("Empêcher l'écran de l'ordinateur de passer en veille", "Prevent the computer screen from going to sleep");
                awakeItem.Checked = settings.KeepAwake;
                for (int i = 0; i < Looks.Count; i++)
                {
                    ToolStripMenuItem it = (ToolStripMenuItem)lookMenu.Items[i];
                    it.Text = Looks.Name(i);
                    it.Checked = i == Looks.Current;
                }
            };
            btnLook.Click += delegate { lookMenu.Show(btnLook, new Point(0, btnLook.Height)); };
            Tr(delegate { tips.SetToolTip(btnLook, Lang.T("Allure des boutons : Classique, Win3.11, Néon IA, Moderne, Verre, Terminal ou Métal (clic droit : couleur du bouton)", "Button style: Classic, Win3.11, AI Neon, Modern, Glass, Terminal or Metal (right-click: button colour)")); });
            row1.Controls.Add(Colorable("Look", btnLook));
            // Panneau de commande : de la ligne Interface à la ligne des Mute, en haut ou sous la page du WebSDR.
            Button btnPanel = Btn("Panneau de commande", "Control panel", delegate { SetPanelBottom(!settings.PanelBottom); });
            Tr(delegate { tips.SetToolTip(btnPanel, Lang.T("Place le panneau de commande (de la ligne Interface à la ligne des Mute) en haut de la fenêtre ou sous la page du WebSDR ; la barre d'état reste en bas (clic droit : couleur du bouton)", "Puts the control panel (from the Interface row to the Mute row) at the top of the window or below the WebSDR page; the status bar stays at the bottom (right-click: button colour)")); });
            row1.Controls.Add(Colorable("Panel", btnPanel));
            row1.Controls.Add(Colorable("TextSize", Btn("Taille du texte…", "Text size…", delegate { AskFontScale(); })));
            // Bouton « Vérifier les mises à jour » avec sa case (depuis la 1.27) : la case = vérification automatique au
            // démarrage ; un clic ailleurs sur le bouton vérifie tout de suite et ouvre la fenêtre de mise à jour.
            chkUpdates = new CheckButton();
            Tr(delegate
            {
                chkUpdates.Text = Lang.T("Vérifier les mises à jour", "Check for updates");
                tips.SetToolTip(chkUpdates, Lang.T("Case cochée : vérification automatique des mises à jour au démarrage. Clic sur le bouton : vérifier maintenant et ouvrir la fenêtre de mise à jour (clic droit : couleur du bouton)",
                                                   "Box ticked: automatic update check at startup. Click the button: check now and open the update window (right-click: button colour)"));
            });
            chkUpdates.Click += delegate { CheckForUpdate(true); };
            row1.Controls.Add(Colorable("Updates", chkUpdates));
            // Import/Export : tous les réglages (interface, favoris, mémoires, couleurs…) dans un fichier, pour retrouver
            // la même configuration sur un autre ordinateur. Clic gauche : menu ; clic droit : couleur du bouton.
            Button btnImpExp = Btn("Import/Export ▾", "Import/Export ▾", null);
            ContextMenuStrip ieMenu = new ContextMenuStrip();
            ToolStripMenuItem ieExport = new ToolStripMenuItem(), ieImport = new ToolStripMenuItem();
            ieMenu.Items.Add(ieExport);
            ieMenu.Items.Add(ieImport);
            ieMenu.Opening += delegate
            {
                ieExport.Text = Lang.T("Exporter tous les réglages…", "Export all settings…");
                ieImport.Text = Lang.T("Importer des réglages…", "Import settings…");
            };
            ieExport.Click += delegate { ExportSettings(); };
            ieImport.Click += delegate { ImportSettings(); };
            btnImpExp.Click += delegate { ieMenu.Show(btnImpExp, new Point(0, btnImpExp.Height)); };
            // Clic droit : réinitialiser le programme, puis la couleur du bouton (ajoutée par Colorable).
            ContextMenuStrip ieRight = new ContextMenuStrip();
            ToolStripMenuItem ieReset = new ToolStripMenuItem();
            ieRight.Items.Add(ieReset);
            ieRight.Opening += delegate { ieReset.Text = Lang.T("Réinitialiser le programme…", "Reset the program…"); };
            ieReset.Click += delegate { AskReset(); };
            btnImpExp.ContextMenuStrip = ieRight;
            Tr(delegate { tips.SetToolTip(btnImpExp, Lang.T("Exporter ou importer tous les réglages, pour la même configuration sur un autre ordinateur (clic droit : réinitialiser le programme, couleur du bouton)", "Export or import all settings, for the same configuration on another computer (right-click: reset the program, button colour)")); });
            row1.Controls.Add(Colorable("ImportExport", btnImpExp));
            // Pseudo/Call : nom donné d'office aux WebSDR qui en demandent un avant le son (KiwiSDR, websdr.org) ;
            // le bouton le montre, un clic ouvre la fenêtre pour le changer.
            btnCallsign = new Button();
            btnCallsign.AutoSize = true;
            btnCallsign.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnCallsign.MinimumSize = new Size(30, 25);
            btnCallsign.Click += delegate { AskCallsign(); };
            Tr(delegate
            {
                UpdateCallsignButton();
                tips.SetToolTip(btnCallsign, Lang.T("Nom ou indicatif donné d'office aux WebSDR qui en demandent un avant le son (KiwiSDR, websdr.org). Clic : le changer (clic droit : couleur du bouton)",
                                                    "Name or callsign given automatically to WebSDRs that ask for one before the audio (KiwiSDR, websdr.org). Click: change it (right-click: button colour)"));
            });
            row1.Controls.Add(Colorable("Callsign", btnCallsign));

            // Ligne 2 : paramètres propres à l'interface choisie
            FlowLayoutPanel row2 = rowParams = Row();
            pnlCom = SubRow();
            cbPort = Combo(80);
            cbPort.DropDownStyle = ComboBoxStyle.DropDown;
            Button btnRefresh = new Button();
            btnRefresh.Text = "↻";
            btnRefresh.Width = 28;
            btnRefresh.Height = 25;
            btnRefresh.Click += delegate { RefreshPorts(); };
            cbBaud = Combo(80, "1200", "4800", "9600", "19200", "38400", "57600", "115200");
            cbBaud.DropDownStyle = ComboBoxStyle.DropDown;
            cbStop = Combo(40, "1", "2");
            txtCiv = new TextBox();
            txtCiv.Width = 40;
            chkRts = Check("RTS", "RTS");
            chkDtr = Check("DTR", "DTR");
            pnlCom.Controls.Add(Lbl("Port :", "Port:"));
            pnlCom.Controls.Add(cbPort);
            pnlCom.Controls.Add(btnRefresh);
            pnlCom.Controls.Add(Lbl("Vitesse :", "Baud rate:"));
            pnlCom.Controls.Add(cbBaud);
            pnlCom.Controls.Add(Lbl("Bits de stop :", "Stop bits:"));
            pnlCom.Controls.Add(cbStop);
            pnlCom.Controls.Add(Lbl("Adresse CI-V (hex) :", "CI-V address (hex):"));
            pnlCom.Controls.Add(txtCiv);
            pnlCom.Controls.Add(chkRts);
            pnlCom.Controls.Add(chkDtr);
            row2.Controls.Add(pnlCom);

            pnlOmni = SubRow();
            cbOmni = Combo(70, "Rig 1", "Rig 2");
            pnlOmni.Controls.Add(Lbl("Poste OmniRig :", "OmniRig rig:"));
            pnlOmni.Controls.Add(cbOmni);
            row2.Controls.Add(pnlOmni);

            pnlNet = SubRow();
            txtHost = new TextBox();
            txtHost.Width = 120;
            numNetPort = new NumericUpDown();
            numNetPort.Minimum = 1;
            numNetPort.Maximum = 65535;
            numNetPort.Width = 70;
            pnlNet.Controls.Add(Lbl("Hôte :", "Host:"));
            pnlNet.Controls.Add(txtHost);
            pnlNet.Controls.Add(Lbl("Port :", "Port:"));
            pnlNet.Controls.Add(numNetPort);
            row2.Controls.Add(pnlNet);

            // HRD : moyen de détecter l'émission par la pédale/le micro, que HRD ne signale pas toujours par MOX.
            pnlHrdTx = SubRow();
            cbHrdTx = Combo(190, new[] { "Boutons MOX/TX/PTT", "Boutons MOX/VOX/TX/PTT" },
                                 new[] { "MOX/TX/PTT buttons", "MOX/VOX/TX/PTT buttons" });
            pnlHrdTx.Controls.Add(Lbl("Détection TX (HRD) :", "TX detection (HRD):"));
            // Hamlib : rigctld déjà lancé (hôte/port), ou lancé par SDRLink avec le poste, le port COM et la vitesse choisis.
            pnlHamlib = SubRow();
            chkHamlibLaunch = Check("Lancer rigctld :", "Start rigctld:");
            chkHamlibLaunch.CheckedChanged += delegate { UpdateInterfacePanels(); };
            txtRigctld = new TextBox();
            txtRigctld.Width = 230;
            Button btnRigctld = Btn("…", "…", delegate { BrowseRigctld(); });
            numHamlibModel = new NumericUpDown();
            numHamlibModel.Minimum = 1;
            numHamlibModel.Maximum = 99999;
            numHamlibModel.Width = 65;
            pnlHamlib.Controls.Add(chkHamlibLaunch);
            pnlHamlib.Controls.Add(txtRigctld);
            pnlHamlib.Controls.Add(btnRigctld);
            pnlHamlib.Controls.Add(Lbl("N° de modèle Hamlib :", "Hamlib model no.:"));
            pnlHamlib.Controls.Add(numHamlibModel);
            pnlHamlib.Controls.Add(Btn("Télécharger Hamlib…", "Download Hamlib…", delegate { OpenHamlibDownload(); }));
            // Ligne à part (sous la ligne du port COM), affichée seulement pour Hamlib.
            rowHamlib = Row();
            rowHamlib.Controls.Add(pnlHamlib);
            pnlHrdTx.Controls.Add(cbHrdTx);
            row2.Controls.Add(pnlHrdTx);
            // Réglage lu à la connexion : on reconnecte pour l'appliquer tout de suite.
            cbHrdTx.SelectedIndexChanged += delegate
            {
                if (loading || worker == null || IfaceSel != 3) return;
                if (pttActive) SetPttButton(false);
                Disconnect();
                Connect();
            };

            cbLang = Combo(110, Lang.Names);
            cbLang.MaxDropDownItems = Lang.Names.Length;
            cbLang.SelectedIndexChanged += delegate
            {
                if (loading) return;
                Lang.Code = Lang.Codes[Math.Max(0, cbLang.SelectedIndex)];
                settings.Language = Lang.Code;
                ApplyLanguage();
            };
            row2.Controls.Add(Lbl("Langue :", "Language:"));
            row2.Controls.Add(cbLang);
            // Câble SDRLINK : le son du WebSDR recopié vers un câble audio virtuel (entrée de WSJT-X...).
            btnCable = Btn("Câble SDRLINK ▾", "SDRLINK cable ▾", null);
            btnCable.ContextMenuStrip = BuildCableMenu();
            btnCable.Click += delegate { btnCable.ContextMenuStrip.Show(btnCable, new Point(0, btnCable.Height)); };
            row2.Controls.Add(btnCable);
            BuildShortcutsButton(row2);   // 1.87 : raccourcis clavier et boutons masqués
            BuildVoiceButton(row2);       // 1.90 : la voix

            // Ligne 3 : synchronisation
            FlowLayoutPanel row3 = rowSync = Row();
            cbDirection = Combo(160, new[] { "Bidirectionnelle", "Radio → WebSDR", "WebSDR → Radio", "Désactivée" },
                                     new[] { "Both ways", "Rig → WebSDR", "WebSDR → Rig", "Off" });
            // Passage en "Bidirectionnelle" ou "Poste → WebSDR" : le WebSDR est recalé tout de suite sur le poste.
            cbDirection.SelectedIndexChanged += delegate
            {
                if (loading) return;
                Log.Write("Synchro : " + cbDirection.Text);
                if (RigToSdr && rigOnline) PushToSdr();
                // "WebSDR → Poste" : le poste est aussitôt réglé sur la fréquence et le mode du WebSDR.
                else if (Dir == Direction.SdrToRig) PushToRig(true, true);
            };
            chkMode = Check("Synchroniser le mode", "Sync mode");
            chkMode.CheckedChanged += delegate
            {
                if (loading) return;
                Log.Write("Synchro du mode : " + (chkMode.Checked ? "oui" : "non"));
                shownModeFamily = null;
                UpdateDisplays();
            };
            numOffset = new NumericUpDown();
            numOffset.Minimum = -2000000000;
            numOffset.Maximum = 2000000000;
            numOffset.Increment = 100;
            numOffset.Width = 100;
            numOffset.ThousandsSeparator = true;
            row3.Controls.Add(Lbl("Synchro :", "Sync:"));
            row3.Controls.Add(cbDirection);
            row3.Controls.Add(chkMode);
            row3.Controls.Add(Lbl("Décalage WebSDR (Hz) :", "WebSDR offset (Hz):"));
            row3.Controls.Add(numOffset);
            chkMute = Check("Couper le son du WebSDR en émission", "Mute WebSDR while transmitting");
            chkMute.CheckedChanged += delegate { ApplyMute(); };   // 1.56 : l'état d'émission est lu même sans cette case
            // Clic droit : réceptions coupées en émission (toutes par défaut) ; le menu reste ouvert pour en cocher plusieurs.
            ContextMenuStrip muteTxMenu = new ContextMenuStrip();
            muteTxMenu.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e) { e.Cancel = false; FillMuteTxMenu(muteTxMenu); };
            muteTxMenu.Closing += delegate(object s, ToolStripDropDownClosingEventArgs e) { if (e.CloseReason == ToolStripDropDownCloseReason.ItemClicked) e.Cancel = true; };
            muteTxMenu.Items.Add("-");
            chkMute.ContextMenuStrip = muteTxMenu;
            Tr(delegate { tips.SetToolTip(chkMute, Lang.T("Clic droit : réceptions dont le son est coupé en émission", "Right-click: receivers muted while transmitting")); });
            numUnmute = new NumericUpDown();
            numUnmute.Minimum = 0;
            numUnmute.Maximum = 10000;
            numUnmute.Increment = 250;
            numUnmute.Width = 65;
            row3.Controls.Add(chkMute);
            row3.Controls.Add(Lbl("rétablir après (ms) :", "restore after (ms):"));
            row3.Controls.Add(numUnmute);
            // Notch auto (DNF) : clic = marche / arrêt, l'état se voit à la couleur du bouton ; clic droit = fenêtre des options, du niveau
            // et des couleurs (1.48 ; de la 1.38 à la 1.47 : case dans le bouton, et la fenêtre au clic sur le reste du bouton).
            chkNotch = new CheckButton();
            chkNotch.NoBox = true;
            chkNotch.Tag = Theme.Custom;
            chkNotch.Margin = new Padding(8, 3, 3, 3);
            chkNotch.CheckedChanged += delegate
            {
                settings.AutoNotch = chkNotch.Checked;
                RefreshNotch();
                UpdateNotchButton();
                if (!loading) { settings.Save(); ShowStatus(chkNotch.Checked ? Lang.F("Notch auto en marche : {0}, niveau {1}", "Auto notch on: {0}, level {1}", NotchName(settings.NotchAlgo), NotchLevelNow) : Lang.T("Notch auto arrêté", "Auto notch off")); }
            };
            chkNotch.MouseUp += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Right) ShowNotchMenu(); };
            Tr(delegate
            {
                chkNotch.Text = Lang.T("Notch auto (DNF)", "Auto notch (DNF)");
                tips.SetToolTip(chkNotch, Lang.T("Notch automatique (DNF). Clic : marche / arrêt (couleur du bouton). Clic droit : type (d'origine, adaptatif ou spectral) et son niveau de 1 à 10, coupure en mode numérique et en FreeDV, couleurs",
                    "Automatic notch (DNF). Click: on / off (button colour). Right-click: type (original, adaptive or spectral) and its level 1 to 10, off in digital modes and FreeDV, colours"));
            });
            row3.Controls.Add(chkNotch);
            // Couleurs au clic droit : notch arrêté / en marche (1.41 ; avant, une seule couleur « Notch », gardée pour les deux).
            AddColorMenu(chkNotch, Slot("NotchOff", () => Lang.T("Couleur notch arrêté", "Colour when the notch is off")),
                Slot("NotchOn", () => Lang.T("Couleur notch en marche", "Colour when the notch is on")));
            // Le clic droit ouvre la fenêtre du notch (1.48) : le menu des couleurs n'est plus attaché au bouton, la fenêtre l'ouvre.
            notchColorMenu = chkNotch.ContextMenuStrip;
            chkNotch.ContextMenuStrip = null;
            // DNR (1.46) : clic = marche / arrêt ; clic droit = type (classique, amélioré, IA) et niveau, coupures en numérique / FreeDV, couleurs.
            CreateDnrButton();
            row3.Controls.Add(btnDnr);
            // Scan : réglages (fréquences ou mémoires) et marche / arrêt. Clic = reprendre le scan (ou l'arrêter) ;
            // clic droit = scan de la bande, profils, options (MainFormScan.cs), puis couleurs.
            row3.Controls.Add(Colorable("ScanSetup", Btn("Conf scan", "Scan setup", delegate { ConfigureScan(); })));
            btnScan = Btn("▶ Scan", "▶ Scan", delegate { OnScanClick(); });
            btnScan.Tag = Theme.Custom;
            btnScan.FlatStyle = FlatStyle.Flat;
            ContextMenuStrip scanMenu = new ContextMenuStrip();
            scanMenu.Opening += delegate { FillScanMenu(scanMenu); };   // avant les couleurs (AddColorMenu)
            btnScan.ContextMenuStrip = scanMenu;
            row3.Controls.Add(btnScan);
            // REC : enregistre le son entendu dans les haut-parleurs ; à l'arrêt, fenêtre pour sauvegarder le fichier.
            // Même allure que les boutons Mute : même police, même hauteur (30), mêmes marges, bordure qui fait contour.
            // « REC » est dessiné en image : en texte, il passerait à la ligne dans un carré de 30.
            btnRec = new Button();
            btnRec.AccessibleName = "REC";
            btnRec.MinimumSize = btnRec.Size = RecSize();
            btnRec.Margin = new Padding(6, 3, 3, 3);
            btnRec.Padding = Padding.Empty;
            btnRec.Tag = Theme.Custom;
            btnRec.FlatStyle = FlatStyle.Flat;
            btnRec.Click += delegate { if (recorder == null) StartRecording(); else StopRecording(false); };
            Tr(delegate { UpdateRecButton(); });
            // Clic droit : carte son du poste (enregistrée à la place des haut-parleurs quand seul le poste est écouté)
            // et couleur du bouton au repos. Le bouton est placé sur la ligne de son, après le dernier volume affiché.
            ContextMenuStrip recMenu = new ContextMenuStrip();
            recMenu.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e) { e.Cancel = false; FillRecCardMenu(recMenu); };
            recMenu.Items.Add("-");
            btnRec.ContextMenuStrip = recMenu;
            // Réinit WebSDR (après REC) : relance un WebSDR arrêté (délai d'inactivité dépassé, son perdu…).
            // Clic : la page est rechargée en gardant ses réglages. Clic droit : Auto (relance automatique quand le son est perdu)
            // et son délai, réinitialisation totale, couleurs des deux états. En Auto, le bouton devient « Réinit Auto WebSDR » ;
            // sa largeur est celle du plus long des deux textes, pour qu'il ne change pas de taille.
            btnReinit = Btn("Réinit WebSDR", "Reset WebSDR", delegate { ReinitWebSdr(false); });
            btnReinit.Margin = new Padding(6, 3, 3, 3);
            btnReinit.Tag = Theme.Custom;
            btnReinit.FlatStyle = FlatStyle.Flat;
            btnReinit.FontChanged += delegate { UpdateReinitButton(); };
            ContextMenuStrip reinitMenu = new ContextMenuStrip();
            reinitMenu.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e) { e.Cancel = false; FillReinitMenu(reinitMenu); };
            reinitMenu.Items.Add("-");
            btnReinit.ContextMenuStrip = reinitMenu;
            Tr(delegate
            {
                UpdateReinitButton();
                tips.SetToolTip(btnReinit, Lang.T("Relance le WebSDR en cours (par exemple arrêté après un temps d'inactivité). Clic : relance en gardant ses réglages (fréquence, mode, filtre, zoom, volume). Clic droit : relance automatique quand le son est perdu (Auto) et son délai, réinitialisation totale du WebSDR, couleurs du bouton",
                    "Restarts the current WebSDR (for example stopped after an idle time). Click: restart keeping its settings (frequency, mode, filter, zoom, volume). Right-click: automatic restart when the sound is lost (Auto) and its delay, full reset of the WebSDR, button colours"));
            });

            // Ligne 4 : PTT, fréquences, modes, saisie ; l'affichage réduit coupe la fenêtre juste après cette ligne.
            rowDisplay = Row();
            rowDisplay.Layout += delegate { OnRowDisplayLayout(); };
            btnPtt = new Button();
            btnPtt.Size = new Size(130, 44);
            btnPtt.Margin = new Padding(8, 0, 0, 0);
            btnPtt.Font = new Font("Segoe UI", 14f, FontStyle.Bold);
            btnPtt.FlatStyle = FlatStyle.Flat;
            btnPtt.FlatAppearance.BorderSize = 2;
            btnPtt.Click += delegate { SetPttButton(!pttActive); };
            btnPtt.Tag = Theme.Custom;
            btnPtt.ContextMenuStrip = BuildPttMenu();
            InitPttFloat();   // 1.75 : touche PTT flottante quand SDRLink n'est plus visible
            lblRig = FreqLabel();
            lblSdr = FreqLabel();
            rowDisplay.Controls.Add(btnPtt);
            rowDisplay.Controls.Add(lblRig);
            rowDisplay.Controls.Add(lblSdr);
            InitFreqKeypad();

            // Boutons de mode : poste et WebSDR ensemble.
            modeButtons = new Button[ModeButtonModes.Length];
            for (int i = 0; i < ModeButtonModes.Length; i++)
            {
                string mode = ModeButtonModes[i];
                Button b = new Button();
                b.Text = ModeButtonText(mode, false);
                // DIGI et CW affichent aussi la bande latérale (DIGI U, CW L...) : police un peu plus petite.
                bool sided = mode == Modes.DATAU || mode == Modes.CW;
                b.Size = new Size(mode == Modes.DATAU ? 54 : mode == Modes.CW ? 46 : 44, 30);
                b.Margin = new Padding(i == 0 ? 8 : 1, 5, 0, 0);
                b.Padding = Padding.Empty;
                b.Font = new Font("Segoe UI", sided ? 8f : 9f, FontStyle.Bold);
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderColor = Color.FromArgb(0, 150, 75);
                b.Tag = Theme.Custom;
                b.Click += delegate { OnModeButton(mode); };
                if (mode == Modes.FM) CreateSquelchHooks(b);   // clic droit : niveau du squelch (1.64)
                modeButtons[i] = b;
                rowDisplay.Controls.Add(b);
            }

            // Saisie d'une fréquence en kHz, avec l'historique des valeurs précédentes.
            cbFreq = new ComboBox();
            cbFreq.DropDownStyle = ComboBoxStyle.DropDown;
            cbFreq.Width = 75;
            cbFreq.MaxDropDownItems = 25;
            cbFreq.Margin = new Padding(2, 6, 2, 0);
            cbFreq.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { TuneFromEntry(); e.SuppressKeyPress = true; }
            };
            // Choisir une valeur dans la liste y accorde directement (BeginInvoke : la liste se réorganise après la sélection).
            cbFreq.SelectionChangeCommitted += delegate { BeginInvoke((Action)TuneFromEntry); };
            BuildFreqMenu();
            cbStep = Combo(70, new[] { "10 Hz", "25 Hz", "50 Hz", "100 Hz", "250 Hz", "500 Hz", "1 kHz", "2,5 kHz", "5 kHz", "10 kHz" },
                               new[] { "10 Hz", "25 Hz", "50 Hz", "100 Hz", "250 Hz", "500 Hz", "1 kHz", "2.5 kHz", "5 kHz", "10 kHz" });
            cbStep.SelectedIndexChanged += delegate { OnStepChosen(); };   // pas retenu pour le mode affiché (depuis la 1.38)
            // Affichage réduit (à partir de la ligne Synchro, page comprise) et mini (de Synchro au volume) : l'un ou l'autre.
            chkReduced = Check("Affichage réduit", "Reduced view");
            chkMini = Check("Affichage mini", "Mini view");
            chkReduced.CheckedChanged += delegate { OnViewBox(chkReduced, chkMini, 1); };
            chkMini.CheckedChanged += delegate { OnViewBox(chkMini, chkReduced, 2); };
            chkTop = Check("Avant plan", "Always on top");
            chkTop.CheckedChanged += delegate { TopMost = chkTop.Checked; };
            rowDisplay.Controls.Add(Lbl("kHz :", "kHz:"));
            rowDisplay.Controls.Add(cbFreq);
            Button btnQsy = Btn("QSY", "QSY", delegate { TuneFromEntry(); });
            rowDisplay.Controls.Add(Colorable("Qsy", btnQsy));
            Button btnSave = Btn("Save", "Save", delegate
            {
                long f = CurrentFreq();
                if (f > 0) AddToHistory(f);
                else ShowStatus(Lang.T("Save : aucune fréquence connue (poste ou WebSDR)", "Save: no known frequency (rig or WebSDR)"));
            });
            rowDisplay.Controls.Add(Colorable("Save", btnSave));
            Tr(delegate
            {
                tips.SetToolTip(btnQsy, Lang.T("Accorde le poste et le WebSDR sur la fréquence tapée dans la case kHz (comme la touche Entrée), puis l'ajoute à la liste de la case (clic droit : couleur du bouton)",
                                               "Tunes the rig and the WebSDR to the frequency typed in the kHz box (like the Enter key), then adds it to the box's list (right-click: button colour)"));
                tips.SetToolTip(btnSave, Lang.T("Ajoute la fréquence actuelle (poste, sinon WebSDR) en tête de la liste de la case kHz, sans changer d'accord (clic droit : couleur du bouton)",
                                                "Adds the current frequency (rig, otherwise WebSDR) at the top of the kHz box's list, without retuning (right-click: button colour)"));
            });
            // Mémoires de fréquences : fenêtre de gestion, et menu des 20 dernières utilisées.
            Button btnMem = Btn("Mémoires", "Memories", delegate { ShowMemories(); });
            ContextMenuStrip memMenu = new ContextMenuStrip();
            ToolStripMenuItem memAdd = new ToolStripMenuItem();
            memMenu.Items.Add(memAdd);
            memMenu.Opening += delegate { memAdd.Text = Lang.T("Mémoriser la fréquence actuelle…", "Store the current frequency…"); };
            memAdd.Click += delegate { AddMemoryHere(); };
            btnMem.ContextMenuStrip = memMenu;
            Colorable("Memories", btnMem);
            btnMemRecent = Btn("▾", "▾", null);
            btnMemRecent.Margin = new Padding(0, 3, 3, 3);
            btnMemRecent.MinimumSize = new Size(22, 25);
            btnMemRecent.Click += delegate { ShowRecentMemories(); };
            Tr(delegate { tips.SetToolTip(btnMemRecent, Lang.F("{0} dernières mémoires utilisées", "Last {0} memories used", MemoryBook.RecentSize)); });
            rowDisplay.Controls.Add(btnMem);
            rowDisplay.Controls.Add(btnMemRecent);
            rowDisplay.Controls.Add(Lbl("Pas :", "Step:"));
            rowDisplay.Controls.Add(cbStep);
            CreateBwCombo(rowDisplay);
            // Les cases deux par deux, l'une sous l'autre : elles tiennent dans la hauteur du bouton PTT.
            FlowLayoutPanel views = SubRow();
            views.FlowDirection = FlowDirection.TopDown;
            chkReduced.Margin = chkMini.Margin = chkTop.Margin = new Padding(8, 2, 2, 0);
            views.Controls.Add(chkReduced);
            views.Controls.Add(chkMini);
            rowDisplay.Controls.Add(views);
            FlowLayoutPanel views2 = SubRow();
            views2.FlowDirection = FlowDirection.TopDown;
            views2.Controls.Add(chkTop);
            // Affichage ptt : toute petite fenêtre avec le seul bouton PTT ; décocher revient à l'affichage d'avant, à l'identique.
            chkPttView = Check("Affichage ptt", "PTT view");
            chkPttView.Margin = new Padding(8, 2, 2, 0);
            chkPttView.CheckedChanged += delegate { if (!loading) SetPttView(chkPttView.Checked); };
            views2.Controls.Add(chkPttView);
            rowDisplay.Controls.Add(views2);
            // Tune (1.49) : même forme que PTT, au bout de la ligne, aligné sur lui.
            BuildTuneButton(rowDisplay);

            // Ligne 5 : barre d'adresse WebSDR et favoris
            rowUrl = Row();
            cbUrl = new ComboBox();
            cbUrl.Width = 380;
            cbUrl.MaxDropDownItems = 30;
            cbUrl.DropDownStyle = ComboBoxStyle.DropDown;
            cbUrl.Name = "des WebSDR";
            GuardDropDown(cbUrl);   // ne se referme que sur un geste de l'utilisateur (1.56)
            cbUrl.SelectionChangeCommitted += delegate
            {
                Favorite f = cbUrl.SelectedItem as Favorite;
                if (f != null) BeginInvoke((Action)delegate { Navigate(f.Url); });
            };
            // Propositions pendant la frappe (WebSDR de la liste choisie dont le nom ou l'adresse contient un mot tapé).
            urlSuggest = new UrlSuggest(cbUrl, delegate(Favorite f)
            {
                cbUrl.Text = f.Name;
                cbUrl.SelectionStart = cbUrl.Text.Length;
                Navigate(f.Url);
            });
            cbUrl.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (urlSuggest.HandleKey(e.KeyCode)) { e.Handled = e.SuppressKeyPress = true; return; }
                if (e.KeyCode == Keys.Enter) { NavigateFromBar(); e.SuppressKeyPress = true; }
            };
            BuildUrlLabel(rowUrl);
            rowUrl.Controls.Add(cbUrl);

            // Liste de favoris affichée dans la liste déroulante des WebSDR (clic droit : renommer).
            cbFavList = Combo(110);
            cbFavList.SelectedIndexChanged += delegate
            {
                if (loading) return;
                if (cbFavList.SelectedIndex < 0 || cbFavList.SelectedIndex >= favListShown.Count) return;
                settings.CurrentList = favListShown[cbFavList.SelectedIndex];
                RefillUrlCombo();
            };
            ContextMenuStrip listMenu = new ContextMenuStrip();
            ToolStripMenuItem renameList = new ToolStripMenuItem();
            listMenu.Items.Add(renameList);
            listMenu.Opening += delegate
            {
                renameList.Text = Lang.F("Renommer « {0} »…", "Rename \"{0}\"…", FavoritesDialog.ListLabel(settings.ListNames, settings.CurrentList));
            };
            renameList.Click += delegate { RenameFavoriteList(); };
            cbFavList.ContextMenuStrip = listMenu;
            cbFavList.Name = "des favoris";
            GuardDropDown(cbFavList);
            rowUrl.Controls.Add(cbFavList);
            rowUrl.Controls.Add(Colorable("Go", Btn("Aller", "Go", delegate { NavigateFromBar(); })));
            rowUrl.Controls.Add(Colorable("Back", Btn("◀ Retour", "◀ Back", delegate { if (web.CoreWebView2 != null && web.CanGoBack) web.GoBack(); })));
            rowUrl.Controls.Add(Colorable("Reload", Btn("Recharger", "Reload", delegate { if (web.CoreWebView2 != null) web.Reload(); })));
            rowUrl.Controls.Add(Colorable("FavAdd", Btn("★ Ajouter aux favoris", "★ Add to favorites", delegate { AddFavorite(); })));
            rowUrl.Controls.Add(Colorable("FavRemove", Btn("Retirer des favoris", "Remove from favorites", delegate { RemoveCurrentFavorite(); })));
            rowUrl.Controls.Add(Colorable("FavManage", Btn("Gérer les favoris…", "Manage favorites…", delegate { ManageFavorites(); })));
            rowUrl.Controls.Add(Colorable("Find", Btn("Rechercher des WebSDR…", "Find WebSDRs…", delegate { SearchWebSdrs(); })));
            // FreeDV auto : clic = marche / arrêt, clic droit = RADE V1 / V2 (pas de menu).
            btnFreeDv = Btn("FreeDV auto", "FreeDV auto", delegate { SetFreeDv(!settings.FreeDvAuto); });
            btnFreeDv.Tag = Theme.Custom;
            btnFreeDv.FlatStyle = FlatStyle.Flat;
            btnFreeDv.MouseUp += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Right) SetFreeDvVersion(!settings.FreeDvV2); };
            Tr(delegate
            {
                UpdateFreeDvButton();
                tips.SetToolTip(btnFreeDv, Lang.T("FreeDV RADE : la parole est décodée dès qu'un signal FreeDV est reçu (clic : marche / arrêt ; clic droit : RADE V1 / V2)",
                    "FreeDV RADE: speech is decoded as soon as a FreeDV signal is received (click: on / off; right-click: RADE V1 / V2)"));
            });
            rowUrl.Controls.Add(btnFreeDv);
            // Modes numériques (SSTV, FT8, CW, WEFAX…) : clic = marche / arrêt, clic droit = choix du mode et réglages (MainFormDigi.cs).
            CreateDigiButton(rowUrl);

            // Volume du WebSDR seul (pas celui de Windows), mémorisé pour chaque favori.
            trkVolume = new TrackBar();
            trkVolume.Minimum = 0;
            trkVolume.Maximum = 100;
            trkVolume.TickStyle = TickStyle.None;
            trkVolume.AutoSize = false;
            trkVolume.Size = new Size(130, 28);
            trkVolume.SmallChange = 1;   // pas de 1 au clavier, au clic et à la molette (1.47)
            trkVolume.LargeChange = 1;
            VolumeWheel(trkVolume);
            trkVolume.Margin = new Padding(2, 2, 0, 0);
            trkVolume.ValueChanged += delegate { OnVolumeChanged(); };
            lblVolume = new Label();
            lblVolume.AutoSize = false;
            lblVolume.Size = new Size(44, 20);
            lblVolume.Margin = new Padding(0, 7, 2, 0);
            // Réglages de son regroupés : ils passent à la ligne d'un seul bloc si la fenêtre est étroite.
            FlowLayoutPanel audio = SubRow();
            audioRow = audio;
            lblVolumeCaption = new Label();
            lblVolumeCaption.AutoSize = true;
            lblVolumeCaption.Margin = new Padding(8, 7, 2, 0);
            Tr(delegate { ShowVolumeCaption(); });
            // La ligne de son commence toujours une nouvelle ligne, même quand elle tiendrait après les boutons.
            rowUrl.SetFlowBreak(rowUrl.Controls[rowUrl.Controls.Count - 1], true);
            rowUrl.Controls.Add(audio);

            // Coupures du son : WebSDR (dans la page) et poste (gain BF mis à zéro puis rétabli), et volume du poste.
            btnMuteSdr = Btn("Mute WebSDR", "Mute WebSDR", delegate { sdrMuted = !sdrMuted; ApplyVolume(); UpdateMuteButtons(); });
            // REC suit la hauteur des Mute (taille du texte) et redessine « REC » quand sa police change.
            btnMuteSdr.SizeChanged += delegate { ResizeRecButton(); };
            btnRec.FontChanged += delegate { UpdateRecButton(); };
            btnMuteRig = Btn("Mute TX", "Mute TRX", delegate { ToggleRigMute(); });
            // Inverse les deux coupures d'un coup (Mute TX seulement si le volume du poste est télécommandé).
            // Bouton ⇄ : passe le son d'une réception à la suivante (WebSDR, poste, ExpertSDR).
            btnMuteSwap = Btn("⇄", "⇄", delegate { SwapMutes(); });
            btnMuteSwap.AutoSize = false;
            btnMuteSwap.MinimumSize = new Size(25, 25);   // d'abord le minimum : celui de Btn (30 de large) empêcherait le carré
            btnMuteSwap.Size = new Size(25, 25);
            Tr(delegate { tips.SetToolTip(btnMuteSwap, Lang.T("Passer le son à la réception suivante (clic droit : réception à laisser coupée)", "Switch the audio to the next receiver (right-click: receiver to keep muted)")); });
            // Clic droit : coupure dont le bouton ⇄ ne tient pas compte (elle reste coupée).
            ContextMenuStrip swapMenu = new ContextMenuStrip();
            swapMenu.Opening += delegate { FillSwapMenu(swapMenu); };
            btnMuteSwap.ContextMenuStrip = swapMenu;
            AddColorMenu(btnMuteSwap, Slot("Swap", () => Lang.T("Couleur du bouton", "Button colour")));
            // Visible seulement quand ExpertSDR tourne : coupe son son dans le mélangeur de volume de Windows.
            btnMuteEsdr = Btn("Mute ExpertSDR", "Mute ExpertSDR", delegate { ToggleExpertSdrMute(); });
            btnMuteEsdr.Visible = false;
            // Clic droit : port du serveur TCI d'ExpertSDR (40001 par défaut).
            ContextMenuStrip esdrMenu = new ContextMenuStrip();
            ToolStripMenuItem esdrPort = new ToolStripMenuItem();
            esdrMenu.Items.Add(esdrPort);
            esdrMenu.Opening += delegate { esdrPort.Text = Lang.F("Port TCI d'ExpertSDR : {0}…", "ExpertSDR TCI port: {0}…", settings.EsdrTciPort); };
            esdrPort.Click += delegate { AskExpertSdrPort(); };
            btnMuteEsdr.ContextMenuStrip = esdrMenu;
            // Mute ExpertSDR est masqué tant qu'ExpertSDR ne répond pas : le port se règle aussi par clic droit sur « Volume WebSDR ».
            lblVolumeCaption.ContextMenuStrip = audio.ContextMenuStrip = esdrMenu;
            // 1.82 : couplage du curseur Volume WebSDR avec le curseur de volume de la page (clic droit sur le volume).
            ContextMenuStrip volMenu = new ContextMenuStrip();
            foreach (ContextMenuStrip m in new[] { volMenu, esdrMenu })
            {
                ToolStripMenuItem couple = new ToolStripMenuItem();
                if (m == esdrMenu) m.Items.Insert(0, couple); else m.Items.Add(couple);
                m.Opening += delegate
                {
                    couple.Text = Lang.T("Coupler au volume de la page du WebSDR", "Link to the WebSDR page volume");
                    couple.Checked = settings.VolumeCouple;
                };
                couple.Click += delegate { SetVolumeCouple(!settings.VolumeCouple); };
            }
            trkVolume.ContextMenuStrip = lblVolume.ContextMenuStrip = volMenu;
            btnMuteSwap.Visible = false;
            // Visible seulement quand HDSDR tourne : coupe son son dans le mélangeur de volume de Windows.
            btnMuteHdsdr = Btn("Mute HDSDR", "Mute HDSDR", delegate { ToggleHdsdrMute(); });
            btnMuteHdsdr.Visible = false;
            btnMuteSdr.Tag = btnMuteRig.Tag = btnMuteSwap.Tag = btnMuteEsdr.Tag = btnMuteHdsdr.Tag = Theme.Custom;
            btnMuteSdr.FlatStyle = btnMuteRig.FlatStyle = btnMuteSwap.FlatStyle = btnMuteEsdr.FlatStyle = btnMuteHdsdr.FlatStyle = FlatStyle.Flat;
            trkRigVolume = new TrackBar();
            trkRigVolume.Minimum = 0;
            trkRigVolume.Maximum = 100;
            trkRigVolume.TickStyle = TickStyle.None;
            trkRigVolume.AutoSize = false;
            trkRigVolume.Size = new Size(110, 28);
            trkRigVolume.SmallChange = 1;   // pas de 1 au clavier, au clic et à la molette (1.47)
            trkRigVolume.LargeChange = 1;
            VolumeWheel(trkRigVolume);
            trkRigVolume.Margin = new Padding(2, 2, 0, 0);
            trkRigVolume.ValueChanged += delegate { OnRigVolumeChanged(); };
            lblRigVolume = new Label();
            lblRigVolume.AutoSize = false;
            lblRigVolume.Size = new Size(44, 20);
            lblRigVolume.Margin = new Padding(0, 7, 2, 0);
            // Volume TX et Mute TX ne sont affichés que si le volume du poste est télécommandé.
            lblRigVolumeCaption = Lbl("Volume TX :", "TRX volume:");
            lblRigVolumeCaption.Visible = trkRigVolume.Visible = lblRigVolume.Visible = btnMuteRig.Visible = false;
            // « Volume TX sur PC » (1.45) : volume de l'écoute du poste sur le PC, affiché quand elle est cochée (clic droit
            // sur Mute TX), entre Volume WebSDR et Volume TX.
            trkMonVolume = new TrackBar();
            trkMonVolume.Minimum = 0;
            trkMonVolume.Maximum = 100;
            trkMonVolume.TickStyle = TickStyle.None;
            trkMonVolume.AutoSize = false;
            trkMonVolume.Size = new Size(110, 28);
            trkMonVolume.SmallChange = 1;   // pas de 1 au clavier, au clic et à la molette (1.47)
            trkMonVolume.LargeChange = 1;
            VolumeWheel(trkMonVolume);
            trkMonVolume.Margin = new Padding(2, 2, 0, 0);
            trkMonVolume.ValueChanged += delegate { OnMonVolumeChanged(); };
            lblMonVolume = new Label();
            lblMonVolume.AutoSize = false;
            lblMonVolume.Size = new Size(44, 20);
            lblMonVolume.Margin = new Padding(0, 7, 2, 0);
            lblMonVolumeCaption = Lbl("Volume TX sur PC :", "TRX volume on PC:");
            lblMonVolumeCaption.Visible = trkMonVolume.Visible = lblMonVolume.Visible = false;
            Tr(delegate { tips.SetToolTip(trkMonVolume, Lang.T("Volume du poste écouté sur le PC (n'agit ni sur REC, ni sur la diversité, ni sur les décodeurs)", "Volume of the rig heard on the PC (does not affect REC, diversity or the decoders)")); });
            // Volume d'ExpertSDR (mélangeur de Windows ou TCI), affiché quand ExpertSDR tourne.
            trkEsdrVolume = new TrackBar();
            trkEsdrVolume.Minimum = 0;
            trkEsdrVolume.Maximum = 100;
            trkEsdrVolume.TickStyle = TickStyle.None;
            trkEsdrVolume.AutoSize = false;
            trkEsdrVolume.Size = new Size(110, 28);
            trkEsdrVolume.SmallChange = 1;   // pas de 1 au clavier, au clic et à la molette (1.47)
            trkEsdrVolume.LargeChange = 1;
            VolumeWheel(trkEsdrVolume);
            trkEsdrVolume.Margin = new Padding(2, 2, 0, 0);
            trkEsdrVolume.ValueChanged += delegate { OnEsdrVolumeChanged(); };
            lblEsdrVolume = new Label();
            lblEsdrVolume.AutoSize = false;
            lblEsdrVolume.Size = new Size(44, 20);
            lblEsdrVolume.Margin = new Padding(0, 7, 2, 0);
            lblEsdrVolumeCaption = Lbl("Volume ExpertSDR :", "ExpertSDR volume:");
            lblEsdrVolumeCaption.Visible = trkEsdrVolume.Visible = lblEsdrVolume.Visible = false;
            Tr(delegate { RenameEsdrControls(); });   // ColibrinanoLink à la place d'ExpertSDR s'il tourne seul (1.59)
            // Volume de HDSDR (mélangeur de Windows), affiché quand HDSDR tourne.
            trkHdsdrVolume = new TrackBar();
            trkHdsdrVolume.Minimum = 0;
            trkHdsdrVolume.Maximum = 100;
            trkHdsdrVolume.TickStyle = TickStyle.None;
            trkHdsdrVolume.AutoSize = false;
            trkHdsdrVolume.Size = new Size(110, 28);
            trkHdsdrVolume.SmallChange = 1;   // pas de 1 au clavier, au clic et à la molette (1.47)
            trkHdsdrVolume.LargeChange = 1;
            VolumeWheel(trkHdsdrVolume);
            trkHdsdrVolume.Margin = new Padding(2, 2, 0, 0);
            trkHdsdrVolume.ValueChanged += delegate { OnHdsdrVolumeChanged(); };
            lblHdsdrVolume = new Label();
            lblHdsdrVolume.AutoSize = false;
            lblHdsdrVolume.Size = new Size(44, 20);
            lblHdsdrVolume.Margin = new Padding(0, 7, 2, 0);
            lblHdsdrVolumeCaption = Lbl("Volume HDSDR :", "HDSDR volume:");
            lblHdsdrVolumeCaption.Visible = trkHdsdrVolume.Visible = lblHdsdrVolume.Visible = false;
            CreateDiversityButton();
            CreateDiv2Combo();   // second WebSDR de la diversité (1.44), juste après le bouton
            CreateEqButton();    // égaliseur 10 bandes (1.54), après la diversité
            CreateTranslateButton();   // traduction de la parole reçue (1.62) ; depuis la 1.67 sur la ligne du WebSDR, après « Mode ? »
            rowUrl.Controls.Add(btnTr);
            rowUrl.Controls.SetChildIndex(btnTr, rowUrl.Controls.GetChildIndex(audio));   // avant la ligne du son
            rowUrl.SetFlowBreak(btnFindMode, false);
            rowUrl.SetFlowBreak(btnTr, true);
            // Ordre : ⇄, les quatre Mute, puis chaque volume (libellé, réglette, valeur), et REC.
            // Les volumes masqués ne prennent pas de place : REC suit toujours le dernier volume affiché.
            audioOrder = new Control[]
            {
                btnMuteSwap, btnMuteSdr, btnMuteRig, btnMuteEsdr, btnMuteHdsdr,
                lblVolumeCaption, trkVolume, lblVolume,
                lblMonVolumeCaption, trkMonVolume, lblMonVolume,
                lblRigVolumeCaption, trkRigVolume, lblRigVolume,
                lblEsdrVolumeCaption, trkEsdrVolume, lblEsdrVolume,
                lblHdsdrVolumeCaption, trkHdsdrVolume, lblHdsdrVolume,
                btnRec, btnReinit, chkDiversity, cbUrl2, btnEq,
            };
            audio.Controls.AddRange(audioOrder);

            web = new WebView2();
            web.Dock = DockStyle.Fill;
            // La page et, par-dessus, la fenêtre des modes numériques (cachée tant que le bouton des modes numériques est arrêté).
            Panel webHost = new Panel();
            webHost.Dock = DockStyle.Fill;
            webHost.Margin = web.Margin;
            webHost.Controls.Add(web);
            CreateDigiView(webHost);
            CreatePageButtons(webHost);

            table.Controls.Add(row1, 0, 0);
            table.Controls.Add(row2, 0, 1);
            table.Controls.Add(rowHamlib, 0, 2);
            table.Controls.Add(row3, 0, 3);
            table.Controls.Add(rowDisplay, 0, 4);
            table.Controls.Add(rowUrl, 0, 5);
            table.Controls.Add(webHost, 0, 6);
            ApplyPanelPosition();

            strip = new StatusStrip();
            status = new ToolStripStatusLabel();
            status.Spring = true;
            status.TextAlign = ContentAlignment.MiddleLeft;
            strip.Items.Add(status);
            // Clic droit sur la barre d'état : derniers messages, et types de messages à ne plus afficher.
            ContextMenuStrip history = new ContextMenuStrip();
            history.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e) { e.Cancel = false; FillStatusHistory(history); };
            history.Items.Add("-");
            strip.ContextMenuStrip = history;
            lblUpdate = new ToolStripStatusLabel();
            lblUpdate.Visible = false;
            // 1.80 : pavé vert à texte blanc, façon bouton (un simple lien passait inaperçu).
            lblUpdate.Font = new Font(Font, FontStyle.Bold);
            lblUpdate.BorderSides = ToolStripStatusLabelBorderSides.All;
            lblUpdate.BorderStyle = Border3DStyle.Raised;
            lblUpdate.Padding = new Padding(8, 0, 8, 0);
            // Dessiné ici : en mode clair, le dessin de la barre d'état ignore la couleur de fond (texte blanc sur gris clair).
            lblUpdate.Paint += delegate(object s, PaintEventArgs e)
            {
                Rectangle r = new Rectangle(Point.Empty, lblUpdate.Size);
                r.Inflate(0, -1);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(0, 150, 75))) e.Graphics.FillRectangle(b, r);
                ControlPaint.DrawBorder3D(e.Graphics, r, Border3DStyle.Raised);
                TextRenderer.DrawText(e.Graphics, lblUpdate.Text, lblUpdate.Font, r, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            };
            lblUpdate.MouseEnter += delegate { strip.Cursor = Cursors.Hand; };
            lblUpdate.MouseLeave += delegate { strip.Cursor = Cursors.Default; };
            // Clic : la fenêtre de mise à jour (mise à jour automatique ou page de téléchargement).
            lblUpdate.Click += delegate { if (updateVersion != null) ShowUpdateWindow(updateVersion, updateUrl, updateAsset); else OpenUpdatePage(); };
            Tr(delegate { if (updateVersion != null) lblUpdate.Text = Lang.F("⚠ Mise à jour V{0} disponible : cliquez pour la télécharger", "⚠ Update V{0} available: click to download it", updateVersion); });
            strip.Items.Add(lblUpdate);

            // Couleurs au clic droit des boutons à deux états (ajoutées après le menu propre au bouton, s'il en a un).
            AddColorMenu(btnConnect, Slot("ConnectOn", () => Lang.T("Couleur quand connecté", "Colour when connected")),
                Slot("ConnectOff", () => Lang.T("Couleur quand déconnecté", "Colour when disconnected")),
                Slot("ConnectWait", () => Lang.T("Couleur quand le poste ne répond pas encore", "Colour when the rig is not answering yet")));
            AddColorMenu(btnCable, Slot("CableOn", () => Lang.T("Couleur quand activé", "Colour when on")),
                Slot("CableOff", () => Lang.T("Couleur quand désactivé", "Colour when off")));
            AddColorMenu(btnReinit, Slot("ReinitOff", () => Lang.T("Couleur de « Réinit WebSDR » (Auto arrêté)", "Colour of \"Reset WebSDR\" (Auto off)")),
                Slot("ReinitAuto", () => Lang.T("Couleur de « Réinit Auto WebSDR » (Auto en marche)", "Colour of \"Auto Reset WebSDR\" (Auto on)")));
            AddColorMenu(btnScan, Slot("ScanOff", () => Lang.T("Couleur scan arrêté", "Colour when the scan is stopped")),
                Slot("ScanOn", () => Lang.T("Couleur scan en marche", "Colour while scanning")));
            AddColorMenu(btnPtt, Slot("PttRx", () => Lang.T("Couleur en réception", "Colour when receiving")),
                Slot("PttTx", () => Lang.T("Couleur en émission (PTT activé)", "Colour when transmitting (PTT on)")));
            AddColorMenu(btnVcom, Slot("VcomOff", () => Lang.T("Couleur partage arrêté", "Colour when sharing is off")),
                Slot("VcomOn", () => Lang.T("Couleur port COM virtuel en service (vert au départ)", "Colour when the virtual COM port is active (green at first)")));
            AddColorMenu(btnTci, Slot("TciOff", () => Lang.T("Couleur serveur TCI arrêté", "Colour when the TCI server is off")),
                Slot("TciOn", () => Lang.T("Couleur serveur TCI en service (vert au départ)", "Colour when the TCI server is running (green at first)")));
            AddColorMenu(btnTune, Slot("TuneOff", () => Lang.T("Couleur au repos", "Colour when idle")),
                Slot("TuneOn", () => Lang.T("Couleur pendant Tune (émission)", "Colour during Tune (transmitting)")));
            AddTuneCloseItem();   // ligne « Fermer » à la fin du menu de Tune, après les couleurs
            BuildVfoMenu();   // VFO A / B (1.49) au clic droit sur RADIO, avant les couleurs
            AddColorMenu(lblRig, Slot("RigBack", () => Lang.T("Couleur du fond", "Background colour")), Slot("RigText", () => Lang.T("Couleur du texte", "Text colour")));
            AddColorMenu(lblSdr, Slot("SdrBack", () => Lang.T("Couleur du fond", "Background colour")), Slot("SdrText", () => Lang.T("Couleur du texte", "Text colour")));
            foreach (Button b in modeButtons)
                AddColorMenu(b, Slot("ModeOn", () => Lang.T("Couleur du mode sélectionné", "Colour of the selected mode")),
                    Slot("ModeOff", () => Lang.T("Couleur des modes non sélectionnés", "Colour of the other modes")));
            InitWebOutMenu();   // 1.81 : carte son et renfort du WebSDR, avant les couleurs
            AddColorMenu(btnMuteSdr, Slot("MuteSdrCut", () => Lang.T("Couleur son coupé", "Colour when muted")), Slot("MuteSdrOn", () => Lang.T("Couleur son actif", "Colour when the sound is on")));
            // Clic droit sur Mute TX : écoute du poste sur le PC (carte son de REC), puis les couleurs.
            ContextMenuStrip rigMenu = new ContextMenuStrip();
            rigMenu.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e) { e.Cancel = false; FillRigMonitorMenu(rigMenu); };
            rigMenu.Items.Add("-");
            btnMuteRig.ContextMenuStrip = rigMenu;
            // Clic droit sur Volume TX (1.68) : les choix TCI de l'émetteur-récepteur, comme sur Mute TX.
            ContextMenuStrip rigVolMenu = new ContextMenuStrip();
            rigVolMenu.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e) { e.Cancel = false; rigVolMenu.Items.Clear(); AddRigTciItems(rigVolMenu); };
            rigVolMenu.Items.Add("-");
            lblRigVolumeCaption.ContextMenuStrip = trkRigVolume.ContextMenuStrip = lblRigVolume.ContextMenuStrip = rigVolMenu;
            InitRigTci();
            AddColorMenu(btnMuteRig, Slot("MuteRigCut", () => Lang.T("Couleur son coupé", "Colour when muted")), Slot("MuteRigOn", () => Lang.T("Couleur son actif", "Colour when the sound is on")));
            AddColorMenu(btnMuteEsdr, Slot("MuteEsdrCut", () => Lang.T("Couleur son coupé", "Colour when muted")), Slot("MuteEsdrOn", () => Lang.T("Couleur son actif", "Colour when the sound is on")));
            AddColorMenu(btnMuteHdsdr, Slot("MuteHdsdrCut", () => Lang.T("Couleur son coupé", "Colour when muted")), Slot("MuteHdsdrOn", () => Lang.T("Couleur son actif", "Colour when the sound is on")));

            InitShortcuts();   // 1.87 : tous les boutons existent
            InitVoice();
            InitOrders();

            Controls.Add(table);
            Controls.Add(strip);
        }

        // ---------------------------------------------------------------- Import / export des réglages

        // Première ligne des fichiers exportés (ignorée à la lecture : elle n'a pas de « = »).
        const string ExportHeader = "# SDRLink";
        // Redémarrage après un import (remplacé dans les tests).
        Action restartApp = Application.Restart;

        void ExportSettings()
        {
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Title = Lang.T("Exporter tous les réglages de SDRLink", "Export all SDRLink settings");
                d.Filter = Lang.T("Réglages SDRLink (*.ini)|*.ini", "SDRLink settings (*.ini)|*.ini");
                d.FileName = "SDRLink-reglages-" + DateTime.Now.ToString("yyyy-MM-dd") + ".ini";
                d.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (d.ShowDialog(this) == DialogResult.OK) ExportSettingsTo(d.FileName);
            }
        }

        // Réglages du moment (fenêtre comprise) enregistrés, puis recopiés tels quels dans le fichier choisi.
        bool ExportSettingsTo(string path)
        {
            try
            {
                SaveUiToSettings();
                SaveWindowBounds();
                settings.Save();
                string body = File.ReadAllText(Settings.FilePath, Encoding.UTF8);
                File.WriteAllText(path, ExportHeader + " V" + Program.Version + " : " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "\r\n" + body, new UTF8Encoding(false));
                Log.Write("Réglages exportés : " + path);
                ShowStatus(Lang.F("Réglages exportés dans « {0} »", "Settings exported to \"{0}\"", path));
                return true;
            }
            catch (Exception ex)
            {
                Log.Write("Export des réglages impossible : " + ex.Message);
                ShowStatus(Lang.T("Export des réglages impossible : ", "Cannot export the settings: ") + ex.Message);
                return false;
            }
        }

        void ImportSettings()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = Lang.T("Importer des réglages SDRLink", "Import SDRLink settings");
                d.Filter = Lang.T("Réglages SDRLink (*.ini)|*.ini", "SDRLink settings (*.ini)|*.ini");
                d.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (d.ShowDialog(this) == DialogResult.OK) ImportSettingsFrom(d.FileName, true);
            }
        }

        // Le fichier est vérifié puis mis de côté : il remplace les réglages au redémarrage (Settings.Load), ce qui évite
        // que la fermeture de SDRLink réenregistre les anciens réglages par-dessus.
        bool ImportSettingsFrom(string path, bool ask)
        {
            string text;
            try { text = File.ReadAllText(path, Encoding.UTF8); }
            catch (Exception ex)
            {
                ShowStatus(Lang.T("Import des réglages impossible : ", "Cannot import the settings: ") + ex.Message);
                return false;
            }
            if (!text.StartsWith(ExportHeader) && !text.StartsWith("Interface=") && !text.Contains("\nInterface="))
            {
                ShowStatus(Lang.T("Import : ce fichier ne contient pas de réglages SDRLink", "Import: this file does not contain SDRLink settings"));
                return false;
            }
            // Ce qu'il faut importer (cases), et si favoris, mémoires et scan importés remplacent les actuels ou s'y ajoutent.
            bool[] take = SettingsImport.Present(text);
            bool replace = true;
            if (ask)
            {
                using (ImportDialog d = new ImportDialog(path, take))
                {
                    if (d.ShowDialog(this) != DialogResult.OK) return false;
                    take = d.Take;
                    replace = d.Replace;
                }
            }
            return ImportSettingsFrom(path, text, take, replace);
        }

        // Réglages du moment enregistrés, puis mélangés avec les catégories choisies du fichier (SettingsImport.Merge).
        bool ImportSettingsFrom(string path, string text, bool[] take, bool replace)
        {
            List<string> report = new List<string>();
            try
            {
                SaveUiToSettings();
                SaveWindowBounds();
                settings.Save();
                text = SettingsImport.Merge(File.ReadAllText(Settings.FilePath, Encoding.UTF8), text, take, replace, report);
                File.WriteAllText(Settings.PendingImportPath, text, new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                ShowStatus(Lang.T("Import des réglages impossible : ", "Cannot import the settings: ") + ex.Message);
                return false;
            }
            Log.Write("Import des réglages : " + path + " (" + string.Join(", ", report.ToArray()) + ", pris en compte au redémarrage)");
            restartApp();
            return true;
        }

        // Réinitialisation (clic droit sur Import/Export) : choisie dans la fenêtre, confirmée, puis faite au redémarrage
        // (SettingsReset.ApplyPending), réglages du moment enregistrés d'abord pour qu'ils soient gardés en copie.
        void AskReset()
        {
            bool[] reset;
            using (ResetDialog d = new ResetDialog())
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                reset = d.Reset;
            }
            string what = SettingsReset.All(reset)
                ? Lang.T("Réinitialisation totale : tous les réglages, favoris, mémoires, scans et couleurs seront perdus.", "Full reset: all settings, favorites, memories, scans and colours will be lost.")
                : Lang.T("Les éléments cochés seront remis comme à la première installation.", "The checked items will be set back as at first installation.");
            if (MessageBox.Show(this, what + "\n\n" + Lang.T("SDRLink va redémarrer. Continuer ?", "SDRLink will restart. Continue?"),
                    Lang.T("Réinitialiser le programme", "Reset the program"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            ResetFor(reset);
        }

        bool ResetFor(bool[] reset)
        {
            try
            {
                SaveUiToSettings();
                SaveWindowBounds();
                settings.Save();
                SettingsReset.Request(reset);
            }
            catch (Exception ex)
            {
                ShowStatus(Lang.T("Réinitialisation impossible : ", "Cannot reset: ") + ex.Message);
                return false;
            }
            Log.Write("Réinitialisation demandée (faite au redémarrage)");
            restartApp();
            return true;
        }

        // ---------------------------------------------------------------- Couleurs des boutons (clic droit)

        // Couleur réglable : clé dans Settings.Colors et titre du sous-menu.
        class ColorSlot { public string Key; public Func<string> Title; }

        static ColorSlot Slot(string key, Func<string> title) { return new ColorSlot { Key = key, Title = title }; }

        readonly Dictionary<Control, ColorSlot[]> colorSlots = new Dictionary<Control, ColorSlot[]>();
        readonly HashSet<ContextMenuStrip> colorMenus = new HashSet<ContextMenuStrip>();
        readonly Dictionary<Button, string> plainColorKeys = new Dictionary<Button, string>();
        const string ColorItemTag = "couleurs";

        // Bouton ordinaire (un seul état) : couleur du thème, ou celle choisie au clic droit.
        Button Colorable(string key, Button b)
        {
            plainColorKeys[b] = key;
            AddColorMenu(b, Slot(key, () => Lang.T("Couleur du bouton", "Button colour")));
            return b;
        }

        // Ajoute les sous-menus de couleur au clic droit (menu existant conservé, sinon menu créé).
        // Un menu partagé entre plusieurs commandes ne montre que les couleurs de celle qui a été cliquée.
        void AddColorMenu(Control c, params ColorSlot[] slots)
        {
            colorSlots[c] = slots;
            ContextMenuStrip m = c.ContextMenuStrip;
            if (m == null)
            {
                m = new ContextMenuStrip();
                m.Items.Add(new ToolStripSeparator { Tag = ColorItemTag });   // sinon le menu vide ne s'ouvre pas
                c.ContextMenuStrip = m;
            }
            if (!colorMenus.Add(m)) return;
            m.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e)
            {
                FillColorItems(m);
                if (m.Items.Count > 0) e.Cancel = false;
            };
        }

        void FillColorItems(ContextMenuStrip m)
        {
            for (int i = m.Items.Count - 1; i >= 0; i--)
                if (ColorItemTag.Equals(m.Items[i].Tag)) m.Items.RemoveAt(i);
            ColorSlot[] slots;
            if (m.SourceControl == null || !colorSlots.TryGetValue(m.SourceControl, out slots)) return;
            if (m.Items.Count > 0) m.Items.Add(new ToolStripSeparator { Tag = ColorItemTag });
            foreach (ColorSlot slot in slots)
            {
                string key = slot.Key;
                ToolStripMenuItem it = BuildColorMenu(slot.Title(), ColorOf(key), ButtonColors, false, delegate(int rgb) { SetColor(key, rgb); });
                it.Tag = ColorItemTag;
                m.Items.Add(it);
            }
        }

        // Couleur choisie (RVB) ou -1 : couleur par défaut.
        int ColorOf(string key)
        {
            int v;
            return settings.Colors.TryGetValue(key, out v) ? v : -1;
        }

        void SetColor(string key, int rgb)
        {
            if (rgb < 0) settings.Colors.Remove(key);
            else settings.Colors[key] = rgb & 0xFFFFFF;
            Log.Write("Couleur " + key + " : " + (rgb < 0 ? "par défaut" : (rgb & 0xFFFFFF).ToString("X6")));
            settings.Save();
            if (key == "UrlLabel" || key == "UrlBack" || key == "UrlText") UpdateUrlLook();   // seule la ligne WebSDR change : immédiat
            else RefreshColors();
        }

        // Remet toutes les couleurs réglables (thème, état des boutons, couleurs choisies).
        void RefreshColors()
        {
            foreach (KeyValuePair<Button, string> p in plainColorKeys) PaintKeyed(p.Key, p.Value);
            UpdateConnectButton();
            UpdateCableButton();
            UpdateScanButton();
            UpdateReinitButton();
            UpdateFindModeButton();
            UpdateDiversityButton(true);
            UpdateNotchButton();
            UpdateEqButton();
            UpdateDnrButton();
            UpdateSstvButton();
            UpdatePttButton();
            UpdateMuteButtons();
            UpdateFreqColors();
            UpdateUrlLook();
            shownModeFamily = null;   // force la remise en couleur des boutons de mode
            UpdateDisplays();
        }

        // Liste déroulante qui reste ouverte jusqu'à un nouveau clic, avec anti-rebond (1.56, voir StickyDropDown ;
        // remplace la parade de la 1.41 : réouverture si fermée moins de 0,5 s après l'ouverture).
        void GuardDropDown(ComboBox cb) { StickyDropDown.Attach(cb); }

        // Notch auto : couleur de l'état (marche / arrêt), sinon l'ancienne couleur unique « Notch », sinon le thème.
        void UpdateNotchButton()
        {
            if (chkNotch == null) return;
            ConfigureRigNotch();
            int c = ColorOf(chkNotch.Checked ? "NotchOn" : "NotchOff");
            if (c < 0 && chkNotch.Checked) c = 0x00783C;   // en marche : vert par défaut, comme le DNR (1.48 : plus de case pour voir l'état)
            if (c < 0) c = ColorOf("Notch");
            if (c < 0) Theme.StyleButton(chkNotch);
            else PaintCustom(chkNotch, c);
        }

        // Bouton ordinaire : couleur choisie pour la clé, sinon celle du thème.
        void PaintKeyed(Button b, string key)
        {
            int c = ColorOf(key);
            if (c < 0) Theme.StyleButton(b);
            else PaintCustom(b, c);
        }

        // Fond choisi, texte noir ou blanc selon le fond, bordure qui fait contour (comme REC).
        static void PaintCustom(Button b, int rgb)
        {
            Color back = Opaque(rgb);
            b.FlatStyle = FlatStyle.Flat;
            b.UseVisualStyleBackColor = false;
            b.BackColor = back;
            b.ForeColor = Contrast(back);
            b.FlatAppearance.BorderColor = Outline(back);
        }

        static Color Opaque(int rgb) { return Color.FromArgb(255, Color.FromArgb(rgb)); }

        static bool IsLight(Color c) { return c.R * 299 + c.G * 587 + c.B * 114 > 160000; }

        static Color Contrast(Color back) { return IsLight(back) ? Color.Black : Color.White; }

        // RADIO et WEBSDR : fond et texte choisis, sinon ceux du thème ; en émission, RADIO passe en rouge
        // (rouge vif sur fond sombre, rouge foncé sur fond clair).
        void UpdateFreqColors()
        {
            int rb = ColorOf("RigBack"), sb = ColorOf("SdrBack");
            lblRig.BackColor = rb < 0 ? Theme.Back : Opaque(rb);
            lblSdr.BackColor = sb < 0 ? Theme.Back : Opaque(sb);
            lblRig.ForeColor = RigFore();
            int st = ColorOf("SdrText");
            lblSdr.ForeColor = st >= 0 ? Opaque(st) : IsLight(lblSdr.BackColor) ? Color.FromArgb(0, 120, 60) : Color.FromArgb(90, 225, 130);
        }

        Color RigFore()
        {
            bool light = IsLight(lblRig.BackColor);
            if (Transmitting) return light ? Color.FromArgb(200, 0, 0) : Color.FromArgb(255, 95, 95);
            int t = ColorOf("RigText");
            return t >= 0 ? Opaque(t) : light ? Color.FromArgb(0, 90, 160) : Color.FromArgb(110, 185, 255);
        }

        // ---------------------------------------------------------------- Fabrication des contrôles (textes bilingues)

        // 1.86 : pendant BuildUi, la traduction est seulement enregistrée ; LoadSettingsIntoUi (ApplyLanguage) les passe
        // toutes une fois, mise en page suspendue (avant : chaque texte posé deux fois au démarrage).
        bool buildingUi;

        void Tr(Action apply)
        {
            translators.Add(apply);
            if (!buildingUi) apply();
        }

        static FlowLayoutPanel Row()
        {
            FlowLayoutPanel p = new FlowLayoutPanel();
            p.AutoSize = true;
            p.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            p.Dock = DockStyle.Fill;
            p.WrapContents = true;
            p.Padding = new Padding(4, 2, 4, 2);
            return p;
        }

        static FlowLayoutPanel SubRow()
        {
            FlowLayoutPanel p = new FlowLayoutPanel();
            p.AutoSize = true;
            p.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            p.WrapContents = false;
            p.Margin = new Padding(0);
            return p;
        }

        Label Lbl(string fr, string en)
        {
            Label l = new Label();
            l.AutoSize = true;
            l.Margin = new Padding(8, 7, 2, 0);
            Tr(delegate { l.Text = Lang.T(fr, en); });
            return l;
        }

        // Liste dont les éléments ne dépendent pas de la langue.
        static ComboBox Combo(int width, params string[] items)
        {
            ComboBox c = new ComboBox();
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.Width = width;
            c.Margin = new Padding(2, 3, 2, 3);
            c.Items.AddRange(items);
            return c;
        }

        // Liste traduite : les éléments sont remplacés au changement de langue, la sélection est conservée.
        ComboBox Combo(int width, string[] fr, string[] en)
        {
            ComboBox c = Combo(width);
            Tr(delegate
            {
                int sel = c.SelectedIndex;
                c.Items.Clear();
                for (int i = 0; i < fr.Length; i++) c.Items.Add(Lang.T(fr[i], en[i]));
                if (sel >= 0) c.SelectedIndex = sel;
            });
            return c;
        }

        CheckBox Check(string fr, string en)
        {
            CheckBox c = new CheckBox();
            c.AutoSize = true;
            c.Margin = new Padding(8, 6, 2, 0);
            Tr(delegate { c.Text = Lang.T(fr, en); });
            return c;
        }

        // Molette sur un curseur de volume : 1 % par cran (1.47). Sans cela, la molette d'un TrackBar avance du nombre de lignes
        // réglé dans Windows (3, 6…) quel que soit SmallChange. Les petits pas des pavés tactiles sont cumulés.
        static void VolumeWheel(TrackBar t)
        {
            int acc = 0;
            t.MouseWheel += delegate(object s, MouseEventArgs e)
            {
                HandledMouseEventArgs h = e as HandledMouseEventArgs;
                if (h != null) h.Handled = true;   // TrackBar.OnMouseWheel ne bouge plus le curseur lui-même
                acc += e.Delta;
                int steps = acc / 120;
                if (steps == 0) return;
                acc -= steps * 120;
                t.Value = Math.Max(t.Minimum, Math.Min(t.Maximum, t.Value + steps));
            };
        }

        Button Btn(string fr, string en, EventHandler click)
        {
            Button b = new Button();
            b.AutoSize = true;
            b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            b.MinimumSize = new Size(30, 25);
            b.Click += click;
            Tr(delegate { b.Text = Lang.T(fr, en); });
            return b;
        }

        // Couleurs fixées par UpdateDisplays/ApplyTheme selon le thème et l'émission.
        static Label FreqLabel()
        {
            Label l = new Label();
            l.AutoSize = false;
            l.Font = new Font("Consolas", 13f, FontStyle.Bold);
            l.Margin = new Padding(8, 8, 0, 0);
            l.Tag = Theme.Custom;
            return l;
        }

        // Thème clair/sombre de toute la fenêtre ; les éléments colorés de SDRLink prennent leurs teintes adaptées.
        // Palette : couleur de fond du thème en cours (sombre ou clair), choisie dans une petite fenêtre sous le bouton.
        void ShowPalette()
        {
            PalettePopup p = new PalettePopup(Theme.Dark ? Theme.DarkBase : Theme.LightBase);
            // Centrée sous le bouton : une moitié de la palette de chaque côté, sans sortir de l'écran.
            Point below = btnPalette.PointToScreen(new Point(btnPalette.Width / 2 - p.Width / 2, btnPalette.Height + 2));
            Rectangle wa = Screen.FromControl(btnPalette).WorkingArea;
            below.X = Math.Max(wa.Left, Math.Min(below.X, wa.Right - p.Width));
            if (below.Y + p.Height > wa.Bottom) below.Y = Math.Max(wa.Top, btnPalette.PointToScreen(Point.Empty).Y - p.Height - 2);
            p.Location = below;
            p.FormClosed += delegate
            {
                if (!p.Picked) return;
                if (Theme.Dark) { Theme.DarkBase = p.Chosen; settings.DarkBase = Theme.ToHex(p.Chosen); }
                else { Theme.LightBase = p.Chosen; settings.LightBase = Theme.ToHex(p.Chosen); }
                ApplyTheme();
            };
            p.Show(this);
        }

        void SetLook(int look)
        {
            settings.Look = look;
            Looks.Set(look);
            settings.Save();
        }

        void ApplyTheme()
        {
            Looks.Current = settings.Look;
            Theme.Dark = chkDark.Checked;
            settings.DarkMode = Theme.Dark;
            Theme.DarkBase = Theme.FromHex(settings.DarkBase);
            Theme.LightBase = Theme.FromHex(settings.LightBase);
            SuspendLayout();
            Theme.Apply(this);
            // Couleurs choisies au clic droit : reposées après le thème.
            foreach (KeyValuePair<Button, string> p in plainColorKeys) PaintKeyed(p.Key, p.Value);
            UpdateConnectButton();
            UpdateCableButton();
            UpdateFreqColors();
            UpdateUrlLook();
            shownModeFamily = null;     // force la remise en couleur des boutons de mode
            ResumeLayout();
            btnPalette.Invalidate();
            UpdatePttButton();
            UpdateMuteButtons();
            UpdateDisplays();
            StyleUpdateLabel();
            UpdateScanButton();
            UpdateReinitButton();
            UpdateFindModeButton();
            UpdateDiversityButton(true);
            UpdateNotchButton();
            UpdateDnrButton();
            UpdateSstvButton();
            // 1.79 : touches à état oubliées ici, qui restaient à la couleur du thème (serveur TCI gris alors qu'il tourne).
            UpdateTciButton();
            UpdateShareButton();
            UpdateEqButton();
            UpdateTranslateButton();
            UpdateFreeDvButton();
            UpdateTuneButton();
            if (btnRec != null) UpdateRecButton();
        }

        // Largeur fixe des fréquences, calculée sur une fréquence HF avec le mode le plus long : les boutons à droite
        // ne bougent plus quand le mode change (USB, AM...). Une fréquence plus longue (VHF, GHz) élargit la zone une fois.
        void SizeFreqLabels()
        {
            FitWidth(lblRig, RigCaption() + " 14.074.000 RTTY-R", true);
            FitWidth(lblSdr, "WEBSDR 14.074.000 USB", true);
        }

        static void FitWidth(Label l, string text, bool reset)
        {
            Size s = TextRenderer.MeasureText(text, l.Font);
            int w = s.Width + 6;
            if (reset || w > l.Width) l.Size = new Size(w, s.Height + 2);
        }

        // Applique la langue choisie à tous les textes ; "loading" évite que les listes rechargées déclenchent des actions.
        void ApplyLanguage()
        {
            bool wasLoading = loading;
            loading = true;
            foreach (Action a in translators) a();
            loading = wasLoading;
            UpdateConnectButton();
            SizeFreqLabels();
            if (cbFavList.Items.Count > 0) FillFavListCombo();
            UpdateCableButton();
            UpdateScanButton();
            UpdateReinitButton();
            UpdateFindModeButton();
            UpdateDiversityButton(true);
            UpdateNotchButton();
            UpdateDnrButton();
            UpdateSstvButton();
            if (worker == null) ShowStatus(Lang.T("Déconnecté", "Disconnected"));
            UpdateDisplays();
            // Les textes ont changé de longueur : on recalcule la hauteur de l'affichage mini.
            if (viewShown != 0) KeepRowWhole();
            if (viewShown == 2) FitMiniHeight();
        }

        void UpdateConnectButton()
        {
            // Trois états : pas de liaison, liaison lancée mais poste muet (« Connexion... », clic = arrêter), poste qui répond.
            btnConnect.Text = worker == null ? Lang.T("Connecter", "Connect") : rigOnline ? Lang.T("Déconnecter", "Disconnect") : Lang.T("Connexion...", "Connecting...");
            if (worker != null && !rigOnline && ColorOf("ConnectWait") < 0) PaintCustom(btnConnect, ConnectWaitDefault);
            else PaintKeyed(btnConnect, worker == null ? "ConnectOff" : rigOnline ? "ConnectOn" : "ConnectWait");
        }

        // Numéro d'interface (settings.Interface : 0 COM, 1 OmniRig, 2 TCI, 3 HRD, 4 Hamlib, 5 wfview) de la ligne choisie ;
        // la ligne « HamRadioLink » (place 4) compte comme HRD.
        int IfaceSel { get { int i = cbInterface.SelectedIndex; return i <= 3 ? i : i == 4 ? 3 : i - 1; } }

        void UpdateInterfacePanels()
        {
            int i = IfaceSel;
            // Hamlib avec rigctld lancé par SDRLink : il faut aussi le poste, le port COM et la vitesse.
            pnlModel.Visible = pnlCom.Visible = i == 0 || (i == 4 && chkHamlibLaunch.Checked);
            pnlOmni.Visible = i == 1;
            pnlNet.Visible = i >= 2;
            pnlHrdTx.Visible = i == 3;
            pnlHamlib.Visible = i == 4;
            rowHamlib.Visible = i == 4 && !TopRowsHidden && !PageOnlyShown;
            if (i != lastInterfaceShown && i >= 2)
            {
                if (lastInterfaceShown >= 2) StoreNetSettings(lastInterfaceShown);
                txtHost.Text = i == 2 ? settings.TciHost : i == 3 ? settings.HrdHost : i == 5 ? settings.WfviewHost : settings.HamlibHost;
                numNetPort.Value = i == 2 ? settings.TciPort : i == 3 ? settings.HrdPort : i == 5 ? settings.WfviewPort : settings.HamlibPort;
            }
            lastInterfaceShown = i;
        }

        int lastInterfaceShown = -1;

        // Hôte et port affichés : ceux de l'interface réseau choisie (TCI, HRD ou Hamlib).
        void StoreNetSettings(int i)
        {
            if (i == 2) { settings.TciHost = txtHost.Text.Trim(); settings.TciPort = (int)numNetPort.Value; }
            if (i == 3) { settings.HrdHost = txtHost.Text.Trim(); settings.HrdPort = (int)numNetPort.Value; }
            if (i == 4) { settings.HamlibHost = txtHost.Text.Trim(); settings.HamlibPort = (int)numNetPort.Value; }
            if (i == 5) { settings.WfviewHost = txtHost.Text.Trim(); settings.WfviewPort = (int)numNetPort.Value; }
        }

        void BrowseRigctld()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = Lang.T("Emplacement de rigctld.exe (Hamlib)", "Location of rigctld.exe (Hamlib)");
                d.Filter = "rigctld (rigctld*.exe)|rigctld*.exe|" + Lang.T("Programmes (*.exe)|*.exe", "Programs (*.exe)|*.exe");
                if (txtRigctld.Text != "" && File.Exists(txtRigctld.Text)) d.InitialDirectory = Path.GetDirectoryName(txtRigctld.Text);
                if (d.ShowDialog(this) == DialogResult.OK) txtRigctld.Text = d.FileName;
            }
        }

        void OpenHamlibDownload()
        {
            try { System.Diagnostics.Process.Start("https://github.com/Hamlib/Hamlib/releases/latest"); } catch { }
        }

        void FillModels()
        {
            cbModel.Items.Clear();
            foreach (RigModel m in RigCatalog.ForBrand((string)cbBrand.SelectedItem)) cbModel.Items.Add(m);
            if (cbModel.Items.Count > 0) cbModel.SelectedIndex = 0;
        }

        void ApplyModelDefaults()
        {
            RigModel m = cbModel.SelectedItem as RigModel;
            if (m == null || loading) return;
            cbBaud.Text = m.Baud.ToString(CultureInfo.InvariantCulture);
            cbStop.SelectedItem = m.StopBits.ToString(CultureInfo.InvariantCulture);
            txtCiv.Text = m.Protocol == RigProtocol.Icom ? m.CivAddress.ToString("X2") : "";
            int hamlibId;
            if (HamlibRig.ModelIds.TryGetValue(m.Name, out hamlibId)) numHamlibModel.Value = hamlibId;
            txtCiv.Enabled = m.Protocol == RigProtocol.Icom;
        }

        void RefreshPorts()
        {
            string current = cbPort.Text;
            cbPort.Items.Clear();
            string[] ports = SerialPort.GetPortNames();
            Array.Sort(ports, delegate(string a, string b) { return PortNumber(a).CompareTo(PortNumber(b)); });
            foreach (string p in ports) if (p.StartsWith("COM")) cbPort.Items.Add(p);
            cbPort.Text = current;
        }

        static int PortNumber(string p)
        {
            int n;
            return int.TryParse(p.Replace("COM", ""), out n) ? n : 9999;
        }

        static List<Control> SuspendAllLayouts(Control root)
        {
            List<Control> l = new List<Control>();
            Stack<Control> st = new Stack<Control>();
            st.Push(root);
            while (st.Count > 0)
            {
                Control c = st.Pop();
                if (c.Controls.Count == 0) continue;   // seuls les conteneurs placent des contrôles
                c.SuspendLayout();
                l.Add(c);
                foreach (Control k in c.Controls) st.Push(k);
            }
            return l;
        }

        // Ordre inverse : les panneaux intérieurs d'abord, la fenêtre en dernier (une seule mise en page complète).
        static void ResumeAllLayouts(List<Control> l)
        {
            for (int i = l.Count - 1; i >= 1; i--) l[i].ResumeLayout(false);
            if (l.Count > 0) l[0].ResumeLayout(true);
            foreach (Control c in l) c.PerformLayout();
        }

        void LoadSettingsIntoUi()
        {
            loading = true;
            cbLang.SelectedIndex = Math.Max(0, Array.IndexOf(Lang.Codes, Lang.Code));
            chkHamlibLaunch.Checked = settings.HamlibLaunch;
            int iface = Math.Max(0, Math.Min(5, settings.Interface));
            cbInterface.SelectedIndex = iface < 3 ? iface : iface == 3 ? (settings.HamRadioLink ? 4 : 3) : iface + 1;
            cbBrand.SelectedItem = settings.Brand;
            if (cbBrand.SelectedIndex < 0) cbBrand.SelectedIndex = 0;
            FillModels();
            foreach (object o in cbModel.Items) if (o.ToString() == settings.Model) cbModel.SelectedItem = o;
            RefreshPorts();
            cbPort.Text = settings.Port;
            cbBaud.Text = settings.Baud.ToString(CultureInfo.InvariantCulture);
            cbStop.SelectedItem = settings.StopBits == 2 ? "2" : "1";
            txtCiv.Text = settings.Civ;
            RigModel model = cbModel.SelectedItem as RigModel;
            txtCiv.Enabled = model != null && model.Protocol == RigProtocol.Icom;
            chkRts.Checked = settings.Rts;
            chkDtr.Checked = settings.Dtr;
            cbOmni.SelectedIndex = settings.OmniRigNumber == 2 ? 1 : 0;
            int hamlibDefault;
            if (!HamlibRig.ModelIds.TryGetValue(settings.Model, out hamlibDefault)) hamlibDefault = 1;
            numHamlibModel.Value = Math.Max(1, Math.Min(99999, settings.HamlibModel > 0 ? settings.HamlibModel : hamlibDefault));
            txtRigctld.Text = Rigctld.FindExe(settings.RigctldPath) ?? settings.RigctldPath;
            lastInterfaceShown = -1;
            chkAuto.Checked = settings.AutoConnect;
            cbHrdTx.SelectedIndex = Math.Max(0, Math.Min(cbHrdTx.Items.Count - 1, settings.HrdTxDetect));
            foreach (string f in settings.FreqHistory) cbFreq.Items.Add(f);
            int stepIndex = Array.IndexOf(Steps, settings.TuneStepHz);
            cbStep.SelectedIndex = stepIndex >= 0 ? stepIndex : 0;
            chkReduced.Checked = settings.ViewMode == 1;
            chkMini.Checked = settings.ViewMode == 2;
            chkTop.Checked = settings.TopMost;
            chkDark.Checked = settings.DarkMode;
            chkUpdates.Checked = settings.CheckUpdates;
            UpdateCallsignButton();
            sdrVolume = settings.DefaultVolume;
            trkVolume.Value = settings.DefaultVolume;
            trkMonVolume.Value = settings.RigMonitorVolume;
            lblMonVolume.Text = trkMonVolume.Value + " %";
            chkMute.Checked = settings.MuteOnTx;
            chkNotch.Checked = settings.AutoNotch;
            numUnmute.Value = Math.Max(0, Math.Min(10000, settings.UnmuteDelayMs));
            cbDirection.SelectedIndex = Math.Max(0, Math.Min(3, settings.Direction));
            chkMode.Checked = settings.SyncMode;
            numOffset.Value = settings.OffsetHz;
            FillFavListCombo();
            RefillUrlCombo();
            // 1.66 : lancé sur une page vide « about:blank » : on passe directement sur le WebSDR de Wessex.
            if (string.Equals((settings.LastUrl ?? "").Trim(), "about:blank", StringComparison.OrdinalIgnoreCase))
            {
                Log.Write("Dernière page « about:blank » : WebSDR de Wessex à la place");
                settings.LastUrl = Settings.WessexUrl;
            }
            cbUrl.Text = settings.LastUrl;
            ApplyUrlMask();
            UpdateDiv2Combo();
            PlacePageButtons();
            UpdateInterfacePanels();
            loading = false;
            ApplyLanguage();
            ApplyTheme();
            UpdateRigVolumeControls();
            if (settings.FontScale != 100) ApplyFontScale(settings.FontScale);
        }

        void SaveUiToSettings()
        {
            settings.Interface = IfaceSel;
            settings.HamRadioLink = cbInterface.SelectedIndex == 4;
            settings.Brand = (string)cbBrand.SelectedItem;
            settings.Model = cbModel.SelectedItem != null ? cbModel.SelectedItem.ToString() : "";
            settings.Port = cbPort.Text.Trim();
            int baud;
            if (int.TryParse(cbBaud.Text, out baud)) settings.Baud = baud;
            settings.StopBits = (string)cbStop.SelectedItem == "2" ? 2 : 1;
            settings.Civ = txtCiv.Text.Trim();
            settings.Rts = chkRts.Checked;
            settings.Dtr = chkDtr.Checked;
            settings.OmniRigNumber = cbOmni.SelectedIndex + 1;
            StoreNetSettings(settings.Interface);
            settings.HamlibLaunch = chkHamlibLaunch.Checked;
            settings.RigctldPath = txtRigctld.Text.Trim();
            settings.HamlibModel = (int)numHamlibModel.Value;
            settings.AutoConnect = chkAuto.Checked;
            settings.HrdTxDetect = cbHrdTx.SelectedIndex;
            settings.Language = Lang.Code;
            settings.TuneStepHz = Steps[Math.Max(0, cbStep.SelectedIndex)];
            settings.FreqHistory.Clear();
            foreach (object o in cbFreq.Items) settings.FreqHistory.Add(o.ToString());
            settings.ViewMode = WantedView;
            settings.TopMost = chkTop.Checked;
            settings.CheckUpdates = chkUpdates.Checked;
            settings.MuteOnTx = chkMute.Checked;
            settings.UnmuteDelayMs = (int)numUnmute.Value;
            settings.Direction = cbDirection.SelectedIndex;
            settings.SyncMode = chkMode.Checked;
            settings.OffsetHz = (long)numOffset.Value;
            if (web.Source != null) settings.LastUrl = web.Source.ToString();
        }

        // ---------------------------------------------------------------- Poste

        void Connect()
        {
            SaveUiToSettings();
            Func<IRig> factory;
            switch (settings.Interface)
            {
                case 0:
                {
                    RigModel model = cbModel.SelectedItem as RigModel;
                    if (model == null) { Notice(Lang.T("Choisissez un modèle de poste.", "Please choose a rig model."), MessageBoxIcon.Warning, null); return; }
                    SerialSettings ss = new SerialSettings();
                    ss.Port = settings.Port;
                    ss.Baud = settings.Baud;
                    ss.StopBits = settings.StopBits;
                    ss.Rts = settings.Rts;
                    ss.Dtr = settings.Dtr;
                    byte civ = model.CivAddress;
                    if (model.Protocol == RigProtocol.Icom &&
                        !byte.TryParse(settings.Civ.Replace("0x", ""), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out civ))
                    {
                        Notice(Lang.T("Adresse CI-V invalide (ex. 70 pour l'IC-7000).", "Invalid CI-V address (e.g. 70 for the IC-7000)."), MessageBoxIcon.Warning, null);
                        return;
                    }
                    factory = delegate
                    {
                        switch (model.Protocol)
                        {
                            case RigProtocol.Yaesu: return new YaesuRig(ss, model.FreqDigits) { ModelName = model.Name, PreampChoices = Preamps.ForModel(model), PowerChoices = Powers.ForModel(model) };
                            case RigProtocol.Yaesu817: return new Ft817Rig(ss, model.Name);
                            case RigProtocol.YaesuOld: return new YaesuOldRig(ss, model.Name);
                            case RigProtocol.YaesuLegacy: return new YaesuLegacyRig(ss, model.Name);
                            case RigProtocol.Yaesu767: return new Ft767Rig(ss);
                            case RigProtocol.YaesuWriteOnly: return new YaesuWriteOnlyRig(ss, model.Name);
                            case RigProtocol.Icom: return new IcomRig(ss, civ, model.ShortFreq ? 4 : 5) { ModelName = model.Name, PreampChoices = Preamps.ForModel(model), PowerChoices = Powers.ForModel(model) };
                            // Gain BF Elecraft : 000-250, sauf K4 : 000-060 (Hamlib).
                            case RigProtocol.Elecraft: return new KenwoodRig(ss, true) { ModelName = model.Name, AfMax = model.Name == "K4" ? 60 : 250, PreampChoices = Preamps.ForModel(model), PowerChoices = Powers.ForModel(model) };
                            default: return new KenwoodRig(ss, false) { ModelName = model.Name, NoTx = model.NoTx, PreampChoices = Preamps.ForModel(model), PowerChoices = Powers.ForModel(model) };
                        }
                    };
                    break;
                }
                case 1:
                {
                    int n = settings.OmniRigNumber;
                    factory = delegate { return new OmniRigRig(n); };
                    break;
                }
                case 2:
                {
                    string h = settings.TciHost; int p = settings.TciPort;
                    factory = delegate { return new TciRig(h, p); };
                    break;
                }
                case 4:
                    if (!PrepareHamlib(out factory)) return;
                    break;
                case 5:
                {
                    // 1.61 : wfview (rigctld intégré, Mute et Volume par le mélangeur de Windows).
                    string h = settings.WfviewHost; int p = settings.WfviewPort;
                    factory = delegate { return new WfviewRig(h, p); };
                    break;
                }
                default:
                {
                    string h = settings.HrdHost; int p = settings.HrdPort;
                    HrdRig.TxDetect detect = (HrdRig.TxDetect)settings.HrdTxDetect;
                    bool hrl = settings.HamRadioLink;
                    factory = delegate { return new HrdRig(h, p, detect) { HamRadioLink = hrl }; };
                    break;
                }
            }

            // VFO commandé (1.49) et mode du VFO B par MD1 sur les Yaesu à deux récepteurs.
            {
                Func<IRig> make = factory;
                int vfo = VfoForConnect();
                bool sub = settings.Interface == 0 && HasSubMode(cbModel.SelectedItem as RigModel);
                factory = delegate
                {
                    IRig r = make();
                    r.Vfo = vfo;
                    YaesuRig y = r as YaesuRig;
                    if (y != null) y.SubMode = sub;
                    return r;
                };
            }
            lastRigF = 0; lastRigFam = null; rigF = 0; rigM = null;
            // HRD tourne sur le même PC : on peut l'interroger plus souvent pour réagir plus vite au PTT.
            worker = new RigWorker(factory, settings.Interface == 3 ? 100 : 200);
            worker.StateReceived += delegate(long f, string m) { BeginInvokeSafe(delegate { OnRigState(f, m); }); };
            worker.StatusChanged += delegate(string msg, bool online) { BeginInvokeSafe(delegate { OnRigStatus(msg, online); }); };
            worker.TxChanged += delegate(int tx) { BeginInvokeSafe(delegate { OnRigTx(tx); }); };
            worker.AfGainChanged += delegate(int a) { BeginInvokeSafe(delegate { OnRigAfGain(a); }); };
            worker.PreampsKnown += delegate(PreampSet ps) { BeginInvokeSafe(delegate { rigPreamps = ps; }); };
            rigPreamps = null;
            worker.PowerKnown += delegate(PowerRange pr) { BeginInvokeSafe(delegate { rigPower = pr; }); };
            rigPower = null;
            worker.PollTx = true;   // 1.56 : toujours (avant : seulement avec « Couper le son du WebSDR en émission »)
            worker.AfTciPort = settings.RigAfTci ? settings.RigAfTciPort : 0;   // Mute TX / Volume TX par TCI (1.56)
            // Port COM virtuel (1.49) : seulement en CAT direct.
            worker.ShareCom = settings.Interface == 0 ? settings.ShareCom : "";
            worker.ShareBaud = settings.Baud;
            worker.ShareStatus += delegate(string msg) { BeginInvokeSafe(delegate { ShowStatus(msg); }); };
            worker.ShareChanged += delegate(bool on) { BeginInvokeSafe(delegate { UpdateShareButton(); }); };
            rigAfSupported = -1;
            rigMuted = false;
            srcWait[1] = true;   // Mute TX remis comme il était dès que le volume du poste est connu (1.90)
            // MONI éteint par SDRLink et pas encore rallumé (arrêt brutal) : il sera rallumé si l'option ne le veut plus éteint (1.74).
            worker.MoniSaved = settings.MoniRestore;
            moniWorker = null;
            worker.MoniSavedChanged += delegate(bool v) { BeginInvokeSafe(delegate { if (settings.MoniRestore != v) { settings.MoniRestore = v; settings.Save(); } }); };
            worker.Start();
            UpdateRigVolumeControls();
            pttActive = false;
            UpdatePttButton();
            UpdateConnectButton();
            StartLinkCheck();
            SetConfigEnabled(false);
        }

        // Hamlib : lance rigctld si demandé (poste, port COM, vitesse de la ligne de réglages), puis s'y connecte.
        bool PrepareHamlib(out Func<IRig> factory)
        {
            factory = null;
            string host = settings.HamlibHost;
            int port = settings.HamlibPort;
            if (settings.HamlibLaunch)
            {
                string exe = Rigctld.FindExe(settings.RigctldPath);
                if (exe == null)
                {
                    Notice(Lang.T("rigctld.exe (Hamlib) est introuvable. Indiquez son emplacement avec le bouton « … », " +
                            "ou installez Hamlib (gratuit).\n\nOuvrir la page de téléchargement de Hamlib ?",
                            "rigctld.exe (Hamlib) was not found. Set its location with the \"…\" button, " +
                            "or install Hamlib (free).\n\nOpen the Hamlib download page?"),
                            MessageBoxIcon.Question, OpenHamlibDownload);
                    return false;
                }
                txtRigctld.Text = settings.RigctldPath = exe;
                if (settings.Port == "")
                {
                    Notice(Lang.T("Choisissez le port COM du poste.", "Please choose the rig's COM port."), MessageBoxIcon.Warning, null);
                    return false;
                }
                // Options série : celles de la ligne de réglages (RTS/DTR seulement s'ils sont cochés).
                List<string> conf = new List<string>();
                conf.Add("stop_bits=" + settings.StopBits);
                if (settings.Rts) conf.Add("rts_state=ON");
                if (settings.Dtr) conf.Add("dtr_state=ON");
                string args = string.Format(CultureInfo.InvariantCulture, "-m {0} -r {1} -s {2} -T 127.0.0.1 -t {3} -C {4}",
                    settings.HamlibModel, settings.Port, settings.Baud, port, string.Join(",", conf.ToArray()));
                RigModel model = cbModel.SelectedItem as RigModel;
                byte civ;
                if (model != null && model.Protocol == RigProtocol.Icom &&
                    byte.TryParse(settings.Civ.Replace("0x", ""), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out civ))
                    args += " -c 0x" + civ.ToString("X2");
                try { Rigctld.Start(exe, args); }
                catch (Exception ex)
                {
                    Notice(Lang.T("Impossible de lancer rigctld : ", "Cannot start rigctld: ") + ex.Message, MessageBoxIcon.Error, null);
                    return false;
                }
                host = "127.0.0.1";
            }
            factory = delegate { return new HamlibRig(host, port); };
            return true;
        }

        void Disconnect()
        {
            startupConnect = false;
            if (worker == null) return;
            StopTune(null);
            // Diversité sur le poste : arrêtée d'abord (son du poste rendu tant que la liaison existe).
            if (diversity != null && divSource == 1) StopDiversity(Lang.T("Diversité arrêtée : poste déconnecté", "Diversity off: rig disconnected"));
            RigWorker w = worker;
            // Son du poste coupé par SDRLink : on le rétablit avant de lâcher la liaison.
            if (rigMuted || monRigSilenced || scanRigSilenced) w.SetAfGain(trkRigVolume.Value);
            monRigSilenced = scanRigSilenced = false;
            StopLinkCheck();
            worker = null;
            w.Stop();
            if (settings.MoniRestore != w.MoniSaved) { settings.MoniRestore = w.MoniSaved; settings.Save(); }   // MONI rallumé (ou pas) à l'arrêt de la liaison (1.74)
            rigPreamps = null;
            rigPower = null;
            Rigctld.Stop();
            rigMuted = txMuted[1] = false;
            rigAfSupported = -1;
            UpdateRigVolumeControls();
            rigOnline = false;
            rigF = 0;
            rigTx = false;
            rigTxReported = -1;
            pttActive = false;
            ApplyMute();
            UpdatePttButton();
            UpdateConnectButton();
            ShowStatus(Lang.T("Déconnecté", "Disconnected"));
            SetConfigEnabled(true);
            UpdateDisplays();
        }

        // Pendant la connexion, seuls les champs sont verrouillés : les libellés restent lisibles (surtout en mode sombre).
        void SetConfigEnabled(bool on)
        {
            cbInterface.Enabled = on;
            foreach (FlowLayoutPanel p in new[] { pnlModel, pnlCom, pnlOmni, pnlNet })
                foreach (Control c in p.Controls)
                    if (!(c is Label) && c != btnVcom) c.Enabled = on;   // port COM virtuel : réglable connecté (reconnexion)
        }

        void BeginInvokeSafe(Action a)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(a); } catch (InvalidOperationException) { }
        }

        void OnRigStatus(string msg, bool online)
        {
            if (worker == null) return;
            rigOnline = online;
            lastRigMsg = msg;
            ShowStatus(msg);
            UpdateConnectButton();
            UpdateDisplays();
        }

        // Cocher une case passe à cet affichage (l'autre case se décoche) ; décocher la case en place ramène toujours
        // à l'affichage normal, les deux cases décochées.
        bool viewSwitching;

        void OnViewBox(CheckBox box, CheckBox other, int view)
        {
            if (loading || viewSwitching) return;
            viewSwitching = true;
            if (box.Checked) other.Checked = false;
            else chkReduced.Checked = chkMini.Checked = false;
            viewSwitching = false;
            ApplyView();
            ApplyPageOnly();
        }

        // Affichage demandé par les cases (Visible n'est pas fiable avant l'affichage de la fenêtre).
        int WantedView { get { return chkMini != null && chkMini.Checked ? 2 : chkReduced != null && chkReduced.Checked ? 1 : 0; } }
        bool TopRowsHidden { get { return WantedView != 0; } }

        // Passe à l'affichage demandé. Normal : tout. Réduit : à partir de la ligne Synchro, page du WebSDR comprise
        // (la fenêtre perd la hauteur des lignes masquées). Mini : de Synchro à la ligne du volume, page masquée (le WebSDR
        // continue de jouer et de suivre le poste). Chaque affichage retrouve la taille qu'il avait en le quittant.
        // 1.88 : fenêtre réduite dans la barre des tâches = page cachée au moteur web, comme en vue mini : il ne la dessine
        // plus (moitié moins de calcul mesurée), le WebSDR continue de jouer et de suivre le poste.
        bool pageAsleep;
        void PageSleep()
        {
            bool sleep = WindowState == FormWindowState.Minimized;
            if (sleep == pageAsleep || web == null) return;
            pageAsleep = sleep;
            if (sleep) web.Visible = false;
            else web.Visible = viewShown != 2;
            Log.Write(sleep ? "Fenêtre réduite : page WebSDR cachée au moteur web (plus de dessin, le son continue)"
                            : "Fenêtre rétablie : page WebSDR de nouveau dessinée");
        }

        void ApplyView()
        {
            int want = WantedView;
            if (want == viewShown || pttView) return;
            // Fenêtre réduite dans la barre des tâches : Windows ignore le redimensionnement, on attend sa réapparition.
            if (WindowState == FormWindowState.Minimized) { compactPending = true; return; }
            compactPending = false;
            if (viewShown == 0)
            {
                // Plein écran : retenu pour y revenir en repassant en affichage normal (au démarrage dans un autre
                // affichage, il vient des réglages enregistrés).
                if (WindowState == FormWindowState.Maximized)
                {
                    wasMaximized = true;
                    WindowState = FormWindowState.Normal;
                }
                normalSize = Size;
                // Hauteur des lignes masquées (Interface, paramètres, Hamlib), où que soit le panneau de commande.
                topRowsHeight = rowSync.Top - rowConn.Top + rowConn.Margin.Top;
            }
            else if (viewShown == 1)
            {
                // Réduit en plein écran : on n'en retient pas la taille (celle-ci ne vaut que hors plein écran).
                if (WindowState == FormWindowState.Maximized) WindowState = FormWindowState.Normal;
                else reducedSize = Size;
            }
            MaximumSize = Size.Empty;
            bool top = want == 0;
            rowConn.Visible = rowParams.Visible = top && !PageOnlyShown;
            rowHamlib.Visible = top && IfaceSel == 4 && !PageOnlyShown;
            web.Visible = web.Parent.Visible = want != 2;   // la page et la fenêtre SSTV posée dessus
            viewShown = want;
            Log.Write("Affichage : " + (want == 0 ? "normal" : want == 1 ? "réduit" : "mini"));
            if (want == 0)
            {
                MinimumSize = Size.Empty;
                rowNeed = 0;
                Size = normalSize.IsEmpty ? DefaultWindowSize() : normalSize;
                if (wasMaximized) WindowState = FormWindowState.Maximized;
                wasMaximized = false;
                FitOnScreen();
                return;
            }
            if (want == 1)
            {
                Size baseSize = normalSize.IsEmpty ? DefaultWindowSize() : normalSize;
                if (wasMaximized)
                {
                    // Venu du plein écran : le réduit reste en plein écran, toute la page du WebSDR est visible.
                    KeepRowWhole();
                    WindowState = FormWindowState.Maximized;
                    return;
                }
                if (!reducedSize.IsEmpty) Size = reducedSize;
                else Size = new Size(baseSize.Width, Math.Max(300, baseSize.Height - topRowsHeight));
            }
            KeepRowWhole();
            if (want == 2) FitMiniHeight();
            FitOnScreen();
        }

        // Écran où se trouve la fenêtre (zone de travail, sans la barre des tâches). Les tests en donnent une autre.
        Rectangle workAreaOverride;
        Rectangle WorkArea { get { return !workAreaOverride.IsEmpty ? workAreaOverride : Screen.FromControl(this).WorkingArea; } }

        // Affichages réduit et mini : la ligne PTT / fréquences / modes / cases reste sur une seule ligne ; la fenêtre
        // est au moins assez large pour elle (dans la limite de l'écran).
        void KeepRowWhole()
        {
            if (viewShown == 0 || pttView) return;
            PerformLayout();
            // Largeur de la ligne posée sur une seule rangée (largeur proposée sans limite).
            int w = rowDisplay.GetPreferredSize(new Size(100000, 0)).Width + rowDisplay.Margin.Horizontal + 2;
            int need = Math.Min(SizeFromClientSize(new Size(w, 10)).Width, WorkArea.Width);
            // Windows peut plafonner la largeur minimale (taille de l'écran) : on ne la redemande que si elle change.
            if (need != rowNeed || MinimumSize.Width == 0) { rowNeed = need; MinimumSize = new Size(need, 0); }
            if (Width < need) Width = need;
        }
        int rowNeed;

        // La ligne s'élargit (fréquence plus longue, texte agrandi…) : la fenêtre suit, après la mise en page.
        bool rowCheckQueued;
        void OnRowDisplayLayout()
        {
            if (viewShown == 0 || pttView || rowCheckQueued || !IsHandleCreated) return;
            rowCheckQueued = true;
            BeginInvoke((Action)delegate
            {
                rowCheckQueued = false;
                KeepRowWhole();
                if (viewShown == 2) FitMiniHeight();
            });
        }

        // La fenêtre reste entière dans l'écran : bas de fenêtre visible, sans passer sous la barre des tâches.
        void FitOnScreen()
        {
            if (WindowState != FormWindowState.Normal) return;
            Rectangle a = WorkArea;
            int w = Math.Min(Width, a.Width), h = Math.Min(Height, a.Height);
            if (w != Width || h != Height) Size = new Size(w, h);
            Location = new Point(Math.Max(a.Left, Math.Min(Left, a.Right - Width)), Math.Max(a.Top, Math.Min(Top, a.Bottom - Height)));
        }

        // ---------------------------------------------------------------- Affichage ptt

        // Fenêtre réduite au bouton PTT, à sa case et à la case « Avant plan » ; tout ce qui précède (affichage, taille, position, plein écran,
        // tailles minimale et maximale) est gardé tel quel et rétabli en décochant.
        bool pttView;
        FlowLayoutPanel pttPanel, pttChecks;
        Rectangle pttPrevBounds;
        FormWindowState pttPrevState;
        Size pttPrevMin, pttPrevMax;
        Control[] pttMoved;
        Control[] pttParents;
        int[] pttIndexes;

        void SetPttView(bool on)
        {
            if (on == pttView) return;
            SuspendLayout();
            if (on)
            {
                pttPrevState = WindowState;
                pttPrevBounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                pttPrevMin = MinimumSize;
                pttPrevMax = MaximumSize;
                if (pttPanel == null)
                {
                    pttPanel = new FlowLayoutPanel();
                    pttPanel.AutoSize = true;
                    pttPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                    pttPanel.WrapContents = false;
                    pttPanel.Padding = new Padding(4);
                    pttPanel.Location = Point.Empty;
                    // Les deux cases l'une sous l'autre, à droite du bouton : elles tiennent dans sa hauteur.
                    pttChecks = SubRow();
                    pttChecks.FlowDirection = FlowDirection.TopDown;
                    pttPanel.Controls.Add(pttChecks);
                    Controls.Add(pttPanel);
                }
                pttView = true;
                // Le bouton PTT et les cases « Affichage ptt » et « Avant plan » quittent leur ligne ; leur place est
                // notée pour les y remettre.
                pttMoved = new Control[] { btnPtt, chkPttView, chkTop };
                pttParents = new Control[pttMoved.Length];
                pttIndexes = new int[pttMoved.Length];
                for (int i = 0; i < pttMoved.Length; i++)
                {
                    pttParents[i] = pttMoved[i].Parent;
                    pttIndexes[i] = pttParents[i].Controls.GetChildIndex(pttMoved[i]);
                }
                pttPanel.Controls.Add(btnPtt);
                pttPanel.Controls.SetChildIndex(btnPtt, 0);
                pttChecks.Controls.Add(chkPttView);
                pttChecks.Controls.Add(chkTop);
                chkPttView.Margin = chkTop.Margin = new Padding(8, 0, 4, 0);
                mainTable.Visible = strip.Visible = false;
                pttPanel.Visible = true;
                MinimumSize = MaximumSize = Size.Empty;
                if (WindowState != FormWindowState.Normal) WindowState = FormWindowState.Normal;
                ResumeLayout(true);
                ClientSize = pttPanel.GetPreferredSize(Size.Empty);
                Location = pttPrevBounds.Location;
                FitOnScreen();
                Log.Write("Affichage : ptt");
                return;
            }
            pttView = false;
            pttPanel.Visible = false;
            chkPttView.Margin = chkTop.Margin = new Padding(8, 2, 2, 0);
            for (int i = pttMoved.Length - 1; i >= 0; i--)
            {
                pttParents[i].Controls.Add(pttMoved[i]);
                pttParents[i].Controls.SetChildIndex(pttMoved[i], pttIndexes[i]);
            }
            mainTable.Visible = true;
            strip.Visible = !PageOnlyShown;
            WindowState = FormWindowState.Normal;
            MinimumSize = Size.Empty;
            MaximumSize = Size.Empty;
            Bounds = pttPrevBounds;
            MinimumSize = pttPrevMin;
            MaximumSize = pttPrevMax;
            ResumeLayout(true);
            if (pttPrevState == FormWindowState.Maximized) WindowState = FormWindowState.Maximized;
            Log.Write("Affichage : retour de l'affichage ptt");
        }

        // Affichage mini : hauteur fixe, juste ce qu'il faut pour les lignes affichées.
        void FitMiniHeight()
        {
            if (pttView) return;
            MaximumSize = Size.Empty;
            PerformLayout();
            // Hauteur des lignes affichées seulement (le panneau de commande peut être sous la place de la page).
            int h = SizeFromClientSize(new Size(ClientSize.Width, rowUrl.Bottom - rowSync.Top + rowSync.Margin.Top + strip.Height + 4)).Height;
            MaximumSize = new Size(10000, h);
            Height = h;
        }
        // ---------------------------------------------------------------- Coupure du son en émission

        // Bouton PTT : bascule émission/réception, comme le MOX de HRD. Le son est coupé tout de suite,
        // sans attendre que le poste confirme l'émission.
        // Clic droit sur PTT : délai de sécurité au bout duquel une émission lancée par le bouton est coupée.
        static readonly int[] PttTimeouts = { 0, 30, 60, 120, 180, 300, 600, 900, 1200, 1500, 1800, 2100, 2400, 2700, 3000, 3300 };

        ContextMenuStrip BuildPttMenu()
        {
            ContextMenuStrip m = new ContextMenuStrip();
            m.Opening += delegate
            {
                m.Items.Clear();
                ToolStripMenuItem title = new ToolStripMenuItem(Lang.T("Délai de sécurité TX (bouton PTT)", "TX safety timeout (PTT button)"));
                title.Enabled = false;
                m.Items.Add(title);
                m.Items.Add(new ToolStripSeparator());
                foreach (int s in PttTimeouts)
                {
                    int sec = s;
                    ToolStripMenuItem it = new ToolStripMenuItem(TimeoutLabel(sec));
                    it.Checked = settings.PttTimeoutSec == sec;
                    it.Click += delegate
                    {
                        settings.PttTimeoutSec = sec;
                        Log.Write("Délai de sécurité TX : " + TimeoutLabel(sec));
                        UpdatePttButton();
                    };
                    m.Items.Add(it);
                }
                AddMicRouteItems(m);   // 1.51 : micro du PC vers le poste
                AddPttFloatItems(m);   // 1.75 : touche PTT flottante (avant les couleurs, ajoutées ensuite)
            };
            m.Items.Add("-");   // contenu construit à l'ouverture (langue et choix en cours)
            return m;
        }

        static string TimeoutLabel(int sec)
        {
            if (sec == 0) return Lang.T("Désactivé", "Off");
            return sec < 60 ? sec + " s" : (sec / 60) + " min";
        }

        // Appelé chaque seconde : compte à rebours sur le bouton et coupure à l'échéance.
        void CheckPttTimeout()
        {
            if (!pttActive || settings.PttTimeoutSec <= 0) return;
            if ((DateTime.UtcNow - pttSince).TotalSeconds >= settings.PttTimeoutSec)
            {
                SetPttButton(false);
                string msg = Lang.F("Émission coupée automatiquement après {0} (délai de sécurité, clic droit sur PTT pour le régler)",
                    "Transmission stopped automatically after {0} (safety timeout, right-click PTT to change it)", TimeoutLabel(settings.PttTimeoutSec));
                ShowStatus(msg);
                Log.Write(msg);
                return;
            }
            UpdatePttButton();
        }

        void SetPttButton(bool on)
        {
            if (on && (worker == null || !rigOnline)) { ShowStatus(Lang.T("PTT : connectez d'abord le poste", "PTT: connect the rig first")); return; }
            // Retour en réception pendant Tune : la tonalité s'arrête aussi.
            if (!on && tuneTone != null) { tunePttOwned = false; StopTune(Lang.T("Tune arrêté", "Tune stopped")); }
            if (on) pttSince = DateTime.UtcNow;
            if (on && scanning && !SdrAlone) StopScan(Lang.T("émission", "transmitting"));   // synchro désactivée : le scan ne règle que le WebSDR (1.64)
            // 1.74 : au retour en réception, l'état « émission » lu par CAT juste avant n'est plus cru ; sans cela le bouton passait
            // par un état intermédiaire (« ● TX » rouge sans minuterie) jusqu'à la lecture CAT suivante.
            if (!on && pttActive && rigTx)
            {
                rigTx = false;
                rigTxIgnoreUntil = DateTime.UtcNow.AddMilliseconds(1500);
                // Le poste ne signale que les changements : s'il émet encore après ce délai (VOX, autre logiciel), on le remontre.
                Timer t = new Timer { Interval = 1600 };
                t.Tick += delegate
                {
                    t.Stop(); t.Dispose();
                    if (worker != null && !pttActive && !rigTx && rigTxReported == 1) OnRigTx(1);
                };
                t.Start();
            }
            if (on) rigTxIgnoreUntil = DateTime.MinValue;
            pttActive = on;
            if (worker != null) worker.SetPtt(on);
            UpdatePttButton();
            UpdateDisplays();
            ApplyMute();
            TciTxState();
        }

        void UpdatePttButton()
        {
            // Au repos : jaune clair sur fond sombre, bien visible sur tous les écrans et dans les deux thèmes.
            // Rouge aussi quand le poste émet de lui-même (VOX, FreeDV, micro, autre logiciel) : état lu par CAT (1.56).
            bool tx = pttActive || rigTx;
            VoiceGuards();   // 1.90 : la voix se tait tout de suite au haut-parleur
            string text = "PTT";
            if (tx)
            {
                text = "● TX";
                if (pttActive && settings.PttTimeoutSec > 0)
                {
                    int left = Math.Max(0, settings.PttTimeoutSec - (int)(DateTime.UtcNow - pttSince).TotalSeconds);
                    text += " " + (left / 60) + ":" + (left % 60).ToString("00");
                }
            }
            if (btnPtt.Text != text) btnPtt.Text = text;
            btnPtt.BackColor = tx ? Color.FromArgb(210, 0, 0) : Color.FromArgb(55, 55, 60);
            btnPtt.ForeColor = tx ? Color.White : Color.FromArgb(255, 235, 110);
            btnPtt.FlatAppearance.BorderColor = Color.FromArgb(180, 0, 0);
            // Couleur choisie au clic droit : texte noir sur fond clair ; sur fond sombre, jaune au repos, blanc en émission.
            int custom = ColorOf(tx ? "PttTx" : "PttRx");
            if (custom >= 0)
            {
                Color back = Opaque(custom);
                btnPtt.BackColor = back;
                btnPtt.ForeColor = IsLight(back) ? Color.Black : tx ? Color.White : Color.FromArgb(255, 235, 110);
                btnPtt.FlatAppearance.BorderColor = Outline(back);
            }
            // Toujours actif : désactivé, Windows grise le texte (illisible). Sans poste, un clic affiche un message.
            UpdateTuneButton();
            SyncPttFloat();   // 1.75 : la touche flottante suit le bouton
        }

        bool Transmitting { get { return rigTx || pttActive; } }

        void OnRigTx(int tx)
        {
            if (worker == null) return;
            rigTxReported = tx;
            if (tx == 1 && !pttActive && DateTime.UtcNow < rigTxIgnoreUntil) return;   // lecture CAT d'avant le retour en réception
            rigTx = tx == 1;
            UpdateDisplays();
            ApplyMute();
            TciTxState();
            UpdatePttButton();   // émission par VOX / FreeDV / micro visible sur le bouton PTT (1.56)
        }

        // Coupe tout de suite au passage en émission les réceptions choisies (clic droit sur la case) ; les rétablit
        // après un délai, car le son du WebSDR arrive avec du retard et contiendrait encore la fin de notre propre émission.
        void ApplyMute()
        {
            UpdateDiversityGains();   // diversité : oreilles coupées tout de suite en émission
            if (freedv != null) freedv.OutputMuted = Transmitting || DecodeSourceMuted;   // parole FreeDV muette en émission (ou réception coupée)
            if (chkMute.Checked && Transmitting)
            {
                unmuteTimer.Stop();
                for (int i = 0; i < SwapCount; i++)
                    if (MuteOnTxFor(i)) MuteForTx(i); else RestoreAfterTx(i);
            }
            else if (!chkMute.Checked || numUnmute.Value == 0)
            {
                unmuteTimer.Stop();
                RestoreAfterTx();
            }
            else if (MutedForTx() && !unmuteTimer.Enabled)
            {
                unmuteTimer.Interval = (int)numUnmute.Value;
                unmuteTimer.Start();
            }
        }

        // Réceptions coupées par SDRLink pour l'émission (même ordre que ⇄ : 1 poste, 2 ExpertSDR, 3 HDSDR ; le WebSDR,
        // 0, a sa propre coupure de page, IsMuted). Une réception déjà coupée à la main n'est pas touchée : elle reste coupée.
        readonly bool[] txMuted = new bool[SwapCount];

        // 1.74 : le poste qui émet n'est jamais coupé au passage en émission, ni sa BF (AG0000 faisait commuter un relais du
        // FT-2000 de F5PBG), ni son écoute sur le PC (coupure franche du souffle = clic dans les haut-parleurs, mesuré) : il se tait
        // de lui-même pendant son émission (sortie BF du FT-2000 à -50 dB, mesuré).
        bool MuteOnTxFor(int i) { return i != 1 && !settings.MuteTxSkip.Contains(i); }

        bool MutedForTx()
        {
            if (web.CoreWebView2 != null && web.CoreWebView2.IsMuted) return true;
            for (int i = 1; i < SwapCount; i++) if (txMuted[i]) return true;
            return false;
        }

        void MuteForTx(int i)
        {
            if (i == 0) { SetMuted(true); return; }
            if (txMuted[i] || !SwapAvailable(i) || SwapMuted(i)) return;
            SetSwapMute(i, true);
            txMuted[i] = SwapMuted(i);
            RefreshMuteControls();
        }

        void RestoreAfterTx(int i)
        {
            if (i == 0) { SetMuted(false); return; }
            if (!txMuted[i]) return;
            txMuted[i] = false;
            if (SwapAvailable(i) && SwapMuted(i)) SetSwapMute(i, false);
            RefreshMuteControls();
        }

        void RestoreAfterTx() { for (int i = 0; i < SwapCount; i++) RestoreAfterTx(i); }

        void RefreshMuteControls()
        {
            UpdateEsdrControls();
            UpdateHdsdrControls();
        }

        // Clic droit sur « Couper le son du WebSDR en émission » : une case par réception.
        void FillMuteTxMenu(ContextMenuStrip menu)
        {
            menu.Items.Clear();
            ToolStripMenuItem title = new ToolStripMenuItem(Lang.T("Réceptions dont le son est coupé en émission :", "Receivers muted while transmitting:"));
            title.Enabled = false;
            menu.Items.Add(title);
            string[] names = { "WebSDR", Lang.T("Poste (Mute TX)", "Rig (Mute TRX)"), EsdrName, "HDSDR" };
            for (int i = 0; i < SwapCount; i++)
            {
                if (i == 1) continue;   // 1.74 : poste jamais coupé en émission (voir MuteOnTxFor)
                int idx = i;
                ToolStripMenuItem it = new ToolStripMenuItem(names[i]);
                it.Checked = MuteOnTxFor(i);
                it.Click += delegate { SetMuteOnTxFor(idx, !MuteOnTxFor(idx)); it.Checked = MuteOnTxFor(idx); };
                menu.Items.Add(it);
            }
        }

        void SetMuteOnTxFor(int i, bool on)
        {
            if (on) settings.MuteTxSkip.Remove(i);
            else if (!settings.MuteTxSkip.Contains(i)) { settings.MuteTxSkip.Add(i); settings.MuteTxSkip.Sort(); }
            settings.Save();
            Log.Write("Coupure en émission : " + (on ? "active" : "inactive") + " pour " + SwapNamesFr[i]);
            ApplyMute();
        }

        // 1.85 : la coupure du haut-parleur de la page (IsMuted) ne suffit pas chez tous : le son du WebSDR est aussi mis à 0
        // dans la page, comme avec « Mute WebSDR » (retour d'un utilisateur du FT-991A : Larsen en émission, Mute WebSDR efficace).
        // N'agit qu'en passant par ApplyMute, donc seulement avec « Couper le son du WebSDR en émission » cochée.
        bool txPageMuted;

        void SetMuted(bool muted)
        {
            if (txPageMuted != muted) { txPageMuted = muted; ApplyVolume(false); }
            if (web.CoreWebView2 == null || web.CoreWebView2.IsMuted == muted) return;
            web.CoreWebView2.IsMuted = muted;
            Log.Write(muted ? "Son du WebSDR coupé (émission)" : "Son du WebSDR rétabli");
        }

        // ---------------------------------------------------------------- Molette sur les fréquences

        // Intercepte la molette pour toute l'application : elle agit dès que la souris survole une fréquence,
        // sans avoir à cliquer dessus.
        class WheelFilter : IMessageFilter
        {
            const int WM_MOUSEWHEEL = 0x020A;
            readonly MainForm form;
            public WheelFilter(MainForm form) { this.form = form; }

            public bool PreFilterMessage(ref Message m)
            {
                if (m.Msg != WM_MOUSEWHEEL || form.freqPopup != null) return false;
                // Position écran du curseur au moment du cran, fournie par le message.
                long lp = (long)m.LParam;
                Point p = new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF));
                bool overRig = form.IsOver(form.lblRig, p), overSdr = form.IsOver(form.lblSdr, p);
                if (!overRig && !overSdr) return false;
                form.TuneByWheel((short)(((long)m.WParam >> 16) & 0xFFFF), overSdr);
                return true;
            }
        }

        bool IsOver(Control c, Point screen)
        {
            return c.Visible && c.RectangleToScreen(c.ClientRectangle).Contains(screen);
        }

        // Accélération (pas < 1 kHz seulement) selon le temps entre deux crans de molette.
        static long Accelerate(long step, double msPerNotch)
        {
            if (step >= 1000) return step;
            if (msPerNotch < 30) return step * 10;
            if (msPerNotch < 60) return step * 5;
            if (msPerNotch < 100) return step * 2;
            return step;
        }

        bool WheelActive { get { return DateTime.UtcNow < wheelActiveUntil; } }

        // Ce que bouge la molette dépend du sens de synchronisation :
        //   Bidirectionnelle : poste et WebSDR ensemble, quelle que soit la fréquence survolée ;
        //   Poste → WebSDR   : sur POSTE, les deux (le WebSDR suit) ; sur WEBSDR, le WebSDR seul ;
        //   WebSDR → Poste   : sur WEBSDR, les deux (le poste suit) ; sur POSTE, le poste seul ;
        //   Désactivée       : chaque fréquence ne bouge que la sienne.
        void TuneByWheel(int delta, bool overSdr)
        {
            wheelRemainder += delta;
            int notches = wheelRemainder / 120;
            if (notches == 0) return;
            wheelRemainder -= notches * 120;
            if (scanning) StopScan(null);   // molette de SDRLink pendant le scan : il s'arrête (1.52)

            DateTime now = DateTime.UtcNow;
            double msPerNotch = (now - wheelLast).TotalMilliseconds / Math.Abs(notches);
            wheelLast = now;
            long step = Accelerate(Steps[Math.Max(0, cbStep.SelectedIndex)], msPerNotch);

            bool sdrOnly = overSdr && (Dir == Direction.RigToSdr || Dir == Direction.Off);
            bool rigOnly = !overSdr && (Dir == Direction.SdrToRig || Dir == Direction.Off);
            if (sdrOnly)
            {
                // Pendant qu'on tourne, on part de la dernière cible plutôt que de la fréquence relue, qui a du retard.
                long baseSdr = SdrWheelActive && sdrWheelTarget > 0 ? sdrWheelTarget : sdrF;
                if (baseSdr <= 0 || sdrKind == "") return;
                TuneSdrOnly((long)Math.Round((double)baseSdr / step) * step + notches * step);
                return;
            }
            // Molette sur POSTE seul : on part du poste (en synchro désactivée, CurrentFreq est celle du WebSDR).
            long baseF = WheelActive && wheelTarget > 0 ? wheelTarget : rigOnly && worker != null && rigF > 0 ? rigF : CurrentFreq();
            if (baseF <= 0) return;
            long target = (long)Math.Round((double)baseF / step) * step + notches * step;
            if (rigOnly) TuneRigOnly(target); else TuneBoth(target);
        }

        long sdrWheelTarget;
        DateTime sdrWheelUntil;
        bool SdrWheelActive { get { return DateTime.UtcNow < sdrWheelUntil; } }

        void TuneSdrOnly(long sdrHz)
        {
            if (sdrHz <= 0) return;
            if (SdrAlone) BandAutoMode(sdrHz - Offset, CurrentFreq(), "réglage du WebSDR");
            sdrWheelTarget = sdrHz;
            sdrWheelUntil = DateTime.UtcNow.AddMilliseconds(1000);
            SetSdr(sdrHz, TakeBandSdrMode());
            UpdateDisplays();
        }

        void TuneRigOnly(long rigHz)
        {
            if (rigHz <= 0 || worker == null || !rigOnline) return;
            DateTime now = DateTime.UtcNow;
            wheelTarget = rigHz;
            wheelActiveUntil = now.AddMilliseconds(1000);
            rigOnlyWheel = true;
            ignoreRigUntil = now.AddMilliseconds(EchoIgnoreMs);
            worker.SetFreq(rigHz);
            UpdateDisplays();
        }

        bool rigOnlyWheel;   // la cible de molette en cours ne concerne que le poste (l'affichage WebSDR reste réel)

        // Synchro désactivée : touche kHz, mémoires, liste Mem, scan et boutons de mode ne règlent que le WebSDR.
        bool SdrAlone { get { return Dir == Direction.Off; } }

        // Fréquence actuelle côté poste (ou déduite du WebSDR si aucun poste n'est connecté), 0 si inconnue.
        // Synchro désactivée : celle du WebSDR (c'est lui que règlent mémoires, touche kHz et scan).
        long CurrentFreq()
        {
            if (SdrAlone && sdrKind != "" && sdrF > 0) return sdrF - Offset;
            if (rigF > 0 && worker != null) return rigF;
            return sdrKind != "" ? sdrF - Offset : 0;
        }

        // Règle le poste ET le WebSDR sur la même fréquence (fréquence poste ; le décalage s'applique au WebSDR).
        // Synchro désactivée : le WebSDR seul (le poste ne bouge pas).
        void TuneBoth(long rigHz)
        {
            if (rigHz <= 0) return;
            BandAutoMode(rigHz, CurrentFreq(), "réglage");   // autre bande : son mode (PhoneSDRLink 1.31)
            if (SdrAlone) { if (rigHz + Offset > 0) TuneSdrOnly(rigHz + Offset); return; }
            DateTime now = DateTime.UtcNow;
            wheelTarget = rigHz;
            wheelActiveUntil = now.AddMilliseconds(1000);
            rigOnlyWheel = false;
            if (worker != null && rigOnline)
            {
                ignoreRigUntil = now.AddMilliseconds(EchoIgnoreMs);
                worker.SetFreq(rigHz);
            }
            SetSdr(rigHz + Offset, TakeBandSdrMode());
            UpdateDisplays();
        }

        // Change le mode du poste ET du WebSDR (boutons USB/LSB/AM/FM). Synchro désactivée
        // ou « Synchroniser le mode » décoché : le WebSDR seul, le mode du poste n'est pas touché.
        void SetModeBoth(string mode)
        {
            if (worker != null && rigOnline && !SdrAlone && chkMode.Checked)
            {
                ignoreRigUntil = DateTime.UtcNow.AddMilliseconds(EchoIgnoreMs);
                worker.SetMode(mode);
            }
            SetSdr(0, Modes.ToSdr(mode));
        }

        // hz = 0 : fréquence inchangée ; sdrMode = "" : mode inchangé.
        void SetSdr(long hz, string sdrMode)
        {
            if (sdrKind == "" || web.CoreWebView2 == null) return;
            ignoreSdrUntil = DateTime.UtcNow.AddMilliseconds(EchoIgnoreMs);
            web.CoreWebView2.ExecuteScriptAsync(string.Format(CultureInfo.InvariantCulture,
                "window.__sdrlink && window.__sdrlink.set({0}, '{1}');", hz, sdrMode));
        }

        // ---------------------------------------------------------------- Saisie de fréquence et historique

        const int MaxHistory = 100;

        // Accepte "7074", "7074.5", "7074,5" (kHz) ou "14.074.000" / "14074000" (Hz).
        static long ParseFreq(string text)
        {
            string s = (text ?? "").Trim().Replace(" ", "");
            if (s.Length == 0) return 0;
            if (s.Split('.').Length > 2) s = s.Replace(".", "");          // 14.074.000 : séparateurs de milliers
            double v;
            if (!double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) || v <= 0) return 0;
            return v >= 1000000 ? (long)Math.Round(v) : (long)Math.Round(v * 1000);
        }

        static string KHz(long hz)
        {
            return (hz / 1000.0).ToString("0.###", CultureInfo.InvariantCulture);
        }

        void TuneFromEntry()
        {
            long hz = ParseFreq(cbFreq.Text);
            if (hz <= 0)
            {
                ShowStatus(Lang.T("Fréquence invalide : tapez une valeur en kHz, par ex. 7074 ou 14074.5",
                                     "Invalid frequency: type a value in kHz, e.g. 7074 or 14074.5"));
                return;
            }
            if (scanning) StopScan(null);   // fréquence tapée pendant le scan : il s'arrête (1.52)
            TuneBoth(hz);
            AddToHistory(hz);
        }

        // Ajoute en tête de liste (la plus récente en premier), sans doublon, 100 valeurs au plus.
        void AddToHistory(long hz)
        {
            string k = KHz(hz);
            cbFreq.BeginUpdate();
            cbFreq.Items.Remove(k);
            cbFreq.Items.Insert(0, k);
            while (cbFreq.Items.Count > MaxHistory) cbFreq.Items.RemoveAt(cbFreq.Items.Count - 1);
            cbFreq.EndUpdate();
            cbFreq.Text = k;
        }

        void BuildFreqMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            ToolStripMenuItem removeOne = new ToolStripMenuItem();
            ToolStripMenuItem removeAll = new ToolStripMenuItem();
            menu.Items.Add(removeOne);
            menu.Items.Add(removeAll);
            menu.Opening += delegate
            {
                string k = cbFreq.Text.Trim();
                bool present = cbFreq.Items.Contains(k);
                removeOne.Text = present
                    ? Lang.F("Supprimer « {0} » de la liste", "Remove \"{0}\" from the list", k)
                    : Lang.T("Supprimer cette valeur (choisissez-la d'abord dans la liste)", "Remove this value (pick it in the list first)");
                removeOne.Enabled = present;
                removeAll.Text = Lang.F("Tout supprimer ({0} valeurs)", "Remove all ({0} values)", cbFreq.Items.Count);
                removeAll.Enabled = cbFreq.Items.Count > 0;
            };
            removeOne.Click += delegate { cbFreq.Items.Remove(cbFreq.Text.Trim()); cbFreq.Text = ""; };
            removeAll.Click += delegate
            {
                if (MessageBox.Show(Lang.F("Supprimer les {0} fréquences de la liste ?",
                                           "Remove all {0} frequencies from the list?", cbFreq.Items.Count), "SDRLink",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    cbFreq.Items.Clear();
                    cbFreq.Text = "";
                }
            };
            cbFreq.ContextMenuStrip = menu;
        }

        // ---------------------------------------------------------------- Synchronisation

        Direction Dir { get { return (Direction)Math.Max(0, cbDirection.SelectedIndex); } }
        bool RigToSdr { get { return Dir == Direction.Both || Dir == Direction.RigToSdr; } }
        bool SdrToRig { get { return Dir == Direction.Both || Dir == Direction.SdrToRig; } }
        long Offset { get { return (long)numOffset.Value; } }

        void OnRigState(long f, string m)
        {
            if (worker == null) return;
            long prevRigF = lastRigF;
            string prevRigFam = lastRigFam;
            rigF = f;
            if (m != null) rigM = m;
            UpdateDisplays();
            TciRigState();

            string fam = Modes.ToSdr(rigM);
            bool changed = Math.Abs(f - lastRigF) > Tolerance || fam != lastRigFam;
            // Première relecture du poste (connexion) : le WebSDR se cale sur lui, sans retour vers le poste un moment.
            if (lastRigF == 0) syncSettleUntil = DateTime.UtcNow.AddMilliseconds(SettleMs);
            // Lien de partage ouvert avant la connexion du poste (1.46) : c'est le poste qui prend la fréquence partagée.
            if (lastRigF == 0 && TakeShareForRig()) { lastRigF = f; lastRigFam = fam; return; }
            lastRigF = f;
            lastRigFam = fam;
            // VFO du poste tourné pendant le scan (1.52) : le scan s'arrête, le WebSDR suit la nouvelle fréquence. Avant le test
            // de l'écho : aux durées courtes, le scan commande le poste sans arrêt.
            // Synchro désactivée (1.64) : le scan ne touche que le WebSDR, le poste peut changer de fréquence sans l'arrêter.
            if (scanning && !SdrAlone && prevRigF > 0 && Math.Abs(f - prevRigF) > Tolerance && ScanOperatorTuned(f, true))
            {
                if (RigToSdr) PushToSdr();
                return;
            }
            // Pendant qu'on vient de commander le poste, on n'en renvoie pas l'écho vers le WebSDR.
            if (DateTime.UtcNow < ignoreRigUntil) return;
            // Opérateur qui change de bande sur le poste (1.52, PhoneSDRLink 1.31) : mode de la nouvelle bande, poste et WebSDR ;
            // mode changé sur le poste dans une même bande (hors modes numériques) : retenu pour elle.
            if (changed && !SdrAlone && prevRigF > 0)
            {
                if (Bands.Near(f) != Bands.Near(prevRigF))
                {
                    if (BandAutoMode(f, prevRigF, "poste"))
                    {
                        string bm = TakeBandSdrMode();
                        if (RigToSdr) SetSdr(f + Offset, bm);
                        return;
                    }
                }
                else if (fam != prevRigFam && rigM != Modes.DATAU && rigM != Modes.DATAL) NoteBandMode(rigM);
            }
            if (changed && RigToSdr) PushToSdr();
        }

        // user : le changement suit un geste réel de l'utilisateur dans la page (clic, touche, molette).
        void OnSdrState(string kind, long f, string m, bool user)
        {
            long prevSdrF = sdrF;
            bool first = sdrKind == "";
            if (first)
            {
                Log.Write("WebSDR détecté : " + kind + " " + f + " Hz " + m);
                StartLog.Mark("WebSDR prêt");
                VoiceSdrReady();
                ApplyVolume();
                if (tapShown) SetPageTap(true);
                SetPageNotch();
                PushBwLater(3500);   // page chargée : bande passante du mode remise une fois la page en place
            }
            // Mode vide un instant (page en train de changer de fréquence) : on garde le mode d'avant, sans quoi le mode
            // affiché et le bouton de mode clignotent.
            if (string.IsNullOrEmpty(m) && kind == sdrKind && !string.IsNullOrEmpty(sdrM)) m = sdrM;
            sdrKind = kind;
            sdrF = f;
            sdrM = m;
            UpdateDisplays();
            if (web2 != null) Div2Sync();   // second WebSDR de la diversité : même fréquence, même mode
            if (first && FitAllowed()) StartFit(3, 1500);   // OpenWebRX : panneau de commande vu en entier (1.43)

            string fam = Modes.SdrFamily(m);
            bool freqChanged = Math.Abs(f - lastSdrF) > Tolerance;
            bool modeChanged = fam != lastSdrFam;
            lastSdrF = f;
            lastSdrFam = fam;

            // Juste après un clic qui a arrêté le scan : la fréquence où ce clic a mis la cascade est remise sur la
            // fréquence scannée (poste et WebSDR), rien d'autre n'est suivi.
            if (!first && DateTime.UtcNow < scanHoldUntil)
            {
                if (Math.Abs(f - (scanHoldHz + Offset)) > Tolerance)
                {
                    Log.Write("Scan arrêté par un clic : page remise de " + FormatFreq(f) + " sur " + FormatFreq(scanHoldHz + Offset));
                    TuneBoth(scanHoldHz);
                }
                return;
            }
            // Page ouverte par un lien de partage (1.46) : sa fréquence et son mode sont appliqués, poste compris (comme une mémoire).
            if (first && ApplyPendingShare()) { firstPage = false; syncSettleUntil = DateTime.MinValue; return; }
            if (first)
            {
                // Page qui vient de se charger : le poste impose sa fréquence s'il est connecté. Au démarrage de
                // SDRLink, le poste ne change jamais (en "WebSDR → Radio" non plus) : seul le WebSDR suit.
                syncSettleUntil = DateTime.UtcNow.AddMilliseconds(SettleMs);
                // Sinon, le nouveau WebSDR reprend la fréquence et le mode de celui qu'on vient de quitter.
                if (RigToSdr && rigOnline && rigF > 0) PushToSdr();
                else if (PushCarry(true)) { }
                else if (Dir == Direction.SdrToRig && !firstPage) PushToRig(true, true);
                firstPage = false;
                return;
            }
            // Page en cours de mise en place (elle annonce parfois encore son ancienne fréquence après notre réglage) :
            // rien n'est envoyé au poste ; le WebSDR est recalé sur le poste si la synchro va dans ce sens.
            // Sauf si l'utilisateur vient de cliquer ou taper dans la page : il a la main tout de suite, et la mise en
            // place s'arrête (sans quoi un UberSDR jamais visité, qui part de lui-même sur 7100 LSB vers 2,5 s, ou une
            // page qui annonce encore son ancienne fréquence, serait recopié sur le poste).
            if (DateTime.UtcNow < syncSettleUntil && !user)
            {
                if (RigToSdr && rigOnline && rigF > 0) PushToSdr();
                else PushCarry(false);
                return;
            }
            if (user) syncSettleUntil = DateTime.MinValue;
            else if (DateTime.UtcNow < ignoreSdrUntil) return;
            // Fréquence changée dans la page pendant le scan (molette, touches ; 1.52) : le scan s'arrête, le poste suit.
            if (user && freqChanged && scanning && ScanOperatorTuned(f - Offset, false))
            {
                if (SdrToRig) PushToRig(true, false);
                return;
            }
            // Geste de l'opérateur dans la page (1.52, PhoneSDRLink 1.31) : passage dans une autre bande = mode de cette bande ;
            // mode changé dans une même bande = retenu pour elle.
            if (user && freqChanged && Bands.Near(f - Offset) != Bands.Near(prevSdrF - Offset))
            {
                BandAutoMode(f - Offset, prevSdrF - Offset, "page du WebSDR");
                TakeBandSdrMode();   // mode déjà envoyé à la page par ApplyMode
                if (SdrToRig) PushToRig(true, false);
                return;
            }
            if (user && modeChanged && fam != "") NoteBandMode(Modes.FromSdrFamily(fam));
            if ((freqChanged || modeChanged) && SdrToRig) PushToRig(freqChanged, modeChanged);
        }

        // Le poste fait foi : en "Bidirectionnelle" ou "Poste → WebSDR", un WebSDR resté décalé de plus de 3 s
        // (réglage perdu, page lente, clic dans la cascade en mode "Poste → WebSDR") est recalé sur le poste.
        void CheckSync()
        {
            CheckModeSync();
            // Seulement en "Bidirectionnelle" : en "Poste → WebSDR", on peut maintenant régler le WebSDR seul (molette).
            bool diverged = worker != null && rigOnline && Dir == Direction.Both && sdrKind != "" && rigF > 0 && !WheelActive && !SdrWheelActive
                && DateTime.UtcNow > ignoreSdrUntil && DateTime.UtcNow > ignoreRigUntil
                && Math.Abs(rigF + Offset - sdrF) > Tolerance;
            if (!diverged) { divergedSince = DateTime.MinValue; return; }
            if (divergedSince == DateTime.MinValue) { divergedSince = DateTime.UtcNow; return; }
            if ((DateTime.UtcNow - divergedSince).TotalSeconds < 3) return;
            Log.Write("Synchro : WebSDR recalé sur le poste (" + FormatFreq(sdrF) + " -> " + FormatFreq(rigF + Offset) + ")");
            divergedSince = DateTime.MinValue;
            PushToSdr();
        }

        void PushToSdr()
        {
            if (sdrKind == "" || rigF <= 0 || web.CoreWebView2 == null) return;
            long target = rigF + Offset;
            string fam = chkMode.Checked ? Modes.ToSdr(rigM) : "";
            bool needF = Math.Abs(target - sdrF) > Tolerance;
            bool needM = fam != "" && fam != Modes.SdrFamily(sdrM);
            if (!needF && !needM) return;
            ignoreSdrUntil = DateTime.UtcNow.AddMilliseconds(EchoIgnoreMs);
            web.CoreWebView2.ExecuteScriptAsync(string.Format(CultureInfo.InvariantCulture,
                "window.__sdrlink && window.__sdrlink.set({0}, '{1}');", needF ? target : 0, needM ? fam : ""));
        }

        // WebSDR qui se met en place sans que le poste l'impose : fréquence et mode du WebSDR quitté (faux s'il n'y en a pas).
        bool PushCarry(bool first)
        {
            if (carryF <= 0 || web.CoreWebView2 == null) return false;
            bool needF = Math.Abs(carryF - sdrF) > Tolerance;
            bool needM = carryFam != "" && carryFam != Modes.SdrFamily(sdrM);
            if (!needF && !needM) return true;
            if (first) Log.Write("WebSDR : reprise de la fréquence du WebSDR précédent (" + FormatFreq(carryF) + (carryFam != "" ? " " + carryFam.ToUpperInvariant() : "") + ")");
            ignoreSdrUntil = DateTime.UtcNow.AddMilliseconds(EchoIgnoreMs);
            web.CoreWebView2.ExecuteScriptAsync(string.Format(CultureInfo.InvariantCulture,
                "window.__sdrlink && window.__sdrlink.set({0}, '{1}');", needF ? carryF : 0, needM ? carryFam : ""));
            return true;
        }

        void PushToRig(bool freq, bool mode)
        {
            if (worker == null || !rigOnline || sdrF <= 0) return;
            ignoreRigUntil = DateTime.UtcNow.AddMilliseconds(EchoIgnoreMs);
            if (mode && chkMode.Checked)
            {
                string fam = Modes.SdrFamily(sdrM);
                // On ne touche pas au mode du poste s'il est déjà de la même famille (ex. DATA-U contre USB).
                if (fam != "" && fam != Modes.ToSdr(rigM)) worker.SetMode(Modes.FromSdrFamily(fam));
            }
            if (freq)
            {
                long target = sdrF - Offset;
                if (target > 0 && Math.Abs(target - rigF) > Tolerance) worker.SetFreq(target);
            }
        }

        // Ne touche aux libellés que si leur contenu change, pour éviter de redessiner la fenêtre pour rien.
        void UpdateDisplays()
        {
            // Pendant la molette, on affiche la cible : les relectures arrivent avec un temps de retard.
            bool wheel = WheelActive;
            long shownRig = wheel ? wheelTarget : rigF;
            long shownSdr = SdrWheelActive ? sdrWheelTarget : wheel && !rigOnlyWheel ? wheelTarget + Offset : sdrF;
            SetFreqText(lblRig, RigCaption() + " " + (worker != null && rigF > 0 ? FormatFreq(shownRig) + " " + Modes.Display(rigM) : "---"));
            // L'émission est signalée par la couleur (et le bouton PTT) : la largeur du texte ne change pas.
            Color c = RigFore();
            if (lblRig.ForeColor != c) lblRig.ForeColor = c;
            // Mode WebSDR en forme courte (USB, LSB, CW, AM, FM) : le mode exact est montré par les boutons.
            string fam = Modes.SdrFamily(sdrM);
            RefreshSquelch(fam);
            string sdrMode = fam != "" ? fam.ToUpperInvariant() : (sdrM ?? "").ToUpperInvariant();
            SetFreqText(lblSdr, "WEBSDR " + (sdrKind != "" ? FormatFreq(shownSdr) + " " + sdrMode : "---"));
            ScanBandFollow();

            // Bouton de mode en surbrillance : mode du poste s'il est connecté, sinon celui du WebSDR.
            string active = ActiveModeKey(fam);
            if (active != shownModeFamily)
            {
                shownModeFamily = active;
                string activeKey = active.Split('|')[0];
                OnModeKeyChanged(activeKey);
                for (int i = 0; i < modeButtons.Length; i++)
                {
                    bool on = ModeKey(ModeButtonModes[i]) == activeKey;
                    modeButtons[i].BackColor = on ? Color.FromArgb(0, 120, 60) : Theme.IdleButton;
                    modeButtons[i].ForeColor = on ? Color.White : Theme.ModeIdleText;
                    modeButtons[i].FlatAppearance.BorderColor = Color.FromArgb(0, 150, 75);
                    int custom = ColorOf(on ? "ModeOn" : "ModeOff");
                    if (custom >= 0) PaintCustom(modeButtons[i], custom);
                    modeButtons[i].Text = ModeButtonText(ModeButtonModes[i], on);
                }
            }
        }

        // Famille d'un mode pour les boutons : usb, lsb, am, fm, cw ou digi.
        static string ModeKey(string mode)
        {
            if (mode == Modes.DATAU || mode == Modes.DATAL) return "digi";
            return Modes.ToSdr(mode);
        }

        string ActiveModeKey(string sdrFamily)
        {
            // « Synchroniser le mode » décoché : les boutons montrent le mode du WebSDR, qu'ils sont seuls à régler.
            if (worker != null && rigOnline && rigM != null && !SdrAlone && chkMode.Checked)
            {
                // Le poste dit lui-même de quel côté il est (CW/CW-R, DATA-U/DATA-L), une fois la commande arrivée.
                bool settled = DateTime.UtcNow > modeClickUntil;
                if (!settled) return ModeKey(clickedMode) + "|" + digiMode + cwMode;
                if (settled && (rigM == Modes.DATAU || rigM == Modes.DATAL)) digiMode = rigM;
                if (settled && (rigM == Modes.CW || rigM == Modes.CWR)) cwMode = rigM;
                // Postes qui ne signalent pas le mode DATA (Icom...) : DIGI reste allumé tant que la bande latérale correspond.
                if (digiActive && ModeKey(rigM) != "digi" && settled)
                {
                    if (Modes.ToSdr(rigM) == Modes.ToSdr(digiMode)) return "digi|" + digiMode + cwMode;
                    digiActive = false;
                }
                return ModeKey(rigM) + "|" + digiMode + cwMode;
            }
            if (digiActive && (sdrFamily == "usb" || sdrFamily == "lsb")) return "digi|" + digiMode + cwMode;
            return sdrFamily + "|" + digiMode + cwMode;
        }

        DateTime modeClickUntil;   // jusqu'à cette heure, le mode relu du poste peut encore être l'ancien
        string clickedMode;

        string ModeButtonText(string mode, bool on)
        {
            if (mode == Modes.DATAU) return on ? (digiMode == Modes.DATAL ? "DIGI L" : "DIGI U") : "DIGI";
            if (mode == Modes.CW) return on ? (cwMode == Modes.CWR ? "CW L" : "CW U") : "CW";
            return Modes.Display(mode);
        }

        // Clic sur un bouton de mode. DIGI et CW déjà actifs : bascule bande latérale haute / basse.
        void OnModeButton(string mode)
        {
            bool wasOn = shownModeFamily != null && shownModeFamily.StartsWith(ModeKey(mode) + "|");
            if (mode == Modes.DATAU)
            {
                if (wasOn) digiMode = digiMode == Modes.DATAU ? Modes.DATAL : Modes.DATAU;
                mode = digiMode;
            }
            else if (mode == Modes.CW)
            {
                if (wasOn) cwMode = cwMode == Modes.CW ? Modes.CWR : Modes.CW;
                mode = cwMode;
            }
            digiActive = ModeKey(mode) == "digi";
            modeClickUntil = DateTime.UtcNow.AddSeconds(2);
            clickedMode = mode;
            SetModeBoth(mode);
            NoteBandMode(mode);   // choix de l'opérateur : retenu pour la bande (PhoneSDRLink 1.31)
            shownModeFamily = null;
            UpdateDisplays();
        }

        static void SetFreqText(Label l, string text)
        {
            if (l.Text == text) return;
            l.Text = text;
            FitWidth(l, text, false);
        }

        static string FormatFreq(long hz)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0}.{1:000}.{2:000}", hz / 1000000, (hz / 1000) % 1000, hz % 1000);
        }

        // ---------------------------------------------------------------- WebSDR

        async void InitWebView()
        {
            try
            {
                string dataDir = Settings.WebViewDataDir;
                // 1.88 : page cachée (fenêtre réduite, vue mini) = plus de dessin, mais ses minuteries gardent leur rythme
                // (suivi de fréquence, squelch, notch, câble SDRLINK), même quand le WebSDR est silencieux.
                CoreWebView2EnvironmentOptions opts = new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required"
                    + " --disable-background-timer-throttling --disable-features=IntensiveWakeUpThrottling");
                StartLog.Mark("création du moteur web");
                CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(null, dataDir, opts);
                await web.EnsureCoreWebView2Async(env);
                StartLog.Mark("moteur web prêt, WebView2 " + env.BrowserVersionString);
                CoreWebView2 core = web.CoreWebView2;
                StartMixerAnchor();                                // 1.80 : curseur SDRLink toujours présent dans le mélangeur de volume
                StartMixerGrouping((int)core.BrowserProcessId);   // 1.80 : un seul curseur SDRLink dans le mélangeur de volume
                InitPageTools(env, core);
                await core.AddScriptToExecuteOnDocumentCreatedAsync(WebSdrBridge.Script);
                await ApplyCallsign();
                await ApplyLosslessScript();   // 1.82 : son sans perte sur UberSDR, gardé d'un lancement à l'autre
                core.WebMessageReceived += OnWebMessage;
                core.NewWindowRequested += delegate(object s, CoreWebView2NewWindowRequestedEventArgs e)
                {
                    e.Handled = true;
                    core.Navigate(e.Uri);
                };
                core.NavigationStarting += delegate(object s, CoreWebView2NavigationStartingEventArgs e)
                {
                    if (e.IsRedirected) return;
                    // WebSDR quitté : sa fréquence et son mode seront repris par le suivant (une page sans WebSDR ne les efface pas).
                    if (sdrKind != "" && sdrF > 0) { carryF = sdrF; carryFam = Modes.SdrFamily(sdrM); }
                    if (resetPending) { resetPending = false; carryF = 0; carryFam = ""; }
                    sdrKind = ""; lastSdrF = 0; lastSdrFam = null; UpdateDisplays();
                };
                core.SourceChanged += delegate
                {
                    if (!cbUrl.Focused && !StickyDropDown.IsOpen(cbUrl)) cbUrl.Text = core.Source;   // liste ouverte : pas touchée (1.56)
                    OnPageChanged(core.Source);
                };
                // Dès que la page est chargée : son volume (les gains audio créés plus tard le reprennent aussi).
                core.DOMContentLoaded += delegate { ApplyVolume(); if (tapShown) SetPageTap(true); SetPageNotch(); TestVolume(); };
                ApplyCable();
                UpdateCableButton();
                // Lien de partage reçu au lancement (1.46) : ce WebSDR à la place du dernier ouvert.
                string pend = Program.PendingShare;
                Program.PendingShare = null;
                if (pend != null && OpenShareText(pend)) { }
                else if (shareTune != null) OpenShare(shareTune);
                else if (!firstRunHold) Navigate(settings.LastUrl);
                StartLog.Mark("ouverture de la page du WebSDR demandée");
                core.NavigationCompleted += delegate { StartLog.Mark("première page chargée"); };
                StartReinitWatch();
            }
            catch (Exception ex)
            {
                Notice(Lang.T("Impossible de démarrer WebView2 (Edge) :\n", "Cannot start WebView2 (Edge):\n") + ex.Message, MessageBoxIcon.Error, null);
            }
        }

        // Pseudo sans caractère visible : noté ainsi dans le journal.
        static string ShowCallsign(string name)
        {
            return name.Trim().Length == 0 ? "(invisible)" : name;
        }

        void UpdateCallsignButton()
        {
            if (btnCallsign != null) btnCallsign.Text = "Pseudo/Call";   // le pseudo se voit dans la fenêtre du bouton
        }

        // Fenêtre du pseudo : OK (ou Entrée) le retient et la referme ; un pseudo vide est refusé.
        void AskCallsign()
        {
            using (Form d = new Form())
            {
                d.Text = "Pseudo/Call";
                d.FormBorderStyle = FormBorderStyle.FixedDialog;
                d.MaximizeBox = d.MinimizeBox = false;
                d.ShowInTaskbar = false;
                d.StartPosition = FormStartPosition.CenterParent;
                d.Font = new Font("Segoe UI", 9f);
                d.ClientSize = new Size(440, 168);
                Label l = new Label { Text = Lang.T("Nom ou indicatif donné aux WebSDR qui en demandent un (KiwiSDR, websdr.org) :", "Name or callsign given to WebSDRs that ask for one (KiwiSDR, websdr.org):"), Location = new Point(12, 12), AutoSize = true };
                TextBox box = new TextBox { Text = settings.Callsign, MaxLength = 30 };
                box.SetBounds(12, 36, 200, 23);
                Label hint = new Label { Location = new Point(12, 66), Size = new Size(416, 52) };
                Button ok = new Button { Text = "OK", DialogResult = DialogResult.OK };
                Button cancel = new Button { Text = Lang.T("Annuler", "Cancel"), DialogResult = DialogResult.Cancel };
                ok.SetBounds(262, 128, 80, 28);
                cancel.SetBounds(348, 128, 80, 28);
                d.AcceptButton = ok;
                d.CancelButton = cancel;
                Action check = delegate
                {
                    bool empty = WebSdrBridge.Clean(box.Text) == "";
                    ok.Enabled = !empty;
                    hint.Text = empty
                        ? Lang.T("Le pseudo ne peut pas être vide.", "The callsign cannot be empty.")
                        : Lang.T("Un nom déjà tapé sur un site est gardé.", "A name already typed on a site is kept.");
                };
                box.TextChanged += delegate
                {
                    // Espaces normalisés dès la frappe (comme WebSdrBridge.Clean).
                    if (box.Text.IndexOf(' ') >= 0 || box.Text.IndexOf('\t') >= 0)
                    {
                        int pos = box.SelectionStart;
                        box.Text = box.Text.Replace(' ', WebSdrBridge.Nbsp).Replace('\t', WebSdrBridge.Nbsp);
                        box.SelectionStart = Math.Min(pos, box.Text.Length);
                        return;   // TextChanged revient avec le texte remplacé
                    }
                    check();
                };
                check();
                d.Controls.AddRange(new Control[] { l, box, hint, ok, cancel });
                Theme.Apply(d);
                if (d.ShowDialog(this) == DialogResult.OK) CommitCallsign(box.Text);
            }
        }

        // Pseudo validé : retenu, et donné aux pages ouvertes ensuite.
        async void CommitCallsign(string text)
        {
            string name = WebSdrBridge.Clean(text);
            if (name == "" || name == settings.Callsign) return;
            settings.Callsign = name;
            settings.Save();
            UpdateCallsignButton();
            Log.Write("Pseudo/Call : " + ShowCallsign(name));
            try { await ApplyCallsign(); } catch (Exception ex) { Log.Write("Pseudo/Call non installé : " + ex.Message); }
        }

        async System.Threading.Tasks.Task ApplyCallsign()
        {
            CoreWebView2 core = web.CoreWebView2;
            if (core == null) return;
            if (identityScript != null) { core.RemoveScriptToExecuteOnDocumentCreated(identityScript); identityScript = null; }
            string js = WebSdrBridge.Identity(settings.Callsign);
            if (js != null) identityScript = await core.AddScriptToExecuteOnDocumentCreatedAsync(js);
        }

        void OnWebMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            string msg;
            try { msg = e.TryGetWebMessageAsString(); } catch { return; }
            if (msg != null && msg.StartsWith("pcm|")) { OnPcm(msg); return; }
            if (msg != null && msg.StartsWith("out|")) { OnWebOut(msg); return; }
            if (msg == "say|1" || msg == "say|0") { OnTranslateDuck(msg == "say|1"); return; }
            if (msg == "click") { OnPageClick(); return; }
            if (msg == "vol?") { ApplyVolume(); return; }
            if (msg != null && msg.StartsWith("vol|")) { OnPageVolume(msg.Substring(4)); return; }
            if (msg == "kept") { if (reinitPending) { reinitPending = false; ShowStatus(Lang.T("WebSDR relancé : filtre et zoom remis comme avant", "WebSDR restarted: filter and zoom restored")); } return; }
            string[] p = (msg ?? "").Split('|');
            long f;
            if (p.Length < 3 || !long.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out f)) return;
            OnSdrState(p[0], f, p[2], p.Length > 3 && p[3] == "u");
        }

        void Navigate(string url)
        {
            url = (url ?? "").Trim();
            if (url == "" || web.CoreWebView2 == null) return;
            if (!url.Contains("://")) url = "http://" + url;
            autoReinitTries = 0;   // autre WebSDR : la relance automatique a de nouveau ses 3 essais
            try { web.CoreWebView2.Navigate(url); }
            catch (ArgumentException) { ShowStatus(Lang.T("Adresse invalide : ", "Invalid address: ") + url); }
        }

        // Bouton Réinit WebSDR. Clic (total = faux) : la page garde ses réglages (filtre, zoom : __sdrlink.keep), puis
        // est rechargée ; fréquence et mode sont repris comme d'un WebSDR quitté, volume, Mute et notch remis par SDRLink.
        // Clic droit (total = vrai) : cookies et stockage du site effacés, page rouverte sans la partie après « # »
        // (OpenWebRX y garde fréquence et mode) et sans reprise de fréquence : le WebSDR repart comme à la première
        // visite (le pseudo est redonné par SDRLink, le poste impose toujours sa fréquence si la synchro va dans ce sens).
        async void ReinitWebSdr(bool total, bool auto = false)
        {
            CoreWebView2 core = web.CoreWebView2;
            Uri u;
            if (!auto) autoReinitTries = 0;   // relance à la main : la relance automatique a de nouveau ses 3 essais
            if (core == null || !Uri.TryCreate(core.Source ?? "", UriKind.Absolute, out u) || (u.Scheme != "http" && u.Scheme != "https"))
            {
                ShowStatus(Lang.T("Aucun WebSDR ouvert à relancer", "No open WebSDR to restart"));
                return;
            }
            if (!total && auto)
            {
                string kept = "";
                try { kept = await core.ExecuteScriptAsync("window.__sdrlink && window.__sdrlink.keep ? window.__sdrlink.keep() : ''"); }
                catch (Exception ex) { Log.Write("Réinit Auto WebSDR : réglages non lus : " + ex.Message); }
                Log.Write("Réinit Auto WebSDR : plus de son depuis " + settings.AutoReinitSec + " s, rechargement de " + u.Host
                    + " en gardant les réglages " + kept + " (essai " + autoReinitTries + " sur " + AutoReinitMaxTries + ")");
                reinitPending = false;
                resetPending = false;
                core.Reload();
                ShowStatus(autoReinitTries < AutoReinitMaxTries
                    ? Lang.F("Plus de son depuis {0} s : WebSDR relancé automatiquement", "No sound for {0} s: WebSDR restarted automatically", settings.AutoReinitSec)
                    : Lang.F("Plus de son depuis {0} s : WebSDR relancé automatiquement (3e essai, le dernier tant que le son ne revient pas)",
                        "No sound for {0} s: WebSDR restarted automatically (3rd attempt, the last one until the sound comes back)", settings.AutoReinitSec));
                return;
            }
            if (!total)
            {
                string kept = "";
                try { kept = await core.ExecuteScriptAsync("window.__sdrlink && window.__sdrlink.keep ? window.__sdrlink.keep() : ''"); }
                catch (Exception ex) { Log.Write("Réinit WebSDR : réglages non lus : " + ex.Message); }
                Log.Write("Réinit WebSDR : rechargement de " + u.Host + " en gardant les réglages " + kept);
                reinitPending = true;
                resetPending = false;
                core.Reload();
                ShowStatus(Lang.T("WebSDR relancé en gardant ses réglages", "WebSDR restarted keeping its settings"));
                return;
            }
            string origin = u.GetLeftPart(UriPartial.Authority);
            try
            {
                foreach (CoreWebView2Cookie c in await core.CookieManager.GetCookiesAsync(origin + "/")) core.CookieManager.DeleteCookie(c);
                await core.CallDevToolsProtocolMethodAsync("Storage.clearDataForOrigin",
                    "{\"origin\":\"" + origin + "\",\"storageTypes\":\"all\"}");
            }
            catch (Exception ex) { Log.Write("Réinit WebSDR : effacement incomplet pour " + origin + " : " + ex.Message); }
            Log.Write("Réinit WebSDR : réinitialisation totale de " + origin);
            // Le zoom de la page retenu pour ce WebSDR (+ et −) est oublié aussi : affichage d'origine (1.43).
            string zk = HostKey(u.AbsoluteUri);
            if (zk != "" && settings.PageZooms.Remove(zk)) { settings.Save(); Log.Write("Réinit WebSDR : zoom de la page oublié pour " + zk); }
            SetPageZoom(1.0);
            reinitPending = false;
            resetPending = true;
            Navigate(u.GetLeftPart(UriPartial.Query));
            ShowStatus(Lang.T("WebSDR réinitialisé : cookies et réglages du site effacés, page rouverte comme à la première visite",
                "WebSDR reset: site cookies and settings cleared, page reopened as on a first visit"));
        }

        // ---------------------------------------------------------------- Réinit Auto WebSDR

        // Relance automatique (clic droit sur Réinit WebSDR, comme la « Réinitialisation automatique WEBSDR » de PhoneSDRLink) :
        // toutes les 10 s, SDRLink demande à la page depuis combien de temps elle ne produit plus de son (mesuré avant le volume
        // et Mute WebSDR, qui ne comptent donc pas comme une perte). Au-delà du délai choisi, la page est rechargée en gardant
        // ses réglages, comme au clic. 3 essais de suite au plus : le compteur repart quand le son revient, quand on change de
        // WebSDR ou qu'on relance à la main. Volume de la page à zéro ou son bouton « mute » enfoncé : pas de relance
        // (Mute WebSDR et Volume WebSDR de SDRLink, eux, n'empêchent plus la relance depuis la 1.55).
        const int AutoReinitMaxTries = 3;
        static readonly int[] AutoReinitDelays = { 10, 15, 20, 25, 30, 35, 40, 45, 50, 55, 60 };
        System.Windows.Forms.Timer reinitWatch;
        int autoReinitTries;
        bool reinitAsking;

        void StartReinitWatch()
        {
            if (reinitWatch != null) return;
            reinitWatch = new System.Windows.Forms.Timer { Interval = 10000 };   // toutes les 10 s : le plus court délai choisi
            reinitWatch.Tick += delegate { ReinitWatchTick(); };
            reinitWatch.Start();
        }

        async void ReinitWatchTick()
        {
            CoreWebView2 core = web.CoreWebView2;
            if (!settings.AutoReinit || core == null || sdrKind == "" || reinitAsking) return;
            // Mute WebSDR, Volume WebSDR à 0, parole FreeDV ou diversité ne coupent que le son du PC : la mesure se fait avant,
            // et le WebSDR sert toujours (câble SDRLINK, décodeurs, S-mètre). Il est donc relancé quand même (1.55 : un KiwiSDR
            // arrêté après 15 min d'inactivité ne repartait pas avec le volume à 0). Seuls le volume ou le mute de la page l'empêchent.
            string v = null;
            reinitAsking = true;
            try { v = await core.ExecuteScriptAsync("window.__sdrlink && window.__sdrlink.silentMs ? window.__sdrlink.silentMs() + '|' + (window.__sdrlink.heard ? 1 : 0) : '-1|0'"); }
            catch { }
            finally { reinitAsking = false; }
            string[] p = (v ?? "").Trim('"').Split('|');
            double ms;
            if (p.Length != 2 || !double.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out ms)) return;
            // Vrai son entendu depuis l'ouverture de la page et encore présent : de nouveau 3 essais pour la prochaine perte.
            // (Une page rechargée qui ne joue pas encore a aussi un silence court : elle ne remet pas le compteur à zéro.)
            if (p[1] == "1" && ms >= 0 && ms < 5000) autoReinitTries = 0;
            if (!settings.AutoReinit || sdrKind == "" || ms < settings.AutoReinitSec * 1000.0 || autoReinitTries >= AutoReinitMaxTries) return;
            autoReinitTries++;
            ReinitWebSdr(false, true);
        }

        // Bouton : « Réinit WebSDR » ou « Réinit Auto WebSDR » (Auto en marche, autre couleur), toujours à la même largeur.
        void UpdateReinitButton()
        {
            if (btnReinit == null) return;
            string plain = Lang.T("Réinit WebSDR", "Reset WebSDR"), auto = Lang.T("Réinit Auto WebSDR", "Auto Reset WebSDR");
            int w = 0;
            btnReinit.SuspendLayout();
            btnReinit.MinimumSize = MinSz(30);
            foreach (string t in new[] { plain, auto })
            {
                btnReinit.Text = t;
                w = Math.Max(w, btnReinit.GetPreferredSize(Size.Empty).Width);
            }
            btnReinit.MinimumSize = new Size(w, Mh);
            btnReinit.Text = settings.AutoReinit ? auto : plain;
            btnReinit.ResumeLayout();
            Theme.StyleButton(btnReinit);
            if (settings.AutoReinit)
            {
                btnReinit.FlatStyle = FlatStyle.Flat;
                btnReinit.UseVisualStyleBackColor = false;
                btnReinit.BackColor = Color.FromArgb(0, 120, 150);
                btnReinit.ForeColor = Color.White;
                btnReinit.FlatAppearance.BorderColor = Color.FromArgb(0, 80, 105);
            }
            int custom = ColorOf(settings.AutoReinit ? "ReinitAuto" : "ReinitOff");
            if (custom >= 0) PaintCustom(btnReinit, custom);
        }

        // Clic droit : Auto, délai sans son, réinitialisation totale ; les couleurs des deux états sont ajoutées ensuite.
        void FillReinitMenu(ContextMenuStrip m)
        {
            m.Items.Clear();
            ToolStripMenuItem auto = new ToolStripMenuItem(Lang.T("Auto : relancer le WebSDR quand le son est perdu", "Auto: restart the WebSDR when the sound is lost"));
            auto.Checked = settings.AutoReinit;
            auto.Click += delegate { SetAutoReinit(!settings.AutoReinit); };
            m.Items.Add(auto);
            ToolStripMenuItem delay = new ToolStripMenuItem(Lang.F("Délai sans son avant la relance : {0} s", "Time without sound before the restart: {0} s", settings.AutoReinitSec));
            foreach (int s in AutoReinitDelays)
            {
                int sec = s;
                ToolStripMenuItem it = new ToolStripMenuItem(sec + " s");
                it.Checked = settings.AutoReinitSec == sec;
                it.Click += delegate { SetAutoReinitDelay(sec); };
                delay.DropDownItems.Add(it);
            }
            m.Items.Add(delay);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(Lang.T("Réinitialisation totale du WebSDR (comme une première visite)", "Full reset of the WebSDR (as on a first visit)"), null, delegate { ReinitWebSdr(true); });
        }

        void SetAutoReinit(bool on)
        {
            settings.AutoReinit = on;
            settings.Save();
            autoReinitTries = 0;
            Log.Write("Réinit Auto WebSDR : " + (on ? "en marche (" + settings.AutoReinitSec + " s sans son)" : "arrêtée"));
            ShowStatus(on ? Lang.F("Réinit Auto WebSDR : le WebSDR sera relancé après {0} s sans son (3 essais de suite au plus)", "Auto Reset WebSDR: the WebSDR will be restarted after {0} s without sound (3 attempts in a row at most)", settings.AutoReinitSec)
                : Lang.T("Réinit Auto WebSDR arrêtée", "Auto Reset WebSDR off"));
            UpdateReinitButton();
        }

        void SetAutoReinitDelay(int sec)
        {
            settings.AutoReinitSec = sec;
            settings.Save();
            Log.Write("Réinit Auto WebSDR : délai " + sec + " s");
            ShowStatus(Lang.F("Réinit Auto WebSDR : délai sans son {0} s", "Auto Reset WebSDR: time without sound {0} s", sec));
        }

        // Le texte de la barre peut être une adresse, ou le nom d'un favori choisi dans la liste.
        void NavigateFromBar()
        {
            string text = cbUrl.Text.Trim();
            if (OpenShareText(text)) return;   // lien de partage de SDRLink ou de PhoneSDRLink collé (1.46)
            Favorite f = settings.Favorites.Find(delegate(Favorite x) { return x.Name == text; });
            Navigate(f != null ? f.Url : text);
        }

        // ---------------------------------------------------------------- Câble SDRLINK (son du WebSDR vers un câble audio virtuel)

        // Le son du WebSDR est recopié en permanence (tous modes) vers la sortie choisie, typiquement l'entrée
        // d'un câble virtuel (VB-CABLE) ; l'autre bout du câble, nommé SDRLINK, sert d'entrée audio à WSJT-X & co.
        // La recopie se fait avant le volume et les coupures : Mute WebSDR ne la coupe pas.
        void ApplyCable()
        {
            string dev = settings.CableEnabled ? CableDeviceName() : null;
            if (cableSink != null && cableSink.DeviceName != dev) { cableSink.Dispose(); cableSink = null; }
            if (dev != null && cableSink == null)
            {
                cableSink = new AudioSink(dev);
                shownCableError = null;
                Log.Write("Câble SDRLINK : sortie « " + dev + " »");
            }
            string missing = Lang.T("Câble SDRLINK : aucun câble audio virtuel trouvé. Installez VB-CABLE (gratuit) : bouton « Câble SDRLINK ».",
                                    "SDRLINK cable: no virtual audio cable found. Install VB-CABLE (free): \"SDRLINK cable\" button.");
            if (settings.CableEnabled && dev == null) ShowStatus(missing);
            else if (status.Text == missing) ShowStatus("");   // câble désactivé ou trouvé : le message ne vaut plus
            UpdatePageTap();
        }

        // Recopie du son de la page : pour le câble SDRLINK, ou pour FreeDV et SSTV quand ils écoutent le WebSDR.
        // Diversité seule : prélèvement après le notch (l'oreille du WebSDR est filtrée comme le haut-parleur) ; câble et
        // décodeurs gardent le son brut.
        void UpdatePageTap()
        {
            bool raw = cableSink != null || ((freedv != null || DigiRunning || probe != null) && fdvSource == 0);
            // Traduction seule sur le WebSDR : son après notch et réducteur de bruit (plus facile à reconnaître).
            bool trWeb = translator != null && fdvSource == 0;
            // Détection sur la voix du scan (1.74) : même son que la traduction.
            bool lang = LangScan && fdvSource == 0;
            tapPost = !raw && (diversity != null || trWeb || lang);
            SetPageTap(raw || diversity != null || trWeb || lang);
        }

        bool tapPost;

        void SetPageTap(bool on)
        {
            tapShown = on;
            if (web.CoreWebView2 != null)
                web.CoreWebView2.ExecuteScriptAsync("window.__sdrlink && window.__sdrlink.setTap && window.__sdrlink.setTap(" + (on ? "true" : "false") + "," + (on && tapPost ? "true" : "false") + ");");
        }

        string CableDeviceName()
        {
            List<string> devs = AudioSink.OutputDevices();
            if (settings.CableDevice != "" && devs.Contains(settings.CableDevice)) return settings.CableDevice;
            return AudioSink.DefaultDevice();
        }

        // Bouton "Câble SDRLINK" : sortie utilisée, nom SDRLINK du bout enregistrement, installation de VB-CABLE.
        ContextMenuStrip BuildCableMenu()
        {
            ContextMenuStrip m = new ContextMenuStrip();
            m.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e)
            {
                e.Cancel = false;
                m.Items.Clear();
                ToolStripMenuItem title = new ToolStripMenuItem(Lang.T("Sortie recevant le son du WebSDR :", "Output receiving the WebSDR audio:"));
                title.Enabled = false;
                m.Items.Add(title);
                ToolStripMenuItem off = new ToolStripMenuItem(Lang.T("Désactivé", "Off"));
                off.Checked = !settings.CableEnabled;
                off.Click += delegate { settings.CableEnabled = false; ApplyCable(); UpdateCableButton(); };
                m.Items.Add(off);
                string current = settings.CableEnabled ? CableDeviceName() : null;
                foreach (string d in AudioSink.OutputDevices())
                {
                    string dev = d;
                    ToolStripMenuItem it = new ToolStripMenuItem(dev);
                    it.Checked = dev == current;
                    it.Click += delegate
                    {
                        if (!AudioSink.LooksVirtual(dev) && MessageBox.Show(this, Lang.F(
                                "« {0} » ne semble pas être un câble virtuel : le son du WebSDR y sera joué en permanence " +
                                "(et émis, s'il s'agit de la carte son d'émission d'un poste).\n\nUtiliser quand même cette sortie ?",
                                "\"{0}\" does not look like a virtual cable: the WebSDR audio will be played there all the time " +
                                "(and transmitted, if it is a radio's transmit sound card).\n\nUse this output anyway?", dev),
                                "SDRLink", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                        settings.CableDevice = dev;
                        settings.CableEnabled = true;
                        ApplyCable();
                        UpdateCableButton();
                    };
                    m.Items.Add(it);
                }
                m.Items.Add(new ToolStripSeparator());
                AudioEndpoints.Endpoint cap = null;
                try { cap = AudioEndpoints.CaptureOf(current); } catch (Exception ex) { Log.Write("Câble SDRLINK : " + ex.Message); }
                ToolStripMenuItem name = new ToolStripMenuItem(cap == null
                    ? Lang.T("Nommer « SDRLINK » l'autre bout du câble (choisir d'abord un câble virtuel)", "Name the other end of the cable \"SDRLINK\" (pick a virtual cable first)")
                    : Lang.F("Nommer « SDRLINK » l'autre bout du câble (« {0} »)…", "Name the other end of the cable \"SDRLINK\" (\"{0}\")…", cap.FullName));
                name.Enabled = cap != null && cap.Name != CableName;
                AudioEndpoints.Endpoint target = cap;
                name.Click += delegate { NameCableEnd(target); };
                m.Items.Add(name);
                ToolStripMenuItem get = new ToolStripMenuItem(Lang.T("Télécharger VB-CABLE (gratuit, vb-audio.com)…", "Download VB-CABLE (free, vb-audio.com)…"));
                get.Click += delegate
                {
                    try { System.Diagnostics.Process.Start("https://vb-audio.com/Cable/"); } catch { }
                };
                m.Items.Add(get);
            };
            m.Items.Add("-");   // contenu construit à l'ouverture (liste des sorties à jour)
            return m;
        }

        const string CableName = "SDRLINK";

        // Renomme le bout "enregistrement" du câble, comme le panneau Son de Windows (droits d'administrateur si besoin).
        void NameCableEnd(AudioEndpoints.Endpoint cap)
        {
            // Câble déjà renommé par l'utilisateur : il sert sans doute déjà à autre chose.
            if (!(cap.Name ?? "").StartsWith("CABLE", StringComparison.OrdinalIgnoreCase) && MessageBox.Show(this, Lang.F(
                    "Ce câble a déjà été renommé « {0} » : il sert peut-être déjà à un autre logiciel (VoiceMeeter…). " +
                    "Le renommer en « {1} » obligera à le choisir à nouveau dans ces logiciels.\n\nContinuer ?",
                    "This cable was already renamed \"{0}\": it may already be used by other software (VoiceMeeter…). " +
                    "Renaming it \"{1}\" means selecting it again in that software.\n\nContinue?", cap.Name, CableName),
                    "SDRLink", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            if (MessageBox.Show(this, Lang.F(
                    "Le périphérique d'enregistrement « {0} » va être renommé « {1} ».\n\n" +
                    "Il apparaîtra sous ce nom dans les entrées audio de WSJT-X, JTDX, fldigi… (à redémarrer). " +
                    "Windows peut demander l'autorisation d'administrateur.\n\nContinuer ?",
                    "The recording device \"{0}\" will be renamed \"{1}\".\n\n" +
                    "It will show under this name in the audio inputs of WSJT-X, JTDX, fldigi… (restart them). " +
                    "Windows may ask for administrator permission.\n\nContinue?", cap.FullName, CableName),
                    "SDRLink", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            int hr;
            try { hr = AudioEndpoints.SetName(cap.Id, CableName); }
            catch (Exception ex) { hr = Marshal.GetHRForException(ex); }
            if (hr == AudioEndpoints.E_ACCESSDENIED)
            {
                try
                {
                    System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo(Application.ExecutablePath,
                        "--name-endpoint \"" + cap.Id + "\" " + CableName);
                    psi.Verb = "runas";
                    psi.UseShellExecute = true;
                    using (System.Diagnostics.Process p = System.Diagnostics.Process.Start(psi))
                    {
                        p.WaitForExit(30000);
                        hr = p.HasExited ? p.ExitCode : -1;
                    }
                }
                catch (System.ComponentModel.Win32Exception) { hr = AudioEndpoints.E_ACCESSDENIED; }   // autorisation refusée
            }
            Log.Write("Câble SDRLINK : renommage de « " + cap.FullName + " » -> " + (hr == 0 ? "OK" : "erreur 0x" + hr.ToString("X8")));
            if (hr == 0)
                MessageBox.Show(this, Lang.F("C'est fait : l'entrée audio s'appelle maintenant « {0} ». Redémarrez WSJT-X pour la voir.",
                                             "Done: the audio input is now called \"{0}\". Restart WSJT-X to see it.", CableName),
                    "SDRLink", MessageBoxButtons.OK, MessageBoxIcon.Information);
            else
                MessageBox.Show(this, Lang.F("Le renommage n'a pas abouti ({0}).\n\n" +
                                             "À la main : Panneau de configuration Son › onglet Enregistrement › « {1} » › Propriétés › nom.",
                                             "Renaming failed ({0}).\n\n" +
                                             "By hand: Sound control panel › Recording tab › \"{1}\" › Properties › name.",
                                             hr == AudioEndpoints.E_ACCESSDENIED ? Lang.T("autorisation refusée", "permission denied") : Lang.T("erreur", "error") + " 0x" + hr.ToString("X8"),
                                             cap.FullName),
                    "SDRLink", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        void UpdateCableButton()
        {
            bool on = settings.CableEnabled && cableSink != null;
            btnCable.Text = Lang.T("Câble SDRLINK", "SDRLINK cable") + (on ? " ▾" : Lang.T(" (arrêt) ▾", " (off) ▾"));
            PaintKeyed(btnCable, on ? "CableOn" : "CableOff");
        }

        // Bloc audio de la page ("pcm|fréquence|base64") à recopier vers le câble, et à décoder si FreeDV ou SSTV écoute le WebSDR.
        void OnPcm(string msg)
        {
            bool toDec = DecodingOn && fdvSource == 0;
            DiversityMixer div = diversity;
            if (cableSink == null && !toDec && div == null) return;
            int a = msg.IndexOf('|'), b = msg.IndexOf('|', a + 1);
            int rate;
            if (b < 0 || !int.TryParse(msg.Substring(a + 1, b - a - 1), out rate)) return;
            byte[] pcm;
            try { pcm = Convert.FromBase64String(msg.Substring(b + 1)); }
            catch (FormatException) { return; }
            if (toDec || div != null)
            {
                float[] f = new float[pcm.Length / 2];
                for (int i = 0; i < f.Length; i++) f[i] = (short)(pcm[2 * i] | pcm[2 * i + 1] << 8) / 32768f;
                if (toDec) DecodeFeed(rate, f, f.Length);
                if (div != null) div.FeedA(rate, f, f.Length);
            }
            if (cableSink == null) return;
            cableSink.Write(rate, pcm);
            if (cableSink.Error != shownCableError)
            {
                shownCableError = cableSink.Error;
                ShowStatus(shownCableError == null
                    ? Lang.F("Câble SDRLINK : son du WebSDR envoyé vers « {0} »", "SDRLINK cable: WebSDR audio sent to \"{0}\"", cableSink.DeviceName)
                    : Lang.F("Câble SDRLINK : « {0} » : {1}", "SDRLINK cable: \"{0}\": {1}", cableSink.DeviceName, shownCableError));
            }
        }
        string shownCableError;


        // ---------------------------------------------------------------- Volume du WebSDR

        // Nouvelle page : on reprend le volume mémorisé de ce favori (ou le volume des pages hors favoris).
        void OnPageChanged(string url)
        {
            // Volume mémorisé : celui du favori de la liste affichée, sinon celui d'une autre liste.
            currentFav = FavoriteInCurrentList(url) ?? settings.Favorites.Find(delegate(Favorite f) { return f.Matches(url); });
            int v = currentFav != null && currentFav.Volume >= 0 ? currentFav.Volume : settings.DefaultVolume;
            sdrVolume = Math.Max(0, Math.Min(100, v));
            if (!volumeShowsFdv) ShowVolumeSlider(sdrVolume);   // pendant la parole FreeDV, le curseur garde le volume FreeDV
            ApplyVolume();
        }

        void ShowVolumeSlider(int v)
        {
            volumeLoading = true;
            trkVolume.Value = Math.Max(0, Math.Min(100, v));
            volumeLoading = false;
            lblVolume.Text = trkVolume.Value + " %";
        }

        void OnVolumeChanged()
        {
            lblVolume.Text = trkVolume.Value + " %";
            if (volumeLoading) return;
            if (volumeShowsFdv)
            {
                // Parole FreeDV : le curseur règle le volume FreeDV (mémorisé à part), pas celui du WebSDR.
                settings.FreeDvVolume = trkVolume.Value;
                if (freedv != null) freedv.Volume = settings.FreeDvVolume / 100f;
                return;
            }
            sdrVolume = trkVolume.Value;
            if (currentFav != null) currentFav.Volume = sdrVolume;
            else settings.DefaultVolume = sdrVolume;
            ApplyVolume();
        }

        void SetVolumeCouple(bool on)
        {
            settings.VolumeCouple = on;
            settings.Save();
            ApplyVolume();
            ShowStatus(on ? Lang.T("Volume WebSDR couplé au volume de la page (websdr.org, KiwiSDR, OpenWebRX, UberSDR, PhantomSDR)",
                                   "WebSDR volume linked to the page volume (websdr.org, KiwiSDR, OpenWebRX, UberSDR, PhantomSDR)")
                          : Lang.T("Volume WebSDR réglé par SDRLink seul, volume de la page laissé tel quel",
                                   "WebSDR volume set by SDRLink alone, page volume left as is"));
        }

        // Curseur de volume de la page bougé par l'utilisateur (couplage, 1.82) : le curseur Volume WebSDR le suit et le
        // garde pour ce favori, comme s'il avait été bougé dans SDRLink.
        void OnPageVolume(string s)
        {
            int n;
            if (!settings.VolumeCouple || !int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) return;
            n = Math.Max(0, Math.Min(100, n));
            if (n == sdrVolume) return;
            sdrVolume = n;
            if (currentFav != null) currentFav.Volume = sdrVolume;
            else settings.DefaultVolume = sdrVolume;
            if (!volumeShowsFdv) ShowVolumeSlider(sdrVolume);
            ApplyVolume(false);
        }

        // Le curseur passe au volume FreeDV au début de la parole FreeDV, et revient au volume du WebSDR à sa fin (1.45).
        void ShowFreeDvVolume(bool fdv)
        {
            if (volumeShowsFdv == fdv) return;
            volumeShowsFdv = fdv;
            ShowVolumeSlider(fdv ? settings.FreeDvVolume : sdrVolume);
            ShowVolumeCaption();
        }

        void ShowVolumeCaption()
        {
            lblVolumeCaption.Text = volumeShowsFdv ? Lang.T("Volume FreeDV :", "FreeDV volume:") : Lang.T("Volume WebSDR :", "WebSDR volume:");
            tips.SetToolTip(trkVolume, volumeShowsFdv
                ? Lang.T("Volume de la parole FreeDV (mémorisé à part du volume du WebSDR, réglable seulement pendant la parole FreeDV)", "Volume of the FreeDV speech (kept apart from the WebSDR volume, adjustable only while FreeDV speech is played)")
                : Lang.T("Volume du WebSDR (mémorisé pour chaque favori)", "WebSDR volume (kept for each favorite)"));
        }

        // pushPage : le volume de SDRLink est aussi donné au curseur de volume de la page (couplage, 1.82) ; faux quand
        // le changement vient justement de la page.
        void ApplyVolume(bool pushPage = true)
        {
            lblVolume.Text = trkVolume.Value + " %";
            UpdateDiversityGains();
            if (web.CoreWebView2 == null) return;
            // Parole FreeDV jouée, diversité, scan avec détection sur la voix (1.74) : page muette.
            double v = sdrMuted || txPageMuted || (fdvVoice && fdvSource == 0) || diversity != null || LangScan || orderDuck ? 0 : sdrVolume / 100.0;
            web.CoreWebView2.ExecuteScriptAsync(string.Format(CultureInfo.InvariantCulture,
                "if (window.__sdrlink) {{ __sdrlink.setVolCouple({0}); {1}__sdrlink.setVolume({2}); }}",
                settings.VolumeCouple ? "true" : "false",
                pushPage && settings.VolumeCouple ? string.Format(CultureInfo.InvariantCulture, "__sdrlink.setPageVolume({0}); ", sdrVolume / 100.0) : "",
                v));
            web.CoreWebView2.ExecuteScriptAsync(WebOutScript());   // 1.81 : carte son et renfort du WebSDR
            if (settings.WebOutId.Length == 0) StopWebOut();
        }

        // ---------------------------------------------------------------- Volume et coupure du son du poste

        void ToggleRigMute()
        {
            if (worker == null) { ShowStatus(Lang.T("Mute TX : connectez d'abord le poste", "Mute TRX: connect the rig first")); return; }
            if (rigAfSupported != 1)
            {
                ShowStatus(Lang.T("Volume du poste non disponible avec ce poste ou cette interface ; émetteur commandé en TCI (Brick SDR, Thetis…) : clic droit sur Mute TX",
                                     "Rig volume not available with this rig or interface; transceiver controlled by TCI (Brick SDR, Thetis…): right-click Mute TRX"));
                return;
            }
            rigMuted = !rigMuted;
            if (!RigSpeakerSilenced) worker.SetAfGain(rigMuted ? 0 : trkRigVolume.Value);
            Log.Write(rigMuted ? "Son du poste coupé (gain BF à 0)" : "Son du poste rétabli à " + trkRigVolume.Value + " %");
            UpdateMuteButtons();
            // Diversité sur le poste (1.46) : son haut-parleur est déjà coupé, son oreille continue ; Mute TX vaudra à l'arrêt.
            if (divRigSilenced)
                ShowStatus(rigMuted
                    ? Lang.T("Mute TX : le poste restera muet après la diversité ; pendant la diversité, son son reste dans l'oreille (Volume TX règle son niveau)", "Mute TRX: the rig will stay muted after diversity; during diversity its audio stays in the ear (TRX volume sets its level)")
                    : Lang.T("Mute TX retiré : le poste reprendra son volume après la diversité", "Mute TRX released: the rig will get its volume back after diversity"));
        }

        // ---------------------------------------------------------------- FreeDV auto (bouton après « Rechercher des WebSDR »)

        // Coché : le son écouté est décodé en permanence (FreeDvEngine, son tel que reçu, USB ou LSB) ; dès que de la parole sort,
        // le son brut de cette réception est coupé et la parole jouée, puis tout revient 1,5 s après la fin. Une seule
        // réception est décodée : le poste (carte son de REC) si Mute TX n'est pas actif, sinon le WebSDR si Mute WebSDR
        // n'est pas actif, sinon ExpertSDR, sinon HDSDR (capture par programme). Décoché : rien ne tourne, DLL non chargée.
        Button btnFreeDv;
        FreeDvEngine freedv;
        AudioTap fdvTap;
        int fdvSource = -2;          // même numérotation que ⇄ : 0 WebSDR, 1 poste, 2 ExpertSDR, 3 HDSDR ; -1 aucune ; -2 décodage arrêté
        bool fdvVoice;               // parole FreeDV en cours
        System.Windows.Forms.Timer fdvTimer;

        bool RigMonitorMuted { get { return rigMuted || (fdvVoice && fdvSource == 1) || (diversity != null && divSource == 1) || trDucking || orderDuck || LangScan; } }

        string FreeDvName { get { return "RADE " + (settings.FreeDvV2 ? "V2" : "V1"); } }

        string FreeDvSourceName(int i)
        {
            return i == 0 ? "WebSDR" : i == 1 ? Lang.T("poste", "rig") : i == 2 ? "ExpertSDR" : i == 3 ? "HDSDR" : i == 4 ? "ColibrinanoLink" : "—";
        }

        void SetFreeDv(bool on)
        {
            if (on)
            {
                string err = FreeDvNative.Load();
                if (err != null) { ShowStatus(Lang.F("FreeDV : décodeur indisponible ({0})", "FreeDV: decoder not available ({0})", err)); return; }
            }
            settings.FreeDvAuto = on;
            settings.Save();
            Log.Write("FreeDV auto : " + (on ? "activé (" + FreeDvName + ")" : "désactivé"));
            ShowStatus(on
                ? Lang.F("FreeDV auto ({0}) : la parole sera décodée dès qu'un signal FreeDV est reçu", "FreeDV auto ({0}): speech will be decoded as soon as a FreeDV signal is received", FreeDvName)
                : Lang.T("FreeDV auto arrêté", "FreeDV auto off"));
            UpdateFreeDv();
        }

        void SetFreeDvVersion(bool v2)
        {
            settings.FreeDvV2 = v2;
            settings.Save();
            Log.Write("FreeDV : " + FreeDvName);
            ShowStatus(Lang.F("FreeDV : {0}", "FreeDV: {0}", FreeDvName + (v2 ? Lang.T(" (FreeDV 3, en développement)", " (FreeDV 3, under development)") : "")));
            UpdateFreeDv();
            UpdateFreeDvButton();
        }

        void UpdateFreeDvButton()
        {
            if (btnFreeDv == null || settings == null) return;
            btnFreeDv.Text = "FreeDV auto " + (settings.FreeDvV2 ? "V2" : "V1");
            if (fdvVoice) { btnFreeDv.BackColor = Color.FromArgb(255, 140, 0); btnFreeDv.ForeColor = Color.Black; btnFreeDv.FlatAppearance.BorderColor = Color.FromArgb(200, 100, 0); }
            else if (settings.FreeDvAuto) { btnFreeDv.BackColor = Color.FromArgb(0, 120, 60); btnFreeDv.ForeColor = Color.White; btnFreeDv.FlatAppearance.BorderColor = Color.FromArgb(0, 150, 75); }
            else { btnFreeDv.BackColor = Theme.ButtonBack; btnFreeDv.ForeColor = Theme.Fore; btnFreeDv.FlatAppearance.BorderColor = Theme.Border; }
        }

        // Toutes les 500 ms tant que FreeDV auto ou SSTV est coché, et à chaque changement de réglage.
        // Les deux décodeurs écoutent la même réception (une seule capture).
        void UpdateFreeDv()
        {
            RefreshNotch();   // FreeDV ou décodeur mis en marche / arrêté : notch coupé ou remis selon ses options
            if (!settings.FreeDvAuto) StopFreeDvEngine();
            else
            {
                if (freedv != null && freedv.V2 != settings.FreeDvV2) StopFreeDvEngine();
                if (freedv == null)
                {
                    if (FreeDvNative.Load() != null) { settings.FreeDvAuto = false; UpdateFreeDvButton(); }
                    else
                    {
                        FreeDvEngine e = new FreeDvEngine(settings.FreeDvV2);
                        e.Volume = settings.FreeDvVolume / 100f;
                        e.VoiceChanged += delegate(bool on, int snr) { BeginInvokeSafe(delegate { if (freedv == e) OnFreeDvVoice(on, snr); }); };
                        freedv = e;
                        Log.Write("FreeDV : décodage démarré (" + FreeDvName + ")");
                    }
                }
            }
            UpdateDigiEngine();
            TranslateTick();
            if (!DecodingOn) { StopDecodeSource(); UpdateFreeDvButton(); UpdateSstvButton(); return; }
            if (fdvTimer == null)
            {
                fdvTimer = new System.Windows.Forms.Timer { Interval = 500 };
                fdvTimer.Tick += delegate { UpdateFreeDv(); };
            }
            if (!fdvTimer.Enabled) fdvTimer.Start();
            // Scan sur la voix (1.74) : la réception choisie au départ du scan est gardée jusqu'à son arrêt.
            int src = LangScan && scanSrc >= -1 ? scanSrc : Transmitting && fdvSource >= -1 ? fdvSource : PickFreeDvSource();
            if (src != fdvSource) SwitchFreeDvSource(src);
            if (freedv != null)
            {
                freedv.OutputMuted = Transmitting || DecodeSourceMuted;
                if (fdvVoice) status.Text = VoiceText(freedv.Snr);   // SNR tenu à jour, sans remplir l'historique
            }
            UpdateFreeDvButton();
            DigiTick();
        }

        string VoiceText(int snr)
        {
            return Lang.F("FreeDV {0} : parole décodée ({1}, SNR {2} dB)", "FreeDV {0}: speech decoded ({1}, SNR {2} dB)",
                FreeDvName, FreeDvSourceName(fdvSource), snr);
        }

        // Priorité : le poste, puis le WebSDR, puis ExpertSDR, puis HDSDR (seulement une réception écoutée).
        int PickFreeDvSource()
        {
            if (worker != null && rigAfSupported == 1 && !rigMuted && settings.RecCardId.Length > 0) return 1;
            if (!sdrMuted && web.CoreWebView2 != null) return 0;
            if (EsdrAvailable && !esdrMuted && esdrPids.Count > 0) return 2;
            if (hdsdrWin && !hdsdrMuted && hdsdrPids.Count > 0 && AudioTap.ProcessCaptureWorks) return 3;   // Windows 11 seulement (muet sous Windows 10)
            // Toutes les réceptions coupées : le décodage continue sur le poste ou le WebSDR (le son reste coupé ; leur coupure
            // n'arrête pas le son capturé). ExpertSDR et HDSDR coupés ne donnent plus rien à capturer.
            if (fdvSource == 1 && worker != null && settings.RecCardId.Length > 0) return 1;
            if (fdvSource == 0 && web.CoreWebView2 != null) return 0;
            if (worker != null && rigAfSupported == 1 && settings.RecCardId.Length > 0) return 1;
            if (web.CoreWebView2 != null) return 0;
            return -1;
        }

        // Le décodage écoute une réception coupée (toutes le sont) : la parole FreeDV n'est pas jouée.
        bool DecodeSourceMuted { get { return (fdvSource == 0 && sdrMuted) || (fdvSource == 1 && rigMuted); } }

        void SwitchFreeDvSource(int src)
        {
            EndFreeDvVoice();
            if (fdvTap != null) { fdvTap.Stop(); fdvTap = null; }
            fdvSource = src;
            FreeDvEngine fe = freedv;
            if (fe != null) fe.Reset();
            if (translator != null) translator.Reset();
            DigiReset();
            UpdatePageTap();
            if (src == 1) fdvTap = AudioTap.ForRigCard(settings.RecCardId, settings.RecCardName, DecodeFeed);
            // ExpertSDR : son de réception par TCI (la capture d'un programme ne rend que du silence sous Windows 10).
            else if (src == 2) fdvTap = new AudioTap(settings.EsdrTciPort, FreeDvSourceName(src), DecodeFeed);
            else if (src == 3 || src == 4)   // 4 : ColibrinanoLink, seulement pour le scan sur la voix (1.74), Windows 11
            {
                int pid = RootProcess(src == 3 ? hdsdrPids.Keys : colibriPids.Keys);
                if (pid != 0) fdvTap = new AudioTap(null, pid, FreeDvSourceName(src), DecodeFeed);
            }
            if (fdvTap != null)
            {
                AudioTap t = fdvTap;
                t.Problem += delegate(string msg)
                {
                    BeginInvokeSafe(delegate
                    {
                        if (fdvTap != t || msg == null) return;
                        Log.Write(DecodersName + " : capture de « " + t.Name + " » : " + msg);
                        ShowStatus(Lang.F("{0} : {1} : son indisponible ({2})", "{0}: {1}: audio not available ({2})", DecodersName, t.Name, msg));
                    });
                };
            }
            Log.Write(DecodersName + " : décodage de " + (src < 0 ? "aucune réception (toutes coupées)" : FreeDvSourceName(src)));
        }

        bool DecodingOn { get { return freedv != null || DigiRunning || probe != null || translator != null || LangScan; } }

        string DecodersName { get { if (freedv == null && !DigiRunning && probe == null) return translator == null && LangScan ? Lang.T("Détection sur la voix", "Voice detection") : Lang.T("Traduction", "Translation"); string d = digiRun != null ? DigiName(digiRun) : DigiName(CurDigiMode); return freedv != null && DigiRunning ? "FreeDV / " + d : DigiRunning ? d : "FreeDV"; } }

        // Son de la réception décodée (fil de capture, ou page WebSDR) vers les décodeurs en marche.
        void DecodeFeed(int rate, float[] x, int n)
        {
            FreeDvEngine fe = freedv;
            if (fe != null) fe.Feed(rate, x, n);
            DigiFeed(rate, x, n);
            ModeProbe pr = probe;
            if (pr != null) pr.Feed(rate, x, n);
            Translator tr = translator;
            if (tr != null) tr.Feed(rate, x, n);
            LangCapture lc = langCap;   // scan sur la voix (1.74) : écoute d'une fréquence, et S/N hors WebSDR
            if (lc != null) lc.Feed(rate, x, n);
            SnrMeter sm = scanSnr;
            if (sm != null) sm.Feed(rate, x, n);
        }

        // Programme le plus ancien du groupe (le principal ; ses sous-processus sont capturés avec lui).
        static int RootProcess(IEnumerable<int> pids)
        {
            int best = 0;
            DateTime first = DateTime.MaxValue;
            foreach (int pid in pids)
            {
                try
                {
                    DateTime t = System.Diagnostics.Process.GetProcessById(pid).StartTime;
                    if (t < first) { first = t; best = pid; }
                }
                catch { }
            }
            return best;
        }

        void OnFreeDvVoice(bool on, int snr)
        {
            if (!on) { EndFreeDvVoice(); ShowStatus(Lang.T("FreeDV : fin de la parole, retour au son normal", "FreeDV: end of speech, back to normal audio")); UpdateFreeDvButton(); return; }
            fdvVoice = true;
            ShowFreeDvVolume(true);
            // Son brut coupé pour le WebSDR (volume de la page) et le poste (écoute sur le PC). Pas pour ExpertSDR ni HDSDR :
            // la capture par programme de Windows ne reçoit plus rien d'un programme coupé dans le mélangeur.
            if (fdvSource == 0) ApplyVolume();
            else if (fdvSource == 1) UpdateRigMonitor();
            Log.Write("FreeDV : parole décodée (" + FreeDvName + ", " + FreeDvSourceName(fdvSource) + ", SNR " + snr + " dB" + ")");
            ShowStatus(VoiceText(snr));
            UpdateFreeDvButton();
        }

        // Fin de la parole (ou arrêt) : le son brut de la réception revient.
        void EndFreeDvVoice()
        {
            bool was = fdvVoice;
            fdvVoice = false;
            ShowFreeDvVolume(false);
            if (was) { ApplyVolume(); UpdateRigMonitor(); }
        }

        void StopFreeDvEngine()
        {
            EndFreeDvVoice();
            if (freedv == null) return;
            FreeDvEngine e = freedv;
            freedv = null;
            e.Stop();
            Log.Write("FreeDV : décodage arrêté");
        }

        // Plus aucun décodeur : capture arrêtée.
        void StopDecodeSource()
        {
            if (fdvTimer != null) fdvTimer.Stop();
            if (fdvTap != null) { fdvTap.Stop(); fdvTap = null; }
            fdvSource = -2;
            UpdatePageTap();
        }

        // Fermeture de SDRLink : les deux décodeurs.
        void StopDecoders()
        {
            StopFreeDvEngine();
            StopDigiEngine();
            StopDecodeSource();
        }

        // ---------------------------------------------------------------- Écoute du poste sur le PC (clic droit sur Mute TX)

        // Son de l'entrée de la carte son du poste (la même que celle de REC) rejoué dans les haut-parleurs, quand l'option
        // est cochée, le poste connecté avec Mute TX affiché et Mute TX pas actif. Mute TX actif (à la main, par ⇄ ou en
        // émission) : la carte reste ouverte, rien n'est joué.
        RigMonitor rigMonitor;
        bool rigMonitorTrouble;

        bool RigCardPresent()
        {
            if (settings.RecCardId.Length == 0) return false;
            if (RigTci.Is(settings.RecCardId)) return true;   // son du poste par TCI (1.68)
            try { return AudioEndpoints.All().Exists(e => e.Capture && e.Id == settings.RecCardId); }
            catch (Exception ex) { Log.Write("Écoute du poste : lecture des cartes son impossible : " + ex.Message); return false; }
        }

        void FillRigMonitorMenu(ContextMenuStrip m)
        {
            m.Items.Clear();
            string card = settings.RecCardId.Length > 0 ? RigCardName : Lang.T("carte son à choisir", "sound card to choose");
            ToolStripMenuItem on = new ToolStripMenuItem(Lang.F("Écouter aussi le poste sur le PC ({0})", "Also hear the rig on the PC ({0})", card));
            on.Checked = settings.RigMonitor;
            on.Click += delegate { SetRigMonitor(!settings.RigMonitor); };
            m.Items.Add(on);
            // 1.68 : pendant l'écoute sur le PC, la BF du poste est mise à 0 (le son ne sort plus que du PC).
            ToolStripMenuItem muteRig = new ToolStripMenuItem(Lang.T("Mute le TX lorsque écoute le poste sur PC", "Mute the TRX while hearing the rig on the PC"));
            muteRig.Checked = settings.RigMonitorMuteRig;
            muteRig.Click += delegate
            {
                settings.RigMonitorMuteRig = !settings.RigMonitorMuteRig;
                settings.Save();
                Log.Write("Mute TX pendant l'écoute du poste sur le PC : " + (settings.RigMonitorMuteRig ? "oui" : "non"));
                ShowStatus(settings.RigMonitorMuteRig
                    ? Lang.T("Pendant l'écoute du poste sur le PC, la BF du poste est mise à 0", "While the rig is heard on the PC, the rig's AF gain is set to 0")
                    : Lang.T("La BF du poste n'est plus coupée pendant l'écoute sur le PC", "The rig's AF gain is no longer cut while hearing it on the PC"));
                UpdateMonRigSilence();
            };
            m.Items.Add(muteRig);
            ToolStripMenuItem moniOff = new ToolStripMenuItem(Lang.T("Désactiver le Monitoring lorsque écoute le poste sur PC", "Turn the rig's Monitor off while hearing the rig on the PC"));
            moniOff.Checked = settings.RigMonitorMoniOff;
            moniOff.Click += delegate
            {
                settings.RigMonitorMoniOff = !settings.RigMonitorMoniOff;
                settings.Save();
                Log.Write("MONI éteint pendant l'écoute du poste sur le PC : " + (settings.RigMonitorMoniOff ? "oui" : "non"));
                ShowStatus(settings.RigMonitorMoniOff
                    ? Lang.T("Pendant l'écoute du poste sur le PC, la touche MONI du poste est éteinte (puis remise comme avant)", "While the rig is heard on the PC, the rig's MONI is off (then put back as before)")
                    : Lang.T("La touche MONI du poste n'est plus touchée pendant l'écoute sur le PC", "The rig's MONI is no longer touched while hearing it on the PC"));
                UpdateMonMoni();
            };
            m.Items.Add(moniOff);
            ToolStripMenuItem pick = new ToolStripMenuItem(Lang.T("Carte son du poste…", "Rig sound card…"));
            pick.Click += delegate { AskRigCard(); };
            m.Items.Add(pick);
            AddOutputItems(m, false);   // 1.81 : carte son de sortie et renfort de l'écoute sur le PC
            // Mute TX et Volume TX par une liaison TCI à part (1.56) : commandes TCI standard, pour tout émetteur commandé en TCI
            // (Thetis pour un Brick SDR ou un Hermes-Lite, ExpertSDR…), quelle que soit l'interface choisie pour le poste.
            m.Items.Add(new ToolStripSeparator());
            AddRigTciItems(m);
        }

        // « Émetteur commandé par TCI » et « Port TCI de l'émetteur-récepteur… » : clic droit sur Mute TX, et sur Volume TX (1.68).
        void AddRigTciItems(ContextMenuStrip m)
        {
            ToolStripMenuItem tci = new ToolStripMenuItem(Lang.F("Émetteur commandé par TCI (port {0})", "Transceiver controlled by TCI (port {0})", settings.RigAfTciPort));
            tci.Checked = settings.RigAfTci;
            tci.Click += delegate { SetRigAfTci(!settings.RigAfTci); };
            m.Items.Add(tci);
            ToolStripMenuItem tciPort = new ToolStripMenuItem(Lang.T("Port TCI de l'émetteur-récepteur…", "Transceiver TCI port…"));
            tciPort.Click += delegate
            {
                int p = AskTciPort(Lang.T("Port TCI de l'émetteur-récepteur", "Transceiver TCI port"),
                    Lang.T("Port du serveur TCI (Thetis, ExpertSDR…) :", "TCI server port (Thetis, ExpertSDR…):"), settings.RigAfTciPort);
                if (p < 0 || p == settings.RigAfTciPort) return;
                settings.RigAfTciPort = p;
                settings.Save();
                Log.Write("Port TCI de l'émetteur-récepteur : " + p);
                ApplyRigAfTci();
                RestartRigTciAudio();
            };
            m.Items.Add(tciPort);
        }

        // Son du poste par TCI (1.68) : hôte et port du serveur TCI. Interface TCI : les siens ; sinon le port TCI de
        // l'émetteur-récepteur (clic droit sur Mute TX ou Volume TX), sur cet ordinateur.
        void InitRigTci()
        {
            RigTci.Host = () => settings.Interface == 2 ? settings.TciHost : "127.0.0.1";
            RigTci.Port = () => settings.Interface == 2 ? settings.TciPort : settings.RigAfTciPort;
        }

        string RigTciCardLabel
        {
            get { return Lang.F("Port TCI de l'émetteur-récepteur ({0})", "Transceiver TCI port ({0})", RigTci.Host() + ":" + RigTci.Port()); }
        }

        // Nom de la carte son du poste pour les menus et messages.
        string RigCardName { get { return RigTci.Is(settings.RecCardId) ? RigTciCardLabel : settings.RecCardName; } }

        // Port changé : l'écoute du poste par TCI repart sur le nouveau port (REC, diversité et décodeurs le prennent au prochain départ).
        void RestartRigTciAudio()
        {
            if (!RigTci.Is(settings.RecCardId) || rigMonitor == null) return;
            StopRigMonitor();
            UpdateRigMonitor();
        }

        // Clic droit sur Mute TX > « Émetteur commandé par TCI » (1.56) : Mute TX et Volume TX par le serveur TCI (commandes
        // standard « volume »), quelle que soit l'interface du poste. Pour un Brick SDR ou un Hermes-Lite piloté par Thetis.
        void SetRigAfTci(bool on)
        {
            settings.RigAfTci = on;
            settings.Save();
            Log.Write("Volume du poste par TCI : " + (on ? "activé (port " + settings.RigAfTciPort + ")" : "désactivé (interface du poste)"));
            ShowStatus(on
                ? Lang.F("Mute TX et Volume TX par TCI (port {0})", "Mute TRX and TRX volume over TCI (port {0})", settings.RigAfTciPort)
                : Lang.T("Mute TX et Volume TX par l'interface du poste", "Mute TRX and TRX volume through the rig interface"));
            ApplyRigAfTci();
        }

        // Le volume est relu tout de suite par la nouvelle voie (Mute TX et Volume TX apparaissent ou se grisent selon la réponse).
        void ApplyRigAfTci()
        {
            if (worker == null) return;
            worker.AfTciPort = settings.RigAfTci ? settings.RigAfTciPort : 0;
            worker.RereadAf();
        }

        // Fenêtre du numéro de port d'un serveur TCI ; -1 si annulée.
        int AskTciPort(string title, string label, int current)
        {
            using (Form f = new Form())
            {
                f.Text = title;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = f.MinimizeBox = false;
                f.ShowInTaskbar = false;
                f.StartPosition = FormStartPosition.CenterParent;
                f.Font = Font;
                f.ClientSize = new Size(360, 92);
                Label l = new Label { Text = label, Location = new Point(12, 18), AutoSize = true };
                NumericUpDown n = new NumericUpDown { Minimum = 1, Maximum = 65535, Value = Math.Max(1, Math.Min(65535, current)), Location = new Point(270, 14), Width = 76 };
                Button ok = new Button { Text = "OK", DialogResult = DialogResult.OK };
                Button cancel = new Button { Text = Lang.T("Annuler", "Cancel"), DialogResult = DialogResult.Cancel };
                ok.SetBounds(180, 52, 80, 28);
                cancel.SetBounds(266, 52, 80, 28);
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                f.Controls.AddRange(new Control[] { l, n, ok, cancel });
                Theme.Apply(f);
                return f.ShowDialog(this) == DialogResult.OK ? (int)n.Value : -1;
            }
        }

        // « Volume TX sur PC » (1.45) : seulement le son de l'écoute du poste rejoué dans les haut-parleurs.
        void OnMonVolumeChanged()
        {
            lblMonVolume.Text = trkMonVolume.Value + " %";
            settings.RigMonitorVolume = trkMonVolume.Value;
            ApplyRigMonitorGain();
        }

        // Pas de carte choisie (ou carte débranchée) : la fenêtre de choix s'ouvre au lieu d'un message d'erreur.
        void SetRigMonitor(bool on)
        {
            if (on && !RigCardPresent() && !AskRigCard()) return;
            settings.RigMonitor = on;
            settings.Save();
            Log.Write("Écoute du poste sur le PC : " + (on ? "activée (" + settings.RecCardName + ")" : "désactivée"));
            ShowStatus(on
                ? Lang.F("Écoute du poste sur le PC : « {0} » est joué dans les haut-parleurs quand Mute TX n'est pas actif",
                         "Rig on the PC: \"{0}\" is played in the speakers when Mute TRX is off", settings.RecCardName)
                : Lang.T("Écoute du poste sur le PC désactivée", "Rig on the PC turned off"));
            UpdateRigMonitor();
        }

        // Fenêtre de choix de la carte son du poste (entrées de Windows) ; c'est aussi celle de REC.
        bool AskRigCard()
        {
            List<AudioEndpoints.Endpoint> cards = new List<AudioEndpoints.Endpoint>();
            try { cards = AudioEndpoints.All().FindAll(e => e.Capture); }
            catch (Exception ex) { Log.Write("Écoute du poste : lecture des cartes son impossible : " + ex.Message); }
            using (Form d = new Form())
            {
                d.Text = Lang.T("Carte son du poste", "Rig sound card");
                d.FormBorderStyle = FormBorderStyle.FixedDialog;
                d.MaximizeBox = d.MinimizeBox = false;
                d.ShowInTaskbar = false;
                d.StartPosition = FormStartPosition.CenterParent;
                d.Font = new Font("Segoe UI", 9f);
                d.ClientSize = new Size(480, 280);
                Label l = new Label { Location = new Point(12, 10), Size = new Size(456, 36),
                    Text = Lang.T("Entrée de Windows qui reçoit le son du poste (par exemple « USB AUDIO CODEC ») ; c'est aussi la carte son du poste de REC :",
                                  "Windows input that receives the rig's audio (for example \"USB AUDIO CODEC\"); it is also REC's rig sound card:") };
                ListBox list = new ListBox { IntegralHeight = false };
                list.SetBounds(12, 50, 456, 180);
                // 1.68 : en tête, le son du poste par TCI (émetteur-récepteur commandé en TCI), puis les entrées de Windows.
                list.Items.Add(RigTciCardLabel);
                foreach (AudioEndpoints.Endpoint e in cards) list.Items.Add(e.FullName ?? e.Name ?? e.Id);
                int ci = cards.FindIndex(e => e.Id == settings.RecCardId);
                list.SelectedIndex = RigTci.Is(settings.RecCardId) ? 0 : ci >= 0 ? ci + 1 : -1;
                if (cards.Count == 0) list.Items.Add(Lang.T("Aucune entrée son trouvée dans Windows", "No sound input found in Windows"));
                Button ok = new Button { Text = "OK", DialogResult = DialogResult.OK };
                Button cancel = new Button { Text = Lang.T("Annuler", "Cancel"), DialogResult = DialogResult.Cancel };
                ok.SetBounds(302, 242, 80, 28);
                cancel.SetBounds(388, 242, 80, 28);
                d.AcceptButton = ok;
                d.CancelButton = cancel;
                Action check = delegate { ok.Enabled = list.SelectedIndex >= 0 && list.SelectedIndex <= cards.Count; };
                list.SelectedIndexChanged += delegate { check(); };
                list.DoubleClick += delegate { if (ok.Enabled) { d.DialogResult = DialogResult.OK; } };
                check();
                d.Controls.AddRange(new Control[] { l, list, ok, cancel });
                Theme.Apply(d);
                if (d.ShowDialog(this) != DialogResult.OK || list.SelectedIndex < 0 || list.SelectedIndex > cards.Count) return false;
                if (list.SelectedIndex == 0) { SetRecCard(RigTci.Id, "TCI"); return true; }
                AudioEndpoints.Endpoint c = cards[list.SelectedIndex - 1];
                SetRecCard(c.Id, c.FullName ?? c.Name ?? c.Id);
                return true;
            }
        }

        void UpdateRigMonitor()
        {
            bool want = settings.RigMonitor && settings.RecCardId.Length > 0 && worker != null && rigAfSupported == 1;
            if (rigMonitor != null && (!want || rigMonitor.CaptureId != settings.RecCardId || (rigMonitor.OutputId ?? "") != settings.RigOutId)) StopRigMonitor();
            if (want && rigMonitor == null)
            {
                RigMonitor mon = new RigMonitor(settings.RecCardId, settings.RigOutId.Length > 0 ? settings.RigOutId : null, RigMonitorMuted, false, "Écoute du poste");
                mon.Problem += msg => BeginInvokeSafe(delegate { if (rigMonitor == mon) OnRigMonitorProblem(msg); });
                rigMonitor = mon;
                rigMonitorTrouble = false;
            }
            if (rigMonitor != null) { rigMonitor.Muted = RigMonitorMuted; ApplyRigMonitorGain(); }
            UpdateMonRigSilence();
            UpdateMonMoni();
            UpdateAudioRow();
        }

        // « Désactiver le Monitoring lorsque écoute le poste sur PC » (1.74) : MONI du poste éteint pendant l'écoute sur le PC,
        // remis à son état d'avant ensuite (le relais du monitoring du FT-2000 claquait en émission avec la BF à 0).
        RigWorker moniWorker;
        bool moniWantOff;

        void UpdateMonMoni()
        {
            if (worker == null) { moniWorker = null; return; }
            bool want = settings.RigMonitorMoniOff && rigMonitor != null;
            if (moniWorker == worker && want == moniWantOff) return;
            moniWorker = worker;
            moniWantOff = want;
            worker.SetMoniOff(want);
        }

        // « Mute le TX lorsque écoute le poste sur PC » (1.68) : écoute sur le PC en marche et option cochée = BF du poste à 0,
        // comme la diversité sur le poste (Volume TX garde sa valeur, rendue quand l'écoute s'arrête ou l'option est décochée).
        bool monRigSilenced;
        bool RigSpeakerSilenced { get { return divRigSilenced || monRigSilenced || scanRigSilenced; } }   // scanRigSilenced : scan sur la voix (1.74)

        void UpdateMonRigSilence()
        {
            bool want = settings.RigMonitorMuteRig && rigMonitor != null && worker != null && rigAfSupported == 1;
            if (want == monRigSilenced) return;
            monRigSilenced = want;
            Log.Write(want ? "Écoute du poste sur le PC : BF du poste à 0" : "Écoute du poste sur le PC : BF du poste rendue");
            if (worker == null || rigAfSupported != 1 || divRigSilenced || scanRigSilenced) return;
            worker.SetAfGain(want || rigMuted ? 0 : trkRigVolume.Value);
        }

        // Carte débranchée ou sortie perdue : un message dans la barre d'état, la lecture reprend seule dès que possible.
        void OnRigMonitorProblem(string msg)
        {
            if (msg == null)
            {
                if (rigMonitorTrouble) ShowStatus(Lang.T("Écoute du poste sur le PC rétablie", "Rig on the PC back"));
                rigMonitorTrouble = false;
                return;
            }
            rigMonitorTrouble = true;
            Log.Write("Écoute du poste : « " + settings.RecCardName + " » : " + msg);
            ShowStatus(Lang.F("Écoute du poste : carte son « {0} » indisponible ({1})", "Rig on the PC: sound card \"{0}\" not available ({1})", settings.RecCardName, CardProblemText(msg)));
        }

        void StopRigMonitor()
        {
            if (rigMonitor == null) return;
            RigMonitor m = rigMonitor;
            rigMonitor = null;
            m.Stop();
            Log.Write("Écoute du poste sur le PC arrêtée");
        }

        void OnRigVolumeChanged()
        {
            lblRigVolume.Text = rigAfSupported == 1 ? trkRigVolume.Value + " %" : "—";
            if (rigVolumeLoading || worker == null || rigAfSupported != 1) return;
            // Bouger le curseur rétablit le son s'il était coupé.
            rigMuted = false;
            if (!RigSpeakerSilenced) worker.SetAfGain(trkRigVolume.Value);
            UpdateMuteButtons();
        }

        // Volume relu sur le poste (à la connexion, puis quand on tourne le bouton du poste).
        void OnRigAfGain(int pct)
        {
            if (worker == null) return;
            if (pct == 0 && rigAfSupported != 1 && settings.RigAfBack > 0) { pct = settings.RigAfBack; Log.Write("Volume du poste rendu après un arrêt brutal : " + pct + " %"); worker.SetAfGain(pct); }
            rigAfSupported = pct < 0 ? 0 : 1;
            // Diversité : le 0 est celui que SDRLink a mis ; un autre volume vient du bouton du poste : il règle l'oreille du poste,
            // et le haut-parleur est refait taire.
            if (RigSpeakerSilenced)
            {
                if (pct > 0)
                {
                    rigVolumeLoading = true;
                    trkRigVolume.Value = Math.Max(0, Math.Min(100, pct));
                    rigVolumeLoading = false;
                    rigMuted = false;
                    worker.SetAfGain(0);
                }
                UpdateRigVolumeControls();
                return;
            }
            if (pct >= 0 && !(rigMuted && pct == 0))
            {
                rigMuted = false;
                rigVolumeLoading = true;
                trkRigVolume.Value = Math.Max(0, Math.Min(100, pct));
                rigVolumeLoading = false;
            }
            RestoreSource(1);
            UpdateRigVolumeControls();
        }

        void UpdateRigVolumeControls()
        {
            bool on = worker != null && rigAfSupported == 1;
            trkRigVolume.Enabled = on;
            UpdateAudioRow();
            lblRigVolume.Text = on ? trkRigVolume.Value + " %" : "—";
            UpdateMuteButtons();
        }

        void UpdateMuteButtons()
        {
            UpdateDiversityGains();
            StyleToggle(btnMuteSdr, sdrMuted, true, "MuteSdr");
            StyleToggle(btnMuteRig, rigMuted, worker != null && rigAfSupported == 1, "MuteRig");
            btnMuteSwap.BackColor = Theme.ButtonBack;   // ⇄ n'est pas une coupure : couleurs ordinaires
            btnMuteSwap.ForeColor = Theme.Fore;
            btnMuteSwap.FlatAppearance.BorderColor = Theme.Border;
            if (ColorOf("Swap") >= 0) PaintCustom(btnMuteSwap, ColorOf("Swap"));
            StyleToggle(btnMuteEsdr, esdrMuted, EsdrAvailable, "MuteEsdr");
            StyleToggle(btnMuteHdsdr, hdsdrMuted, hdsdrWin, "MuteHdsdr");
            UpdateRigMonitor();
            UpdateFreeDvButton();
            UpdateSstvButton();
        }

        // ---------------------------------------------------------------- Bouton ⇄

        // Coupures parcourues par le bouton ⇄ : 0 WebSDR, 1 poste (volume télécommandé), 2 ExpertSDR (s'il répond),
        // 3 HDSDR (s'il joue par le son de Windows).
        const int SwapCount = 4;
        static readonly string[] SwapNamesFr = { "Mute WebSDR", "Mute TX", "Mute ExpertSDR", "Mute HDSDR" };
        static readonly string[] SwapNamesEn = { "Mute WebSDR", "Mute TRX", "Mute ExpertSDR", "Mute HDSDR" };

        bool SwapAvailable(int i)
        {
            if (i == 0) return true;
            if (i == 1) return worker != null && rigAfSupported == 1;
            if (i == 2) return EsdrAvailable;
            return hdsdrWin;
        }

        bool SwapMuted(int i) { return i == 0 ? sdrMuted : i == 1 ? rigMuted : i == 2 ? esdrMuted : hdsdrMuted; }

        void SetSwapMute(int i, bool mute)
        {
            if (SwapMuted(i) == mute) return;
            if (i == 0) { sdrMuted = mute; ApplyVolume(); }
            else if (i == 1) ToggleRigMute();
            else if (i == 2)
            {
                bool? r = SetExpertSdrMute(mute);
                if (!r.HasValue) return;
                esdrMuted = esdrMutedByUs = r.Value;
                Log.Write((esdrMuted ? "Son coupé : " : "Son rétabli : ") + EsdrName + (colibriMsg && esdrPids.Count == 0 ? " (message Windows)" : esdrWin ? " (mélangeur Windows)" : " (TCI)"));
            }
            else SetHdsdrMute(mute);
        }

        // Aucune coupure : toutes coupées. Une seule réception audible : elle est coupée et la suivante rétablie.
        // Tout coupé : la première est rétablie. Plusieurs audibles (sans l'être toutes) : toutes coupées.
        // Les coupures laissées de côté (clic droit, deux au plus) restent coupées : ⇄ permute entre les autres.
        void SwapMutes()
        {
            List<int> used = new List<int>();
            for (int i = 0; i < SwapCount; i++)
            {
                if (!SwapAvailable(i)) continue;
                if (settings.SwapIgnore.Contains(i)) SetSwapMute(i, true);
                else used.Add(i);
            }
            if (used.Count == 1) SetSwapMute(used[0], !SwapMuted(used[0]));
            else if (used.Count > 1)
            {
                List<int> on = used.FindAll(delegate(int i) { return !SwapMuted(i); });
                if (on.Count == 1)
                {
                    int k = used.IndexOf(on[0]);
                    SetSwapMute(on[0], true);
                    SetSwapMute(used[(k + 1) % used.Count], false);
                }
                else if (on.Count == 0) SetSwapMute(used[0], false);
                else foreach (int i in used) SetSwapMute(i, true);
            }
            UpdateEsdrControls();
            UpdateHdsdrControls();
        }

        // Cases à cocher : deux coupures au plus ; les autres sont grisées tant que deux sont cochées.
        void FillSwapMenu(ContextMenuStrip menu)
        {
            menu.Items.Clear();
            ToolStripMenuItem title = new ToolStripMenuItem(Lang.T("Coupures dont ⇄ ne tient pas compte (restent coupées, deux au plus) :", "Mutes ignored by ⇄ (stay muted, two at most):"));
            title.Enabled = false;
            menu.Items.Add(title);
            ToolStripMenuItem none = new ToolStripMenuItem(Lang.T("Aucune", "None"));
            none.Checked = settings.SwapIgnore.Count == 0;
            none.Click += delegate { SetSwapIgnore(-1); };
            menu.Items.Add(none);
            for (int i = 0; i < SwapCount; i++)
            {
                int idx = i;
                ToolStripMenuItem it = new ToolStripMenuItem(Lang.T(SwapNamesFr[i], SwapNamesEn[i]).Replace("ExpertSDR", EsdrName));
                it.Checked = settings.SwapIgnore.Contains(i);
                it.Enabled = it.Checked || settings.SwapIgnore.Count < Settings.MaxSwapIgnore;
                it.Click += delegate { SetSwapIgnore(idx); };
                menu.Items.Add(it);
            }
        }

        // -1 : plus aucune coupure laissée de côté ; sinon coche ou décoche la coupure i (cochée : coupée tout de suite).
        void SetSwapIgnore(int i)
        {
            bool add = false;
            if (i < 0) settings.SwapIgnore.Clear();
            else if (settings.SwapIgnore.Contains(i)) settings.SwapIgnore.Remove(i);
            else if (settings.SwapIgnore.Count < Settings.MaxSwapIgnore) { settings.SwapIgnore.Add(i); settings.SwapIgnore.Sort(); add = true; }
            else return;
            settings.Save();
            Log.Write("Bouton ⇄ : coupures laissées de côté = " + (settings.SwapIgnore.Count == 0 ? "aucune"
                : string.Join(", ", settings.SwapIgnore.ConvertAll(delegate(int k) { return SwapNamesFr[k]; }).ToArray())));
            if (add && SwapAvailable(i)) SetSwapMute(i, true);
            UpdateEsdrControls();
            UpdateHdsdrControls();
        }

        // ---------------------------------------------------------------- HDSDR

        // Processus HDSDR (identifiants relevés à chaque surveillance).
        readonly Dictionary<int, bool> hdsdrPids = new Dictionary<int, bool>();

        bool IsHdsdr(int pid) { return hdsdrPids.ContainsKey(pid); }

        // Toutes les 3 secondes : Mute et Volume HDSDR affichés si le logiciel tourne. Son et volume réglés dans le
        // mélangeur de Windows ; tant que HDSDR n'y a pas de session (pas démarré, ou son sorti par ASIO), ils sont grisés.
        void CheckHdsdr()
        {
            hdsdrRunning = hdsdrPids.Count > 0;
            bool? m = null;
            if (hdsdrRunning)
                try { m = AudioEndpoints.ProcessMute(IsHdsdr, null); } catch (Exception ex) { Log.Write("HDSDR, lecture du son : " + ex.Message); }
            hdsdrWin = m.HasValue;
            if (hdsdrWin)
            {
                hdsdrMuted = m.Value;
                if (!divHdsdrSilenced && !scanHdsdrSilenced) try { ShowHdsdrVolume(AudioEndpoints.ProcessVolume(IsHdsdr, null)); } catch { }   // diversité : -60 dB mis par SDRLink
            }
            else hdsdrMuted = false;
            if (!hdsdrRunning) hdsdrMutedByUs = false;
            UpdateHdsdrControls();
        }

        void UpdateHdsdrControls()
        {
            UpdateAudioRow();
            trkHdsdrVolume.Enabled = hdsdrWin;
            lblHdsdrVolume.Text = hdsdrWin ? trkHdsdrVolume.Value + " %" : "—";
            UpdateMuteButtons();
        }

        void ShowHdsdrVolume(int pct)
        {
            if (pct < 0 || trkHdsdrVolume.Capture || trkHdsdrVolume.Value == pct) return;   // pas pendant que l'on fait glisser le curseur
            hdsdrVolumeLoading = true;
            trkHdsdrVolume.Value = Math.Max(0, Math.Min(100, pct));
            hdsdrVolumeLoading = false;
        }

        void OnHdsdrVolumeChanged()
        {
            lblHdsdrVolume.Text = hdsdrWin ? trkHdsdrVolume.Value + " %" : "—";
            if (hdsdrVolumeLoading || !hdsdrWin) return;
            if (divHdsdrSilenced) { UpdateDiversityGains(); return; }   // diversité : le curseur règle l'oreille de HDSDR
            try { AudioEndpoints.ProcessVolume(IsHdsdr, trkHdsdrVolume.Value); } catch { }
        }

        void ToggleHdsdrMute()
        {
            if (!hdsdrWin) CheckHdsdr();   // HDSDR vient peut-être de démarrer sa réception
            if (!hdsdrWin)
            {
                ShowStatus(Lang.T("HDSDR ne passe pas par le son de Windows (réception arrêtée, ou son sorti par ASIO) : SDRLink ne peut pas couper son son.",
                    "HDSDR does not play through Windows sound (reception stopped, or audio through ASIO): SDRLink cannot mute it."));
                return;
            }
            SetHdsdrMute(!hdsdrMuted);
            UpdateHdsdrControls();
        }

        // Mélangeur de volume de Windows.
        void SetHdsdrMute(bool mute)
        {
            bool? r = null;
            try { r = AudioEndpoints.ProcessMute(IsHdsdr, mute); }
            catch (Exception ex) { Log.Write("HDSDR, coupure du son : " + ex.Message); }
            if (!r.HasValue) return;
            hdsdrMuted = hdsdrMutedByUs = r.Value;
            Log.Write(hdsdrMuted ? "Son de HDSDR coupé (mélangeur Windows)" : "Son de HDSDR rétabli (mélangeur Windows)");
        }

        // ---------------------------------------------------------------- ExpertSDR

        // Processus ExpertSDR2, ExpertSDR3… (identifiants relevés à chaque surveillance).
        readonly Dictionary<int, bool> esdrPids = new Dictionary<int, bool>();

        // 1.59 : ColibrinanoLink est traité comme ExpertSDR (mêmes Mute et Volume, par le mélangeur de Windows seulement :
        // il n'a pas de serveur TCI ; en mode exclusif il n'a pas de session dans le mélangeur et les commandes restent masquées).
        readonly Dictionary<int, bool> colibriPids = new Dictionary<int, bool>();

        bool IsExpertSdr(int pid) { return esdrPids.ContainsKey(pid) || colibriPids.ContainsKey(pid); }

        // Nom affiché sur Mute et Volume : ExpertSDR s'il tourne, sinon ColibrinanoLink s'il tourne seul.
        string EsdrName { get { return esdrPids.Count == 0 && colibriPids.Count > 0 ? "ColibrinanoLink" : "ExpertSDR"; } }

        string shownEsdrName;

        // Libellés de Mute et Volume ExpertSDR selon le logiciel lancé (aussi après un changement de langue).
        void RenameEsdrControls()
        {
            if (btnMuteEsdr == null || lblEsdrVolumeCaption == null) return;
            string n = EsdrName;
            btnMuteEsdr.Text = Lang.T("Mute ExpertSDR", "Mute ExpertSDR").Replace("ExpertSDR", n);
            lblEsdrVolumeCaption.Text = Lang.T("Volume ExpertSDR :", "ExpertSDR volume:").Replace("ExpertSDR", n);
            shownEsdrName = n;
        }

        bool EsdrAvailable { get { return esdrWin || (esdrTci != null && esdrTci.Connected) || colibriMsg; } }
        // Volume : mélangeur de Windows ou TCI seulement (ColibrinanoLink en mode exclusif : Mute seul).
        bool EsdrVolumeAvailable { get { return esdrWin || (esdrTci != null && esdrTci.Connected); } }

        // Toutes les 3 secondes : processus ExpertSDR et HDSDR en cours, relevés en un seul passage.
        // Essais seulement : SDRLINK_TEST_ESDR = nom exact du faux ExpertSDR ; tout autre ExpertSDR ou HDSDR est alors ignoré
        // (la copie d'essai ne touche jamais au vrai logiciel qui tournerait sur la station).
        static readonly string testEsdrName = Environment.GetEnvironmentVariable("SDRLINK_TEST_ESDR");
        // Même chose pour ColibrinanoLink : SDRLINK_TEST_COLIBRI = nom exact du faux ColibrinanoLink.
        static readonly string testColibriName = Environment.GetEnvironmentVariable("SDRLINK_TEST_COLIBRI");

        void FindSoundPrograms()
        {
            esdrPids.Clear();
            colibriPids.Clear();
            hdsdrPids.Clear();
            foreach (System.Diagnostics.Process p in System.Diagnostics.Process.GetProcesses())
            {
                try
                {
                    string name = p.ProcessName;
                    if (!string.IsNullOrEmpty(testEsdrName)) { if (name == testEsdrName) esdrPids[p.Id] = true; }
                    else if (!string.IsNullOrEmpty(testColibriName)) { if (name == testColibriName) colibriPids[p.Id] = true; }
                    else if (name.StartsWith("ColibrinanoLink", StringComparison.OrdinalIgnoreCase)) colibriPids[p.Id] = true;
                    else if (name.StartsWith("ExpertSDR", StringComparison.OrdinalIgnoreCase)) esdrPids[p.Id] = true;
                    else if (name.StartsWith("HDSDR", StringComparison.OrdinalIgnoreCase)) hdsdrPids[p.Id] = true;
                }
                catch { }
                p.Dispose();
            }
        }

        // Toutes les 3 secondes : Mute et Volume ExpertSDR affichés si le logiciel tourne. Son par Windows : état lu
        // dans le mélangeur ; sinon liaison TCI (tentée en arrière-plan toutes les 10 s tant qu'elle ne répond pas).
        void CheckExpertSdr()
        {
            esdrRunning = esdrPids.Count > 0 || colibriPids.Count > 0;
            if (esdrPids.Count == 0 && esdrTci != null) { esdrTci.Dispose(); esdrTci = null; }   // TCI : ExpertSDR seulement
            if (!esdrRunning)
            {
                if (esdrTci != null) { esdrTci.Dispose(); esdrTci = null; }
                esdrWin = esdrMuted = esdrMutedByUs = esdrUnreachableShown = colibriMsg = false;
                UpdateEsdrControls();
                return;
            }
            bool? m = null;
            try { m = AudioEndpoints.ProcessMute(IsExpertSdr, null); } catch (Exception ex) { Log.Write(EsdrName + ", lecture du son : " + ex.Message); }
            esdrWin = m.HasValue;
            if (esdrWin)
            {
                if (!divEsdrSilenced && !scanEsdrSilenced && !(colibriMsg && esdrPids.Count == 0)) esdrMuted = m.Value;   // 1.73 : ColibrinanoLink seul à Mute partagé = état lu par message, pas dans le mélangeur ; diversité : la coupure dans le mélangeur est celle de SDRLink
                if (!scanEsdrSilenced) try { ShowEsdrVolume(AudioEndpoints.ProcessVolume(IsExpertSdr, null)); } catch { }   // scan sur la voix : -60 dB mis par SDRLink
            }
            else if (esdrPids.Count > 0)
            {
                ConnectExpertSdrTci();
                RefreshExpertSdr();
            }
            if (colibriPids.Count > 0) PollColibriMute(); else colibriMsg = false;
            UpdateEsdrControls();
        }

        // Chaque seconde : état annoncé par ExpertSDR sur la liaison TCI (réglages faits dans ExpertSDR compris).
        void RefreshExpertSdr()
        {
            if (esdrRunning && colibriPids.Count > 0) { PollColibriMute(); if (esdrWin || esdrTci == null) { UpdateEsdrControls(); return; } }
            if (!esdrRunning || esdrWin || esdrTci == null) return;
            if (esdrTci.Connected)
            {
                bool? m = esdrTci.Mute;
                if (m.HasValue && !divEsdrSilenced && !scanEsdrSilenced) esdrMuted = m.Value;
                if (!scanEsdrSilenced) ShowEsdrVolume(esdrTci.VolumePercent);
            }
            UpdateEsdrControls();
        }

        void ConnectExpertSdrTci()
        {
            if ((esdrTci != null && esdrTci.Connected) || esdrConnecting || DateTime.UtcNow < esdrTciRetry) return;
            esdrConnecting = true;
            esdrTciRetry = DateTime.UtcNow.AddSeconds(10);
            int port = settings.EsdrTciPort;
            System.Threading.Thread t = new System.Threading.Thread(delegate()
            {
                ExpertSdrTci c = ExpertSdrTci.TryConnect("127.0.0.1", port);
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        esdrConnecting = false;
                        if (esdrTci != null) esdrTci.Dispose();
                        esdrTci = c;
                        if (c != null) Log.Write("ExpertSDR : liaison TCI établie sur le port " + port);
                        else if (esdrRunning && !esdrWin && !esdrUnreachableShown)
                        {
                            // Mute et Volume ExpertSDR restent masqués : on dit où changer le port.
                            esdrUnreachableShown = true;
                            ShowStatus(Lang.F("ExpertSDR est lancé mais ne répond pas sur le port TCI {0} : clic droit sur « Volume WebSDR » pour changer le port.",
                                "ExpertSDR is running but does not answer on TCI port {0}: right-click \"WebSDR volume\" to change the port.", port));
                        }
                        RefreshExpertSdr();
                    });
                }
                catch (InvalidOperationException) { if (c != null) c.Dispose(); }   // fenêtre fermée entre-temps
            });
            t.IsBackground = true;
            t.Start();
        }

        // Windows Forms peut changer la place d'une commande cachée quand elle s'affiche pour la première fois
        // (création de sa fenêtre) : on remet l'ordre voulu de la ligne de son à chaque affichage ou masquage.
        void OrderAudioRow()
        {
            audioRow.SuspendLayout();
            for (int i = 0; i < audioOrder.Length; i++) audioRow.Controls.SetChildIndex(audioOrder[i], i);
            audioRow.ResumeLayout(true);
        }

        // Ligne de son : Mute TX et Volume TX seulement si le volume du poste est télécommandé, Mute et Volume ExpertSDR
        // seulement si ExpertSDR répond, Mute et Volume HDSDR dès que HDSDR est lancé, ⇄ seulement s'il y a au moins
        // deux sons à permuter. Les commandes masquées ne laissent pas de place vide (la ligne se resserre à gauche).
        void UpdateAudioRow()
        {
            if (audioRow == null || trkMonVolume == null) return;
            bool rig = worker != null && rigAfSupported == 1, esdr = EsdrAvailable, hdsdr = hdsdrRunning;
            // 1.56 : Mute TX reste affiché (grisé) dès que le poste est connecté, même sans volume télécommandé, pour garder son clic
            // droit (« Émetteur commandé par TCI » : Brick SDR, Hermes-Lite… pilotés par Thetis).
            bool rigBtn = worker != null && rigAfSupported >= 0;
            bool swap = rig || esdr || hdsdrWin;
            bool mon = rig && settings.RigMonitor;   // « Volume TX sur PC » : écoute du poste sur le PC cochée
            if (audioShownRigBtn == rigBtn && audioShownRig == rig && audioShownEsdr == esdr && audioShownHdsdr == hdsdr && audioShownSwap == swap && audioShownMon == mon) return;
            audioShownMon = mon;
            lblMonVolumeCaption.Visible = trkMonVolume.Visible = lblMonVolume.Visible = mon;
            audioShownRig = rig;
            audioShownRigBtn = rigBtn;
            audioShownEsdr = esdr;
            audioShownHdsdr = hdsdr;
            audioShownSwap = swap;
            lblRigVolumeCaption.Visible = trkRigVolume.Visible = lblRigVolume.Visible = rig;
            btnMuteRig.Visible = rigBtn;
            btnMuteEsdr.Visible = lblEsdrVolumeCaption.Visible = trkEsdrVolume.Visible = lblEsdrVolume.Visible = esdr;
            btnMuteHdsdr.Visible = lblHdsdrVolumeCaption.Visible = trkHdsdrVolume.Visible = lblHdsdrVolume.Visible = hdsdr;
            btnMuteSwap.Visible = swap;
            OrderAudioRow();
        }

        void UpdateEsdrControls()
        {
            if (shownEsdrName != EsdrName) RenameEsdrControls();
            UpdateAudioRow();
            bool avail = EsdrVolumeAvailable;
            trkEsdrVolume.Enabled = avail;
            lblEsdrVolume.Text = avail ? trkEsdrVolume.Value + " %" : "—";
            UpdateMuteButtons();
        }

        void ShowEsdrVolume(int pct)
        {
            if (pct < 0 || trkEsdrVolume.Capture || trkEsdrVolume.Value == pct || divEsdrByVolume) return;   // diversité : volume d'ExpertSDR baissé par SDRLink, le curseur règle l'oreille   // pas pendant que l'on fait glisser le curseur
            esdrVolumeLoading = true;
            trkEsdrVolume.Value = Math.Max(0, Math.Min(100, pct));
            esdrVolumeLoading = false;
        }

        void OnEsdrVolumeChanged()
        {
            UpdateDiversityGains();
            lblEsdrVolume.Text = EsdrVolumeAvailable ? trkEsdrVolume.Value + " %" : "—";
            if (esdrVolumeLoading || divEsdrByVolume) return;
            if (esdrWin) { try { AudioEndpoints.ProcessVolume(IsExpertSdr, trkEsdrVolume.Value); } catch { } }
            else if (esdrTci != null && esdrTci.Connected) esdrTci.SetVolumePercent(trkEsdrVolume.Value);
        }

        void ToggleExpertSdrMute()
        {
            // Pas encore de liaison TCI : on la tente tout de suite.
            if (!EsdrAvailable && esdrPids.Count > 0)
            {
                Cursor = Cursors.WaitCursor;
                if (esdrTci != null) esdrTci.Dispose();
                esdrTci = ExpertSdrTci.TryConnect("127.0.0.1", settings.EsdrTciPort);
                Cursor = Cursors.Default;
            }
            bool? r = SetExpertSdrMute(!esdrMuted);
            if (!r.HasValue && esdrPids.Count == 0)
            {
                Log.Write("ColibrinanoLink : pas de son dans le mélangeur de Windows (mode exclusif ?)");
                UpdateEsdrControls();
                return;
            }
            if (!r.HasValue)
            {
                Log.Write("ExpertSDR : ni son Windows ni serveur TCI sur le port " + settings.EsdrTciPort);
                MessageBox.Show(this, Lang.F("SDRLink ne peut pas couper le son d'ExpertSDR : ExpertSDR ne passe pas par le son de Windows (son sorti par le poste ou par ASIO), et son serveur TCI ne répond pas sur le port {0}.\n\nDans ExpertSDR, activez le serveur TCI (Options > TCI). Si son port n'est pas {0}, faites un clic droit sur Mute ExpertSDR pour l'indiquer.",
                    "SDRLink cannot mute ExpertSDR: ExpertSDR does not play through Windows sound (audio comes out of the radio or through ASIO), and its TCI server does not answer on port {0}.\n\nIn ExpertSDR, enable the TCI server (Options > TCI). If its port is not {0}, right-click Mute ExpertSDR to set it.",
                    settings.EsdrTciPort), "SDRLink", MessageBoxButtons.OK, MessageBoxIcon.Information);
                UpdateEsdrControls();
                return;
            }
            esdrMuted = r.Value;
            esdrMutedByUs = esdrMuted;
            Log.Write((esdrMuted ? "Son coupé : " : "Son rétabli : ") + EsdrName + (colibriMsg && esdrPids.Count == 0 ? " (message Windows)" : esdrWin ? " (mélangeur Windows)" : " (TCI)"));
            UpdateEsdrControls();
        }

        // Mélangeur de volume de Windows si ExpertSDR y joue, sinon commande TCI "mute". null si aucun des deux.
        bool? SetExpertSdrMute(bool mute)
        {
            if (divEsdrSilenced) return mute;   // diversité : ExpertSDR reste coupé, seule son oreille change
            // 1.73 : ColibrinanoLink 1.39 et suivants coupés par leur propre touche Mute (aussi en mode exclusif).
            bool colibri = colibriMsg && SetColibriMute(mute);
            if (colibri && esdrPids.Count == 0) return mute;
            if (esdrWin)
            {
                try { bool? r = AudioEndpoints.ProcessMute(colibri ? (Predicate<int>)IsExpertSdrOnly : IsExpertSdr, mute); if (r.HasValue) return r; }
                catch (Exception ex) { Log.Write("ExpertSDR, coupure du son : " + ex.Message); }
            }
            if (esdrTci != null && esdrTci.Connected) { esdrTci.SetMute(mute); return mute; }
            return null;
        }

        // Clic droit sur Mute ExpertSDR ou sur « Volume WebSDR » : port du serveur TCI d'ExpertSDR.
        void AskExpertSdrPort()
        {
            using (Form f = new Form())
            {
                f.Text = Lang.T("Port TCI d'ExpertSDR", "ExpertSDR TCI port");
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = f.MinimizeBox = false;
                f.ShowInTaskbar = false;
                f.StartPosition = FormStartPosition.CenterParent;
                f.Font = Font;
                f.ClientSize = new Size(360, 92);
                Label l = new Label { Text = Lang.T("Port du serveur TCI (ExpertSDR, Options > TCI) :", "TCI server port (ExpertSDR, Options > TCI):"), Location = new Point(12, 18), AutoSize = true };
                NumericUpDown n = new NumericUpDown { Minimum = 1, Maximum = 65535, Value = settings.EsdrTciPort, Location = new Point(270, 14), Width = 76 };
                Button ok = new Button { Text = "OK", DialogResult = DialogResult.OK };
                Button cancel = new Button { Text = Lang.T("Annuler", "Cancel"), DialogResult = DialogResult.Cancel };
                ok.SetBounds(180, 52, 80, 28);
                cancel.SetBounds(266, 52, 80, 28);
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                f.Controls.AddRange(new Control[] { l, n, ok, cancel });
                Theme.Apply(f);
                if (f.ShowDialog(this) != DialogResult.OK || (int)n.Value == settings.EsdrTciPort) return;
                settings.EsdrTciPort = (int)n.Value;
            }
            Log.Write("ExpertSDR : port TCI changé en " + settings.EsdrTciPort);
            settings.Save();
            // Reconnexion sur le nouveau port.
            if (esdrTci != null) { esdrTci.Dispose(); esdrTci = null; }
            esdrTciRetry = DateTime.MinValue;
            CheckExpertSdr();
        }

        // Bouton de coupure : rouge quand le son est coupé, vert quand il passe (comme le bouton de mode choisi),
        // écriture blanche ; grisé à la main s'il est indisponible (pas désactivé, pour rester lisible).
        // Couleurs « son coupé » et « son actif » réglables au clic droit (clé + Cut / On).
        void StyleToggle(Button b, bool active, bool available, string key)
        {
            b.BackColor = active ? Color.FromArgb(200, 0, 0) : available ? Color.FromArgb(0, 120, 60) : Theme.ButtonBack;
            b.ForeColor = active || available ? Color.White : Color.FromArgb(140, 140, 140);
            b.FlatAppearance.BorderColor = active ? Color.FromArgb(150, 0, 0) : available ? Color.FromArgb(0, 150, 75) : Theme.Border;
            int custom = active ? ColorOf(key + "Cut") : available ? ColorOf(key + "On") : -1;
            if (custom >= 0) PaintCustom(b, custom);
        }

        // ---------------------------------------------------------------- Favoris

        // Liste déroulante des WebSDR : seulement les favoris de la liste choisie.
        void RefillUrlCombo()
        {
            FillFavListCombo();   // une liste a pu se vider ou se remplir
            string text = cbUrl.Text;
            cbUrl.BeginUpdate();
            cbUrl.Items.Clear();
            foreach (Favorite f in settings.Favorites)
                if (f.List == settings.CurrentList) cbUrl.Items.Add(f);
            cbUrl.EndUpdate();
            cbUrl.Text = text;
            RefillDiv2Combo();
        }

        // Numéro de liste de chaque ligne du menu des listes (les listes vides n'y figurent pas).
        readonly List<int> favListShown = new List<int>();

        // Noms des listes (ils changent quand on les renomme ou qu'on change de langue). Seules les listes
        // contenant des favoris sont proposées ; si la liste choisie s'est vidée, on passe à la première non vide.
        void FillFavListCombo()
        {
            favListShown.Clear();
            for (int i = 0; i < Favorite.ListCount; i++)
                if (settings.Favorites.Exists(delegate(Favorite f) { return f.List == i; })) favListShown.Add(i);
            if (favListShown.Count == 0) favListShown.Add(Math.Max(0, Math.Min(Favorite.ListCount - 1, settings.CurrentList)));
            if (!favListShown.Contains(settings.CurrentList)) settings.CurrentList = favListShown[0];

            bool was = loading;
            loading = true;
            cbFavList.Items.Clear();
            foreach (int i in favListShown) cbFavList.Items.Add(FavoritesDialog.ListLabel(settings.ListNames, i));
            cbFavList.SelectedIndex = favListShown.IndexOf(settings.CurrentList);
            loading = was;
        }

        void RenameFavoriteList()
        {
            int i = settings.CurrentList;
            string name = FavoritesDialog.AskListName(this, settings.ListNames[i]);
            if (string.IsNullOrEmpty(name)) return;
            settings.ListNames[i] = name.Replace("|", "/");
            FillFavListCombo();
            settings.Save();
        }

        // Page affichée, proposée comme nouveau favori (nom = titre de la page).
        Favorite CurrentPage()
        {
            if (web.CoreWebView2 == null || string.IsNullOrEmpty(web.CoreWebView2.Source)) return null;
            return new Favorite(web.CoreWebView2.DocumentTitle, web.CoreWebView2.Source);
        }

        void AddFavorite()
        {
            Favorite cur = CurrentPage();
            // La liste est demandée à chaque ajout (la liste affichée est proposée) ; une page déjà présente
            // dans la liste choisie est refusée. La même page peut figurer dans plusieurs listes.
            using (FavoriteEditDialog d = new FavoriteEditDialog(Lang.T("Ajouter un favori", "Add favorite"),
                cur != null ? cur.Name : "", cur != null ? cur.Url : cbUrl.Text.Trim(), settings.ListNames, settings.CurrentList,
                delegate(string url, int list) { return settings.Favorites.Exists(delegate(Favorite x) { return x.List == list && x.Matches(url); }); }))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                // Le nouveau favori garde le volume actuel ; s'il s'agit de la page affichée dans la liste affichée, il devient le favori courant.
                Favorite f = new Favorite(d.FavName, d.FavUrl);
                f.Volume = sdrVolume;
                f.List = d.FavList;
                settings.Favorites.Add(f);
                if (f.List == settings.CurrentList && web.CoreWebView2 != null && f.Matches(web.CoreWebView2.Source)) currentFav = f;
                RefillUrlCombo();
                ShowStatus(Lang.F("« {0} » ajouté à « {1} ».", "\"{0}\" added to \"{1}\".", f.Name, FavoritesDialog.ListLabel(settings.ListNames, f.List)));
            }
            SaveUiToSettings();
            settings.Save();
        }

        // Favori de la liste affichée correspondant à cette adresse (null si la page n'y figure pas).
        Favorite FavoriteInCurrentList(string url)
        {
            return settings.Favorites.Find(delegate(Favorite f) { return f.List == settings.CurrentList && f.Matches(url); });
        }

        // Retire la page affichée de la liste de favoris affichée seulement (elle reste dans les autres listes).
        void RemoveCurrentFavorite()
        {
            string listName = FavoritesDialog.ListLabel(settings.ListNames, settings.CurrentList);
            Favorite fav = web.CoreWebView2 != null ? FavoriteInCurrentList(web.CoreWebView2.Source) : null;
            if (fav == null)
            {
                ShowStatus(Lang.F("Cette page n'est pas dans « {0} ».", "This page is not in \"{0}\".", listName));
                return;
            }
            if (MessageBox.Show(Lang.F("Retirer « {0} » de « {1} » ?", "Remove \"{0}\" from \"{1}\"?", fav.Name, listName),
                    "SDRLink", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            settings.Favorites.Remove(fav);
            RefillUrlCombo();
            if (web.CoreWebView2 != null) OnPageChanged(web.CoreWebView2.Source);
            SaveUiToSettings();
            settings.Save();
        }

        // Recherche dans les annuaires publics ; les récepteurs cochés sont ajoutés aux favoris.
        void SearchWebSdrs()
        {
            using (WebSdrSearchDialog d = new WebSdrSearchDialog(settings.Favorites, settings.ListNames, delegate(string url) { Navigate(url); }, settings.SearchPosition))
            {
                d.TargetList = settings.CurrentList;
                d.ShowDialog(this);
                bool posChanged = d.Position != settings.SearchPosition;
                settings.SearchPosition = d.Position;      // locator ou coordonnées tapés (vide = position de l'ordinateur)
                if (d.Added == 0) { if (posChanged) settings.Save(); return; }
            }
            RefillUrlCombo();
            if (web.CoreWebView2 != null) OnPageChanged(web.CoreWebView2.Source);
            SaveUiToSettings();
            settings.Save();
        }

        // Premier démarrage (1.73) : étape obligatoire. Position de l'ordinateur (localisation de Windows), sinon locator,
        // coordonnées ou pays demandés sans possibilité de passer ; puis, sans autre question, les WebSDR à moins de 2000 km
        // (1500 avant la 1.83) sont ajoutés à la dernière liste de favoris, renommée « À trier ». Sans Internet (ou si aucun
        // annuaire ne répond), la recherche est refaite au démarrage suivant (la position tapée est gardée).
        // 1.83 : encart « Création de la liste des WebSDR » sur la page pendant ce temps ; aucune page ouverte avant la fin,
        // puis SDRLink s'ouvre sur le premier WebSDR de la liste « HF » (première liste).
        public const double FirstRunRadiusKm = 2000;
        bool firstRunBusy, firstRunHold;
        Label firstRunBanner;
        // Essais seulement : SDRLINK_TEST_NOGEO=1 fait comme si la position de l'ordinateur était inconnue.
        static readonly bool testNoGeo = Environment.GetEnvironmentVariable("SDRLINK_TEST_NOGEO") == "1";

        void FirstRunSearch()
        {
            if (settings.FirstSearchDone || firstRunBusy) { FirstRunFinish(); return; }
            firstRunBusy = true;
            ShowFirstRunBanner();
            double plat, plon;
            bool typed = GeoPosition.Parse(settings.SearchPosition, out plat, out plon);
            if (!typed) ShowStatus(Lang.T("Premier démarrage : recherche de la position de l'ordinateur…", "First start: looking for the computer's position…"));
            System.Threading.Thread t = new System.Threading.Thread(delegate()
            {
                double lat = plat, lon = plon;
                bool pc = !typed && !testNoGeo && GeoPosition.FromWindows(10000, out lat, out lon);
                try { BeginInvoke((Action)delegate { FirstRunPosition(typed || pc, lat, lon, pc); }); }
                catch (InvalidOperationException) { }   // fenêtre fermée entre-temps
            });
            t.IsBackground = true;
            t.Start();
        }

        void FirstRunPosition(bool known, double lat, double lon, bool fromPc)
        {
            if (!known) { FirstRunAskPosition(); return; }
            // Position donnée par Windows : langue d'après la région de Windows (1.83).
            if (fromPc)
            {
                string region = "";
                try { region = System.Globalization.RegionInfo.CurrentRegion.TwoLetterISORegionName; } catch { }
                FirstRunLanguage(FirstRunPositionDialog.LanguageOf(region));
            }
            FirstRunStart(lat, lon, fromPc);
        }

        // 1.83 : fenêtre de position toujours devant (TopMost), non masquable ; SDRLink reste « bloqué » : tout clic ou touche
        // dans la fenêtre principale fait un son et fait clignoter la question (FirstRunBlocker). Seule la croix de SDRLink
        // (barre de titre, laissée libre) ferme le logiciel ; la position sera redemandée au prochain démarrage.
        FirstRunPositionDialog firstRunDialog;
        FirstRunBlocker firstRunBlocker;

        void FirstRunAskPosition()
        {
            bool minBox = MinimizeBox;
            MinimizeBox = false;   // SDRLink réduit cacherait la question
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            firstRunDialog = FirstRunPositionDialog.Open(this, delegate(string pos, string lang)
            {
                Application.RemoveMessageFilter(firstRunBlocker);
                firstRunBlocker = null;
                firstRunDialog = null;
                MinimizeBox = minBox;
                double lat, lon;
                GeoPosition.Parse(pos, out lat, out lon);
                settings.SearchPosition = pos;
                FirstRunLanguage(lang);
                settings.Save();
                FirstRunStart(lat, lon, false);
            });
            firstRunBlocker = new FirstRunBlocker(this, firstRunDialog);
            Application.AddMessageFilter(firstRunBlocker);
            // Essais seulement : SDRLINK_TEST_POS=<locator ou « lat, lon »> remplit la fenêtre et la valide après 10 s.
            string testPos = Environment.GetEnvironmentVariable("SDRLINK_TEST_POS");
            if (!string.IsNullOrEmpty(testPos))
            {
                Timer tt = new Timer { Interval = 10000 };
                tt.Tick += delegate { tt.Stop(); tt.Dispose(); if (firstRunDialog != null) firstRunDialog.TestAccept(testPos); };
                tt.Start();
            }
        }

        // Langue de SDRLink choisie d'après le pays (premier démarrage seulement).
        void FirstRunLanguage(string lang)
        {
            int i = Array.IndexOf(Lang.Codes, lang);
            if (i < 0) return;
            Log.Write("Premier démarrage : langue " + lang);
            if (cbLang.SelectedIndex != i) cbLang.SelectedIndex = i;   // même chemin que le choix à la main (ApplyLanguage)
            if (firstRunBanner != null) firstRunBanner.Text = Lang.T("Création de la liste des WebSDR, veuillez patienter…", "Creating the WebSDR list, please wait…");
        }

        sealed class FirstRunBlocker : IMessageFilter
        {
            readonly MainForm main;
            readonly FirstRunPositionDialog dlg;
            DateTime last;
            public FirstRunBlocker(MainForm main, FirstRunPositionDialog dlg) { this.main = main; this.dlg = dlg; }

            [System.Runtime.InteropServices.DllImport("user32.dll")]
            static extern IntPtr GetAncestor(IntPtr h, uint flags);

            public bool PreFilterMessage(ref Message m)
            {
                switch (m.Msg)
                {
                    case 0x0201: case 0x0203: case 0x0204: case 0x0206: case 0x0207: case 0x0209:   // boutons de souris (zone client)
                    case 0x020A: case 0x020E:                                                     // molettes
                    case 0x0100: case 0x0102:                                                     // touches, caractères
                        break;
                    default: return false;
                }
                if (main.IsDisposed || dlg.IsDisposed || !main.IsHandleCreated) return false;
                if (GetAncestor(m.HWnd, 2) != main.Handle) return false;   // GA_ROOT : seulement la fenêtre principale
                if (m.Msg != 0x0100 && m.Msg != 0x0102 || (DateTime.Now - last).TotalMilliseconds > 400)
                {
                    if (m.Msg == 0x0201 || m.Msg == 0x0204 || m.Msg == 0x0207 || m.Msg == 0x0100)
                    {
                        // Essais seulement : SDRLINK_TEST_NOBEEP=1, pas de son (rien vers les haut-parleurs).
                        if (Environment.GetEnvironmentVariable("SDRLINK_TEST_NOBEEP") != "1") System.Media.SystemSounds.Beep.Play();
                        dlg.Attention();
                        last = DateTime.Now;
                        Log.Write("Premier démarrage : action dans SDRLink bloquée (message 0x" + m.Msg.ToString("X") + "), question de position remise devant");
                    }
                }
                return true;   // le message n'atteint pas SDRLink
            }
        }

        void FirstRunStart(double lat, double lon, bool fromPc)
        {
            string loc = GeoPosition.ToLocator(lat, lon);
            Log.Write("Premier démarrage : position " + loc + (fromPc ? " (ordinateur)" : " (tapée)"));
            ShowStatus(Lang.F("Premier démarrage : recherche des WebSDR à moins de {0} km de {1}…", "First start: looking for WebSDRs within {0} km of {1}…", FirstRunRadiusKm, loc));
            System.Threading.Thread t = new System.Threading.Thread(delegate()
            {
                List<string> report = new List<string>();
                List<FoundSdr> found = InternetAvailable() ? WebSdrFinder.LoadAll(report) : null;
                try { BeginInvoke((Action)delegate { FirstRunAdd(found, report, lat, lon, loc); }); }
                catch (InvalidOperationException) { }
            });
            t.IsBackground = true;
            t.Start();
        }

        void FirstRunAdd(List<FoundSdr> found, List<string> report, double lat, double lon, string loc)
        {
            firstRunBusy = false;
            if (found == null || found.Count == 0)
            {
                Log.Write("Premier démarrage : " + (found == null ? "pas de connexion Internet" : "aucun annuaire n'a répondu (" + string.Join(", ", report.ToArray()) + ")") + ", recherche des WebSDR reportée");
                ShowStatus(Lang.T("Premier démarrage : pas de connexion aux annuaires de WebSDR, la recherche sera refaite au prochain démarrage.",
                                  "First start: the WebSDR directories cannot be reached, the search will be done again at the next start."));
                FirstRunFinish();
                return;
            }
            // Dernière liste existante ; si elle contient déjà des favoris (réinitialisation partielle), une nouvelle liste.
            int list = Favorite.ListCount - 1;
            if (settings.Favorites.Exists(delegate(Favorite f) { return f.List == list; }) && Favorite.ListCount < Favorite.MaxLists)
                list = Favorite.ListCount++;
            settings.ListNames[list] = Lang.T("À trier", "To sort");
            WebSdrFinder.SetDistances(found, lat, lon);
            found.Sort(delegate(FoundSdr a, FoundSdr b) { return a.DistanceKm.CompareTo(b.DistanceKm); });
            int n = 0;
            foreach (FoundSdr s in found)
            {
                if (s.DistanceKm > FirstRunRadiusKm) break;
                if (settings.Favorites.Exists(delegate(Favorite f) { return f.Matches(s.Url); })) continue;
                settings.Favorites.Add(new Favorite(WebSdrFinder.FavoriteName(s), s.Url) { List = list });
                n++;
            }
            settings.FirstSearchDone = true;
            RefillUrlCombo();
            SaveUiToSettings();
            FirstRunFinish();
            settings.Save();
            Log.Write("Premier démarrage : " + n + " WebSDR à moins de " + FirstRunRadiusKm + " km de " + loc + " ajoutés à la liste " + (list + 1) + " (" + string.Join(", ", report.ToArray()) + ")");
            ShowStatus(Lang.F("{0} WebSDR à moins de {1} km ajoutés à la liste de favoris « {2} ».", "{0} WebSDRs within {1} km added to the \"{2}\" favorites list.",
                n, FirstRunRadiusKm, FavoritesDialog.ListLabel(settings.ListNames, list)));
        }

        // Encart posé sur la page pendant la recherche de position et la création de la liste.
        void ShowFirstRunBanner()
        {
            if (firstRunBanner != null || web == null || web.Parent == null) return;
            // Langue pas encore connue : français et anglais.
            firstRunBanner = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 16f, FontStyle.Bold),
                BackColor = Theme.Back,
                ForeColor = Theme.Fore,
                Text = "Création de la liste des WebSDR, veuillez patienter…\n\nCreating the WebSDR list, please wait…",
            };
            web.Parent.Controls.Add(firstRunBanner);
            firstRunBanner.BringToFront();
        }

        void HideFirstRunBanner()
        {
            if (firstRunBanner == null) return;
            if (firstRunBanner.Parent != null) firstRunBanner.Parent.Controls.Remove(firstRunBanner);
            firstRunBanner.Dispose();
            firstRunBanner = null;
        }

        // Fin du premier démarrage (liste créée ou recherche reportée) : encart retiré, premier WebSDR de la liste HF ouvert.
        void FirstRunFinish()
        {
            HideFirstRunBanner();
            if (!firstRunHold) return;
            firstRunHold = false;
            Favorite first = settings.Favorites.Find(delegate(Favorite f) { return f.List == 0; });
            if (first != null)
            {
                settings.CurrentList = 0;
                settings.LastUrl = first.Url;
                RefillUrlCombo();
                cbUrl.Text = first.Url;
                ApplyUrlMask();
            }
            Log.Write("Premier démarrage : ouverture de " + settings.LastUrl);
            if (web.CoreWebView2 != null) Navigate(settings.LastUrl);   // sinon InitWebView l'ouvrira
        }

        static bool InternetAvailable()
        {
            if (!System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable()) return false;
            try
            {
                System.Net.HttpWebRequest req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create("http://rx.linkfanel.net/");
                req.Method = "HEAD";
                req.Timeout = 6000;
                req.UserAgent = "SDRLink/1.0 (F5PBG)";
                using (req.GetResponse()) return true;
            }
            catch (System.Net.WebException ex) { return ex.Response != null; }   // le serveur a répondu, même par une erreur
            catch (Exception) { return false; }
        }

        public void ShowError(string message)
        {
            try { ShowStatus(Lang.F("Erreur inattendue, notée dans le journal : {0}", "Unexpected error, written to the log: {0}", message)); } catch { }
        }

        // ---------------------------------------------------------------- Mémoires de fréquences

        // Fréquence et mode actuels, proposés pour une nouvelle mémoire.
        Memory CurrentMemory()
        {
            string mode = worker != null && rigM != null && !SdrAlone ? rigM : SdrAlone ? MemHistModeNow() : (clickedMode ?? "");
            return new Memory("", CurrentFreq(), mode);
        }

        void ShowMemories()
        {
            // Décodage en marche : la fenêtre s'ouvre sur la liste « Modes numériques » du mode utilisé (FreeDV si lui seul décode).
            string dm = !settings.SstvAuto && settings.FreeDvAuto ? "FreeDV" : CurDigiMode;
            UpdatePreampChoices();
            using (MemoriesDialog d = new MemoriesDialog(settings.Memories, CurrentMemory, TuneMemory, dm, settings.IaruRegion,
                settings.SstvAuto || settings.FreeDvAuto, DigiName))
            {
                d.ShowDialog(this);
                settings.IaruRegion = d.IaruRegion;
            }
            settings.Save();
        }

        void AddMemoryHere()
        {
            Memory m = CurrentMemory();
            m.List = settings.Memories.CurrentList;
            UpdatePreampChoices();
            using (MemoryEditDialog d = new MemoryEditDialog(Lang.T("Ajouter une mémoire", "Add memory"), m, settings.Memories))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                settings.Memories.Items.Add(d.Result);
                ShowStatus(Lang.F("Mémoire « {0} » ajoutée à « {1} ».", "Memory \"{0}\" added to \"{1}\".", d.Result.Label,
                    FavoritesDialog.ListLabel(settings.Memories.ListNames, d.Result.List)));
            }
            settings.Save();
        }

        // Accord immédiat sur une mémoire (poste et WebSDR), avec son mode s'il est mémorisé.
        void TuneMemory(Memory m)
        {
            if (m == null || m.Hz <= 0) return;
            ApplyMemory(m);
            AddToHistory(m.Hz);
            settings.Memories.Used(m);
            Log.Write("Mémoire : " + m.Label + " (" + Memory.KHz(m.Hz) + " kHz" + (m.Mode != "" ? " " + m.Mode : "") + ")");
            ShowStatus(Lang.F("Mémoire « {0} » : {1} kHz", "Memory \"{0}\": {1} kHz", m.Label, Memory.KHz(m.Hz)) + PreampStatus(m) + PowerStatus(m));
            settings.Save();
        }

        // Fréquence (poste et WebSDR) et mode de la mémoire, sans la noter (sert aussi au scan).
        void ApplyMemory(Memory m)
        {
            // Mode d'abord, fréquence ensuite : websdr.org décale la fréquence de 750 Hz en passant d'USB à CW (corrigé dans la 1.38 ;
            // une mémoire CW rappelée depuis USB tombait 750 Hz à côté).
            bandModeQuietUntil = DateTime.UtcNow.AddSeconds(3);   // la mémoire garde son mode (ou le mode en cours), pas celui de la bande
            if (m.Mode != "") ApplyMode(m.Mode);
            TuneBoth(m.Hz);
            // Préampli mémorisé (1.41) : envoyé avec la fréquence, appliqué par le poste juste après elle (RigWorker).
            if (m.Preamp >= 0 && worker != null && rigOnline && !SdrAlone)
            {
                if (rigPreamps != null) worker.SetPreamp(m.Preamp);
            }
            // Puissance mémorisée (1.42) : ramenée sous le plafond ; le poste la reçoit après la fréquence, jamais pendant l'émission.
            if (m.Power >= 0 && worker != null && rigOnline && !SdrAlone && rigPower != null) worker.SetPower(Math.Min(m.Power, Powers.Limit));
        }

        // Mode (poste et WebSDR) d'une mémoire ou d'un scan, comme un clic sur son bouton de mode.
        void ApplyMode(string mode)
        {
            if (ModeKey(mode) == "digi") digiMode = mode;
            else if (mode == Modes.CW || mode == Modes.CWR) cwMode = mode;
            digiActive = ModeKey(mode) == "digi";
            modeClickUntil = DateTime.UtcNow.AddSeconds(2);
            clickedMode = mode;
            SetModeBoth(mode);
            shownModeFamily = null;
            UpdateDisplays();
        }

        PreampSet rigPreamps;   // réglages de préampli annoncés par le poste connecté (null : non pilotable ou pas connecté)
        PowerRange rigPower;    // puissance réglable du poste connecté (1.42 ; null : non pilotable ou pas connecté)

        // Préampli proposé dans la fenêtre des mémoires : celui du poste connecté, sinon celui du modèle choisi (port COM).
        void UpdatePreampChoices()
        {
            PreampSet ps = rigPreamps;
            if (ps == null && worker == null && settings.Interface == 0) ps = Preamps.ForModel(cbModel.SelectedItem as RigModel);
            Preamps.Current = ps;
            PowerRange pr = rigPower;
            if (pr == null && worker == null && settings.Interface == 0) pr = Powers.ForModel(cbModel.SelectedItem as RigModel);
            Powers.Current = pr;
        }

        // Fin du message de rappel d'une mémoire : préampli appliqué, ou pourquoi il ne l'est pas.
        string PreampStatus(Memory m)
        {
            if (m.Preamp < 0 || worker == null || !rigOnline || SdrAlone) return "";
            if (rigPreamps == null) return Lang.T(" ; préampli non pilotable sur ce poste / cette interface", "; preamp cannot be set on this rig / interface");
            return ", " + rigPreamps.LabelOf(rigPreamps.Map(m.Preamp));
        }

        // Fin du message de rappel : puissance demandée, ou pourquoi elle ne l'est pas.
        string PowerStatus(Memory m)
        {
            if (m.Power < 0 || worker == null || !rigOnline || SdrAlone) return "";
            if (rigPower == null) return Lang.T(" ; puissance non pilotable sur ce poste / cette interface", "; power cannot be set on this rig / interface");
            int w = Powers.Clamp(m.Power, rigPower);
            return ", " + w + " W" + (rigTx ? Lang.T(" (au retour en réception)", " (on return to receive)") : "");
        }

        // ---------------------------------------------------------------- Enregistrement (REC)

        AudioRecorder recorder;
        string recName;             // nom proposé pour le fichier : date, heure, fréquence et mode au départ

        // Seul le poste est écouté : Mute WebSDR actif, Mute ExpertSDR aussi si ExpertSDR répond, Mute HDSDR si HDSDR joue.
        bool OnlyRigHeard { get { return sdrMuted && (!EsdrAvailable || esdrMuted) && (!hdsdrWin || hdsdrMuted); } }

        void StartRecording()
        {
            // Carte son du poste choisie et seul le poste écouté : on enregistre son entrée, sinon les haut-parleurs.
            string card = settings.RecCardId.Length > 0 && OnlyRigHeard ? settings.RecCardId : null;
            string cardError = null;
            if (card != null)
            {
                try { recorder = AudioRecorder.Start(card); }
                catch (Exception ex)
                {
                    cardError = ex.Message;
                    Log.Write("Enregistrement : carte son du poste « " + settings.RecCardName + " » indisponible (" + ex.Message + "), haut-parleurs à la place");
                }
            }
            if (recorder == null)
            {
                try { recorder = AudioRecorder.Start(null); }
                catch (Exception ex)
                {
                    recorder = null;
                    Log.Write("Enregistrement impossible : " + ex.Message);
                    ShowStatus(Lang.F("Enregistrement impossible : {0}", "Cannot record: {0}", ex.Message));
                    return;
                }
            }
            long hz = sdrF > 0 ? sdrF : rigF;
            string mode = sdrF > 0 ? sdrM : rigM;
            recName = "SDRLink " + DateTime.Now.ToString("yyyy-MM-dd HH'h'mm", CultureInfo.InvariantCulture)
                + (hz > 0 ? " " + Memory.KHz(hz) + " kHz" : "") + (!string.IsNullOrEmpty(mode) ? " " + Modes.Display(mode) : "");
            if (cardError != null)
                ShowStatus(Lang.F("Carte son du poste « {0} » indisponible ({1}) : enregistrement des haut-parleurs", "Rig sound card \"{0}\" not available ({1}): recording the speakers", settings.RecCardName, cardError));
            else
                ShowStatus(Lang.F("Enregistrement en cours : son de « {0} » (cliquez sur REC pour l'arrêter)", "Recording the sound of \"{0}\" (click REC to stop)", recorder.DeviceName));
            UpdateRecButton();
        }

        // Menu du clic droit sur REC : entrées des cartes son de Windows (celle du poste : « USB Audio CODEC »…).
        void FillRecCardMenu(ContextMenuStrip m)
        {
            m.Items.Clear();
            ToolStripMenuItem title = new ToolStripMenuItem(Lang.T("Carte son du poste, enregistrée quand Mute WebSDR, Mute ExpertSDR et Mute HDSDR sont actifs :",
                "Rig sound card, recorded when Mute WebSDR, Mute ExpertSDR and Mute HDSDR are on:"));
            title.Enabled = false;
            m.Items.Add(title);
            ToolStripMenuItem none = new ToolStripMenuItem(Lang.T("Aucune (toujours les haut-parleurs)", "None (always the speakers)"));
            none.Checked = settings.RecCardId.Length == 0;
            none.Click += delegate { SetRecCard("", ""); };
            m.Items.Add(none);
            ToolStripMenuItem viaTci = new ToolStripMenuItem(RigTciCardLabel);   // son du poste par TCI (1.68)
            viaTci.Checked = RigTci.Is(settings.RecCardId);
            viaTci.Click += delegate { SetRecCard(RigTci.Id, "TCI"); };
            m.Items.Add(viaTci);
            bool found = viaTci.Checked;
            try
            {
                foreach (AudioEndpoints.Endpoint e in AudioEndpoints.All())
                {
                    if (!e.Capture) continue;
                    string id = e.Id, name = e.FullName ?? e.Name ?? id;
                    ToolStripMenuItem it = new ToolStripMenuItem(name);
                    it.Checked = id == settings.RecCardId;
                    found |= it.Checked;
                    it.Click += delegate { SetRecCard(id, name); };
                    m.Items.Add(it);
                }
            }
            catch (Exception ex) { Log.Write("REC : lecture des cartes son impossible : " + ex.Message); }
            // Carte choisie mais absente (débranchée) : gardée, affichée grisée.
            if (!found && settings.RecCardId.Length > 0)
            {
                ToolStripMenuItem gone = new ToolStripMenuItem(Lang.F("{0} (non branchée)", "{0} (not connected)", settings.RecCardName));
                gone.Checked = true;
                gone.Enabled = false;
                m.Items.Add(gone);
            }
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(BuildRecColorMenu());
        }

        // REC (et Mute TX) : même largeur et même hauteur que Mute WebSDR (suivent la langue et la taille du texte).
        Size RecSize()
        {
            int h = btnMuteSdr != null && btnMuteSdr.Height > 0 ? btnMuteSdr.Height : 30;
            int w = btnMuteSdr != null && btnMuteSdr.Width > 0 ? btnMuteSdr.Width : 2 * h;
            return new Size(w, h);
        }

        void ResizeRecButton()
        {
            if (btnMuteRig != null && btnMuteSdr != null && btnMuteSdr.Width > 0 && (btnMuteRig.MinimumSize.Width != btnMuteSdr.Width || btnMuteRig.MinimumSize.Height != Mh))
                btnMuteRig.MinimumSize = new Size(btnMuteSdr.Width, Mh);
            Size s = RecSize();
            if (btnRec.Size == s && btnRec.Image != null) return;
            btnRec.MinimumSize = Size.Empty;   // d'abord le minimum, sinon il empêche de rétrécir
            btnRec.Size = btnRec.MinimumSize = s;
            UpdateRecButton();
        }

        // Couleurs proposées pour le fond de REC au repos (pas d'orange : c'est la couleur de l'enregistrement en cours).
        static readonly int[] RecColors = { 0x000080, 0x1E5AC8, 0x4FA3E0, 0x008080, 0x1E7D32, 0xB71C1C, 0x6D1028, 0x6A1B9A, 0xD81B60, 0x6D4C41, 0x607080, 0x000000, 0xF2C200 };
        // Autres boutons : les mêmes, plus orange et blanc.
        static readonly int[] ButtonColors = { 0x000080, 0x1E5AC8, 0x4FA3E0, 0x008080, 0x1E7D32, 0xB71C1C, 0x6D1028, 0x6A1B9A, 0xD81B60, 0x6D4C41, 0x607080, 0x000000, 0xF2C200, 0xFF8C00, 0xFFFFFF };

        ToolStripMenuItem BuildRecColorMenu()
        {
            return BuildColorMenu(Lang.T("Couleur du bouton REC", "REC button colour"), settings.RecColor, RecColors, true, SetRecColor);
        }

        // Noms des couleurs de ButtonColors (RecColors en est le début).
        static string[] ColorNames(bool rec)
        {
            return new[]
            {
                rec ? Lang.T("Bleu marine (par défaut)", "Navy blue (default)") : Lang.T("Bleu marine", "Navy blue"),
                Lang.T("Bleu", "Blue"), Lang.T("Bleu ciel", "Sky blue"), Lang.T("Bleu canard", "Teal"), Lang.T("Vert", "Green"),
                Lang.T("Rouge", "Red"), Lang.T("Bordeaux", "Burgundy"), Lang.T("Violet", "Purple"), Lang.T("Rose", "Pink"),
                Lang.T("Marron", "Brown"), Lang.T("Gris", "Grey"), Lang.T("Noir", "Black"), Lang.T("Jaune", "Yellow"),
                Lang.T("Orange", "Orange"), Lang.T("Blanc", "White"),
            };
        }

        // Sous-menu de couleurs : « Par défaut » (sauf REC, dont le défaut est le bleu marine), la palette,
        // et « Autre couleur… » (choix libre). current = -1 : couleur par défaut ; set(-1) y revient.
        ToolStripMenuItem BuildColorMenu(string title, int current, int[] colors, bool rec, Action<int> set)
        {
            string[] names = ColorNames(rec);
            ToolStripMenuItem menu = new ToolStripMenuItem(title);
            if (current >= 0) menu.Image = ColorSwatch(current);
            bool found = false;
            if (!rec)
            {
                ToolStripMenuItem def = new ToolStripMenuItem(Lang.T("Par défaut", "Default"));
                def.Checked = found = current < 0;
                def.Click += delegate { set(-1); };
                menu.DropDownItems.Add(def);
                menu.DropDownItems.Add(new ToolStripSeparator());
            }
            for (int i = 0; i < colors.Length; i++)
            {
                int rgb = colors[i];
                ToolStripMenuItem it = new ToolStripMenuItem(names[i], ColorSwatch(rgb));
                it.Checked = rgb == current;
                found |= it.Checked;
                it.Click += delegate { set(rgb); };
                menu.DropDownItems.Add(it);
            }
            menu.DropDownItems.Add(new ToolStripSeparator());
            ToolStripMenuItem other = new ToolStripMenuItem(Lang.T("Autre couleur…", "Other colour…"), found ? null : ColorSwatch(current));
            other.Checked = !found;
            other.Click += delegate
            {
                using (ColorDialog d = new ColorDialog())
                {
                    d.FullOpen = true;
                    if (current >= 0)
                    {
                        d.Color = Color.FromArgb(current);
                        d.CustomColors = new int[] { ToBgr(current) };
                    }
                    if (d.ShowDialog(this) == DialogResult.OK) set(d.Color.ToArgb() & 0xFFFFFF);
                }
            };
            menu.DropDownItems.Add(other);
            return menu;
        }

        // ColorDialog.CustomColors est en BGR.
        static int ToBgr(int rgb) { return ((rgb & 0xFF) << 16) | (rgb & 0xFF00) | ((rgb >> 16) & 0xFF); }

        static Bitmap ColorSwatch(int rgb)
        {
            Bitmap b = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(b))
            {
                using (SolidBrush br = new SolidBrush(Color.FromArgb(255, Color.FromArgb(rgb)))) g.FillRectangle(br, 1, 1, 14, 14);
                g.DrawRectangle(Pens.Gray, 1, 1, 13, 13);
            }
            return b;
        }

        void SetRecColor(int rgb)
        {
            settings.RecColor = rgb & 0xFFFFFF;
            settings.Save();
            UpdateRecButton();
        }

        void SetRecCard(string id, string name)
        {
            settings.RecCardId = id;
            settings.RecCardName = name;
            settings.Save();
            Log.Write("REC : carte son du poste = " + (id.Length > 0 ? (RigTci.Is(id) ? "son TCI de l'émetteur-récepteur (" + RigTci.Host() + ":" + RigTci.Port() + ")" : name) : "aucune"));
            ShowStatus(id.Length > 0
                ? Lang.F("REC : « {0} » sera enregistrée quand seul le poste est écouté", "REC: \"{0}\" will be recorded when only the rig is heard", RigCardName)
                : Lang.T("REC : enregistrement des haut-parleurs", "REC: recording the speakers"));
            UpdateRecButton();
            UpdateRigMonitor();
        }

        // Arrêt : fenêtre pour sauvegarder le son (nom, dossier, format). En fermant SDRLink, le fichier est écrit tout de suite.
        void StopRecording(bool closing)
        {
            AudioRecorder r = recorder;
            recorder = null;
            r.Stop();
            UpdateRecButton();
            Log.Write("Enregistrement : arrêt (" + r.Duration.ToString(@"hh\:mm\:ss") + ")");
            if (r.Frames == 0)
            {
                r.Discard();
                ShowStatus(Lang.T("Enregistrement vide : rien à sauvegarder", "Empty recording: nothing to save"));
                return;
            }
            AskSaveRecording(r, closing);
        }

        void AskSaveRecording(AudioRecorder r, bool wait)
        {
            string folder = settings.RecFolder.Length > 0 ? settings.RecFolder
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "SDRLink");
            string path;
            int format;
            using (RecordSaveDialog d = new RecordSaveDialog(r.Duration, recName, folder))
            {
                if (d.ShowDialog(this) != DialogResult.OK)
                {
                    r.Discard();
                    Log.Write("Enregistrement : supprimé sans sauvegarde");
                    ShowStatus(Lang.T("Enregistrement supprimé", "Recording deleted"));
                    return;
                }
                path = d.FilePath;
                format = d.Format;
                settings.RecFolder = d.Folder;
            }
            settings.Save();
            string file = Path.GetFileName(path);
            System.Threading.ThreadStart work = delegate
            {
                Exception error = null;
                try
                {
                    AudioFile.Save(r.TempPath, r.SampleRate, r.Frames, path, format, delegate(int pc)
                    {
                        if (!wait) UiPost(delegate { status.Text = Lang.F("Écriture de « {0} » : {1} %", "Writing \"{0}\": {1}%", file, pc); });
                    });
                    r.Discard();
                    Log.Write("Enregistrement sauvegardé : " + path);
                }
                catch (Exception ex)
                {
                    error = ex;
                    Log.Write("Enregistrement : échec de l'écriture de " + path + " : " + ex.Message);
                }
                Action done = delegate
                {
                    if (error == null) { ShowStatus(Lang.F("Enregistrement sauvegardé : « {0} »", "Recording saved: \"{0}\"", path)); return; }
                    // Le son est gardé : nouvel essai, avec un autre format ou un autre dossier.
                    MessageBox.Show(this, Lang.T("Le fichier n'a pas pu être écrit : ", "The file could not be written: ") + error.Message,
                        "SDRLink", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    AskSaveRecording(r, wait);
                };
                if (wait) done(); else UiPost(done);
            };
            if (wait)
            {
                Cursor = Cursors.WaitCursor;
                try { work(); } finally { Cursor = Cursors.Default; }
                return;
            }
            // Écriture en arrière-plan ; SDRLink attend sa fin avant de se fermer (thread de premier plan).
            System.Threading.Thread t = new System.Threading.Thread(work);
            t.IsBackground = false;
            t.Name = "REC écriture";
            t.Start();
        }

        // Action renvoyée vers la fenêtre (ignorée si elle est déjà fermée).
        void UiPost(Action a)
        {
            try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); } catch (InvalidOperationException) { }
        }

        void UpdateRecButton()
        {
            bool on = recorder != null;
            Color idle = Color.FromArgb(255, Color.FromArgb(settings.RecColor));
            btnRec.BackColor = on ? Color.FromArgb(255, 140, 0) : idle;
            // Texte blanc, noir sur les fonds clairs (jaune, bleu ciel…).
            btnRec.ForeColor = !on && idle.R * 299 + idle.G * 587 + idle.B * 114 > 160000 ? Color.Black : Color.White;
            // Bordure comme les Mute : plus claire que le fond au repos (vert 0,120,60 → 0,150,75), plus foncée en marche
            // (rouge 200,0,0 → 150,0,0).
            btnRec.FlatAppearance.BorderColor = on ? Color.FromArgb(190, 105, 0) : Lighter(idle);
            Image old = btnRec.Image;
            btnRec.Image = RecLabel(btnRec.ClientSize, btnRec.ForeColor);
            if (old != null) old.Dispose();
            tips.SetToolTip(btnRec, on
                ? Lang.T("Arrêter l'enregistrement et sauvegarder le son", "Stop recording and save the sound")
                : Lang.T("Enregistrer le son entendu dans les haut-parleurs (clic droit : carte son du poste, couleur)", "Record the sound heard in the speakers (right-click: rig sound card, colour)"));
        }

        // Bordure d'un quart plus claire (au moins un peu pour le noir).
        static Color Lighter(Color c)
        {
            return Color.FromArgb(Math.Min(255, c.R * 5 / 4 + 15), Math.Min(255, c.G * 5 / 4 + 15), Math.Min(255, c.B * 5 / 4 + 15));
        }

        // Contour : plus clair sur un fond sombre, plus foncé sur un fond clair (sinon invisible sur blanc ou jaune).
        static Color Outline(Color c)
        {
            return IsLight(c) ? Color.FromArgb(c.R * 3 / 4, c.G * 3 / 4, c.B * 3 / 4) : Lighter(c);
        }

        // « REC » dans la police des boutons Mute, centré, sans retour à la ligne.
        Bitmap RecLabel(Size size, Color fore)
        {
            Bitmap b = new Bitmap(Math.Max(1, size.Width - 2), Math.Max(1, size.Height - 2));
            using (Graphics g = Graphics.FromImage(b))
            using (SolidBrush br = new SolidBrush(fore))
            using (StringFormat sf = new StringFormat(StringFormatFlags.NoWrap | StringFormatFlags.NoClip))
            {
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                sf.Alignment = sf.LineAlignment = StringAlignment.Center;
                g.DrawString("REC", btnRec.Font, br, new RectangleF(0, 0, b.Width, b.Height), sf);
            }
            return b;
        }

        // Bouton ▾ : les 20 dernières mémoires utilisées (nom s'il y en a un, sinon fréquence).
        void ShowRecentMemories()
        {
            BuildRecentMenu().Show(btnMemRecent, new Point(0, btnMemRecent.Height));
        }

        ContextMenuStrip BuildRecentMenu()
        {
            ContextMenuStrip m = new ContextMenuStrip();
            if (settings.Memories.Recent.Count == 0)
            {
                ToolStripMenuItem none = new ToolStripMenuItem(Lang.T("(aucune mémoire utilisée)", "(no memory used yet)"));
                none.Enabled = false;
                m.Items.Add(none);
            }
            foreach (Memory r in settings.Memories.Recent.ToArray())
            {
                Memory mem = r;
                ToolStripMenuItem it = new ToolStripMenuItem(mem.Label);
                it.ToolTipText = Memory.KHz(mem.Hz) + " kHz" + (mem.Mode != "" ? "  " + Modes.Display(mem.Mode) : "");
                it.Click += delegate { TuneMemory(mem); };
                m.Items.Add(it);
            }
            m.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem open = new ToolStripMenuItem(Lang.T("Mémoires…", "Memories…"));
            open.Click += delegate { ShowMemories(); };
            m.Items.Add(open);
            ToolStripMenuItem clear = new ToolStripMenuItem(Lang.T("Effacer cette liste", "Clear this list"));
            clear.Enabled = settings.Memories.Recent.Count > 0;
            clear.Click += delegate { settings.Memories.Recent.Clear(); settings.Save(); };
            m.Items.Add(clear);
            return m;
        }

        // ---------------------------------------------------------------- Taille du texte

        // Tailles d'origine (100 %) des polices et des contrôles de taille fixe, relevées au premier changement.
        readonly Dictionary<Control, Font> baseFonts = new Dictionary<Control, Font>();
        readonly Dictionary<Control, Size> baseSizes = new Dictionary<Control, Size>();
        readonly Dictionary<Control, int> baseWidths = new Dictionary<Control, int>();
        readonly Dictionary<ToolStripItem, Font> baseItemFonts = new Dictionary<ToolStripItem, Font>();
        Font baseFormFont;
        readonly Dictionary<Control, Size> baseMins = new Dictionary<Control, Size>(), lastMins = new Dictionary<Control, Size>();
        readonly Dictionary<Control, Padding> baseMargins = new Dictionary<Control, Padding>(), lastMargins = new Dictionary<Control, Padding>();
        readonly Dictionary<Control, Padding> basePads = new Dictionary<Control, Padding>(), lastPads = new Dictionary<Control, Padding>();

        readonly Dictionary<Control, int> baseFlowW = new Dictionary<Control, int>();

        // Proportions conservées : une ligne qui tient sur une seule rangée en plein écran ne se replie plus quand la fenêtre
        // est réduite (le texte réduit prend un peu plus de place, elle se replierait plus tôt). Sa largeur en plein écran est
        // calculée d'après la largeur de départ de chacun de ses éléments affichés. Tout est rétabli à l'échelle 1.
        readonly List<FlowLayoutPanel> unwrapped = new List<FlowLayoutPanel>();
        void SetRowWrapping(Control parent, double fp)
        {
            if (parent == this)
            {
                foreach (FlowLayoutPanel r in unwrapped) r.WrapContents = true;
                unwrapped.Clear();
                if (propK >= 0.999) return;
            }
            int full = WorkArea.Width - 24;
            foreach (Control c in parent.Controls)
            {
                if (c is WebView2) continue;
                FlowLayoutPanel r = c as FlowLayoutPanel;
                if (r != null && r.WrapContents && r.Dock == DockStyle.Fill)
                {
                    double w = FullRowWidth(r, fp);
                    if (w > 0 && w <= full) { r.WrapContents = false; unwrapped.Add(r); }
                    continue;
                }
                if (c.Controls.Count > 0) SetRowWrapping(c, fp);
            }
        }

        // Largeur d'une ligne sur une seule rangée, à l'échelle 1 (fp = taille du texte) ; -1 si un élément est inconnu.
        double FullRowWidth(FlowLayoutPanel r, double fp)
        {
            Padding p;
            double w = basePads.TryGetValue(r, out p) ? p.Horizontal : r.Padding.Horizontal;
            foreach (Control k in r.Controls)
            {
                if (!k.Visible) continue;
                int bw;
                if (!baseFlowW.TryGetValue(k, out bw)) return -1;
                Padding m;
                w += bw * fp + (baseMargins.TryGetValue(k, out m) ? m.Horizontal : k.Margin.Horizontal);
            }
            return w;
        }

        // Ligne qui ne se replie plus la plus à l'étroit : largeur sur une rangée / largeur disponible (plus de 1 : elle dépasse).
        double WorstClip()
        {
            double worst = 0;
            // Largeur disponible prise sur la fenêtre : une ligne qui ne se replie plus peut élargir sa colonne au-delà.
            int avail = ClientSize.Width - 8;
            if (avail < 50) return 0;
            foreach (FlowLayoutPanel r in unwrapped)
                if (r.Visible) worst = Math.Max(worst, (double)(r.GetPreferredSize(new Size(100000, 0)).Width + r.Margin.Horizontal) / avail);
            return worst;
        }

        Padding ScalePad(Padding p)
        {
            return new Padding((int)Math.Round(p.Left * propK), (int)Math.Round(p.Top * propK), (int)Math.Round(p.Right * propK), (int)Math.Round(p.Bottom * propK));
        }

        void CaptureBaseSizes(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                if (c is WebView2) continue;
                baseFonts[c] = c.Font;
                // Zones de saisie et listes : la hauteur suit la police, seule la largeur est agrandie.
                if (c is TextBoxBase || c is ComboBox || c is UpDownBase) baseWidths[c] = c.Width;
                else if (!c.AutoSize && c.Dock == DockStyle.None && !(c is FlowLayoutPanel) && !(c is TableLayoutPanel)) baseSizes[c] = c.Size;
                // Tailles minimales des boutons (30 × 25…) : elles suivent les proportions (Look), pas la taille du texte.
                if (!baseSizes.ContainsKey(c) && !c.MinimumSize.IsEmpty && !(c is Form)) baseMins[c] = lastMins[c] = c.MinimumSize;
                // Marges et retraits : eux aussi suivent les proportions, pour que les lignes se replient comme en plein écran.
                baseMargins[c] = lastMargins[c] = c.Margin;
                // Largeur de départ de chaque élément d'une ligne : sert à vérifier qu'une ligne réduite se replie comme en grand.
                if (parent is FlowLayoutPanel) baseFlowW[c] = c.AutoSize ? c.GetPreferredSize(Size.Empty).Width : c.Width;
                basePads[c] = lastPads[c] = c.Padding;
                ToolStrip ts = c as ToolStrip;
                if (ts != null) foreach (ToolStripItem i in ts.Items) baseItemFonts[i] = i.Font;
                CaptureBaseSizes(c);
            }
        }

        // Taille du texte de la fenêtre principale (100 % = taille d'origine) ; les boutons et curseurs de taille fixe suivent.
        void ApplyFontScale(int percent)
        {
            if (baseFormFont == null) { baseFormFont = Font; CaptureBaseSizes(this); }
            float f = (float)(percent / 100.0 * propK);
            // Mise en page et dessin suspendus partout (pas seulement sur la fenêtre) : sinon chaque police changée relance
            // la mise en page de sa ligne, et le tout prend plusieurs secondes.
            List<Control> boxes = new List<Control>();
            CollectContainers(this, boxes);
            SetRedraw(false);
            foreach (Control c in boxes) c.SuspendLayout();
            SuspendLayout();
            // Minimum laissé tel quel par le code qui le recalcule (largeur sur le texte) : celui-ci le repose plus bas.
            foreach (KeyValuePair<Control, Size> kv in baseMins)
            {
                Size last;
                if (!lastMins.TryGetValue(kv.Key, out last) || kv.Key.MinimumSize != last) continue;
                Size s = new Size(Math.Max(8, (int)Math.Round(kv.Value.Width * propK)), Math.Max(8, (int)Math.Round(kv.Value.Height * propK)));
                kv.Key.MinimumSize = lastMins[kv.Key] = s;
            }
            // Marge ou retrait reposé entre-temps par un autre code (affichage ptt…) : laissé tel quel.
            foreach (KeyValuePair<Control, Padding> kv in baseMargins)
                if (kv.Key.Margin == lastMargins[kv.Key]) kv.Key.Margin = lastMargins[kv.Key] = ScalePad(kv.Value);
            foreach (KeyValuePair<Control, Padding> kv in basePads)
                if (kv.Key.Padding == lastPads[kv.Key]) kv.Key.Padding = lastPads[kv.Key] = ScalePad(kv.Value);
            Action<float> setFonts = delegate(float g)
            {
                Font = new Font(baseFormFont.FontFamily, baseFormFont.Size * g, baseFormFont.Style);
                foreach (KeyValuePair<Control, Font> kv in baseFonts) kv.Key.Font = new Font(kv.Value.FontFamily, kv.Value.Size * g, kv.Value.Style);
                foreach (KeyValuePair<ToolStripItem, Font> kv in baseItemFonts) kv.Key.Font = new Font(kv.Value.FontFamily, kv.Value.Size * g, kv.Value.Style);
                UrlLabelFont();
            };
            setFonts(f);
            foreach (KeyValuePair<Control, Size> kv in baseSizes)
            {
                // Taille minimale égale à la taille (bouton ⇄) : levée le temps du changement, sinon il ne rapetisserait pas.
                bool fixedMin = kv.Key.MinimumSize.Width > 0;
                if (fixedMin) kv.Key.MinimumSize = Size.Empty;
                kv.Key.Size = new Size((int)Math.Round(kv.Value.Width * f), (int)Math.Round(kv.Value.Height * f));
                if (fixedMin) kv.Key.MinimumSize = kv.Key.Size;
            }
            foreach (KeyValuePair<Control, int> kv in baseWidths) kv.Key.Width = (int)Math.Round(kv.Value * f);
            // Proportions conservées : les lignes gardent leurs rangées du plein écran ; texte un peu plus petit (15 % au plus)
            // si l'une d'elles dépasse alors à droite.
            SetRowWrapping(this, percent / 100.0);
            if (propK < 0.999 && unwrapped.Count > 0)
            {
                float g = f;
                for (int i = 0; i < 6 && g > f * 0.85f; i++)
                {
                    double m = WorstClip();
                    if (m <= 1.0) break;
                    g = Math.Max(f * 0.85f, (float)(g / (m * 1.01)));
                    setFonts(g);
                }
                // Ligne qui dépasse encore (très petite fenêtre : les bords fixes des boutons) : elle se replie, rien n'est caché.
                int avail = ClientSize.Width - 8;
                for (int i = unwrapped.Count - 1; i >= 0; i--)
                    if (unwrapped[i].Visible && unwrapped[i].GetPreferredSize(new Size(100000, 0)).Width + unwrapped[i].Margin.Horizontal > avail)
                    { unwrapped[i].WrapContents = true; unwrapped.RemoveAt(i); }
            }
            // Boutons de taille fixe (USB, LSB…) : en réduit, leurs bords ne rétrécissent pas ; le texte est réduit juste assez pour tenir.
            if (propK < 0.999)
                foreach (KeyValuePair<Control, Size> kv in baseSizes)
                {
                    Button b = kv.Key as Button;
                    if (b == null || string.IsNullOrEmpty(b.Text)) continue;
                    for (int i = 0; i < 5 && b.Width > 10 && b.Font.Size > 3f; i++)
                    {
                        int need = TextRenderer.MeasureText(b.Text, b.Font, Size.Empty, TextFormatFlags.NoPadding).Width + 12;   // bords et retraits fixes d'un bouton plat
                        if (need <= b.Width) break;
                        b.Font = new Font(b.Font.FontFamily, Math.Max(3f, b.Font.Size * b.Width / need * 0.97f), b.Font.Style);
                    }
                }
            ResizeRecButton();   // REC et Mute TX reprennent la largeur de Mute WebSDR à la nouvelle taille
            SizeFreqLabels();
            UpdateReinitButton();
            UpdateFindModeButton();
            UpdateDiversityButton(true);
            for (int i = boxes.Count - 1; i >= 0; i--) boxes[i].ResumeLayout(true);
            ResumeLayout(true);
            SetRedraw(true);
            // Affichages réduit et mini : la ligne PTT reste entière ; en mini, la hauteur de la fenêtre suit celle des lignes.
            if (viewShown != 0) KeepRowWhole();
            if (viewShown == 2) FitMiniHeight();
            if (viewShown != 0) FitOnScreen();
        }

        static void CollectContainers(Control parent, List<Control> into)
        {
            foreach (Control c in parent.Controls)
            {
                if (c.Controls.Count == 0 || c is WebView2) continue;
                into.Add(c);
                CollectContainers(c, into);
            }
        }

        void SetRedraw(bool on)
        {
            if (!IsHandleCreated) return;
            SendMessage(Handle, 0x000B, (IntPtr)(on ? 1 : 0), IntPtr.Zero);   // WM_SETREDRAW
            if (on) Invalidate(true);
        }

        // Petite fenêtre « Taille du texte » : 70 à 200 %, appliquée en direct ; Annuler revient à la taille d'avant.
        void AskFontScale()
        {
            int before = settings.FontScale;
            using (Form d = new Form())
            {
                d.Text = Lang.T("Taille du texte", "Text size");
                d.FormBorderStyle = FormBorderStyle.FixedDialog;
                d.MaximizeBox = d.MinimizeBox = false;
                d.ShowInTaskbar = false;
                d.StartPosition = FormStartPosition.CenterParent;
                d.Font = new Font("Segoe UI", 9f);
                d.ClientSize = new Size(420, 132);
                Label l = new Label { Text = Lang.T("Taille du texte de la fenêtre (100 % = taille d'origine) :", "Window text size (100% = original size):"), Location = new Point(12, 14), AutoSize = true };
                TrackBar tb = new TrackBar { Minimum = Settings.FontScaleMin / 5, Maximum = Settings.FontScaleMax / 5, TickFrequency = 2, SmallChange = 1, LargeChange = 2, Value = before / 5 };
                tb.SetBounds(46, 38, 270, 40);
                Button minus = new Button { Text = "−" }, plus = new Button { Text = "+" }, reset = new Button { Text = "100 %" };
                minus.SetBounds(12, 40, 30, 28);
                plus.SetBounds(320, 40, 30, 28);
                Label value = new Label { Location = new Point(356, 46), AutoSize = true };
                reset.SetBounds(12, 90, 80, 28);
                Button ok = new Button { Text = "OK", DialogResult = DialogResult.OK };
                Button cancel = new Button { Text = Lang.T("Annuler", "Cancel"), DialogResult = DialogResult.Cancel };
                ok.SetBounds(240, 90, 80, 28);
                cancel.SetBounds(326, 90, 80, 28);
                d.AcceptButton = ok;
                d.CancelButton = cancel;
                Action show = delegate { value.Text = tb.Value * 5 + " %"; };
                tb.ValueChanged += delegate { show(); ApplyFontScale(tb.Value * 5); };
                minus.Click += delegate { tb.Value = Math.Max(tb.Minimum, tb.Value - 1); };
                plus.Click += delegate { tb.Value = Math.Min(tb.Maximum, tb.Value + 1); };
                reset.Click += delegate { tb.Value = 20; };
                show();
                d.Controls.AddRange(new Control[] { l, minus, tb, plus, value, reset, ok, cancel });
                Theme.Apply(d);
                if (d.ShowDialog(this) == DialogResult.OK) settings.FontScale = tb.Value * 5;
                else if (tb.Value * 5 != before) ApplyFontScale(before);
            }
            Log.Write("Taille du texte : " + settings.FontScale + " %");
            settings.Save();
        }

        // ---------------------------------------------------------------- Barre d'état et historique des messages

        // 20 derniers messages (le plus récent en tête) ; un type de message masqué reste dans l'historique
        // mais ne s'affiche plus dans la barre.
        const int HistorySize = 20;
        readonly List<DateTime> historyTimes = new List<DateTime>();
        readonly List<string> historyTexts = new List<string>();

        void ShowStatus(string text)
        {
            text = text ?? "";
            if (text.Length > 0)
            {
                if (historyTexts.Count > 0 && historyTexts[0] == text) historyTimes[0] = DateTime.Now;   // message répété
                else
                {
                    historyTimes.Insert(0, DateTime.Now);
                    historyTexts.Insert(0, text);
                    if (historyTexts.Count > HistorySize) { historyTimes.RemoveAt(HistorySize); historyTexts.RemoveAt(HistorySize); }
                }
                if (settings.HiddenMessages.Contains(MessageKey(text))) return;
                VoiceStatus(text);
            }
            status.Text = text;
        }

        // Type d'un message : son texte sans les nombres ni les noms entre guillemets (fréquences, appareils, favoris…).
        public static string MessageKey(string text)
        {
            string k = Regex.Replace(text ?? "", "«[^»]*»|\"[^\"]*\"|“[^”]*”|„[^“”]*[“”]", "«…»");
            k = Regex.Replace(k, "\\d+([.,]\\d+)*", "#");
            return k.Replace("|", "/").Trim();
        }

        void FillStatusHistory(ContextMenuStrip m)
        {
            m.Items.Clear();
            ToolStripMenuItem title = new ToolStripMenuItem(Lang.F("{0} derniers messages (clic : masquer ou réafficher ce type de message, ✓ = masqué)",
                "Last {0} messages (click: hide or show this kind of message again, ✓ = hidden)", HistorySize));
            title.Enabled = false;
            m.Items.Add(title);
            if (historyTexts.Count == 0)
            {
                ToolStripMenuItem none = new ToolStripMenuItem(Lang.T("(aucun message)", "(no message)"));
                none.Enabled = false;
                m.Items.Add(none);
            }
            for (int i = 0; i < historyTexts.Count; i++)
            {
                string text = historyTexts[i], key = MessageKey(text);
                ToolStripMenuItem it = new ToolStripMenuItem(historyTimes[i].ToString("HH:mm:ss") + "   " + (text.Length > 140 ? text.Substring(0, 137) + "…" : text));
                it.Checked = settings.HiddenMessages.Contains(key);
                it.ToolTipText = text;
                it.Click += delegate { ToggleHiddenMessage(key); };
                m.Items.Add(it);
            }
            m.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem showAll = new ToolStripMenuItem(Lang.F("Réafficher tous les messages masqués ({0})", "Show all hidden messages again ({0})", settings.HiddenMessages.Count));
            showAll.Enabled = settings.HiddenMessages.Count > 0;
            showAll.Click += delegate
            {
                settings.HiddenMessages.Clear();
                settings.Save();
                Log.Write("Barre d'état : tous les messages réaffichés");
            };
            m.Items.Add(showAll);
        }

        void ToggleHiddenMessage(string key)
        {
            if (settings.HiddenMessages.Remove(key)) Log.Write("Barre d'état : messages réaffichés [" + key + "]");
            else
            {
                settings.HiddenMessages.Add(key);
                Log.Write("Barre d'état : messages masqués [" + key + "]");
                if (MessageKey(status.Text) == key) status.Text = "";
            }
            settings.Save();
        }

        // ---------------------------------------------------------------- Mise à jour

        const string ReleasesUrl = "https://github.com/F5pbgLudovic/SDRLink/releases";

        // Au démarrage (case cochée) : dernière version publiée sur GitHub ; si elle est plus récente, fenêtre avec le lien
        // vers la page de cette version (et lien dans la barre d'état). Case cochée à la main : fenêtre dans tous les cas.
        void CheckForUpdate() { CheckForUpdate(false); }

        bool updateChecking;   // vérification demandée par le bouton en cours (un 2e clic ne relance rien)

        void CheckForUpdate(bool manual)
        {
            if (manual)
            {
                if (updateChecking) return;
                updateChecking = true;
                ShowStatus(Lang.T("Recherche des mises à jour sur GitHub…", "Checking GitHub for updates…"));
            }
            System.Threading.Thread t = new System.Threading.Thread(delegate()
            {
                string tag = null, url = null;
                Updater.Asset asset = null;
                try
                {
                    ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;   // TLS 1.2
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/F5pbgLudovic/SDRLink/releases/latest");
                    req.Timeout = 8000;
                    req.UserAgent = "SDRLink/" + Program.Version + " (F5PBG)";
                    req.Accept = "application/vnd.github+json";
                    string json;
                    using (WebResponse resp = req.GetResponse())
                    using (StreamReader r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) json = r.ReadToEnd();
                    ParseRelease(json, out tag, out url);
                    asset = Updater.FindExe(json);
                }
                catch (Exception ex) { Log.Write("Mise à jour : vérification impossible (" + ex.Message + ")"); }
                if (tag == null && !manual) return;
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        if (manual) updateChecking = false;
                        if (tag == null) { ShowUpdateWindow(null, null, null); return; }
                        if (!IsNewer(tag, Program.Version))
                        {
                            Log.Write("Mise à jour : V" + Program.Version + " est la dernière version");
                            if (manual) ShowUpdateWindow(tag, url, null);
                            return;
                        }
                        Log.Write("Mise à jour : V" + tag + " disponible");
                        updateVersion = tag;
                        updateUrl = url;
                        updateAsset = asset;
                        lblUpdate.Text = Lang.F("⚠ Mise à jour V{0} disponible : cliquez pour la télécharger", "⚠ Update V{0} available: click to download it", updateVersion);
                        lblUpdate.Visible = true;
                        StyleUpdateLabel();
                        ShowUpdateWindow(tag, url, asset);
                    });
                }
                catch (InvalidOperationException) { }   // fenêtre fermée entre-temps
            });
            t.IsBackground = true;
            t.Start();
        }

        // Réponse de l'API GitHub (dernière version) : numéro sans le « v » et adresse de la page de cette version.
        static void ParseRelease(string json, out string tag, out string url)
        {
            Match m = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?([0-9][0-9.]*)\"");
            tag = m.Success ? m.Groups[1].Value.TrimEnd('.') : null;
            m = Regex.Match(json, "\"html_url\"\\s*:\\s*\"(https://github\\.com/[^\"]+/releases/tag/[^\"]+)\"");
            url = m.Success ? m.Groups[1].Value : ReleasesUrl + "/latest";
        }

        static bool IsNewer(string latest, string current)
        {
            Version a, b;
            if (!Version.TryParse(latest.Contains(".") ? latest : latest + ".0", out a)) return false;
            if (!Version.TryParse(current.Contains(".") ? current : current + ".0", out b)) return false;
            return a > b;
        }

        void OpenUpdatePage() { OpenUrl(updateUrl ?? ReleasesUrl + "/latest"); }

        void OpenUrl(string url)
        {
            try { System.Diagnostics.Process.Start(url); }
            catch (Exception ex) { Notice(ex.Message, MessageBoxIcon.Warning, null); }
        }

        // Fenêtre de mise à jour : version utilisée, dernière version publiée, lien direct vers la page de cette
        // version et vers la liste des versions. latest = null : vérification impossible (case cochée à la main).
        // asset : SDRLink.exe de cette version (lien de mise à jour automatique), null si GitHub n'en donne pas.
        void ShowUpdateWindow(string latest, string url, Updater.Asset asset)
        {
            if (IsDisposed) return;
            // 1.65 : non bloquante (ouverte d'elle-même au démarrage), fermée seule au bout de 2 minutes.
            ShowFloating(UpdateWindow(Font, latest, url, asset, chkUpdates.Checked, OpenUrl), delegate(DialogResult r)
            {
                if (r == DialogResult.OK) OpenUrl(url);
                else if (r == DialogResult.Yes) AutoUpdate(latest, url, asset);
            });
        }

        // Mise à jour automatique : téléchargement et contrôle de SDRLink.exe, remplacement de l'exe utilisé
        // (l'ancien est renommé SDRLink.previous.exe, que la nouvelle version supprime en démarrant), lancement de la nouvelle
        // version, fermeture de celle-ci.
        // En cas d'échec : explication et proposition d'ouvrir la page de téléchargement.
        void AutoUpdate(string version, string url, Updater.Asset asset)
        {
            string exe = Application.ExecutablePath, dir = Path.GetDirectoryName(exe), dl = Updater.DownloadPath(exe);
            if (!Updater.CanWrite(dir))
            {
                AutoUpdateFailed(version, url, Lang.F("SDRLink n'a pas le droit d'écrire dans le dossier {0} (lancez-le en administrateur, ou installez-le dans un dossier à vous).",
                    "SDRLink is not allowed to write to the folder {0} (run it as administrator, or put it in a folder of your own).", dir));
                return;
            }
            Log.Write("Mise à jour automatique : téléchargement de V" + version + " (" + asset.Url + ", " + asset.Size + " octets, SHA-256 " + (asset.Sha256 ?? "non publiée") + ")");
            string err;
            using (UpdateProgressForm p = new UpdateProgressForm(Font, version, asset, dl))
            {
                p.ShowDialog(this);
                err = p.Error;
            }
            if (err == "") { Log.Write("Mise à jour automatique : annulée"); ShowStatus(Lang.T("Mise à jour annulée.", "Update cancelled.")); return; }
            if (err == null) err = Updater.Install(exe, dl);
            if (err != null)
            {
                try { if (File.Exists(dl)) File.Delete(dl); } catch { }
                AutoUpdateFailed(version, url, err);
                return;
            }
            try
            {
                System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo(exe,
                    Updater.AfterUpdateArg + " " + System.Diagnostics.Process.GetCurrentProcess().Id);
                // 1.78 : lancement par le shell, sans transmettre les prises et fichiers ouverts (le port du serveur TCI
                // restait pris par la nouvelle version après la fermeture de l'ancienne).
                psi.UseShellExecute = true;
                psi.WorkingDirectory = dir;
                System.Diagnostics.Process.Start(psi).Dispose();
            }
            catch (Exception ex)
            {
                Updater.Restore(exe);
                AutoUpdateFailed(version, url, Lang.F("la nouvelle version n'a pas pu être lancée ({0})", "the new version could not be started ({0})", ex.Message));
                return;
            }
            Log.Write("Mise à jour automatique : V" + version + " installée, redémarrage");
            Close();
        }

        void AutoUpdateFailed(string version, string url, string reason)
        {
            Log.Write("Mise à jour automatique : échec (" + reason + ")");
            Notice(Lang.F("La mise à jour automatique n'a pas abouti : {0}\r\n\r\nSDRLink n'a pas été modifié. Ouvrir la page de téléchargement de la V{1} ?",
                    "The automatic update did not complete: {0}\r\n\r\nSDRLink has not been changed. Open the download page of V{1}?", reason, version),
                    MessageBoxIcon.Warning, delegate { OpenUrl(url ?? ReleasesUrl + "/latest"); });
        }

        // autoCheck : case du bouton « Vérifier les mises à jour » (vérification automatique au démarrage).
        static Form UpdateWindow(Font font, string latest, string url, Updater.Asset asset, bool autoCheck, Action<string> openUrl)
        {
            bool newer = latest != null && IsNewer(latest, Program.Version);
            Form f = new Form();
            {
                f.Text = newer ? Lang.T("SDRLink : mise à jour disponible", "SDRLink: update available") : Lang.T("SDRLink : mises à jour", "SDRLink: updates");
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = f.MinimizeBox = false;
                f.ShowInTaskbar = false;
                f.StartPosition = FormStartPosition.CenterParent;
                f.Font = font;
                int y = 16, w = 520;
                Label title = new Label { AutoSize = true, Location = new Point(14, y), Font = new Font(font, FontStyle.Bold) };
                title.Text = latest == null ? Lang.T("Impossible de joindre GitHub pour vérifier les mises à jour.", "Could not reach GitHub to check for updates.")
                    : newer ? Lang.F("Une nouvelle version de SDRLink est disponible : V{0}", "A new version of SDRLink is available: V{0}", latest)
                    : Lang.T("Vous utilisez la dernière version de SDRLink.", "You are using the latest version of SDRLink.");
                f.Controls.Add(title);
                y += 34;
                Label info = new Label { AutoSize = true, Location = new Point(14, y) };
                info.Text = Lang.F("Version utilisée : V{0}", "Version in use: V{0}", Program.Version) + "\r\n" +
                    (latest == null ? Lang.T("Dernière version publiée : inconnue", "Latest published version: unknown")
                                    : Lang.F("Dernière version publiée : V{0}", "Latest published version: V{0}", latest));
                f.Controls.Add(info);
                y += 48;
                List<LinkLabel> links = new List<LinkLabel>();
                Button auto = null;
                if (newer && asset != null)
                {
                    // 1.80 : gros bouton vert (un simple lien passait inaperçu) ; les liens vers la page restent dessous
                    // (certains antivirus bloquent un programme qui se remplace lui-même).
                    auto = new Button { Font = new Font(font.FontFamily, font.Size * 1.25f, FontStyle.Bold), Tag = Theme.Custom,
                        FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false, Cursor = Cursors.Hand,
                        BackColor = Color.FromArgb(0, 150, 75), ForeColor = Color.White,
                        Text = Lang.F("➜ Mettre à jour automatiquement en V{0} maintenant", "➜ Update to V{0} automatically now", latest) };
                    auto.FlatAppearance.BorderColor = Color.FromArgb(0, 100, 50);
                    auto.FlatAppearance.BorderSize = 2;
                    auto.FlatAppearance.MouseOverBackColor = Color.FromArgb(0, 175, 90);
                    auto.FlatAppearance.MouseDownBackColor = Color.FromArgb(0, 120, 60);
                    Size ts = TextRenderer.MeasureText(auto.Text, auto.Font);
                    auto.SetBounds(14, y, ts.Width + 48, ts.Height + 22);
                    auto.Click += delegate { f.DialogResult = DialogResult.Yes; if (!f.Modal) f.Close(); };
                    f.Controls.Add(auto);
                    y = auto.Bottom + 8;
                    f.Controls.Add(new Label { AutoSize = true, Location = new Point(14, y), Text =
                        Lang.T("Télécharge SDRLink.exe sur GitHub, vérifie son empreinte, le met à la place de celui-ci et redémarre SDRLink.",
                               "Downloads SDRLink.exe from GitHub, checks its fingerprint, puts it in place of this one and restarts SDRLink.") + "\r\n" +
                        Lang.T("Si l'antivirus bloque la mise à jour automatique, utilisez les liens ci-dessous.",
                               "If your antivirus blocks the automatic update, use the links below.") });
                    y += 52;
                }
                if (newer)
                {
                    f.Controls.Add(new Label { AutoSize = true, Location = new Point(14, y), Text = Lang.F("Page de la version {0} (téléchargement, nouveautés) :", "Version {0} page (download, what's new):", latest) });
                    y += 22;
                    links.Add(new LinkLabel { AutoSize = true, Location = new Point(14, y), Text = url });
                    y += 30;
                }
                f.Controls.Add(new Label { AutoSize = true, Location = new Point(14, y), Text = Lang.T("Toutes les versions (la dernière est marquée « Latest ») :", "All versions (the latest one is marked “Latest”):") });
                y += 22;
                links.Add(new LinkLabel { AutoSize = true, Location = new Point(14, y), Text = ReleasesUrl });
                y += 34;
                // État de la vérification automatique, dans tous les cas (nouvelle version, à jour, GitHub injoignable).
                f.Controls.Add(new Label { AutoSize = true, Location = new Point(14, y), Text = autoCheck
                    ? Lang.T("Vérification automatique au démarrage : activée.", "Automatic check at startup: on.") + "\r\n" + (newer
                      ? Lang.T("Pour ne plus être prévenu, décochez la case du bouton « Vérifier les mises à jour ».", "To stop these notices, untick the box of the “Check for updates” button.")
                      : Lang.T("Vous serez prévenu au démarrage dès qu'une nouvelle version sera publiée.", "You will be told at startup as soon as a new version is published."))
                    : Lang.T("Vérification automatique au démarrage : désactivée.", "Automatic check at startup: off.") + "\r\n" +
                      Lang.T("Pour l'activer, cochez la case du bouton « Vérifier les mises à jour ».", "To turn it on, tick the box of the “Check for updates” button.") });
                y += 44;
                foreach (LinkLabel l in links)
                {
                    string target = l.Text;
                    l.LinkClicked += delegate { openUrl(target); };
                    f.Controls.Add(l);
                }
                // Largeur selon le texte le plus long (certaines langues sont plus longues que le français).
                foreach (Control c in f.Controls) w = Math.Max(w, c.Left + c.PreferredSize.Width + 14);
                Button close = new Button { Text = newer ? Lang.T("Plus tard", "Later") : Lang.T("Fermer", "Close"), DialogResult = DialogResult.Cancel };
                int cw = Math.Max(110, TextRenderer.MeasureText(close.Text, font).Width + 30);
                close.SetBounds(w - 14 - cw, y, cw, 30);
                if (newer)
                {
                    Button open = new Button { Text = Lang.T("Ouvrir la page de la mise à jour", "Open the update page"), DialogResult = DialogResult.OK };
                    int ow = Math.Max(240, TextRenderer.MeasureText(open.Text, font).Width + 30);
                    open.SetBounds(close.Left - 8 - ow, y, ow, 30);
                    f.Controls.Add(open);
                    f.AcceptButton = auto != null ? (IButtonControl)auto : open;
                }
                f.Controls.Add(close);
                f.CancelButton = close;
                if (!newer) f.AcceptButton = close;
                f.ClientSize = new Size(w, y + 44);
                Theme.Apply(f);
                foreach (LinkLabel l in links)
                    l.LinkColor = l.ActiveLinkColor = l.VisitedLinkColor = Theme.RigFreq;
                if (auto != null) f.Shown += delegate { auto.Focus(); };
            }
            return f;
        }

        void StyleUpdateLabel()
        {
            if (lblUpdate == null) return;
            lblUpdate.BackColor = Color.FromArgb(0, 150, 75);
            lblUpdate.ForeColor = Color.White;
        }
        void ManageFavorites()
        {
            using (FavoritesDialog d = new FavoritesDialog(settings.Favorites, CurrentPage, settings.ListNames, settings.CurrentList, delegate(string url) { Navigate(url); }))
            {
                d.ShowDialog(this);
                FillFavListCombo();
                RefillUrlCombo();
                // Favoris modifiés (supprimé, adresse changée...) : on retrouve celui de la page affichée.
                if (web.CoreWebView2 != null) OnPageChanged(web.CoreWebView2.Source);
                if (d.ToOpen != null) Navigate(d.ToOpen.Url);
            }
            SaveUiToSettings();
            settings.Save();
        }
    }
}
