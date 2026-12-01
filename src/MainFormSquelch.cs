using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace SDRLink
{
    // Squelch FM du WebSDR (1.64) : clic droit sur le bouton FM = petite fenêtre avec un curseur de 0 (ouvert) à 10,
    // réglable aussi à la molette. La détection du souffle est dans la page (WebSdrBridge, L.setSq) ; seul le haut-parleur
    // est coupé, jamais le câble SDRLINK ni les décodeurs. Actif seulement quand le WebSDR est en FM.
    public partial class MainForm
    {
        string sqSent;   // dernier état envoyé à la page (« niveau|fm »), null = à renvoyer
        Form sqWin;
        Button btnFm;

        void CreateSquelchHooks(Button b)
        {
            btnFm = b;
            b.MouseUp += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Right) ShowSquelchWin(); };
            Tr(delegate { tips.SetToolTip(b, SquelchTip()); });
        }

        string SquelchTip()
        {
            return Lang.T("FM. Clic droit : squelch du WebSDR en FM (coupe le souffle entre les passages)", "FM. Right-click: WebSDR squelch in FM (cuts the noise between transmissions)")
                + (settings != null && settings.FmSquelch > 0 ? " — " + Lang.F("niveau {0}", "level {0}", settings.FmSquelch) : "");
        }

        // Envoie à la page le niveau et si le WebSDR est en FM, s'il a changé (appelé à chaque mise à jour de l'affichage).
        void RefreshSquelch(string sdrFamily)
        {
            if (web == null || web.CoreWebView2 == null || settings == null) return;
            bool fm = sdrFamily == "fm";
            string s = settings.FmSquelch + "|" + (fm ? "1" : "0");
            if (s == sqSent) return;
            sqSent = s;
            try { web.CoreWebView2.ExecuteScriptAsync("window.__sdrlink && window.__sdrlink.setSq && window.__sdrlink.setSq(" + settings.FmSquelch + "," + (fm ? "true" : "false") + ");"); } catch { }
        }

        static string SquelchLevelText(int v)
        {
            if (v == 0) return Lang.T("0 : ouvert (squelch arrêté)", "0: open (squelch off)");
            if (v == 10) return Lang.T("10 : le plus exigeant", "10: the most demanding");
            return v.ToString(CultureInfo.InvariantCulture);
        }

        void ShowSquelchWin()
        {
            if (sqWin != null && !sqWin.IsDisposed) { sqWin.Close(); return; }
            Form f = new Form();
            f.Text = Lang.T("Squelch FM", "FM squelch");
            f.FormBorderStyle = FormBorderStyle.FixedToolWindow;
            f.ShowInTaskbar = false;
            f.StartPosition = FormStartPosition.Manual;
            f.Font = Font;
            f.AutoSize = true;
            f.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            f.KeyPreview = true;
            f.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) f.Close(); };
            int width = (int)Math.Round(TextRenderer.MeasureText("abcdefghijklmnopqrstuvwxyz", Font).Width * 1.8);

            FlowLayoutPanel p = new FlowLayoutPanel();
            p.FlowDirection = FlowDirection.TopDown;
            p.WrapContents = false;
            p.AutoSize = true;
            p.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            p.Padding = new Padding(10, 8, 10, 10);

            Label value = new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 2), Font = new Font(Font, FontStyle.Bold) };
            // Curseur de taille normale (avec graduations), un cran de molette = un niveau.
            TrackBar t = new TrackBar { Minimum = 0, Maximum = 10, TickFrequency = 1, SmallChange = 1, LargeChange = 1, TickStyle = TickStyle.BottomRight, Width = width };
            t.Value = Math.Max(0, Math.Min(10, settings.FmSquelch));
            VolumeWheel(t);
            Action show = delegate { value.Text = Lang.T("Niveau du squelch : ", "Squelch level: ") + SquelchLevelText(t.Value); };
            show();
            t.ValueChanged += delegate
            {
                show();
                settings.FmSquelch = t.Value;
                settings.Save();
                RefreshSquelch(Modes.SdrFamily(sdrM));
                tips.SetToolTip(btnFm, SquelchTip());
                ShowStatus(t.Value == 0 ? Lang.T("Squelch FM arrêté", "FM squelch off") : Lang.F("Squelch FM : niveau {0}", "FM squelch: level {0}", t.Value));
            };
            Label help = new Label();
            help.AutoSize = true;
            help.MaximumSize = new Size(width, 0);
            help.Margin = new Padding(0, 4, 0, 8);
            help.Text = Lang.T("Le squelch coupe le haut-parleur tant que le WebSDR ne rend que du souffle, et le rouvre dès qu'une station passe. Il agit seulement quand le WebSDR est en FM. 0 = toujours ouvert ; plus le niveau est haut, plus il faut une station forte pour l'ouvrir. Réglage : commencer bas et monter jusqu'à ce que le souffle soit coupé. Le câble SDRLINK, les décodeurs et la traduction reçoivent toujours le son.",
                "The squelch mutes the speaker while the WebSDR only gives noise, and opens again as soon as a station comes in. It only works when the WebSDR is in FM. 0 = always open; the higher the level, the stronger a station must be to open it. Setting: start low and go up until the noise is cut. The SDRLINK cable, the decoders and the translation always receive the sound.");
            Button close = new Button { AutoSize = true, Text = Lang.T("Fermer", "Close") };
            close.Click += delegate { f.Close(); };
            f.CancelButton = close;

            p.Controls.Add(value);
            p.Controls.Add(t);
            p.Controls.Add(help);
            p.Controls.Add(close);
            f.Controls.Add(p);
            Theme.Apply(f);
            Theme.TitleBar(f);

            // Sous le bouton, gardée dans l'écran.
            Size sz = f.GetPreferredSize(Size.Empty);
            Rectangle wa = WorkArea;
            Point at = btnFm.PointToScreen(new Point(0, btnFm.Height));
            f.Location = new Point(Math.Max(wa.Left, Math.Min(wa.Right - sz.Width, at.X)), Math.Max(wa.Top, Math.Min(wa.Bottom - sz.Height, at.Y)));
            f.Deactivate += delegate { BeginInvokeSafe(delegate { if (!f.IsDisposed) f.Close(); }); };
            f.FormClosed += delegate { if (sqWin == f) sqWin = null; f.Dispose(); };
            f.Shown += delegate { t.Focus(); };
            sqWin = f;
            f.Show(this);
        }
    }
}
