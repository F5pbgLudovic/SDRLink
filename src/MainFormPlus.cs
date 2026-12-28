using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace SDRLink
{
    // Touches + et − quand la voix est en marche (1.90).
    // Fenêtre principale : sur l'élément choisi avec Tab, + = clic gauche, − = clic droit (un curseur ou un nombre : plus, moins).
    // Menu ou fenêtre ouverte : + monte, − descend, deux + d'affilée valident. Dans une liste ou sur un curseur atteints avec Tab, + et − agissent dedans ; Tab en sort.
    public partial class MainForm
    {
        const int PlusTwice = 380;      // deux + séparés de moins que cela : valider
        const int PlusSure = 4000;      // émission : le second + doit venir dans ce délai

        [DllImport("user32.dll", EntryPoint = "VkKeyScanW", CharSet = CharSet.Unicode)] static extern short PlusScan(char c);
        delegate IntPtr PlusHookProc(int code, IntPtr w, IntPtr l);
        [DllImport("user32.dll", EntryPoint = "SetWindowsHookEx")] static extern IntPtr PlusSetHook(int id, PlusHookProc p, IntPtr mod, int thread);
        [DllImport("user32.dll", EntryPoint = "UnhookWindowsHookEx")] static extern bool PlusUnhook(IntPtr h);
        [DllImport("user32.dll", EntryPoint = "CallNextHookEx")] static extern IntPtr PlusNext(IntPtr h, int code, IntPtr w, IntPtr l);

        Timer plusTimer; Action plusOne;      // premier + : en attente d'un second
        Control navIn;                        // liste, curseur ou nombre où + et − agissent
        Control plusArmed; int plusArmedAt;   // émission demandée une première fois
        Control plusLast; int plusLastAt;
        int plusSimAt = unchecked(Environment.TickCount - 100000);      // clic droit fait par la touche −, pas par la souris
        PlusHookProc plusProc; IntPtr plusHook;

        void InitPlus()
        {
            plusTimer = new Timer { Interval = PlusTwice };
            plusTimer.Tick += delegate { plusTimer.Stop(); Action a = plusOne; plusOne = null; if (a != null) a(); };
            plusProc = PlusBoxKey;
            FormClosed += delegate { plusTimer.Stop(); PlusBoxWatch(false); };
        }

        static bool PlusTypes(Keys k, char c) { short v = PlusScan(c); return v != -1 && (int)(k & Keys.KeyCode) == (v & 0xFF) && ((k & Keys.Shift) != 0) == ((v & 0x100) != 0) && (v & 0x600) == 0; }
        // 1 : +, −1 : −, 0 : autre touche
        static int PlusOf(Keys k)
        {
            if ((k & (Keys.Control | Keys.Alt)) != 0) return 0;
            Keys c = k & Keys.KeyCode;
            if (c == Keys.Add || c == Keys.Oemplus) return 1;
            if (c == Keys.Subtract || c == Keys.OemMinus) return -1;
            return PlusTypes(k, '+') ? 1 : PlusTypes(k, '-') ? -1 : 0;
        }

        static bool PlusText(Control c)
        {
            TextBoxBase t = c as TextBoxBase; ComboBox b = c as ComboBox;
            return t != null && !t.ReadOnly || b != null && b.DropDownStyle != ComboBoxStyle.DropDownList || c is UpDownBase;
        }
        static bool PlusInside(Control c)
        {
            TextBoxBase t = c as TextBoxBase;
            return c is ListView || c is ListBox || c is TreeView || c is DataGridView || c is TrackBar || c is UpDownBase || t != null && t.ReadOnly && t.Multiline;
        }

        void PlusDrop() { plusTimer.Stop(); plusOne = null; }

        // Un + peut être le premier de deux : « one » attend un instant, « two » part au second. Touche maintenue : one, sans attendre.
        void PlusTap(bool repeat, Action one, Action two)
        {
            if (repeat) { PlusDrop(); one(); return; }
            if (plusOne != null) { PlusDrop(); two(); return; }
            plusOne = one;
            plusTimer.Stop(); plusTimer.Start();
        }

        // Appelée pour chaque touche, avant Windows. Vrai : touche prise.
        bool PlusKey(Keys key, bool repeat)
        {
            Keys code = key & Keys.KeyCode;
            if (IsModifierKey(code)) return false;
            int dir = Voice.On ? PlusOf(key) : 0;
            if (dir == 0)
            {
                PlusDrop();
                plusArmed = null;
                if (code == Keys.Tab) VoiceLater(20, delegate { Form w = Control.FromHandle(NavActive()) as Form; Control t = w == null ? null : w == this ? FocusedControl() : NavControl(w); navIn = t != null && PlusInside(t) ? t : null; });
                return false;
            }
            if (dir < 0) PlusDrop();
            ToolStripDropDown menu = PlusMenu();
            if (menu != null) { PlusInMenu(menu, dir, repeat); return true; }
            Form f = Control.FromHandle(NavActive()) as Form;
            if (f == null || f.IsDisposed) return false;
            ShortcutWindow sw = f as ShortcutWindow;
            if (sw != null && sw.Learning != null && sw.Learning()) return false;      // la touche tapée est celle du raccourci
            bool pad = code == Keys.Add || code == Keys.Subtract;
            Control c = f == this ? FocusedControl() : NavControl(f);
            if (c == web) return false;
            ComboBox cb = c as ComboBox;
            if (cb != null && StickyDropDown.IsOpen(cb))
            {
                NavRingWake();
                if (dir < 0) PlusSend(cb, Keys.Down); else PlusTap(repeat, delegate { PlusSend(cb, Keys.Up); }, delegate { PlusSend(cb, Keys.Enter); });
                return true;
            }
            if (c != null && PlusText(c) && !pad) return false;      // dans un champ, le + et le − du clavier principal s'écrivent ; ceux du pavé numérique agissent
            if (f == this) return PlusMain(c, dir, repeat);
            PlusWindow(f, c, dir, repeat);
            return true;
        }

        void PlusSend(Control c, Keys k) { if (c != null && !c.IsDisposed && c.IsHandleCreated) NavPost(c.Handle, WM_KEYDOWN, (IntPtr)(int)k, (IntPtr)1); }

        // ---- fenêtre principale

        bool PlusMain(Control c, int dir, bool repeat)
        {
            if (c == null || !c.Enabled) return false;
            if (!navRingOn)      // rien n'est entouré : montrer et dire d'abord où l'on est, sans rien faire
            {
                if (repeat) return true;
                NavRingWake(); NavMark();
                Voice.Hush(Voice.Info); NavTell(VoiceDescribe(c)); vFocus = c; vFocusState = VoiceStateOf(c);
                return true;
            }
            NavRingWake(); NavMark();
            if (c is TrackBar || c is UpDownBase) { PlusStep(c, dir); return true; }
            if (repeat) return true;
            if (dir < 0) { plusArmed = null; PlusRight(c); return true; }
            ComboBox cb = c as ComboBox;
            if (cb != null) { cb.DroppedDown = true; PlusSoon(cb); return true; }
            if (c is TextBoxBase) return false;
            bool twice = c == plusLast && Since(plusLastAt) < PlusTwice;      // rebond ou double appui : un seul clic
            bool air = (c == btnPtt || c == btnTune) && !Transmitting && tuneTone == null;
            if (air && !(plusArmed == c && Since(plusArmedAt) < PlusSure))
            {
                plusArmed = c; plusArmedAt = Environment.TickCount;
                Voice.Say(Lang.T("Appuyez encore sur plus pour émettre", "Press plus again to transmit") + ".", Voice.Ask, null);
                return true;
            }
            plusArmed = null;
            if (twice && !air) return true;
            plusLast = c; plusLastAt = Environment.TickCount;
            navKeyed = true;
            ShortcutCmd cmd = null;
            foreach (ShortcutCmd s in shortcutCmds) if (s.Ctrl == c) cmd = s;
            BeginInvokeSafe(delegate { if (cmd != null) RunCmd(cmd, Keys.None); else PlusClick(c); });
            PlusMenuSoon(null);
            return true;
        }

        // Curseur, nombre : un cran de plus ou de moins, puis la valeur est dite.
        void PlusStep(Control c, int dir)
        {
            TrackBar t = c as TrackBar; UpDownBase u = c as UpDownBase;
            if (t != null) t.Value = Math.Max(t.Minimum, Math.Min(t.Maximum, t.Value + dir * Math.Max(1, t.SmallChange)));
            else if (dir > 0) u.UpButton(); else u.DownButton();
            Voice.Hush(Voice.Info);
            NavTell(NavStateOf(c));
            navCtl = vFocus = c; navState = NavStateOf(c); vFocusState = VoiceStateOf(c);
        }

        static void PlusClick(Control c)
        {
            if (c.IsDisposed || !c.Enabled) return;
            LinkLabel l = c as LinkLabel;
            if (l != null) { NavPost(l.Handle, WM_KEYDOWN, (IntPtr)(int)Keys.Enter, (IntPtr)1); return; }
            Button b = c as Button;
            if (b != null && !(b is CheckButton)) { b.PerformClick(); return; }
            ControlOnClick.Invoke(c, new object[] { EventArgs.Empty });
        }

        // Clic droit au milieu de l'élément, comme avec la souris.
        void PlusRight(Control c)
        {
            IntPtr was = navWin, at = (IntPtr)((c.Height / 2) << 16 | (c.Width / 2) & 0xFFFF);
            navKeyed = true;
            DateTime t = DateTime.UtcNow;
            plusSimAt = Environment.TickCount;
            NavPost(c.Handle, 0x204, (IntPtr)2, at);
            NavPost(c.Handle, 0x205, IntPtr.Zero, at);
            PlusMenuSoon(delegate { if (navWin == was && vMsgAt < t && PlusMenu() == null) NavTell(Lang.T("Rien n'a été changé", "Nothing was changed")); });
        }

        // ---- menus

        static ToolStripDropDown PlusMenu()
        {
            ToolStripDropDown r = null;
            NavThreadWindows(NavThread(), delegate(IntPtr h, IntPtr p)
            {
                ToolStripDropDown d = Control.FromHandle(h) as ToolStripDropDown;
                if (d == null || d is ToolStripOverflow || !d.Visible || d.OwnerItem != null) return true;
                r = d;
                return false;
            }, IntPtr.Zero);
            while (r != null)      // le sous-menu ouvert le plus profond
            {
                ToolStripDropDown sub = null;
                foreach (ToolStripItem i in r.Items) { ToolStripDropDownItem x = i as ToolStripDropDownItem; if (x != null && x.HasDropDownItems && x.DropDown.Visible) sub = x.DropDown; }
                if (sub == null) break;
                r = sub;
            }
            return r;
        }

        // Le menu qui vient de s'ouvrir : sa première ligne utilisable est choisie et dite. none : aucun menu ne s'est ouvert.
        void PlusMenuSoon(Action none)
        {
            int n = 0;
            Timer t = new Timer { Interval = 60 };
            t.Tick += delegate
            {
                ToolStripDropDown d = IsDisposed || closingApp ? null : PlusMenu();
                if (d == null && ++n < 10 && !IsDisposed && !closingApp) return;
                t.Stop(); t.Dispose();
                if (IsDisposed || closingApp) return;
                if (d == null) { if (none != null) none(); return; }
                if (NavSelected(d) == null) foreach (ToolStripItem i in d.Items) if (i.Available && i.Enabled && i.CanSelect) { i.Select(); break; }
                navItem = NavSelected(d);
                if (navItem != null) { Voice.Hush(Voice.Info); NavTell(NavDescribe(navItem)); }
            };
            t.Start();
        }

        // Liste déroulante ouverte : la ligne actuelle est dite.
        void PlusSoon(ComboBox cb) { VoiceLater(120, delegate { if (cb.IsDisposed) return; navCtl = vFocus = cb; navState = NavStateOf(cb); vFocusState = VoiceStateOf(cb); Voice.Hush(Voice.Info); NavTell(navState); }); }

        void PlusInMenu(ToolStripDropDown d, int dir, bool repeat)
        {
            if (dir < 0) { PlusSend(d, Keys.Down); return; }
            PlusTap(repeat, delegate { ToolStripDropDown m = PlusMenu(); if (m != null) PlusSend(m, Keys.Up); }, delegate
            {
                ToolStripDropDown m = PlusMenu();
                ToolStripItem i = m == null ? null : NavSelected(m);
                if (i == null || !i.Enabled) return;
                ToolStripDropDownItem sub = i as ToolStripDropDownItem;
                navKeyed = true;
                if (sub != null && sub.HasDropDownItems) PlusSend(m, Keys.Right); else PlusSend(m, Keys.Enter);
                DateTime t = DateTime.UtcNow; IntPtr was = navWin; string name = NavClean(i.Text);
                VoiceLater(200, delegate { if (PlusMenu() != null) { if (sub == null) navItem = null; NavLook(false, true); } });      // menu resté ouvert ou sous-menu : la ligne et son état
                VoiceLater(600, delegate { if (PlusMenu() == null && NavActive() == was && navWin == was && vMsgAt < t && vSaidAt < t) NavTell(name); });      // rien d'autre ne le confirme
            });
        }

        // ---- autres fenêtres

        void PlusWindow(Form f, Control c, int dir, bool repeat)
        {
            NavRingWake();
            if (c != null && c == navIn)
            {
                if (c is TrackBar || c is UpDownBase) { PlusStep(c, dir); return; }
                if (dir < 0) PlusSend(c, Keys.Down); else PlusTap(repeat, delegate { PlusSend(c, Keys.Up); }, delegate { PlusRun(c); });
                return;
            }
            if (dir < 0) { PlusMove(f, 1); return; }
            PlusTap(repeat, delegate { PlusMove(f, -1); }, delegate { if (c != null && !c.IsDisposed) PlusRun(c); });
        }

        // Élément précédent ou suivant, dans l'ordre de Tab.
        void PlusMove(Form f, int dir)
        {
            if (f.IsDisposed) return;
            Control c = NavControl(f);
            navIn = null;
            Control from = c ?? f;
            f.SelectNextControl(from, dir > 0, true, true, true);
            navIn = null;
            NavMark();
            NavLook(true, false);
        }

        // Deux + : ce que ferait un clic, ou l'entrée dans une liste, un curseur ou un nombre.
        void PlusRun(Control c)
        {
            navKeyed = true;
            ComboBox cb = c as ComboBox;
            if (cb != null) { cb.DroppedDown = true; PlusSoon(cb); return; }
            if (PlusInside(c) && navIn != c)
            {
                navIn = c;
                Voice.Hush(Voice.Info); NavTell(NavDescribe(c));
                return;
            }
            if (c is ListView || c is ListBox || c is TreeView || c is DataGridView)
            {
                BeginInvokeSafe(delegate { if (!c.IsDisposed) PlusDouble(c); });
                return;
            }
            if (c is TextBoxBase || c is UpDownBase || c is TrackBar) return;
            TabControl tab = c as TabControl;
            if (tab != null) { if (tab.TabCount > 0) tab.SelectedIndex = (tab.SelectedIndex + 1) % tab.TabCount; NavLook(true, false); return; }
            RadioButton rb = c as RadioButton;
            if (rb != null) { PlusRadio(rb); return; }
            BeginInvokeSafe(delegate { PlusClick(c); });
            PlusMenuSoon(null);
            VoiceLater(250, delegate
            {
                if (c.IsDisposed || !c.Visible || PlusMenu() != null || NavActive() != navWin) return;
                string s = NavStateOf(c);
                if (s.Length > 0) { Voice.Hush(Voice.Info); NavTell(s); navState = s; }
            });
        }

        // Choix exclusif : le suivant du groupe.
        void PlusRadio(RadioButton rb)
        {
            Control.ControlCollection l = rb.Parent.Controls;
            int n = l.Count, at = l.GetChildIndex(rb);
            for (int i = 1; i < n; i++)
            {
                RadioButton r = l[(at + i) % n] as RadioButton;
                if (r == null || !r.Visible || !r.Enabled) continue;
                r.Focus(); r.Checked = true;
                break;
            }
            NavMark(); NavLook(true, false);
        }

        // Liste : le double-clic de la souris sur la ligne choisie.
        static readonly MethodInfo plusDouble = typeof(Control).GetMethod("OnDoubleClick", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly MethodInfo plusMouseDouble = typeof(Control).GetMethod("OnMouseDoubleClick", BindingFlags.Instance | BindingFlags.NonPublic);
        static void PlusDouble(Control c)
        {
            Point p = new Point(c.Width / 2, c.Height / 2);
            ListView lv = c as ListView; ListBox lb = c as ListBox;
            if (lv != null && lv.FocusedItem != null) { lv.FocusedItem.Selected = true; p = lv.FocusedItem.Bounds.Location; p.Offset(30, 6); }
            if (lb != null && lb.SelectedIndex >= 0) { p = lb.GetItemRectangle(lb.SelectedIndex).Location; p.Offset(30, 6); }
            // liste sans double-clic : Entrée y fait la même chose (Mémoires…)
            FieldInfo key = typeof(Control).GetField("EventDoubleClick", BindingFlags.Static | BindingFlags.NonPublic);
            PropertyInfo events = typeof(System.ComponentModel.Component).GetProperty("Events", BindingFlags.Instance | BindingFlags.NonPublic);
            if (key != null && events != null && ((System.ComponentModel.EventHandlerList)events.GetValue(c, null))[key.GetValue(null)] == null) { NavPost(c.Handle, WM_KEYDOWN, (IntPtr)(int)Keys.Enter, (IntPtr)1); return; }
            plusDouble.Invoke(c, new object[] { EventArgs.Empty });
            if (!c.IsDisposed) plusMouseDouble.Invoke(c, new object[] { new MouseEventArgs(MouseButtons.Left, 2, p.X, p.Y, 0) });
        }

        // ---- messages de Windows (Oui, Non, OK…) : + et − changent de bouton, deux + appuient

        // Leur boucle ne passe pas par NavFilter : ses messages sont regardés à la source, seulement tant qu'un tel message est ouvert (NavTick).
        void PlusBoxWatch(bool on)
        {
            if (on == (plusHook != IntPtr.Zero)) return;
            if (on) plusHook = PlusSetHook(3, plusProc, IntPtr.Zero, NavThread()); else { PlusUnhook(plusHook); plusHook = IntPtr.Zero; }
        }

        IntPtr PlusBoxKey(int code, IntPtr w, IntPtr l)
        {
            try
            {
                if (code == 0 && w == (IntPtr)1 && Voice.On && Marshal.ReadInt32(l, IntPtr.Size) == WM_KEYDOWN)      // l : message reçu (fenêtre, numéro, touche, détails)
                {
                    int dir = PlusOf((Keys)(int)(long)Marshal.ReadIntPtr(l, 2 * IntPtr.Size) | ModifierKeys);
                    IntPtr a = dir == 0 ? IntPtr.Zero : NavActive(), h = Marshal.ReadIntPtr(l, 0);
                    if (a != IntPtr.Zero && NavDialog(a) && Control.FromHandle(a) == null)
                    {
                        StringBuilder s = new StringBuilder(32); NavClassName(h, s, 32);
                        if (s.ToString() == "Button")
                        {
                            bool repeat = ((long)Marshal.ReadIntPtr(l, 3 * IntPtr.Size) & 0x40000000L) != 0;
                            if (dir < 0) { PlusDrop(); NavPost(a, 0x28, IntPtr.Zero, IntPtr.Zero); }      // WM_NEXTDLGCTL
                            else PlusTap(repeat, delegate { NavPost(a, 0x28, (IntPtr)1, IntPtr.Zero); }, delegate { NavPost(h, 0xF5, IntPtr.Zero, IntPtr.Zero); });      // BM_CLICK
                            Marshal.WriteInt32(l, IntPtr.Size, 0);      // touche prise
                        }
                    }
                }
            }
            catch (Exception ex) { Log.Write("Touches + et − : " + ex.Message); }
            return PlusNext(plusHook, code, w, l);
        }
    }
}
