using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace SDRLink
{
    // Touche des ordres parlés (1.90), suivie devant n'importe quelle fenêtre : par défaut Menu, juste à gauche de Ctrl droite.
    // Relâchée, la touche Menu ouvre un menu dans le programme de devant : Windows doit donc être prévenu avant lui. SDRLink ne regarde que cette
    // touche (et le fait qu'une autre soit tapée pendant qu'elle est tenue) ; rien n'est gardé. Suivi arrêté quand les ordres parlés le sont.
    // Un appui bref est rendu au programme de devant : la touche garde son rôle habituel.
    public sealed class KeyHold : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct Key { public int Vk, Scan, Flags, Time; public IntPtr Extra; }
        [StructLayout(LayoutKind.Sequential)] struct Msg { public IntPtr H; public int M; public IntPtr W, L; public int T, X, Y; }
        delegate IntPtr Proc(int code, IntPtr w, ref Key k);
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, Proc p, IntPtr mod, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, ref Key k);
        [DllImport("user32.dll")] static extern int GetMessage(out Msg m, IntPtr h, uint a, uint b);
        [DllImport("user32.dll")] static extern bool PostThreadMessage(int thread, int m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, int flags, IntPtr extra);
        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint type);
        [DllImport("kernel32.dll")] static extern int GetCurrentThreadId();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);

        public const int Brief = 200;                              // ms : plus court, ce n'est pas un ordre
        static readonly IntPtr Mine = new IntPtr(0x53445231);      // marque de l'appui rendu par SDRLink
        static readonly int[] Mods = { 1, 2, 4, 0x10, 0x11, 0x12, 0x5B, 0x5C };      // souris, Maj, Ctrl, Alt, Windows
        public readonly int Vk; readonly bool keep; readonly Action pressed, mixed; readonly Action<int> released;
        readonly Proc proc; readonly Stopwatch clock = Stopwatch.StartNew(); Thread th; volatile int tid; bool down, skip; long at, last;
        public volatile string Error;

        // pressed : touche enfoncée, seule ; released : relâchée, après tant de ms ; mixed : une autre touche tapée en même temps. Appelés hors du fil de l'affichage, ils ne doivent rien faire attendre.
        public KeyHold(int vk, Action pressed, Action<int> released, Action mixed)
        {
            Vk = vk; keep = vk != 0xA3; this.pressed = pressed; this.released = released; this.mixed = mixed; proc = Hook;      // Ctrl droite reste toujours aux autres programmes : seule, elle n'y fait rien
        }
        public void Start() { th = new Thread(Loop); th.IsBackground = true; th.Name = "Touche des ordres"; th.Priority = ThreadPriority.Highest; th.Start(); }
        void Loop()
        {
            tid = GetCurrentThreadId(); IntPtr h = SetWindowsHookEx(13, proc, GetModuleHandle("user32.dll"), 0); if (h == IntPtr.Zero) { Error = "0x" + Marshal.GetLastWin32Error().ToString("X"); Log.Write("Ordres parlés : touche non suivie, erreur " + Error); return; }
            Msg m; while (GetMessage(out m, IntPtr.Zero, 0, 0) > 0) { } UnhookWindowsHookEx(h);
        }
        IntPtr Hook(int code, IntPtr w, ref Key k)
        {
            if (code == 0 && k.Extra != Mine && Seen(k.Vk, (k.Flags & 0x80) == 0, clock.ElapsedMilliseconds, Alone)) return new IntPtr(1);
            return CallNextHookEx(IntPtr.Zero, code, w, ref k);
        }
        bool Alone() { foreach (int i in Mods) if ((i != 0x11 || Vk != 0xA3) && GetAsyncKeyState(i) < 0) return false; return Vk != 0xA3 || GetAsyncKeyState(0xA2) >= 0; }

        // une touche du clavier a bougé ; vrai = elle n'est pas transmise au programme de devant (séparé de Windows pour les essais)
        public bool Seen(int vk, bool isDown, long now, Func<bool> alone)
        {
            if (vk != Vk) { if (isDown && down) mixed(); return false; }
            if (isDown)
            {
                if (skip) return false; if (down && now - last < 2000) { last = now; return keep; }      // répétition d'une touche tenue
                if (!alone()) { skip = true; return false; } down = true; at = last = now; pressed(); return keep;
            }
            if (skip) { skip = false; return false; } if (!down) return false;
            down = false; int held = (int)(now - at); released(held); if (keep && held < Brief) GiveBack(); return keep;
        }
        public Action Back;      // essais : à la place de l'appui rendu
        void GiveBack()
        {
            if (Back != null) { Back(); return; } int ext = Vk == 0x5D ? 1 : 0; byte vk = (byte)Vk, scan = (byte)MapVirtualKey((uint)Vk, 0);
            ThreadPool.QueueUserWorkItem(delegate { keybd_event(vk, scan, ext, Mine); keybd_event(vk, scan, ext | 2, Mine); });
        }
        public void Dispose() { if (tid != 0) PostThreadMessage(tid, 0x12, IntPtr.Zero, IntPtr.Zero); }
    }
}
