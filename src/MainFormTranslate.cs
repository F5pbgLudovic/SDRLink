using System;
using System.Drawing;
using System.Windows.Forms;

namespace SDRLink
{
    // ---------------------------------------------------------------- Traduction de la parole reçue (1.62)
    // Bouton Traduction (ligne du WebSDR, après « Mode ? », depuis la 1.67 ; avant : ligne du son, après EQ) : clic = marche / arrêt ; clic droit = paramètres (clé Google Gemini gratuite, langue, voix).
    // La traduction écoute la même réception que les décodeurs (DecodeFeed : poste, WebSDR, ExpertSDR ou HDSDR).
    public partial class MainForm
    {
        Button btnTr;
        Translator translator;
        TranslateForm trForm;

        void CreateTranslateButton()
        {
            btnTr = new Button();
            btnTr.AutoSize = true;
            btnTr.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            btnTr.MinimumSize = new Size(36, 25);
            btnTr.Tag = Theme.Custom;
            btnTr.Margin = new Padding(3, 3, 3, 3);
            btnTr.Click += delegate { SetTranslation(translator == null); };
            ContextMenuStrip m = new ContextMenuStrip();
            m.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e)
            {
                m.Items.Clear();
                ToolStripMenuItem on = new ToolStripMenuItem(Lang.T("Traduction en marche", "Translation on"));
                on.Checked = translator != null;
                on.Click += delegate { SetTranslation(translator == null); };
                m.Items.Add(on);
                ToolStripMenuItem set = new ToolStripMenuItem(Lang.T("Paramètres (clé Google gratuite, langue, voix)…", "Settings (free Google key, language, voice)…"));
                set.Click += delegate { OpenTranslateSettings(); };
                m.Items.Add(set);
                ToolStripMenuItem speak = new ToolStripMenuItem(Lang.T("Lire la traduction à voix haute", "Read the translation aloud"));
                speak.Checked = settings.TrSpeak;
                speak.Click += delegate { SetTranslateSpeak(!settings.TrSpeak); };
                m.Items.Add(speak);
                ToolStripMenuItem duck = new ToolStripMenuItem(Lang.T("Couper le son reçu pendant la lecture", "Mute received audio while reading"));
                duck.Checked = settings.TrDuck;
                duck.Enabled = settings.TrSpeak;
                duck.Click += delegate { settings.TrDuck = !settings.TrDuck; settings.Save(); };
                m.Items.Add(duck);
                ToolStripMenuItem win = new ToolStripMenuItem(Lang.T("Afficher la fenêtre de traduction", "Show the translation window"));
                win.Enabled = translator != null;
                win.Click += delegate { ShowTranslateForm(); };
                m.Items.Add(win);
                e.Cancel = false;
            };
            m.Items.Add("-");
            btnTr.ContextMenuStrip = m;
            AddColorMenu(btnTr, Slot("TrOff", () => Lang.T("Couleur traduction arrêtée", "Colour when translation is off")),
                Slot("TrOn", () => Lang.T("Couleur traduction en marche", "Colour when translation is on")));
            Tr(delegate
            {
                UpdateTranslateButton();
                tips.SetToolTip(btnTr, Lang.T("Traduction de la parole reçue (poste ou WebSDR) par Google Gemini, affichée et lue à voix haute si vous le voulez. Clic : marche / arrêt. Clic droit : paramètres (clé Google gratuite, langue, voix), couleurs du bouton",
                    "Translation of received speech (rig or WebSDR) by Google Gemini, shown and read aloud if you wish. Click: on / off. Right-click: settings (free Google key, language, voice), button colours"));
            });
        }

        void UpdateTranslateButton()
        {
            if (btnTr == null) return;
            string t = Lang.T("Traduction", "Translation");
            if (btnTr.Text != t) btnTr.Text = t;
            bool on = translator != null;
            int c = ColorOf(on ? "TrOn" : "TrOff");
            if (on && trDayQuota) c = 0xC86400;   // quota du jour épuisé : orange, plus rien n'est envoyé
            if (c < 0) c = on ? 0x00783C : -1;   // en marche : vert par défaut, comme EQ
            if (c < 0) Theme.StyleButton(btnTr);
            else PaintCustom(btnTr, c);
        }

        bool trDayQuota;

        string TranslateTarget { get { return settings.TrTarget.Length > 0 ? settings.TrTarget : Lang.Code; } }

        void SetTranslation(bool on)
        {
            if (on == (translator != null)) { if (on) ShowTranslateForm(); return; }
            if (on)
            {
                string key = Translator.Unprotect(settings.TrKey);
                if (key.Length == 0)
                {
                    if (!OpenTranslateSettings()) return;
                    key = Translator.Unprotect(settings.TrKey);
                    if (key.Length == 0) return;
                    if (translator != null) return;   // déjà lancée par les paramètres
                }
                StartTranslator(key);
                ShowTranslateForm();
                ShowStatus(Lang.F("Traduction en marche (vers : {0})", "Translation on (into: {0})", Lang.Names[Math.Max(0, Array.IndexOf(Lang.Codes, TranslateTarget))]));
            }
            else
            {
                StopTranslator();
                if (trForm != null && !trForm.IsDisposed) trForm.Hide();
                ShowStatus(Lang.T("Traduction arrêtée", "Translation off"));
            }
            UpdateTranslateButton();
            UpdateFreeDv();   // la réception écoutée est choisie (ou libérée) comme pour les décodeurs
        }

        void StartTranslator(string key)
        {
            Translator t = new Translator(key, settings.TrModel, TranslateTarget);
            t.SpeakOn = settings.TrSpeak;
            t.VoiceName = settings.TrVoice;
            t.SpeakRate = settings.TrRate;
            t.Result += delegate(DateTime when, string lang, string orig, string tr)
            {
                BeginInvokeSafe(delegate
                {
                    if (translator != t || trForm == null || trForm.IsDisposed) return;
                    trForm.Add(when, lang, orig, tr);
                    trForm.Waiting();
                });
            };
            t.Busy += delegate(bool busy)
            {
                BeginInvokeSafe(delegate
                {
                    if (translator != t || trForm == null || trForm.IsDisposed) return;
                    if (busy) trForm.State(Lang.T("traduction…", "translating…"));
                    else if (!problemShown) trForm.Waiting();
                });
            };
            t.Problem += delegate(string msg)
            {
                BeginInvokeSafe(delegate
                {
                    if (translator != t) return;
                    problemShown = msg != null;
                    if (msg != null) ShowStatus(msg);
                    if (trForm != null && !trForm.IsDisposed) { if (msg != null) trForm.State(msg); else trForm.Waiting(); }
                });
            };
            t.DayQuota += delegate(bool on) { BeginInvokeSafe(delegate { if (translator != t) return; trDayQuota = on; UpdateTranslateButton(); }); };
            t.Voice += delegate(byte[] wav) { BeginInvokeSafe(delegate { if (translator == t) PlayTranslateVoice(wav); }); };
            translator = t;
            problemShown = false;
            trDayQuota = false;
            Log.Write("Traduction : en marche (vers " + Translator.EnglishName(TranslateTarget) + ", modèle " + (settings.TrModel.Length > 0 ? settings.TrModel : Translator.Models[0]) + ", voix " + (settings.TrSpeak ? "oui" : "non") + ")");
        }
        bool problemShown;

        void StopTranslator()
        {
            Translator t = translator;
            translator = null;
            if (t == null) return;
            t.Stop();
            StopTranslateVoice();
            Log.Write("Traduction : arrêtée");
        }

        void ShowTranslateForm()
        {
            if (trForm == null || trForm.IsDisposed)
            {
                trForm = new TranslateForm(settings);
                trForm.Speak.CheckedChanged += delegate { SetTranslateSpeak(trForm.Speak.Checked); };
                trForm.OpenSettings += delegate { OpenTranslateSettings(); };
                // Fermer la fenêtre arrête la traduction (sinon elle continuerait sans être vue, et userait le quota).
                trForm.FormClosing += delegate(object s, FormClosingEventArgs e)
                {
                    if (e.CloseReason != CloseReason.UserClosing) return;
                    e.Cancel = true;
                    SetTranslation(false);
                };
            }
            if (!trForm.Visible) { trForm.PlaceOn(Screen.FromControl(this)); trForm.Show(this); }
            if (trForm.WindowState == FormWindowState.Minimized) trForm.WindowState = FormWindowState.Normal;
            trForm.BringToFront();
        }

        void SetTranslateSpeak(bool on)
        {
            if (settings.TrSpeak == on) return;
            settings.TrSpeak = on;
            settings.Save();
            Translator t = translator;
            if (t != null) { t.SpeakOn = on; if (!on) StopTranslateVoice(); }
            if (trForm != null && !trForm.IsDisposed && trForm.Speak.Checked != on) trForm.Speak.Checked = on;
        }

        // Fenêtre des paramètres ; OK : la traduction en marche repart avec les nouveaux réglages.
        bool OpenTranslateSettings()
        {
            using (TranslateSettingsForm f = new TranslateSettingsForm(settings))
            {
                if (f.ShowDialog(trForm != null && !trForm.IsDisposed && trForm.Visible ? (IWin32Window)trForm : this) != DialogResult.OK) return false;
            }
            if (trForm != null && !trForm.IsDisposed && trForm.Speak.Checked != settings.TrSpeak) trForm.Speak.Checked = settings.TrSpeak;
            if (translator != null)
            {
                StopTranslator();
                string key = Translator.Unprotect(settings.TrKey);
                if (key.Length > 0) StartTranslator(key);
                UpdateTranslateButton();
                UpdateFreeDv();
            }
            return true;
        }

        // Voix de la traduction jouée par la page du WebSDR : même sortie que le WebSDR, indépendante de son volume et de
        // Mute WebSDR. Sans page, sortie par défaut de Windows.
        System.Media.SoundPlayer trPlayer;

        void PlayTranslateVoice(byte[] wav)
        {
            if (TranslateBlockedByTx || !settings.TrSpeak) return;
            if (web != null && web.CoreWebView2 != null)
            {
                web.CoreWebView2.ExecuteScriptAsync("window.__sdrlink && window.__sdrlink.say && window.__sdrlink.say('" + Convert.ToBase64String(wav) + "'," + (settings.TrDuck ? "true" : "false") + ");");
                return;
            }
            try
            {
                if (trPlayer != null) trPlayer.Stop();
                trPlayer = new System.Media.SoundPlayer(new System.IO.MemoryStream(wav));
                trPlayer.Play();
            }
            catch (Exception ex) { Log.Write("Traduction : voix : " + ex.Message); }
        }

        void StopTranslateVoice()
        {
            try { if (web != null && web.CoreWebView2 != null) web.CoreWebView2.ExecuteScriptAsync("window.__sdrlink && window.__sdrlink.sayStop && window.__sdrlink.sayStop();"); } catch { }
            try { if (trPlayer != null) trPlayer.Stop(); } catch { }
            OnTranslateDuck(false);
        }

        // Pendant la voix (option TrDuck) : la page coupe le WebSDR elle-même ; ici, l'écoute du poste sur le PC.
        bool trDucking;

        void OnTranslateDuck(bool on)
        {
            if (trDucking == on) return;
            trDucking = on;
            UpdateRigMonitor();
        }

        // L'émission n'arrête l'écoute et la voix que si la traduction écoute le poste lui-même (un WebSDR ou un SDR
        // entend toujours ; un autre logiciel peut émettre en FT8 pendant ce temps).
        bool TranslateBlockedByTx { get { return Transmitting && fdvSource == 1; } }

        // Toutes les 500 ms (UpdateFreeDv) : rien n'est écouté ni lu pendant l'émission, si la traduction écoute le poste.
        void TranslateTick()
        {
            Translator t = translator;
            if (t == null) return;
            bool tx = TranslateBlockedByTx;
            if (tx && !t.Paused) StopTranslateVoice();
            t.Paused = tx;
        }
    }
}
