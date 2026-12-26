using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SDRLink
{
    // ---------------------------------------------------------------- Touche PTT flottante (1.75)
    // Option au clic droit sur PTT : quand le bouton PTT de SDRLink n'est plus visible (fenêtre réduite, cachée ou recouverte
    // par une autre application), une simple touche PTT sans bordure reste au premier plan dans un coin de l'écran choisi.
    // Un clic dessus fait exactement comme le bouton PTT (émission / réception) ; elle reprend son texte et ses couleurs.
    // Elle ne prend jamais le focus : le logiciel en cours garde le clavier.
    public partial class MainForm
    {
        PttFloatForm pttFloat;
        Timer pttFloatTimer;

        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);   // GetAncestor et GetWindowThreadProcessId : déjà déclarés ailleurs

        void InitPttFloat()
        {
            pttFloatTimer = new Timer { Interval = 300 };
            pttFloatTimer.Tick += delegate { CheckPttFloat(); };
            pttFloatTimer.Start();
            FormClosed += delegate
            {
                pttFloatTimer.Stop();
                if (pttFloatNotice != null) { pttFloatNotice.Dispose(); pttFloatNotice = null; }
                if (pttFloat != null) { pttFloat.Close(); pttFloat.Dispose(); pttFloat = null; }
            };
        }

        static string CornerLabel(int c)
        {
            switch (c)
            {
                case 0: return Lang.T("En haut à gauche", "Top left");
                case 1: return Lang.T("En haut à droite", "Top right");
                case 2: return Lang.T("En bas à gauche", "Bottom left");
                default: return Lang.T("En bas à droite", "Bottom right");
            }
        }

        // Clic droit sur PTT (et sur la touche flottante) : l'option et le coin de l'écran.
        void AddPttFloatItems(ContextMenuStrip m)
        {
            m.Items.Add(new ToolStripSeparator());
            FillPttFloatItems(m.Items);
        }

        // 1.89 : la case seule, aussi au clic droit sur un rond de la page (bouton PTT masqué en page du WebSDR seule).
        ToolStripMenuItem PttFloatMenuItem()
        {
            ToolStripMenuItem on = new ToolStripMenuItem(Lang.T("Touche PTT flottante quand SDRLink n'est plus visible", "Floating PTT key when SDRLink is no longer visible"));
            on.Checked = settings.PttFloat;
            on.Click += delegate { SetPttFloat(!settings.PttFloat); };
            return on;
        }

        void FillPttFloatItems(ToolStripItemCollection items)
        {
            items.Add(PttFloatMenuItem());
            ToolStripMenuItem pos = new ToolStripMenuItem(Lang.T("Coin de l'écran de la touche PTT flottante", "Screen corner of the floating PTT key"));
            for (int i = 0; i < 4; i++)
            {
                int c = i;
                ToolStripMenuItem it = new ToolStripMenuItem(CornerLabel(c));
                it.Checked = settings.PttFloatCorner == c;
                it.Click += delegate
                {
                    settings.PttFloatCorner = c;
                    settings.Save();
                    Log.Write("Touche PTT flottante : coin " + CornerLabel(c));
                    PlacePttFloat();
                };
                pos.DropDownItems.Add(it);
            }
            items.Add(pos);
        }

        void SetPttFloat(bool on)
        {
            settings.PttFloat = on;
            settings.Save();
            Log.Write("Touche PTT flottante : " + (on ? "oui" : "non"));
            ShowStatus(on ? Lang.T("Touche PTT flottante : elle apparaît dans un coin de l'écran dès que SDRLink n'est plus visible",
                                   "Floating PTT key: it shows in a screen corner as soon as SDRLink is no longer visible")
                          : Lang.T("Touche PTT flottante désactivée", "Floating PTT key turned off"));
            CheckPttFloat();
        }

        // true : un point au moins du bouton PTT de SDRLink est visible ; false : rien n'est visible ; null : seule la touche
        // flottante le recouvre (on garde l'état en cours, sinon elle clignoterait).
        bool? MainPttVisible()
        {
            if (!Visible || WindowState == FormWindowState.Minimized || !btnPtt.Visible || !btnPtt.IsHandleCreated) return false;
            Rectangle r = btnPtt.RectangleToScreen(btnPtt.ClientRectangle);
            if (r.Width < 6 || r.Height < 6) return false;
            Point[] pts = { new Point(r.X + r.Width / 2, r.Y + r.Height / 2), new Point(r.X + 3, r.Y + 3), new Point(r.Right - 4, r.Y + 3),
                            new Point(r.X + 3, r.Bottom - 4), new Point(r.Right - 4, r.Bottom - 4) };
            uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            bool any = false;
            foreach (Point p in pts)
            {
                IntPtr h = WindowFromPoint(p);
                if (h == IntPtr.Zero) continue;
                IntPtr root = GetAncestor(h, 2);   // GA_ROOT
                if (pttFloat != null && pttFloat.IsHandleCreated && root == pttFloat.Handle) continue;
                any = true;
                uint pid;
                GetWindowThreadProcessId(root, out pid);
                if (pid == me) return true;
            }
            return any ? (bool?)false : null;
        }

        void CheckPttFloat()
        {
            if (IsDisposed || Disposing) return;
            bool want;
            if (!settings.PttFloat) want = false;
            else
            {
                bool? vis = MainPttVisible();
                want = vis.HasValue ? !vis.Value : pttFloat != null && pttFloat.Visible;
            }
            if (!want)
            {
                if (pttFloat != null && pttFloat.Visible) pttFloat.Hide();
                return;
            }
            if (pttFloat == null || pttFloat.IsDisposed)
            {
                pttFloat = new PttFloatForm();
                pttFloat.Key.Font = btnPtt.Font;
                pttFloat.Key.MouseUp += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) PttFloatClick(); };
                ContextMenuStrip cm = new ContextMenuStrip();
                cm.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e)
                {
                    cm.Items.Clear();
                    FillPttFloatItems(cm.Items);
                    e.Cancel = false;
                };
                cm.Items.Add("-");
                pttFloat.Key.ContextMenuStrip = cm;
            }
            SyncPttFloat();
            if (!pttFloat.Visible)
            {
                PlacePttFloat();
                pttFloat.Show();
            }
            pttFloat.KeepOnTop();
        }

        // 1.89 : clic sans poste connecté : « Poste non connecté » 3 s sur la touche elle-même, car la barre d'état n'est pas
        // visible (page du WebSDR seule, fenêtre réduite ou recouverte). Rien d'affiché tant qu'on ne clique pas.
        Timer pttFloatNotice;

        void PttFloatClick()
        {
            bool refused = !pttActive && (worker == null || !rigOnline);
            SetPttButton(!pttActive);
            EndPttFloatNotice();
            if (!refused) return;
            Log.Write("Touche PTT flottante : clic sans effet, poste non connecté");
            pttFloatNotice = new Timer { Interval = 3000 };
            pttFloatNotice.Tick += delegate { EndPttFloatNotice(); };
            pttFloatNotice.Start();
            SyncPttFloat();
            PlacePttFloat();
        }

        void EndPttFloatNotice()
        {
            if (pttFloatNotice == null) return;
            pttFloatNotice.Dispose();
            pttFloatNotice = null;
            SyncPttFloat();
            PlacePttFloat();
        }

        // Texte et couleurs du bouton PTT recopiés sur la touche flottante (appelé à chaque mise à jour du bouton).
        void SyncPttFloat()
        {
            if (pttFloat == null || pttFloat.IsDisposed) return;
            Label k = pttFloat.Key;
            string text = pttFloatNotice != null ? Lang.T("Poste non connecté", "Rig not connected") : btnPtt.Text;
            if (k.Text != text) k.Text = text;
            if (k.BackColor != btnPtt.BackColor) { k.BackColor = btnPtt.BackColor; pttFloat.BackColor = btnPtt.BackColor; }
            if (k.ForeColor != btnPtt.ForeColor) k.ForeColor = btnPtt.ForeColor;
        }

        // Plus petite taille qui tient « ● TX 00:00 » (texte le plus long, compte à rebours compris), dans le coin choisi
        // de la zone utile de l'écran de SDRLink (barre des tâches non recouverte).
        void PlacePttFloat()
        {
            if (pttFloat == null || pttFloat.IsDisposed) return;
            Size t = TextRenderer.MeasureText("● TX 00:00", pttFloat.Key.Font);
            if (pttFloatNotice != null) t.Width = Math.Max(t.Width, TextRenderer.MeasureText(pttFloat.Key.Text, pttFloat.Key.Font).Width);
            Size s = new Size(t.Width + 6, t.Height + 6);
            Rectangle wa = Screen.FromHandle(Handle).WorkingArea;
            int c = settings.PttFloatCorner;
            int x = (c == 1 || c == 3) ? wa.Right - s.Width : wa.Left;
            int y = (c == 2 || c == 3) ? wa.Bottom - s.Height : wa.Top;
            pttFloat.Bounds = new Rectangle(x, y, s.Width, s.Height);
        }
    }

    // Fenêtre sans bordure, hors barre des tâches et Alt+Tab, toujours au premier plan, qui ne prend jamais le focus.
    sealed class PttFloatForm : Form
    {
        public readonly Label Key;

        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

        public PttFloatForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Text = "PTT SDRLink";
            Key = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Text = "PTT", Cursor = Cursors.Hand };
            Controls.Add(Key);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08 | 0x80 | 0x08000000;   // WS_EX_TOPMOST, WS_EX_TOOLWINDOW, WS_EX_NOACTIVATE
                return cp;
            }
        }

        // D'autres fenêtres « toujours au premier plan » peuvent passer devant : on se remet au-dessus, sans activer.
        public void KeepOnTop()
        {
            if (IsHandleCreated) SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0002 | 0x0001 | 0x0010);   // HWND_TOPMOST, NOMOVE, NOSIZE, NOACTIVATE
        }
    }
}
