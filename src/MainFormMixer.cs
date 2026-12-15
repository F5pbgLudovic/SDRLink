using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace SDRLink
{
    // 1.80 : un seul curseur « SDRLink » dans le mélangeur de volume de Windows.
    // Le son du WebSDR est joué par le service audio du moteur web (msedgewebview2, processus enfant de SDRLink) :
    // Windows l'affichait comme un logiciel à part, et le curseur « SDRLink » ne bougeait pas. Les sessions audio
    // de SDRLink et de tous ses processus enfants sont rangées dans un même groupe (même nom, même icône).
    //
    // Le rangement est fait par une aide sans fenêtre (SDRLink.exe --mixer) : fait depuis SDRLink lui-même, la session
    // de SDRLink reprenait un groupe au hasard au passage suivant (mesuré ; fait depuis un autre processus, il tient).
    //
    // Windows retient le volume par programme : celui du moteur web (msedgewebview2.exe) vaut pour TOUS les logiciels
    // qui l'utilisent (Teams...). SDRLink garde donc son propre niveau (réglages MixerVolume / MixerMute), l'aide le remet
    // aux sessions qu'elle range, et à la fermeture remet le moteur web à 100 % non coupé.
    partial class MainForm
    {
        // 1.80 : appelé quand SDRLink est relancé alors qu'il est déjà ouvert (le second lancement s'arrête).
        void BringToFront2()
        {
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Show();
            Activate();
            BringToFront();
            Log.Write("Second lancement de SDRLink : fenêtre déjà ouverte mise au premier plan");
        }

        // Sortie son muette gardée ouverte (jamais démarrée, aucun échantillon) sur la sortie par défaut : Windows n'affiche
        // dans le mélangeur que les logiciels qui ont une sortie ouverte ; le curseur SDRLink y est ainsi dès le lancement,
        // même sans son. Suit le changement de sortie par défaut (vérifiée toutes les 3 s).
        Thread mixerAnchor;
        volatile bool mixerAnchorStop;

        void StartMixerAnchor()
        {
            if (mixerAnchor != null) return;
            mixerAnchor = new Thread(delegate()
            {
                AudioRecorder.IAudioClient client = null;
                string current = null, lastError = null;
                while (!mixerAnchorStop)
                {
                    try
                    {
                        string id = AudioEndpoints.DefaultOutputId();
                        if (id != current)
                        {
                            if (client != null) { Marshal.ReleaseComObject(client); client = null; }
                            current = id;
                            if (id != null)
                            {
                                string name;
                                IntPtr p = AudioEndpoints.ActivateDevice(id, typeof(AudioRecorder.IAudioClient).GUID, out name);
                                AudioRecorder.IAudioClient c = (AudioRecorder.IAudioClient)Marshal.GetObjectForIUnknown(p);
                                Marshal.Release(p);
                                IntPtr wf;
                                Marshal.ThrowExceptionForHR(c.GetMixFormat(out wf));
                                try { Marshal.ThrowExceptionForHR(c.Initialize(0, 0, 1000000, 0, wf, IntPtr.Zero)); }   // partagé, 100 ms, jamais démarré
                                finally { Marshal.FreeCoTaskMem(wf); }
                                client = c;
                                Log.Write("Mélangeur de volume : curseur SDRLink présent sur « " + name + " »");
                            }
                        }
                        lastError = null;
                    }
                    catch (Exception ex)
                    {
                        current = null;   // nouvel essai au passage suivant
                        if (ex.Message != lastError) { lastError = ex.Message; Log.Write("Mélangeur de volume, sortie muette : " + ex.Message); }
                    }
                    for (int i = 0; i < 30 && !mixerAnchorStop; i++) Thread.Sleep(100);
                }
                if (client != null) Marshal.ReleaseComObject(client);
            });
            mixerAnchor.IsBackground = true;
            mixerAnchor.SetApartmentState(ApartmentState.MTA);
            mixerAnchor.Start();
        }

        Process mixerHelper;
        string mixerFinal;   // dernière ligne « niveau v m » de l'aide
        readonly ManualResetEvent mixerDone = new ManualResetEvent(false);

        // browserPid : processus du moteur web de SDRLink. Il n'est pas forcément un enfant de SDRLink : un SDRLink lancé
        // pendant qu'un autre tourne (même dossier du moteur web) réutilise le moteur web de l'autre (mesuré).
        void StartMixerGrouping(int browserPid)
        {
            if (mixerHelper != null)
            {
                try { mixerHelper.StandardInput.WriteLine("web " + browserPid); mixerHelper.StandardInput.Flush(); } catch { }
                return;
            }
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(Application.ExecutablePath, string.Format(CultureInfo.InvariantCulture,
                    "--mixer {0} {1} {2} {3} {4}", Process.GetCurrentProcess().Id, Guid.NewGuid(), settings.MixerVolume, settings.MixerMute ? 1 : 0, browserPid));
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardInput = true;
                psi.RedirectStandardOutput = true;
                Process p = new Process { StartInfo = psi };
                p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
                {
                    if (e.Data == null) { mixerDone.Set(); return; }
                    if (e.Data.StartsWith("niveau ")) { mixerFinal = e.Data; mixerDone.Set(); }
                    else Log.Write("Mélangeur de volume : " + e.Data);
                };
                p.Start();
                p.BeginOutputReadLine();
                mixerHelper = p;
            }
            catch (Exception ex) { Log.Write("Mélangeur de volume : aide non lancée (" + ex.Message + ")"); }
        }

        // Fermeture : l'aide remet le moteur web à 100 % non coupé et rend le niveau du curseur SDRLink, gardé dans les réglages.
        void StopMixerGrouping()
        {
            if (mixerAnchor != null) { mixerAnchorStop = true; mixerAnchor.Join(1000); mixerAnchor = null; }
            Process p = mixerHelper;
            if (p == null) return;
            mixerHelper = null;
            try
            {
                p.StandardInput.WriteLine("fin");
                p.StandardInput.Flush();
                if (mixerDone.WaitOne(3000) && mixerFinal != null)
                {
                    string[] v = mixerFinal.Split(' ');
                    int level;
                    if (v.Length == 3 && int.TryParse(v[1], out level))
                    {
                        settings.MixerVolume = Math.Max(0, Math.Min(100, level));
                        settings.MixerMute = v[2] == "1";
                        settings.Save();
                    }
                }
                if (!p.WaitForExit(1000)) p.Kill();
            }
            catch (Exception ex) { Log.Write("Mélangeur de volume, fermeture : " + ex.Message); }
        }
    }

    static class MixerHelper
    {
        // SDRLink.exe --mixer <pid de SDRLink> <groupe> <volume 0-100> <coupé 0/1> <pid du moteur web>
        // Toutes les 2 s : range les sessions de SDRLink, du moteur web et de leurs descendants ; garde le niveau du curseur.
        // Ligne « web <pid> » sur l'entrée : nouveau moteur web. Ligne « fin » : moteur web remis à 100 % non coupé,
        // « niveau v m » écrit, arrêt. Arrêt aussi quand SDRLink n'existe plus.
        public static int Run(string[] args)
        {
            int parent = int.Parse(args[1], CultureInfo.InvariantCulture);
            Guid group = new Guid(args[2]);
            int level = int.Parse(args[3], CultureInfo.InvariantCulture);
            bool mute = args[4] == "1";
            int browser = int.Parse(args[5], CultureInfo.InvariantCulture);
            string icon = Application.ExecutablePath + ",0";
            Process sdr;
            try { sdr = Process.GetProcessById(parent); } catch { return 1; }
            bool stop = false;
            Thread input = new Thread(delegate()
            {
                try
                {
                    while (true)
                    {
                        string l = Console.In.ReadLine();
                        if (l == null || l == "fin") break;
                        int b;
                        if (l.StartsWith("web ") && int.TryParse(l.Substring(4), out b)) browser = b;
                    }
                }
                catch { }
                stop = true;
            });
            input.IsBackground = true;
            input.Start();
            int result = 0;
            // Fil MTA : les objets audio de Windows y sont utilisables sans boucle de messages.
            Thread work = new Thread(delegate()
            {
                bool errorShown = false;
                while (!stop && !sdr.HasExited)
                {
                    try
                    {
                        HashSet<int> tree = ProcessTree(parent, browser);
                        Predicate<int> children = delegate(int pid) { return pid != parent && tree.Contains(pid); };
                        int n = AudioEndpoints.GroupSessions(tree.Contains, group, "SDRLink", icon, level / 100f, mute);
                        if (n > 0) Say(n + " session(s) audio rangée(s) sous « SDRLink », volume " + level + " %" + (mute ? ", coupé" : ""));
                        int v = AudioEndpoints.ProcessVolume(children, null);
                        if (v >= 0) { level = v; mute = AudioEndpoints.ProcessMute(children, null) == true; }
                    }
                    catch (Exception ex) { if (!errorShown) { errorShown = true; Say(ex.Message); } }
                    for (int i = 0; i < 20 && !stop && !sdr.HasExited; i++) Thread.Sleep(100);
                }
                try
                {
                    HashSet<int> tree = ProcessTree(parent, browser);
                    Predicate<int> children = delegate(int pid) { return pid != parent && tree.Contains(pid); };
                    int v = AudioEndpoints.ProcessVolume(children, null);
                    if (v >= 0) { level = v; mute = AudioEndpoints.ProcessMute(children, null) == true; }
                    AudioEndpoints.ProcessLevel(children, 1f);
                    AudioEndpoints.ProcessMute(children, false);
                }
                catch (Exception ex) { Say("fermeture : " + ex.Message); result = 1; }
                Say(string.Format(CultureInfo.InvariantCulture, "niveau {0} {1}", level, mute ? 1 : 0));
            });
            work.SetApartmentState(ApartmentState.MTA);
            work.Start();
            work.Join();
            return result;
        }

        static void Say(string s) { try { Console.Out.WriteLine(s); Console.Out.Flush(); } catch { } }

        // SDRLink, son moteur web et tous leurs descendants (dont le service audio du moteur web).
        static HashSet<int> ProcessTree(int root, int browser)
        {
            HashSet<int> tree = new HashSet<int> { root };
            if (browser > 0) tree.Add(browser);
            Dictionary<int, List<int>> children = new Dictionary<int, List<int>>();
            IntPtr snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
            if (snap == INVALID_HANDLE) return tree;
            try
            {
                PROCESSENTRY32 e = new PROCESSENTRY32();
                e.dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32));
                for (bool ok = Process32First(snap, ref e); ok; ok = Process32Next(snap, ref e))
                {
                    int parent = (int)e.th32ParentProcessID, pid = (int)e.th32ProcessID;
                    if (pid == parent) continue;
                    List<int> l;
                    if (!children.TryGetValue(parent, out l)) children[parent] = l = new List<int>();
                    l.Add(pid);
                }
            }
            finally { CloseHandle(snap); }
            Queue<int> todo = new Queue<int>(tree);
            while (todo.Count > 0)
            {
                List<int> l;
                if (!children.TryGetValue(todo.Dequeue(), out l)) continue;
                foreach (int c in l) if (tree.Add(c)) todo.Enqueue(c);
            }
            return tree;
        }

        const uint TH32CS_SNAPPROCESS = 2;
        static readonly IntPtr INVALID_HANDLE = new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct PROCESSENTRY32
        {
            public uint dwSize, cntUsage, th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public uint th32ModuleID, cntThreads, th32ParentProcessID;
            public int pcPriClassBase;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile;
        }

        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")] static extern bool Process32First(IntPtr snap, ref PROCESSENTRY32 e);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")] static extern bool Process32Next(IntPtr snap, ref PROCESSENTRY32 e);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    }
}
