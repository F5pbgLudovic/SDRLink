using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace SDRLink
{
    // Fenêtre dont l'affichage principal n'est pas un élément choisi au clavier (clavier de fréquence) : ce qu'il montre, dit après une touche qui le change.
    public interface INavSay { string NavSay { get; } }

    // La voix dans toutes les fenêtres (1.90) : une fenêtre qui s'ouvre dit son titre, Tab et les flèches disent où l'on est, y compris dans les menus et les messages de Windows.
    // Une fenêtre n'a rien à faire pour cela : ses éléments sont lus tels qu'ils sont.
    public partial class MainForm
    {
        [DllImport("user32.dll", EntryPoint = "GetActiveWindow")] static extern IntPtr NavActiveNow();
        // Essai (copie isolée) : la copie reste derrière les autres programmes ; sa fenêtre du dessus compte alors comme active.
        static readonly bool navBehind = Environment.GetEnvironmentVariable("SDRLINK_DATA") != null && Environment.GetEnvironmentVariable("SDRLINK_TEST_ACTIVE") != null;
        static IntPtr NavActive()
        {
            IntPtr a = NavActiveNow();
            if (a != IntPtr.Zero || !navBehind) return a;
            NavThreadWindows(NavThread(), delegate(IntPtr h, IntPtr p) { Form f = Control.FromHandle(h) as Form; if (a == IntPtr.Zero && Voice.On && (NavDialog(h) || f != null && f.Visible && !(f is PttFloatForm) && f.FormBorderStyle != FormBorderStyle.None)) a = h; return true; }, IntPtr.Zero);
            return a;
        }
        [DllImport("user32.dll", EntryPoint = "GetFocus")] static extern IntPtr NavFocusHandle();
        delegate bool NavEnum(IntPtr h, IntPtr p);
        [DllImport("user32.dll", EntryPoint = "EnumThreadWindows")] static extern bool NavThreadWindows(int thread, NavEnum f, IntPtr p);
        [DllImport("user32.dll", EntryPoint = "EnumChildWindows")] static extern bool NavChildren(IntPtr h, NavEnum f, IntPtr p);
        [DllImport("kernel32.dll", EntryPoint = "GetCurrentThreadId")] static extern int NavThread();
        [DllImport("user32.dll", EntryPoint = "GetClassName", CharSet = CharSet.Unicode)] static extern int NavClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", EntryPoint = "GetWindowText", CharSet = CharSet.Unicode)] static extern int NavWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", EntryPoint = "PostMessage")] static extern bool NavPost(IntPtr h, int m, IntPtr w, IntPtr l);

        sealed class NavFilter : IMessageFilter      // regarde les touches passer, ne prend que + et − (MainFormPlus.cs)
        {
            readonly MainForm f;
            public NavFilter(MainForm f) { this.f = f; }
            public bool PreFilterMessage(ref Message m)
            {
                if (m.Msg == WM_KEYDOWN || m.Msg == WM_SYSKEYDOWN) { f.navKeyed = true; Keys k = (Keys)(int)(long)m.WParam | ModifierKeys; if (k == Keys.Escape) f.EscKey(); if (f.PlusKey(k, ((long)m.LParam & 0x40000000L) != 0)) return true; if (Voice.On) { f.NavRingKey(k); f.NavKey(k); } }
                else if (Since(f.plusSimAt) > 500 && (m.Msg == 0x201 || m.Msg == 0x204 || m.Msg == 0xA1)) f.navKeyed = false;      // souris
                return false;
            }
        }

        bool navKeyed;                       // dernière action faite au clavier (ou par un ordre parlé), et non à la souris
        IntPtr navWin;                       // fenêtre de SDRLink déjà annoncée
        readonly HashSet<IntPtr> navKnown = new HashSet<IntPtr>();
        IntPtr navBox;                       // message de Windows : bouton choisi
        Control navCtl; string navState = "";
        ToolStripItem navItem;
        string navShown = "";

        void InitNav()
        {
            InitPlus();
            Application.AddMessageFilter(new NavFilter(this));
            if (navTest) InitNavTest();
        }

        static string NavText(IntPtr h) { StringBuilder s = new StringBuilder(1000); NavWindowText(h, s, 1000); return s.ToString(); }
        static bool NavDialog(IntPtr h) { StringBuilder s = new StringBuilder(32); NavClassName(h, s, 32); return s.ToString() == "#32770"; }
        static string NavClean(string s) { return SpeechText.Message((s ?? "").Replace("&&", "\u0001").Replace("&", "").Replace("\u0001", "&").Replace("▾", "").Replace("…", "")); }
        void NavTell(string s) { s = (s ?? "").Trim(); if (s.Length > 0 && recorder == null) Voice.Say(s + (s.EndsWith("?") || s.EndsWith(".") ? "" : "."), Voice.Info, "tab"); }

        // Fenêtre ordinaire de SDRLink qui a le clavier (null : la principale, un message de Windows, ou un autre programme devant)
        Form NavForm() { Form f = Control.FromHandle(NavActive()) as Form; return f == null || f == this || f.IsDisposed ? null : f; }

        // Appelée par VoiceTick, 7 fois par seconde.
        void NavTick()
        {
            IntPtr a = NavActive();
            bool box = a != IntPtr.Zero && NavDialog(a);
            PlusBoxWatch(box);
            if (a == IntPtr.Zero) return;      // un autre programme est devant
            if (a != navWin)
            {
                IntPtr old = navWin;
                navWin = a; navBox = IntPtr.Zero;
                bool seen = !navKnown.Add(a);
                if (navKnown.Count > 40) { navKnown.Clear(); navKnown.Add(a); }
                if (a == Handle)
                {
                    // retour dans la fenêtre principale après avoir fermé une fenêtre au clavier : on dit où l'on est
                    if (old != IntPtr.Zero && navKeyed && VoiceWants("tab")) { Control c = FocusedControl(); if (c != null && c != web) { vFocus = c; vFocusState = VoiceStateOf(c); NavTell(VoiceDescribe(c)); } }
                    return;
                }
                if (!VoiceWants("tab") || (seen && !navKeyed)) return;
                if (box) { navKnown.Remove(a); NavTell(NavBoxText(a)); return; }
                Form f = Control.FromHandle(a) as Form;
                if (f == null) return;
                string t = NavClean(f.Text);
                navCtl = NavControl(f); navState = navCtl != null ? NavStateOf(navCtl) : "";
                navIn = navCtl != null && PlusInside(navCtl) ? navCtl : null;      // + et − y agissent tout de suite
                INavSay own = f as INavSay;
                navShown = own != null ? own.NavSay : "";
                string where = own != null ? NavClean(navShown) : navKeyed && navCtl != null ? NavDescribe(navCtl) : "";
                string read = own == null && !NavAsks(f) ? NavRead(f) : "";      // simple message : son texte est dit aussi
                if (read.Length > 0) t += ". " + read;
                Voice.Hush(Voice.Info);
                NavTell(t + (where.Length > 0 ? ". " + where : ""));
                return;
            }
            if (box)
            {
                IntPtr h = NavFocusHandle();
                if (h == navBox || h == IntPtr.Zero) return;
                bool first = navBox == IntPtr.Zero;
                navBox = h;
                if (!first && VoiceWants("tab")) { Voice.Hush(Voice.Info); NavTell(NavClean(NavText(h))); }
            }
        }

        // La fenêtre a-t-elle quelque chose à remplir ou à choisir ?
        static bool NavAsks(Control p)
        {
            foreach (Control c in p.Controls)
                if (c.Visible && (c is ComboBox || c is TextBoxBase || c is TrackBar || c is UpDownBase || c is ListControl || c is ListView || c is TreeView || c is DataGridView || c is CheckBox || c is RadioButton || c is CheckButton || c is TabControl || c is RoundButton || c.HasChildren && NavAsks(c))) return true;
            return false;
        }

        static string NavRead(Control p)
        {
            string s = "";
            foreach (Control c in p.Controls)
            {
                string t = !c.Visible ? "" : c is Label && !(c is LinkLabel) ? NavClean(c.Text) : c.HasChildren ? NavRead(c) : "";
                if (t.Length > 0) s += (s.Length > 0 ? ". " : "") + t;
            }
            return s.Length > 500 ? s.Substring(0, 500) : s;
        }

        // Message de Windows : son texte, puis le bouton choisi.
        string NavBoxText(IntPtr box)
        {
            string s = "";
            NavChildren(box, delegate(IntPtr h, IntPtr p)
            {
                StringBuilder c = new StringBuilder(32); NavClassName(h, c, 32);
                if (c.ToString() == "Static") { string t = NavText(h).Trim(); if (t.Length > 0) s += (s.Length > 0 ? ". " : "") + NavClean(t); }
                return true;
            }, IntPtr.Zero);
            if (s.Length == 0) s = NavClean(NavText(box));
            navBox = NavFocusHandle();
            string b = navBox != IntPtr.Zero && navBox != box ? NavClean(NavText(navBox)) : "";
            return s + (b.Length > 0 ? ". " + b : "");
        }

        // Touche tapée ailleurs que dans la fenêtre principale (elle a VoiceKeyTyped), ou dans un menu.
        void NavKey(Keys key)
        {
            if (!VoiceWants("tab")) return;
            Keys code = key & Keys.KeyCode;
            if (code == Keys.ShiftKey || code == Keys.ControlKey || code == Keys.Menu || (key & (Keys.Control | Keys.Alt)) != 0 && code != Keys.Tab && code != Keys.Down && code != Keys.Up) return;
            bool move = code == Keys.Tab;
            bool step = code == Keys.Up || code == Keys.Down || code == Keys.Left || code == Keys.Right || code == Keys.PageUp || code == Keys.PageDown || code == Keys.Home || code == Keys.End;
            bool own = NavForm() is INavSay;
            if (!move && !step && !own && code != Keys.Space && code != Keys.Enter && code != Keys.F4) return;
            if (NavForm() == null && !step && code != Keys.Tab) return;
            VoiceLater(move || step || own ? 60 : 250, delegate { NavLook(move, step); });
        }

        void NavLook(bool move, bool step)
        {
            if (recorder != null) return;
            ToolStripItem it = NavMenuItem();
            if (it != null)
            {
                if (it == navItem && !step) return;
                bool same = it == navItem;
                navItem = it;
                if (!same) { Voice.Hush(Voice.Info); NavTell(NavDescribe(it)); }
                return;
            }
            navItem = null;
            Form f = NavForm();
            if (f == null || f.Handle != navWin) return;      // fenêtre pas encore annoncée : NavTick s'en charge
            INavSay own = f as INavSay;
            if (own != null && !move && own.NavSay != navShown) { navShown = own.NavSay; Voice.Hush(Voice.Info); NavTell(NavClean(navShown)); return; }
            Control c = NavControl(f);
            if (c == null) return;
            string s = NavStateOf(c);
            if (c != navCtl || move) { Voice.Hush(Voice.Info); NavTell(NavDescribe(c)); }
            else if (s != navState && s.Length > 0) { Voice.Hush(Voice.Info); NavTell(s); }
            navCtl = c; navState = s;
        }

        // ---- menus

        static ToolStripItem NavSelected(ToolStrip d)
        {
            foreach (ToolStripItem i in d.Items)
                if (i.Selected)
                {
                    ToolStripDropDownItem sub = i as ToolStripDropDownItem;
                    ToolStripItem deep = sub != null && sub.HasDropDownItems && sub.DropDown.Visible ? NavSelected(sub.DropDown) : null;
                    return deep ?? i;
                }
            return null;
        }

        static ToolStripItem NavMenuItem()
        {
            ToolStripItem r = null;
            NavThreadWindows(NavThread(), delegate(IntPtr h, IntPtr p)
            {
                ToolStripDropDown d = Control.FromHandle(h) as ToolStripDropDown;
                if (d != null && d.Visible && d.OwnerItem == null) r = NavSelected(d) ?? r;
                return true;
            }, IntPtr.Zero);
            return r;
        }

        static string NavDescribe(ToolStripItem i)
        {
            ToolStripMenuItem m = i as ToolStripMenuItem;
            ToolStripControlHost host = i as ToolStripControlHost;
            string s = NavClean(!string.IsNullOrEmpty(i.AccessibleName) ? i.AccessibleName : i.Text);
            if (host != null) { string v = NavStateOf(host.Control); if (v.Length > 0) s += (s.Length > 0 ? ", " : "") + v; }
            if (m != null && m.Checked) s += ", " + SpeechText.Say("marche");
            return s;
        }

        // ---- éléments

        Control NavControl(Form f)
        {
            Control c = Control.FromChildHandle(NavFocusHandle());
            if (c == null || c.FindForm() != f || c == f)
            {
                c = f.ActiveControl;
                while (c is ContainerControl && !(c is UpDownBase) && ((ContainerControl)c).ActiveControl != null) c = ((ContainerControl)c).ActiveControl;
            }
            if (c != null && c.Parent is UpDownBase) c = c.Parent;
            return c;
        }

        string NavDescribe(Control c)
        {
            string v = NavStateOf(c);
            if (v.Length > 0 && string.IsNullOrEmpty(c.AccessibleName) && (c is ListView || c is TreeView || c is DataGridView)) return v;      // grande liste : la ligne suffit
            string n = NavClean(NavNameOf(c));
            return n.Length > 0 && v.Length > 0 ? n + ", " + v : n + v;
        }

        // Nom : celui donné à l'élément, son texte, ou le libellé posé à sa gauche, sinon au-dessus.
        string NavNameOf(Control c)
        {
            if (!string.IsNullOrEmpty(c.AccessibleName)) return c.AccessibleName;
            bool box = c is ComboBox || c is TextBoxBase || c is TrackBar || c is UpDownBase || c is ListControl || c is ListView || c is TreeView || c is DataGridView;
            if (!box && !(c is TabControl) && Regex.IsMatch(c.Text, @"\w")) return c.Text;
            if (!box && (c.Text == "−" || c.Text == "-")) return VoicePack.Get(VoiceOrders.Speaks(Lang.Code) ? Lang.Code : "en").Minus.Split('|')[0];
            if (!box && c.Text == "+") return c.Text;
            Form f = c.FindForm();
            if (f == null) return "";
            Rectangle r = f.RectangleToClient(c.Parent.RectangleToScreen(c.Bounds));
            Label best = null; int bestScore = int.MaxValue;
            NavLabels(f, f, r, ref best, ref bestScore);
            return best != null ? best.Text : box ? "" : c.Text;
        }

        static void NavLabels(Form f, Control p, Rectangle r, ref Label best, ref int bestScore)
        {
            foreach (Control k in p.Controls)
            {
                if (!k.Visible) continue;
                Label l = k as Label;
                if (l == null) { if (k.HasChildren && !(k is UpDownBase)) NavLabels(f, k, r, ref best, ref bestScore); continue; }
                if (!Regex.IsMatch(l.Text, @"\w")) continue;
                Rectangle q = f.RectangleToClient(p.RectangleToScreen(l.Bounds));
                int mid = r.Height > 60 ? r.Top + 12 : r.Top + r.Height / 2, score;
                if (q.Top <= mid && q.Bottom >= mid && q.Left < r.Left) score = Math.Max(0, r.Left - q.Right);                                             // sur la même ligne, à gauche
                else if (q.Bottom <= r.Top + 4 && r.Top - q.Bottom < 40 && q.Left < r.Right && q.Right > r.Left) score = 1000 + (r.Top - q.Bottom) * 10 + Math.Abs(q.Left - r.Left);      // juste au-dessus
                else continue;
                if (score < bestScore) { bestScore = score; best = l; }
            }
        }

        static string NavStateOf(Control c)
        {
            if (c is TrackBar && !string.IsNullOrEmpty(c.AccessibleDescription)) return NavClean(c.AccessibleDescription);
            RadioButton rb = c as RadioButton;
            if (rb != null) return SpeechText.Say(rb.Checked ? "marche" : "arrêt");
            ListView lv = c as ListView;
            if (lv != null)
            {
                ListViewItem i = lv.FocusedItem ?? (lv.SelectedIndices.Count > 0 ? lv.Items[lv.SelectedIndices[0]] : null);
                if (i == null) return "";
                List<string> t = new List<string>();
                foreach (ListViewItem.ListViewSubItem s in i.SubItems) { string x = NavClean(s.Text); if (x.Length > 0) t.Add(x); }
                if (lv.CheckBoxes) t.Add(SpeechText.Say(i.Checked ? "marche" : "arrêt"));
                return string.Join(", ", t.ToArray());
            }
            CheckedListBox cl = c as CheckedListBox;
            if (cl != null) return cl.SelectedIndex < 0 ? "" : NavClean(cl.GetItemText(cl.SelectedItem)) + ", " + SpeechText.Say(cl.GetItemChecked(cl.SelectedIndex) ? "marche" : "arrêt");
            ListBox lb = c as ListBox;
            if (lb != null) return lb.SelectedIndex < 0 ? "" : NavClean(lb.GetItemText(lb.SelectedItem));
            TreeView tv = c as TreeView;
            if (tv != null) return tv.SelectedNode == null ? "" : NavClean(tv.SelectedNode.Text) + (tv.CheckBoxes ? ", " + SpeechText.Say(tv.SelectedNode.Checked ? "marche" : "arrêt") : "");
            DataGridView g = c as DataGridView;
            if (g != null) return g.CurrentCell == null ? "" : NavClean(g.Columns[g.CurrentCell.ColumnIndex].HeaderText) + ", " + NavClean(Convert.ToString(g.CurrentCell.FormattedValue));
            TabControl tab = c as TabControl;
            if (tab != null) return tab.SelectedTab == null ? "" : NavClean(tab.SelectedTab.Text);
            ComboBox cb = c as ComboBox;
            if (cb != null) return NavClean(StickyDropDown.Highlight(cb) ?? cb.Text);
            TextBoxBase tx = c as TextBoxBase;
            if (tx != null)
            {
                TextBox pw = tx as TextBox;
                if (pw != null && (pw.UseSystemPasswordChar || pw.PasswordChar != '\0')) return "";      // clé cachée à l'écran : jamais dite
                if (!tx.Multiline) return NavClean(tx.Text);
                string[] l = tx.Lines; int n = tx.GetLineFromCharIndex(tx.SelectionStart), at = tx.GetFirstCharIndexFromLine(n), end = tx.GetFirstCharIndexFromLine(n + 1);
                return l.Length == 0 || at < 0 ? "" : NavClean(end > at ? tx.Text.Substring(at, end - at) : tx.Text.Substring(at));      // la ligne où est le curseur
            }
            return SpeechText.Message(VoiceStateOf(c));
        }

        // ---- Échap (avec ou sans la voix) : ferme le menu ouvert (d'abord le sous-menu), sinon la fenêtre qui a le clavier

        // Windows et les fenêtres qui connaissent déjà Échap passent d'abord ; on ne ferme que ce qui est encore là ensuite.
        void EscKey()
        {
            ToolStripDropDown d = PlusMenu();
            if (d != null)
            {
                EscLater(60, delegate
                {
                    if (!d.IsDisposed && d.Visible && PlusMenu() == d) d.Close(ToolStripDropDownCloseReason.Keyboard);
                    if (!VoiceWants("tab")) return;
                    navItem = null;
                    if (PlusMenu() != null) { NavLook(false, true); return; }      // revenu au menu d'au-dessus : sa ligne
                    Form w = Control.FromHandle(NavActive()) as Form;
                    Control c = w == null ? null : w == this ? FocusedControl() : NavControl(w);
                    if (c != null && c != web) { Voice.Hush(Voice.Info); NavTell(w == this ? VoiceDescribe(c) : NavDescribe(c)); }
                });
                return;
            }
            Form f = NavForm();
            if (f == null || f is PttFloatForm || f is ShortcutWindow || f.FormBorderStyle == FormBorderStyle.None || f == digiWin && settings.DigiFull) return;
            ComboBox cb = NavControl(f) as ComboBox;
            if (cb != null && (cb.DroppedDown || StickyDropDown.IsOpen(cb))) return;      // Échap referme la liste
            EscLater(150, delegate { if (!f.IsDisposed && f.Visible && NavActive() == f.Handle && PlusMenu() == null) { navKeyed = true; NavPost(f.Handle, 0x10, IntPtr.Zero, IntPtr.Zero); } });
        }

        void EscLater(int ms, Action a)
        {
            Timer t = new Timer { Interval = ms };
            t.Tick += delegate { t.Stop(); t.Dispose(); if (!IsDisposed && !closingApp) a(); };
            t.Start();
        }

        // ---- ordre « ferme la fenêtre »

        bool NavClose()
        {
            IntPtr a = navWin;
            if (a == IntPtr.Zero || a == Handle)      // la principale est devant : la dernière fenêtre qui attend une réponse
            {
                a = IntPtr.Zero;
                foreach (Form o in Application.OpenForms) if (o != this && o.Visible && o.Modal) a = o.Handle;
                if (a == IntPtr.Zero) return false;
            }
            Form f = Control.FromHandle(a) as Form;
            if (f == null ? !NavDialog(a) : f.IsDisposed || !f.Visible) return false;
            navKeyed = true;
            NavPost(a, 0x10, IntPtr.Zero, IntPtr.Zero);      // WM_CLOSE : comme sa croix
            return true;
        }

        // ------------------------------------------------------------ essai (copie isolée) : ouvre chaque fenêtre de SDRLINK_TEST_NAV, y tape Tab et les flèches, note les éléments sans nom, la ferme

        static readonly bool navTest = Environment.GetEnvironmentVariable("SDRLINK_DATA") != null && Environment.GetEnvironmentVariable("SDRLINK_TEST_NAV") != null;

        void InitNavTest()
        {
            Queue<string> ids = new Queue<string>(Environment.GetEnvironmentVariable("SDRLINK_TEST_NAV").Split(','));
            Shown += delegate
            {
                Timer t = new Timer { Interval = 300 };
                int step = -14; string id = "";
                Form seen = null; ToolStripDropDown menu = null;
                t.Tick += delegate
                {
                    step++;
                    if (step < 0) return;
                    if (step == 0)
                    {
                        if (ids.Count == 0) { t.Stop(); Log.Write("Essai fenêtres : fini"); return; }
                        id = ids.Dequeue(); seen = null; menu = null; navKeyed = true;
                        ShortcutCmd c = FindCmd(id);
                        if (c == null) { Log.Write("Essai fenêtres : " + id + " inconnue"); step = -1; return; }
                        Log.Write("Essai fenêtres : ---- " + id);
                        BeginInvokeSafe(delegate { RunCmd(c, Keys.None); });
                        return;
                    }
                    if (step == 4)
                    {
                        seen = Control.FromHandle(NavActive()) as Form;
                        if (seen == this) seen = null;
                        if (seen == null) foreach (Form o in Application.OpenForms) if (o != this && o.Visible && !(o is PttFloatForm)) seen = o;
                        NavThreadWindows(NavThread(), delegate(IntPtr h, IntPtr p) { ToolStripDropDown d = Control.FromHandle(h) as ToolStripDropDown; if (d != null && d.Visible) menu = d; return true; }, IntPtr.Zero);
                        Log.Write("Essai fenêtres : " + id + " -> " + (menu != null ? "menu de " + menu.Items.Count : seen != null ? "« " + seen.Text + " »" : NavDialog(NavActive()) ? "message : " + NavBoxText(NavActive()) : "RIEN") + (seen != null && NavActive() != seen.Handle ? " (pas active)" : ""));
                        if (menu == null && seen != null) { List<string> l = new List<string>(); NavList(seen, l); Log.Write("Essai fenêtres :    " + string.Join(" | ", l.ToArray())); }
                    }
                    if (step >= 5 && step <= 9)
                    {
                        IntPtr h = menu != null ? menu.Handle : NavFocusHandle();
                        if (h == IntPtr.Zero && seen != null && seen.ActiveControl != null) h = seen.ActiveControl.Handle;
                        if (h != IntPtr.Zero && (menu != null || seen != null)) NavPost(h, WM_KEYDOWN, (IntPtr)(int)(menu != null || step == 9 ? Keys.Down : Keys.Tab), (IntPtr)1);
                    }
                    if (step == 10 && Environment.GetEnvironmentVariable("SDRLINK_TEST_ECHAP") != null) { IntPtr h = menu != null ? menu.Handle : NavFocusHandle(); if (h == IntPtr.Zero && seen != null) h = seen.ActiveControl != null ? seen.ActiveControl.Handle : seen.Handle; NavPost(h == IntPtr.Zero ? NavActive() : h, WM_KEYDOWN, (IntPtr)27, (IntPtr)1); }
                    else if (step == 10) { if (menu != null) menu.Close(); else if (seen != null) NavPost(seen.Handle, 0x10, IntPtr.Zero, IntPtr.Zero); else if (NavDialog(NavActive())) NavPost(NavActive(), 0x10, IntPtr.Zero, IntPtr.Zero); }
                    if (step == 13) { if (menu != null && !menu.IsDisposed && menu.Visible) { Log.Write("Essai fenêtres : menu de " + id + " RESTE OUVERT"); menu.Close(); } if (seen != null && !seen.IsDisposed && seen.Visible) Log.Write("Essai fenêtres : " + id + " RESTE OUVERTE"); if (seen != null && !seen.IsDisposed && seen.Visible) NavPost(seen.Handle, 0x10, IntPtr.Zero, IntPtr.Zero); step = -1; }
                };
                t.Start();
            };
        }

        void NavList(Control p, List<string> l)
        {
            for (Control c = p.GetNextControl(null, true); c != null; c = p.GetNextControl(c, true))
            {
                if (!c.TabStop || !c.CanSelect || c is ContainerControl && !(c is UpDownBase) || c.Parent is UpDownBase || c is Panel || c is GroupBox) continue;
                string s = NavDescribe(c);
                if (NavClean(NavNameOf(c)).Length == 0) s = "SANS NOM " + c.GetType().Name + " [" + c.Text + "] " + s;
                l.Add(s);
            }
        }
    }
}
