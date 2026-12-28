using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace SDRLink
{
    // Clavier, souris et fenêtre au premier plan, tels que Windows les voit, même quand un autre programme est devant (1.90, repris de HamRadioLink). Down, Fore, Focus, Front, Switching, Lister et Picked sont remplacés pendant les essais automatiques : le clavier et les fenêtres de l'opérateur ne comptent pas.
    public static class Desk
    {
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, int what);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetFocus();
        public static Func<int, bool> Down = delegate(int k) { return GetAsyncKeyState(k) < 0; };      // cette touche, ou ce bouton de souris, est-elle enfoncée ?
        public static Func<IntPtr> Fore = GetForegroundWindow;
        public static bool Click { get { return Down(1) || Down(2) || Down(4) || Down(5) || Down(6); } }      // un bouton de la souris est enfoncé
        public static IntPtr Root(IntPtr h) { if (!IsWindow(h)) return IntPtr.Zero; for (IntPtr o; (o = GetWindow(h, 4)) != IntPtr.Zero; ) h = o; return h; }      // la fenêtre elle-même, ou celle dont cette boîte de dialogue dépend (4 : propriétaire) ; zéro : elle n'existe plus
        public static Func<Control> Focus = delegate { return Control.FromHandle(GetFocus()); };      // élément de SDRLink qui a le clavier

        // ------------------------------------------------------------ passer devant : seulement quand l'opérateur le demande (« aller sur… »)
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int how);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, IntPtr pid);
        [DllImport("user32.dll")] static extern bool AttachThreadInput(int a, int b, bool on);
        [DllImport("kernel32.dll")] static extern int GetCurrentThreadId();
        public static bool Enabled(IntPtr h) { return IsWindowEnabled(h); }      // faux : une boîte de dialogue attend une réponse
        // Windows refuse qu'un programme passe devant celui où l'opérateur tape, sauf s'ils partagent un instant le même clavier. Rend faux si la fenêtre n'a pas pu passer devant.
        public static Func<IntPtr, bool> Front = delegate(IntPtr h)
        {
            if (IsIconic(h)) ShowWindow(h, 9); if (SetForegroundWindow(h) && GetForegroundWindow() == h) return true; IntPtr f = GetForegroundWindow(); int me = GetCurrentThreadId(), other = f == IntPtr.Zero || IsHungAppWindow(f) ? 0 : GetWindowThreadProcessId(f, IntPtr.Zero);      // 9 : fenêtre réduite, remise à sa taille
            if (other != 0 && other != me && AttachThreadInput(me, other, true)) try { BringWindowToTop(h); SetForegroundWindow(h); } finally { AttachThreadInput(me, other, false); } return GetForegroundWindow() == h;
        };

        // ------------------------------------------------------------ liste Alt + Tab de Windows : elle est seulement lue
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern IntPtr GetLastActivePopup(IntPtr h);
        delegate bool EnumProc(IntPtr h, IntPtr p); [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr p); [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        static readonly string[] Lists = { "MultitaskingViewFrame", "ForegroundStaging", "XamlExplorerHostIslandWindow", "TaskSwitcherWnd" };      // Windows 10, Windows 10 pendant l'ouverture, Windows 11, Windows 7 et 8
        static IntPtr seen; static bool list;
        // la liste des fenêtres est-elle à l'écran ? Demandé dix fois par seconde : le nom n'est relu que lorsque la fenêtre de devant change
        public static Func<bool> Switching = delegate { IntPtr h = GetForegroundWindow(); if (h == seen) return list; list = OfList(h); seen = h; return list; };
        static bool OfList(IntPtr h) { StringBuilder c = new StringBuilder(64); GetClassName(h, c, 64); return Array.IndexOf(Lists, c.ToString()) >= 0; }
        [DllImport("user32.dll")] static extern bool EnumThreadWindows(int thread, EnumProc f, IntPtr p);
        // ce fil d'exécution est-il celui de la liste ? Windows donne à SDRLink, quand il passe devant, le fil de la fenêtre qui y était : même une liste trop brève pour être vue se reconnaît ainsi
        public static Func<int, bool> Lister = delegate(int thread) { bool yes = false; if (thread != 0) EnumThreadWindows(thread, delegate(IntPtr h, IntPtr p) { yes = OfList(h); return !yes; }, IntPtr.Zero); return yes; };
        static string Title(IntPtr h) { StringBuilder s = new StringBuilder(300); GetWindowText(h, s, 300); return s.ToString(); }
        // noms sous lesquels cette fenêtre peut figurer dans la liste : le sien, et celui de sa boîte de dialogue ouverte ; pas un nom qu'une fenêtre d'un autre programme porte aussi (« Paramètres »)
        public static List<string> Titles(IntPtr h)
        {
            List<string> l = new List<string>(); l.Add(Title(h)); IntPtr p = GetLastActivePopup(h); if (p != h && IsWindowVisible(p)) l.Add(Title(p));
            EnumWindows(delegate(IntPtr w, IntPtr q) { if (IsWindowVisible(w) && Root(w) != h) l.Remove(Title(w)); return true; }, IntPtr.Zero); l.Remove(""); return l;
        }
        [ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IUia { void V1(); void V2(); void V3(); void V4(); void V5(); [PreserveSig] int GetFocusedElement(out IElem e); }
        [ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IElem { void V1(); void V2(); void V3(); void V4(); void V5(); void V6(); void V7(); [PreserveSig] int GetCurrentPropertyValue(int id, [MarshalAs(UnmanagedType.Struct)] out object v); }
        [ComImport, Guid("ff48dba4-60ef-4201-aa87-54103eef594e")] class Uia { }
        static IUia uia;
        // nom de la fenêtre choisie dans la liste, tel que Windows le donne aux lecteurs d'écran (UI Automation) ; null = aucune. À demander hors du fil de l'affichage : un dixième de seconde la première fois, une milliseconde ensuite.
        public static Func<string> Picked = delegate
        {
            if (uia == null) uia = (IUia)new Uia(); IElem e; if (uia.GetFocusedElement(out e) != 0 || e == null) return null; object v; string s = e.GetCurrentPropertyValue(30005, out v) == 0 ? v as string : null; Marshal.ReleaseComObject(e); return s;      // 30005 : le nom
        };
    }
}
