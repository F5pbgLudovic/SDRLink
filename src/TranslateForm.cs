using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace SDRLink
{
    // Fenêtre des sous-titres de la traduction (1.62) : texte entendu en gris, traduction en gras. La fermer arrête la traduction.
    public class TranslateForm : Form
    {
        readonly RichTextBox box;
        readonly Label state;
        public readonly CheckBox Speak, OnTop;
        public event Action OpenSettings;
        readonly Settings settings;
        int entries;

        public TranslateForm(Settings s)
        {
            settings = s;
            AutoScaleMode = AutoScaleMode.None;
            Font = new Font("Segoe UI", 9f);
            Text = Lang.T("Traduction — SDRLink", "Translation — SDRLink");
            ShowInTaskbar = false;
            MinimumSize = new Size(360, 200);
            Icon = Application.OpenForms.Count > 0 ? Application.OpenForms[0].Icon : null;
            StartPosition = FormStartPosition.Manual;
            Rectangle r;
            if (!TryBounds(s.TrWin, out r))
            {
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                r = new Rectangle(wa.Right - 620, wa.Bottom - 360, 600, 340);
            }
            Bounds = r;

            box = new RichTextBox { Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.None, Font = new Font("Segoe UI", 12f), DetectUrls = false };
            box.BackColor = Theme.InputBack;
            box.ForeColor = Theme.InputFore;
            FlowLayoutPanel bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, WrapContents = true, Padding = new Padding(4, 2, 4, 2) };
            Speak = new CheckBox { Text = Lang.T("Lire à voix haute", "Read aloud"), AutoSize = true, Checked = s.TrSpeak, Margin = new Padding(3, 6, 8, 3) };
            OnTop = new CheckBox { Text = Lang.T("Au premier plan", "Always on top"), AutoSize = true, Checked = s.TrOnTop, Margin = new Padding(3, 6, 8, 3) };
            TopMost = s.TrOnTop;
            OnTop.CheckedChanged += delegate { TopMost = OnTop.Checked; settings.TrOnTop = OnTop.Checked; settings.Save(); };
            Button clear = new Button { Text = Lang.T("Effacer", "Clear"), AutoSize = true };
            clear.Click += delegate { box.Clear(); entries = 0; };
            Button set = new Button { Text = Lang.T("Paramètres…", "Settings…"), AutoSize = true };
            set.Click += delegate { if (OpenSettings != null) OpenSettings(); };
            state = new Label { AutoSize = true, Margin = new Padding(8, 7, 3, 3), ForeColor = Color.Gray };
            bar.Controls.AddRange(new Control[] { Speak, OnTop, clear, set, state });
            Controls.Add(box);
            Controls.Add(bar);
            ResizeEnd += delegate { SaveBounds(); };
            Move += delegate { if (Visible && WindowState == FormWindowState.Normal) SaveBoundsLater(); };
            Waiting();
        }

        static bool TryBounds(string v, out Rectangle r)
        {
            r = Rectangle.Empty;
            string[] p = (v ?? "").Split(',');
            int x, y, w, h;
            if (p.Length != 4 || !int.TryParse(p[0], out x) || !int.TryParse(p[1], out y) || !int.TryParse(p[2], out w) || !int.TryParse(p[3], out h)) return false;
            r = new Rectangle(x, y, Math.Max(360, w), Math.Max(200, h));
            foreach (Screen sc in Screen.AllScreens) if (sc.WorkingArea.IntersectsWith(new Rectangle(r.X + 40, r.Y + 10, 80, 20))) return true;
            return false;
        }

        Timer saveT;
        void SaveBoundsLater()
        {
            if (saveT == null) { saveT = new Timer { Interval = 1000 }; saveT.Tick += delegate { saveT.Stop(); SaveBounds(); }; }
            saveT.Stop(); saveT.Start();
        }

        void SaveBounds()
        {
            if (WindowState != FormWindowState.Normal) return;
            string v = Left + "," + Top + "," + Width + "," + Height;
            if (settings.TrWin == v) return;
            settings.TrWin = v;
            settings.Save();
        }

        // Fenêtre ouverte sur l'écran de SDRLink : si elle est ailleurs (position retenue sur un autre écran, ou pas de
        // position), elle passe sur cet écran, à la même place relative, sinon en bas à droite.
        public void PlaceOn(Screen sc)
        {
            Rectangle wa = sc.WorkingArea, b = Bounds;
            if (wa.Contains(new Point(b.X + b.Width / 2, b.Y + b.Height / 2))) return;
            int w = Math.Min(b.Width, wa.Width), h = Math.Min(b.Height, wa.Height);
            Screen from = Screen.FromRectangle(b);
            int x, y;
            if (from.WorkingArea != wa)
            {
                Rectangle fa = from.WorkingArea;
                x = wa.X + (int)((b.X - fa.X) * (double)wa.Width / Math.Max(1, fa.Width));
                y = wa.Y + (int)((b.Y - fa.Y) * (double)wa.Height / Math.Max(1, fa.Height));
            }
            else { x = wa.Right - w - 20; y = wa.Bottom - h - 20; }
            x = Math.Max(wa.X, Math.Min(x, wa.Right - w));
            y = Math.Max(wa.Y, Math.Min(y, wa.Bottom - h));
            Bounds = new Rectangle(x, y, w, h);
        }

        public void Waiting() { State(Lang.T("à l'écoute…", "listening…")); }

        public void State(string s) { state.Text = s ?? ""; }

        public void Add(DateTime t, string lang, string orig, string tr)
        {
            if (entries > 300)
            {
                // Les plus anciennes lignes sautent (la fenêtre reste légère).
                int cut = box.GetFirstCharIndexFromLine(Math.Min(box.Lines.Length - 1, 60));
                if (cut > 0) { box.Select(0, cut); box.ReadOnly = false; box.SelectedText = ""; box.ReadOnly = true; }
                entries -= 30;
            }
            entries++;
            Color gray = Theme.Mix(box.ForeColor, box.BackColor, 0.45);
            Append(t.ToString("HH:mm:ss") + (lang.Length > 0 ? "  [" + lang.ToUpperInvariant() + "]  " : "  "), new Font("Segoe UI", 9f), gray);
            Append(orig + "\n", new Font("Segoe UI", tr.Length > 0 ? 10f : 12f, tr.Length > 0 ? FontStyle.Italic : FontStyle.Bold), tr.Length > 0 ? gray : box.ForeColor);
            if (tr.Length > 0) Append(tr + "\n", new Font("Segoe UI", 12f, FontStyle.Bold), box.ForeColor);
            Append("\n", new Font("Segoe UI", 4f), box.ForeColor);
            box.SelectionStart = box.TextLength;
            box.ScrollToCaret();
        }

        void Append(string s, Font f, Color c)
        {
            box.SelectionStart = box.TextLength;
            box.SelectionLength = 0;
            box.SelectionFont = f;
            box.SelectionColor = c;
            box.AppendText(s);
        }
    }

    // Paramètres de la traduction (clic droit sur Traduction > Paramètres) : clé Google Gemini gratuite, langue, modèle, voix.
    public class TranslateSettingsForm : Form
    {
        readonly TextBox key;
        readonly ComboBox lang, model, voice;
        readonly CheckBox speak, duck;
        readonly NumericUpDown rate;
        readonly Label test;
        readonly Settings s;

        public TranslateSettingsForm(Settings settings)
        {
            s = settings;
            AutoScaleMode = AutoScaleMode.None;
            Font = new Font("Segoe UI", 9f);
            Text = Lang.T("Paramètres de la traduction — SDRLink", "Translation settings — SDRLink");
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(600, 514);
            Icon = Application.OpenForms.Count > 0 ? Application.OpenForms[0].Icon : null;
            int y = 12;
            Label intro = new Label
            {
                Left = 14, Top = y, Width = 572, Height = 80,
                Text = Lang.T("La parole reçue (poste ou WebSDR) est transcrite et traduite par Google Gemini, gratuit avec une clé personnelle (quota limité chaque jour). Le son reçu est envoyé à Google pendant la traduction. Bon résultat sur un signal fort et propre ; sur un signal faible, la reconnaissance se trompe.",
                    "Received speech (rig or WebSDR) is transcribed and translated by Google Gemini, free with a personal key (daily quota). The received audio is sent to Google while translating. Good results on a strong, clean signal; on a weak signal, recognition makes mistakes.")
            };
            Controls.Add(intro);
            y += 84;
            Controls.Add(new Label { Left = 14, Top = y, Width = 572, Height = 34, Text = Lang.T("1. Créer une clé gratuite (compte Google) : ouvrir la page ci-dessous, « Create API key », puis copier la clé.", "1. Create a free key (Google account): open the page below, \"Create API key\", then copy the key.") });
            y += 36;
            LinkLabel link = new LinkLabel { Left = 30, Top = y, Width = 400, Text = "https://aistudio.google.com/apikey" };
            link.LinkClicked += delegate { try { System.Diagnostics.Process.Start("https://aistudio.google.com/apikey"); } catch { } };
            Controls.Add(link);
            y += 30;
            Controls.Add(new Label { Left = 14, Top = y + 3, Width = 160, Text = Lang.T("2. Coller la clé ici :", "2. Paste the key here:") });
            key = new TextBox { Left = 180, Top = y, Width = 300, UseSystemPasswordChar = true, Text = Translator.Unprotect(s.TrKey) };
            Controls.Add(key);
            CheckBox show = new CheckBox { Left = 490, Top = y + 1, Width = 100, Text = Lang.T("Afficher", "Show") };
            show.CheckedChanged += delegate { key.UseSystemPasswordChar = !show.Checked; };
            Controls.Add(show);
            y += 32;
            Button tbtn = new Button { Left = 180, Top = y, Width = 130, Height = 26, Text = Lang.T("Essayer la clé", "Test the key") };
            test = new Label { Left = 320, Top = y + 5, Width = 270, Height = 20 };
            tbtn.Click += delegate { RunTest(); };
            Controls.Add(tbtn);
            Controls.Add(test);
            y += 42;

            Controls.Add(new Label { Left = 14, Top = y + 3, Width = 160, Text = Lang.T("Traduire en :", "Translate into:") });
            lang = new ComboBox { Left = 180, Top = y, Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (string n in Lang.Names) lang.Items.Add(n);
            int li = Array.IndexOf(Lang.Codes, s.TrTarget.Length > 0 ? s.TrTarget : Lang.Code);
            lang.SelectedIndex = li >= 0 ? li : 0;
            Controls.Add(lang);
            y += 32;
            Controls.Add(new Label { Left = 14, Top = y + 3, Width = 160, Text = Lang.T("Modèle Gemini :", "Gemini model:") });
            model = new ComboBox { Left = 180, Top = y, Width = 200 };
            foreach (string m in Translator.Models) model.Items.Add(m);
            model.Text = s.TrModel.Length > 0 ? s.TrModel : Translator.Models[0];
            Controls.Add(model);
            Controls.Add(new Label { Left = 390, Top = y + 3, Width = 200, ForeColor = Color.Gray, Text = Lang.T("(l'autre prend le relais si besoin)", "(the other one takes over if needed)") });
            y += 42;

            speak = new CheckBox { Left = 14, Top = y, Width = 560, Checked = s.TrSpeak, Text = Lang.T("Lire la traduction à voix haute (voix de Windows, sur la sortie son par défaut)", "Read the translation aloud (Windows voice, on the default sound output)") };
            Controls.Add(speak);
            y += 30;
            Controls.Add(new Label { Left = 30, Top = y + 3, Width = 144, Text = Lang.T("Voix :", "Voice:") });
            voice = new ComboBox { Left = 180, Top = y, Width = 300, DropDownStyle = ComboBoxStyle.DropDownList };
            voice.Items.Add(Lang.T("Automatique (langue de la traduction)", "Automatic (translation language)"));
            foreach (string v in Translator.Voices()) voice.Items.Add(v);
            voice.SelectedIndex = 0;
            for (int i = 1; i < voice.Items.Count; i++) if (s.TrVoice.Length > 0 && ((string)voice.Items[i]).StartsWith(s.TrVoice + " (")) voice.SelectedIndex = i;
            Controls.Add(voice);
            y += 32;
            Controls.Add(new Label { Left = 30, Top = y + 3, Width = 144, Text = Lang.T("Vitesse :", "Speed:") });
            rate = new NumericUpDown { Left = 180, Top = y, Width = 60, Minimum = -10, Maximum = 10, Value = Math.Max(-10, Math.Min(10, s.TrRate)) };
            Controls.Add(rate);
            Controls.Add(new Label { Left = 250, Top = y + 3, Width = 300, ForeColor = Color.Gray, Text = Lang.T("(-10 lent, 0 normal, 10 rapide)", "(-10 slow, 0 normal, 10 fast)") });
            y += 32;
            duck = new CheckBox { Left = 30, Top = y, Width = 550, Checked = s.TrDuck, Text = Lang.T("Couper le son reçu pendant la lecture", "Mute received audio while reading") };
            Controls.Add(duck);

            Button ok = new Button { Text = "OK", Left = 380, Top = 472, Width = 100, Height = 28, DialogResult = DialogResult.OK };
            Button cancel = new Button { Text = Lang.T("Annuler", "Cancel"), Left = 488, Top = 472, Width = 100, Height = 28, DialogResult = DialogResult.Cancel };
            ok.Click += delegate { Store(); };
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        void RunTest()
        {
            string k = key.Text.Trim(), m = model.Text.Trim();
            if (k.Length == 0) { test.ForeColor = Color.Firebrick; test.Text = Lang.T("collez d'abord la clé", "paste the key first"); return; }
            test.ForeColor = Color.Gray;
            test.Text = Lang.T("essai…", "testing…");
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                string err = Translator.Check(k, m.Length > 0 ? m : Translator.Models[0]);
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        test.ForeColor = err == null ? Color.SeaGreen : Color.Firebrick;
                        test.Text = err == null ? Lang.T("clé acceptée ✓", "key accepted ✓") : err;
                    });
                }
                catch { }
            });
        }

        void Store()
        {
            s.TrKey = Translator.Protect(key.Text.Trim());
            s.TrTarget = lang.SelectedIndex >= 0 ? Lang.Codes[lang.SelectedIndex] : "";
            if (s.TrTarget == Lang.Code) s.TrTarget = "";   // suit la langue de l'interface
            s.TrModel = model.Text.Trim() == Translator.Models[0] ? "" : model.Text.Trim();
            s.TrSpeak = speak.Checked;
            s.TrDuck = duck.Checked;
            string v = voice.SelectedIndex > 0 ? (string)voice.Items[voice.SelectedIndex] : "";
            int p = v.LastIndexOf(" (");
            s.TrVoice = p > 0 ? v.Substring(0, p) : "";
            s.TrRate = (int)rate.Value;
            s.Save();
        }
    }
}
