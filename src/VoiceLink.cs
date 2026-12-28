using System;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;

namespace SDRLink
{
    // Ordres parlés (1.90, repris de HamRadioLink) : le programme d'écoute (VoiceEar) vu de SDRLink. Le lance en priorité basse, lui écrit, lit ses réponses, l'arrête.
    // Deux tubes nommés au nom tiré au hasard, réservés à l'utilisateur de cette session. Le programme lancé n'hérite de rien : les ports réseau de SDRLink se libèrent bien quand SDRLink se ferme.
    public class EarLink
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Startup { public int Size; public string R1, Desktop, Title; public int X, Y, W, H, Cw, Ch, Fill, Flags; public short Show, R2; public IntPtr R3, In, Out, Err; }
        [StructLayout(LayoutKind.Sequential)] struct Info { public IntPtr Proc, Thread; public int Pid, Tid; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateProcessW(string app, StringBuilder cmd, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env, string dir, ref Startup s, out Info i);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr h, uint code);
        [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);

        readonly NamedPipeServerStream so, si; readonly IntPtr proc; readonly Action<string[]> got; readonly Action lost; volatile bool closed; public readonly int Pid;
        // code : langue des ordres (« fr », « en »…) ; got : une réponse, découpée en mots ; lost : le programme s'est arrêté tout seul. Tous deux appelés dans le fil de lecture.
        public EarLink(string exe, string code, Action<string[]> got, Action lost)
        {
            this.got = got; this.lost = lost; string name = "SDRLink-ecoute-" + Guid.NewGuid().ToString("N"); PipeSecurity ps = new PipeSecurity(); ps.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow));
            so = new NamedPipeServerStream(name + "-o", PipeDirection.Out, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 32768, ps); si = new NamedPipeServerStream(name + "-r", PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 32768, 0, ps);
            Startup s = new Startup(); s.Size = Marshal.SizeOf(typeof(Startup)); Info i;
            if (!CreateProcessW(exe, new StringBuilder("\"" + exe + "\" " + VoiceEar.Arg + " " + name + " " + code + " " + Lang.Code), IntPtr.Zero, IntPtr.Zero, false, 0x08000000 | 0x4000, IntPtr.Zero, Path.GetDirectoryName(exe), ref s, out i)) { int e = Marshal.GetLastWin32Error(); so.Dispose(); si.Dispose(); throw new IOException("lancement refusé par Windows (erreur " + e + ")"); }      // sans fenêtre, priorité basse
            CloseHandle(i.Thread); proc = i.Proc; Pid = i.Pid; Thread t = new Thread(Loop); t.IsBackground = true; t.Name = "Écoute"; t.Start();
        }
        void Loop()
        {
            try
            {
                IAsyncResult a = so.BeginWaitForConnection(null, null), b = si.BeginWaitForConnection(null, null); if (!a.AsyncWaitHandle.WaitOne(20000) || !b.AsyncWaitHandle.WaitOne(5000)) throw new TimeoutException(); so.EndWaitForConnection(a); si.EndWaitForConnection(b);
                using (StreamReader r = new StreamReader(si, new UTF8Encoding(false))) { string l; while ((l = r.ReadLine()) != null && !closed) got(l.Split('\t')); }
            }
            catch { }
            if (!closed) { Close(false); lost(); }
        }
        public void Send(params object[] a) { byte[] b = Encoding.UTF8.GetBytes(string.Join("\t", a) + "\n"); try { lock (so) so.Write(b, 0, b.Length); } catch { } }      // tube fermé : le fil de lecture le voit et prévient
        // now : le programme ne répond plus, il est arrêté tout de suite ; sinon il s'arrête de lui-même quand le tube se ferme
        public void Close(bool now)
        {
            lock (got) { if (closed) return; closed = true; } if (now) TerminateProcess(proc, 1); try { so.Dispose(); } catch { } try { si.Dispose(); } catch { }
            Thread t = new Thread((ThreadStart)delegate { if (WaitForSingleObject(proc, 6000) != 0) TerminateProcess(proc, 1); CloseHandle(proc); }); t.IsBackground = true; t.Start();
        }
    }
}
