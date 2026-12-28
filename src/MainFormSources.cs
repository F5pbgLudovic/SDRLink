using System;
using System.Windows.Forms;

namespace SDRLink
{
    // Sources écoutées (1.90) : à l'arrêt, SDRLink retient quelles réceptions étaient coupées (Mute WebSDR, TX, ExpertSDR, HDSDR) et les remet
    // ainsi au démarrage. Première fois : seul le WebSDR s'entend. Le poste est remis à chaque connexion ; ExpertSDR, ColibrinanoLink et
    // HDSDR seulement s'ils tournent déjà au démarrage : lancés plus tard, ils ne sont pas coupés dans le dos de l'opérateur.
    public partial class MainForm
    {
        const int SourcesLate = 30000;
        readonly bool[] srcWait = new bool[SwapCount];      // état retenu pas encore remis
        int srcBorn;

        bool SourceKept(int i) { return (settings.MutedSources & (1 << i)) != 0; }

        void InitSources()
        {
            srcBorn = Environment.TickCount;
            for (int i = 1; i < SwapCount; i++) srcWait[i] = true;
            sdrMuted = SourceKept(0);
            Log.Write("Sources écoutées au démarrage : " + SourcesText());
            syncTimer.Tick += delegate { SourcesTick(); };
        }

        string SourcesText()
        {
            string s = "";
            for (int i = 0; i < SwapCount; i++) if (!SourceKept(i)) s += (s.Length > 0 ? ", " : "") + SwapNamesFr[i].Substring(5);
            return s.Length > 0 ? s : "aucune";
        }

        // Coupures passagères (émission, diversité, scan) : ce n'est pas le choix de l'opérateur.
        bool SourcesBusy { get { return closingApp || Transmitting || MutedForTx() || diversity != null || scanning || LangScan; } }

        void SourcesTick()
        {
            if (SourcesBusy) return;
            for (int i = 1; i < SwapCount; i++) RestoreSource(i);
            KeepSources();
        }

        void RestoreSource(int i)
        {
            if (!srcWait[i]) return;
            if (i > 1 && Since(srcBorn) > SourcesLate) { srcWait[i] = false; return; }
            if (!SwapAvailable(i) || SourcesBusy) return;
            srcWait[i] = false;
            SetSwapMute(i, SourceKept(i));
        }

        void KeepSources()
        {
            int m = settings.MutedSources;
            for (int i = 0; i < SwapCount; i++)
                if (!srcWait[i] && SwapAvailable(i)) m = SwapMuted(i) ? m | 1 << i : m & ~(1 << i);
            // Volume du poste à rendre si SDRLink s'arrête brutalement pendant que sa BF est à 0.
            int back = worker != null && rigAfSupported == 1 ? (rigMuted || monRigSilenced ? trkRigVolume.Value : 0) : settings.RigAfBack;
            if (m == settings.MutedSources && back == settings.RigAfBack) return;
            settings.MutedSources = m;
            settings.RigAfBack = back;
            settings.Save();
        }
    }
}
