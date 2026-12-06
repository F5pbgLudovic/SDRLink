using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace SDRLink
{
    // 1.61 : wfview (télécommande des postes Icom, et de quelques Kenwood et Yaesu, en USB ou par le réseau).
    // Fréquence, mode, PTT, préampli, puissance et VFO : par le serveur rigctld intégré à wfview (port 4533 par défaut),
    // avec les mêmes commandes que Hamlib. Mute et Volume du poste : par le mélangeur de volume de Windows sur wfview.exe,
    // car le gain AF du poste (« l AF ») ne change pas le son USB ou réseau que wfview envoie sur la carte son du PC.
    public class WfviewRig : IRig, IRigBandwidth
    {
        readonly HamlibRig rig;
        readonly string host;
        readonly int port;
        int lastPct = -1, wantPct = -1;

        public WfviewRig(string host, int port)
        {
            this.host = host;
            this.port = port;
            rig = new HamlibRig(host, port);
        }

        public void Open()
        {
            try { rig.Open(); }
            catch (Exception ex)
            {
                // Seul le message « Pas de rigctld sur… » (aucune réponse sur le port) est remplacé.
                if (ex.Message.IndexOf("rigctld", StringComparison.Ordinal) < 0) throw;
                throw new Exception(Lang.F("Pas de wfview sur {0}:{1} (dans wfview : Settings > External Control, cocher « Enable RigCtld », port {1}).",
                    "No wfview at {0}:{1} (in wfview: Settings > External Control, tick \"Enable RigCtld\", port {1}).", host, port));
            }
            Log.Write("wfview : liaison rigctld " + host + ":" + port + " ; Mute et Volume par le mélangeur de Windows (wfview.exe)");
        }

        public void Close() { rig.Close(); }
        public void Dispose() { rig.Dispose(); }
        public bool Read(out long freqHz, out string mode) { return rig.Read(out freqHz, out mode); }
        public int ReadTx() { return rig.ReadTx(); }
        public void SetPtt(bool tx) { rig.SetPtt(tx); }
        public void SetFreq(long freqHz) { rig.SetFreq(freqHz); }
        public void SetMode(string mode) { rig.SetMode(mode); }
        public void SetBandwidth(int hz, string mode) { rig.SetBandwidth(hz, mode); }
        public PreampSet Preamps { get { return rig.Preamps; } }
        public void SetPreamp(int code) { rig.SetPreamp(code); }
        public PowerRange Power { get { return rig.Power; } }
        public void SetPower(int watts) { rig.SetPower(watts); }
        public int Vfo { get { return rig.Vfo; } set { rig.Vfo = value; } }
        public bool CanVfoB { get { return rig.CanVfoB; } }

        // Processus wfview en cours (relevés à chaque lecture ou réglage du volume).
        readonly Dictionary<int, bool> pids = new Dictionary<int, bool>();
        static readonly string testName = Environment.GetEnvironmentVariable("SDRLINK_TEST_WFVIEW");

        bool FindWfview()
        {
            pids.Clear();
            foreach (Process p in Process.GetProcessesByName(testName ?? "wfview"))
            {
                pids[p.Id] = true;
                p.Dispose();
            }
            return pids.Count > 0;
        }

        bool IsWfview(int pid) { return pids.ContainsKey(pid); }

        // Volume de wfview dans le mélangeur (0 à 100 %). Tant que wfview n'a pas encore de session audio (son pas encore
        // démarré), on garde la dernière valeur voulue et on l'applique dès que la session apparaît.
        public int ReadAfGain()
        {
            if (!FindWfview()) { lastPct = -1; return -1; }
            int v = AudioEndpoints.ProcessVolume(IsWfview, wantPct >= 0 ? (int?)wantPct : null);
            if (v >= 0) { wantPct = -1; return lastPct = v; }
            return lastPct >= 0 ? lastPct : 100;
        }

        public void SetAfGain(int percent)
        {
            percent = Math.Max(0, Math.Min(100, percent));
            lastPct = percent;
            wantPct = FindWfview() && AudioEndpoints.ProcessVolume(IsWfview, percent) >= 0 ? -1 : percent;
        }
    }
}
