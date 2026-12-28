using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace SDRLink
{
    // Lecteur d'écran en marche (NVDA, JAWS, Narrateur) : la voix de SDRLink est prioritaire, elle le fait taire quand elle parle (1.90).
    // JAWS a une commande pour cela. NVDA et le Narrateur se taisent quand on appuie sur Ctrl : SDRLink fait cet appui, qui n'a aucun autre effet.
    static class ScreenReader
    {
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(int what, int p, ref int v, int f);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
        static readonly string[] Names = { "nvda", "NVDA", "jfw", "JAWS", "narrator", "Narrator" };      // programme, nom montré
        static readonly bool copy = Environment.GetEnvironmentVariable("SDRLINK_DATA") != null;
        static readonly string test = copy ? Environment.GetEnvironmentVariable("SDRLINK_TEST_LECTEUR") : null;      // essai : fichier dont la présence tient lieu de NVDA
        static int at = unchecked(Environment.TickCount - 100000), busy;
        static volatile string name;
        public static string Name { get { return name; } }      // null : aucun

        // Appelée souvent : ne regarde que toutes les 3 s, à part. La liste des programmes n'est lue que si Windows signale un lecteur d'écran ou si sa fenêtre existe.
        public static void Poll()
        {
            if (unchecked(Environment.TickCount - at) < 3000 || Interlocked.CompareExchange(ref busy, 1, 0) != 0) return;
            at = Environment.TickCount;
            ThreadPool.QueueUserWorkItem(delegate { try { Look(); } catch (Exception ex) { Log.Write("Lecteur d'écran : " + ex.Message); } finally { busy = 0; } });
        }

        static void Look()
        {
            string n = null;
            if (test != null) n = System.IO.File.Exists(test) ? "NVDA" : null;
            else
            {
                int on = 0;
                SystemParametersInfo(0x46, 0, ref on, 0);      // SPI_GETSCREENREADER : peut rester levé après un arrêt brutal, d'où la vérification par le nom
                if (on != 0 || FindWindow("wxWindowClassNR", "NVDA") != IntPtr.Zero || FindWindow("JFWUI2", null) != IntPtr.Zero)
                    foreach (Process p in Process.GetProcesses())
                        using (p) for (int i = 0; i < Names.Length && n == null; i += 2) if (string.Equals(p.ProcessName, Names[i], StringComparison.OrdinalIgnoreCase)) n = Names[i + 1];
            }
            if (n == name) return;
            name = n;
            Log.Write(n != null ? "Voix : " + n + " est en marche, la voix de SDRLink l'interrompt" : "Voix : plus de lecteur d'écran");
        }

        // ---- le faire taire : au début de la phrase, puis deux fois encore quand SDRLink est devant, car le lecteur commence souvent un peu après
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        static readonly uint me = (uint)Process.GetCurrentProcess().Id;
        static int began, times = 9;
        static object jaws; static bool noJaws;

        public static void Start() { if (name == null) return; began = Environment.TickCount; times = 1; Quiet(); }
        public static void Again()      // appelée sans cesse pendant la phrase
        {
            if (times > 2 || name == null) return;
            if (unchecked(Environment.TickCount - began) < (times == 1 ? 120 : 320)) return;
            times++;
            uint pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid);
            if (pid == me) Quiet();
        }

        static void Quiet()
        {
            if (copy) { Log.Write("Voix : lecteur d'écran interrompu (essai)"); return; }      // copie d'essai : aucune touche
            if (name == "JAWS" && !noJaws)
                try
                {
                    if (jaws == null) { Type t = Type.GetTypeFromProgID("FreedomSci.JawsApi"); if (t != null) jaws = Activator.CreateInstance(t); }
                    if (jaws != null) { jaws.GetType().InvokeMember("StopSpeech", System.Reflection.BindingFlags.InvokeMethod, null, jaws, null); return; }
                    noJaws = true;
                }
                catch (Exception ex) { noJaws = true; Log.Write("Voix : commande de JAWS refusée, " + ex.Message); }
            foreach (int k in new int[] { 0x10, 0x11, 0x12, 0x5B, 0x5C, 1, 2 }) if (GetAsyncKeyState(k) < 0) return;      // Maj, Ctrl, Alt, Windows ou souris tenus : ne pas s'en mêler
            keybd_event(0x11, 0x1D, 0, UIntPtr.Zero);
            keybd_event(0x11, 0x1D, 2, UIntPtr.Zero);
        }
    }
}
