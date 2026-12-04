using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace SDRLink
{
    // 1.65 : fenêtres qui s'ouvrent d'elles-mêmes (liaison avec le poste, mise à jour, erreurs) jamais bloquantes :
    // la fenêtre principale reste cliquable et SDRLink peut toujours se fermer. Chaque fenêtre s'ouvre au milieu de SDRLink,
    // sur l'écran où il se trouve (on peut la déplacer ailleurs), et se ferme seule au bout de 2 minutes.
    public partial class MainForm
    {
        const int FloatingLifeMs = 120000;

        // Montre f sans bloquer. done (facultatif) reçoit le bouton choisi (None : fermée par la croix ou au bout de 2 min).
        void ShowFloating(Form f, Action<DialogResult> done)
        {
            if (IsDisposed || closingApp) { f.Dispose(); return; }
            f.ShowInTaskbar = false;
            f.TopMost = false;   // au-dessus de SDRLink seulement (fenêtre possédée), pas des autres logiciels
            f.StartPosition = FormStartPosition.Manual;
            HookDialogButtons(f, f.Controls);
            Rectangle area = WorkArea;
            f.Location = new Point(Math.Max(area.Left, Math.Min(area.Right - f.Width, Left + (Width - f.Width) / 2)),
                                   Math.Max(area.Top, Math.Min(area.Bottom - f.Height, Top + (Height - f.Height) / 2)));
            System.Windows.Forms.Timer life = new System.Windows.Forms.Timer { Interval = FloatingLifeMs };
            life.Tick += delegate { life.Stop(); if (!f.IsDisposed) f.Close(); };
            f.FormClosed += delegate
            {
                life.Stop();
                life.Dispose();
                DialogResult r = f.DialogResult;
                if (done != null && !closingApp) BeginInvokeSafe(delegate { done(r); });
            };
            f.Show(this);
            life.Start();
        }

        // Non modale, une fenêtre ne se ferme pas d'elle-même quand on clique un bouton à DialogResult : on le fait ici.
        static void HookDialogButtons(Form f, Control.ControlCollection cs)
        {
            foreach (Control c in cs)
            {
                Button b = c as Button;
                if (b != null && b.DialogResult != DialogResult.None)
                    b.Click += delegate { if (!f.IsDisposed) f.Close(); };
                if (c.HasChildren) HookDialogButtons(f, c.Controls);
            }
        }

        // Remplace MessageBox pour les messages que SDRLink affiche de lui-même. yes != null : boutons Oui / Non.
        void Notice(string text, MessageBoxIcon icon, Action yes)
        {
            if (IsDisposed || closingApp) return;
            Form f = new Form();
            f.Text = "SDRLink";
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.MaximizeBox = f.MinimizeBox = false;
            f.Font = Font;
            f.Icon = Icon;
            const int W = 520;
            Icon sys = icon == MessageBoxIcon.Error ? SystemIcons.Error : icon == MessageBoxIcon.Warning ? SystemIcons.Warning
                : icon == MessageBoxIcon.Question ? SystemIcons.Question : SystemIcons.Information;
            PictureBox pic = new PictureBox { Image = sys.ToBitmap(), SizeMode = PictureBoxSizeMode.AutoSize, Location = new Point(14, 16) };
            f.Controls.Add(pic);
            int x = pic.Right + 12;
            Label l = new Label { AutoSize = true, MaximumSize = new Size(W - x - 14, 0), Location = new Point(x, 18), Text = text };
            f.Controls.Add(l);
            int y = Math.Max(pic.Bottom, l.Top + l.PreferredSize.Height) + 16;
            Button no = new Button { Text = yes != null ? Lang.T("Non", "No") : "OK", DialogResult = DialogResult.Cancel };
            int bw = Math.Max(100, TextRenderer.MeasureText(no.Text, f.Font).Width + 30);
            no.SetBounds(W - 14 - bw, y, bw, 30);
            f.Controls.Add(no);
            f.CancelButton = f.AcceptButton = no;
            if (yes != null)
            {
                Button ok = new Button { Text = Lang.T("Oui", "Yes"), DialogResult = DialogResult.Yes };
                ok.SetBounds(no.Left - 8 - bw, y, bw, 30);
                f.Controls.Add(ok);
                f.AcceptButton = ok;
            }
            f.ClientSize = new Size(W, y + 44);
            Theme.Apply(f);
            Theme.TitleBar(f);
            ShowFloating(f, delegate(DialogResult r) { if (r == DialogResult.Yes && yes != null) yes(); });
        }

        // Fermeture de secours : si un pilote du poste (COM, OmniRig...) reste bloqué pendant la fermeture,
        // le programme s'arrête quand même au bout de 15 s.
        bool closingApp;

        static void StartExitWatchdog()
        {
            Thread t = new Thread(delegate()
            {
                Thread.Sleep(15000);
                Log.Write("Fermeture bloquée depuis 15 s : arrêt forcé de SDRLink");
                Environment.Exit(0);
            });
            t.IsBackground = true;
            t.Start();
        }

        // ---- Garde des fenêtres (1.65) -------------------------------------------------------------------------------
        // Toute fenêtre qui s'ouvre (boîte de message, réglage, choix de fichier, y compris celles de Windows) rend la
        // fenêtre principale désactivée par Windows : on la réactive aussitôt, on peut donc toujours cliquer dans SDRLink et
        // le fermer. Les boîtes de message sont ramenées au milieu de SDRLink si elles s'ouvrent sur un autre écran, et se
        // ferment seules au bout de 2 minutes. Les fenêtres de réglage ne se ferment pas seules (saisie en cours).

        delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] static extern bool EnableWindow(IntPtr h, bool enable);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint flags);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int index);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetDlgItem(IntPtr h, int id);
        [DllImport("user32.dll")] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }

        const uint EVENT_OBJECT_SHOW = 0x8002, WINEVENT_OUTOFCONTEXT = 0;
        const int GWL_STYLE = -16, WS_CAPTION = 0x00C00000, WS_CHILD = 0x40000000;

        IntPtr guardHook;
        WinEventProc guardProc;            // gardé en champ : sinon le ramasse-miettes le libère
        System.Windows.Forms.Timer guardTimer;

        void StartWindowGuard()
        {
            if (guardHook != IntPtr.Zero) return;
            guardProc = OnWindowShown;
            guardHook = SetWinEventHook(EVENT_OBJECT_SHOW, EVENT_OBJECT_SHOW, IntPtr.Zero, guardProc,
                (uint)Process.GetCurrentProcess().Id, GetCurrentThreadId(), WINEVENT_OUTOFCONTEXT);
            // Filet de sécurité : une désactivation sans nouvelle fenêtre est levée dans la demi-seconde.
            guardTimer = new System.Windows.Forms.Timer { Interval = 500 };
            guardTimer.Tick += delegate { KeepMainEnabled(); };
            guardTimer.Start();
            FormClosed += delegate
            {
                guardTimer.Stop();
                if (guardHook != IntPtr.Zero) { UnhookWinEvent(guardHook); guardHook = IntPtr.Zero; }
            };
            StartFreezeWatch();
        }

        void KeepMainEnabled()
        {
            if (closingApp || IsDisposed || !IsHandleCreated) return;
            if (!IsWindowEnabled(Handle)) EnableWindow(Handle, true);
        }

        void OnWindowShown(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            try
            {
                if (idObject != 0 || hwnd == IntPtr.Zero || closingApp || IsDisposed || !IsHandleCreated || hwnd == Handle) return;
                if (GetAncestor(hwnd, 2) != hwnd) return;   // GA_ROOT : fenêtres de premier niveau seulement
                int style = GetWindowLong(hwnd, GWL_STYLE);
                if ((style & WS_CHILD) != 0 || (style & WS_CAPTION) != WS_CAPTION) return;   // menus, bulles, listes déroulantes
                KeepMainEnabled();
                BeginInvokeSafe(KeepMainEnabled);   // ShowDialog désactive parfois juste après l'affichage
                if (!IsMessageBox(hwnd)) return;
                PlaceOnMainScreen(hwnd);
                IntPtr box = hwnd;
                System.Windows.Forms.Timer life = new System.Windows.Forms.Timer { Interval = FloatingLifeMs };
                life.Tick += delegate
                {
                    life.Stop();
                    life.Dispose();
                    if (!IsWindow(box)) return;
                    // Annuler si le bouton existe, sinon Non, sinon OK (IDCANCEL 2, IDNO 7, IDOK 1).
                    int id = GetDlgItem(box, 2) != IntPtr.Zero ? 2 : GetDlgItem(box, 7) != IntPtr.Zero ? 7 : 1;
                    Log.Write("Boîte de message fermée seule au bout de 2 minutes");
                    PostMessage(box, 0x0111, (IntPtr)id, GetDlgItem(box, id));   // WM_COMMAND
                };
                life.Start();
            }
            catch (Exception ex) { Log.Write("Garde des fenêtres : " + ex.Message); }
        }

        static string ClassOf(IntPtr h)
        {
            StringBuilder sb = new StringBuilder(64);
            GetClassName(h, sb, sb.Capacity);
            return sb.ToString();
        }

        // Boîte de message de Windows : boîte « #32770 » sans zone de saisie, liste ni vue de dossiers (≠ choix de fichier).
        static bool IsMessageBox(IntPtr h)
        {
            if (ClassOf(h) != "#32770") return false;
            foreach (string c in new[] { "Edit", "ComboBox", "ComboBoxEx32", "SysListView32", "SysTreeView32", "DUIViewWndClassName", "DirectUIHWND", "SHELLDLL_DefView" })
                if (FindWindowEx(h, IntPtr.Zero, c, null) != IntPtr.Zero) return false;
            return FindWindowEx(h, IntPtr.Zero, "Button", null) != IntPtr.Zero;
        }

        // Ouverte sur un autre écran que SDRLink : ramenée au milieu de SDRLink.
        void PlaceOnMainScreen(IntPtr h)
        {
            RECT r;
            if (!GetWindowRect(h, out r)) return;
            Rectangle wr = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
            Rectangle area = WorkArea;
            if (area.Contains(new Point(wr.Left + wr.Width / 2, wr.Top + wr.Height / 2))) return;
            int x = Math.Max(area.Left, Math.Min(area.Right - wr.Width, Left + (Width - wr.Width) / 2));
            int y = Math.Max(area.Top, Math.Min(area.Bottom - wr.Height, Top + (Height - wr.Height) / 2));
            SetWindowPos(h, IntPtr.Zero, x, y, 0, 0, 0x0001 | 0x0004 | 0x0010);   // NOSIZE | NOZORDER | NOACTIVATE
        }

        // Diagnostic : si la fenêtre de SDRLink ne répond plus pendant 10 s (appel bloqué), c'est noté dans le journal.
        void StartFreezeWatch()
        {
            int lastPong = Environment.TickCount;
            Thread t = new Thread(delegate()
            {
                bool reported = false;
                while (!closingApp)
                {
                    Thread.Sleep(2000);
                    try { BeginInvoke((Action)delegate { lastPong = Environment.TickCount; }); }
                    catch { return; }
                    int age = unchecked(Environment.TickCount - lastPong);
                    if (age > 10000 && !reported)
                    {
                        reported = true;
                        Log.Write("Fenêtre de SDRLink figée depuis " + age / 1000 + " s");
                    }
                    else if (age < 4000 && reported) { reported = false; Log.Write("Fenêtre de SDRLink de nouveau active"); }
                }
            });
            t.IsBackground = true;
            t.Start();
        }
    }
}
