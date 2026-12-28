using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SDRLink
{
    // Cadre jaune autour de l'élément choisi au clavier, par-dessus n'importe quelle fenêtre (1.90, repris de HamRadioLink) : il ne prend ni le clavier ni les clics.
    sealed class NavRing : NativeWindow
    {
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, int flags);
        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h, IntPtr rgn, bool redraw);
        IntPtr owner; Rectangle at; bool shown;

        public void Show(Form f, Rectangle r, int t)
        {
            if (Handle != IntPtr.Zero && owner != f.Handle) DestroyHandle();
            if (Handle == IntPtr.Zero)
            {
                CreateParams p = new CreateParams();
                p.Parent = owner = f.Handle;
                p.Style = unchecked((int)0x80000000);          // fenêtre sans titre, jamais active, absente d'Alt + Tab, traversée par la souris
                p.ExStyle = 0x08000000 | 0x20 | 0x80;
                p.X = r.X; p.Y = r.Y; p.Width = r.Width; p.Height = r.Height;
                CreateHandle(p);
                at = Rectangle.Empty; shown = false;
            }
            if (shown && at == r) return;
            if (at.Size != r.Size)
                using (Region g = new Region(new Rectangle(0, 0, r.Width, r.Height)))
                using (Graphics x = Graphics.FromHwnd(Handle))
                {
                    g.Exclude(new Rectangle(t, t, r.Width - 2 * t, r.Height - 2 * t));
                    SetWindowRgn(Handle, g.GetHrgn(x), true);      // la région appartient ensuite à Windows
                }
            SetWindowPos(Handle, IntPtr.Zero, r.X, r.Y, r.Width, r.Height, 0x10 | 0x40 | 0x4 | 0x200);
            at = r; shown = true;
        }

        public void Hide()
        {
            if (shown && Handle != IntPtr.Zero) SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x80 | 0x10 | 0x1 | 0x2 | 0x4 | 0x200);
            shown = false;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x14) { using (Graphics g = Graphics.FromHdc(m.WParam)) g.Clear(Color.FromArgb(255, 235, 59)); m.Result = (IntPtr)1; return; }
            if (m.Msg == 0x84) { m.Result = (IntPtr)(-1); return; }
            if (m.Msg == 0x21) { m.Result = (IntPtr)3; return; }
            base.WndProc(ref m);
        }
    }

    public partial class MainForm
    {
        const int NavRingMs = 30000;      // le cadre s'efface après 30 s sans touche ; l'élément reste choisi
        readonly NavRing navRing = new NavRing();
        bool navRingOn; int navRingAt;

        void NavRingWake() { navRingOn = true; navRingAt = Environment.TickCount; }

        // Tab fait apparaître le cadre ; les autres touches de réglage le gardent.
        void NavRingKey(Keys key)
        {
            Keys code = key & Keys.KeyCode;
            if ((key & (Keys.Control | Keys.Alt)) != 0) return;
            bool use = code == Keys.Up || code == Keys.Down || code == Keys.Left || code == Keys.Right || code == Keys.PageUp || code == Keys.PageDown || code == Keys.Home || code == Keys.End || code == Keys.Space || code == Keys.Enter;
            if (code != Keys.Tab && !(use && navRingOn)) return;
            NavRingWake();
            VoiceLater(30, NavMark);
        }

        // Le cadre suit l'élément qui a le clavier, même s'il a changé autrement ; il disparaît quand la fenêtre n'est plus devant. Appelée aussi par VoiceTick.
        void NavMark()
        {
            if (navRingOn && Since(navRingAt) >= NavRingMs) navRingOn = false;
            Form f = navRingOn && Voice.On && !closingApp ? Control.FromHandle(NavActive()) as Form : null;
            Control c = f == null || !f.Visible || f.WindowState == FormWindowState.Minimized ? null : f == this ? FocusedControl() : NavControl(f);
            if (c == null || c == f || c.IsDisposed || !c.Visible || c.Parent == null) { navRing.Hide(); return; }
            Rectangle r = c.RectangleToScreen(new Rectangle(Point.Empty, c.Size));
            Point d = c.PointToScreen(Point.Empty), b = c.Parent.PointToScreen(c.Location);
            r.Offset(b.X - d.X, b.Y - d.Y);      // bordure de l'élément comprise
            for (Control p = c.Parent; p != null; p = p.Parent) r.Intersect(p.RectangleToScreen(p.ClientRectangle));      // la partie visible seulement
            if (r.Width < 4 || r.Height < 4) { navRing.Hide(); return; }
            int t = Math.Max(3, (int)Math.Round(4 * ScreenDpi() / 96f));
            if (c == web) r.Inflate(-1, -1); else r.Inflate(t, t);
            navRing.Show(f, r, t);
        }
    }
}
