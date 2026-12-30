using System;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace SDRLink
{
    static class Program
    {
        // Version affichée dans le titre ; à garder identique à AssemblyInfo.cs.
        public const string Version = "1.91";

        // Vrai quand cette version vient d'être installée par la mise à jour automatique.
        public static bool JustUpdated;

        // Lien de partage reçu au lancement, ouvert dès que la page est prête (null : aucun).
        public static string PendingShare;

        [STAThread]
        static int Main(string[] args)
        {
            // Relancé avec les droits d'administrateur pour renommer un périphérique audio (câble SDRLINK).
            if (args.Length == 3 && args[0] == "--name-endpoint") return AudioEndpoints.SetName(args[1], args[2]);
            // 1.80 : aide sans fenêtre qui range le son de SDRLink sous un seul curseur du mélangeur de volume.
            if (args.Length == 6 && args[0] == "--mixer") return MixerHelper.Run(args);
            // 1.90 : programme d'écoute des ordres parlés, sans fenêtre, lancé et arrêté par SDRLink.
            if (args.Length == 4 && args[0] == VoiceEar.Arg) { Lang.Code = args[3]; VoiceEar.Run(args[1], args[2]); return 0; }
            // Lancé par la mise à jour automatique : on attend que l'ancienne version ait fini de se fermer
            // (réglages enregistrés, ports et WebView2 libérés).
            JustUpdated = Updater.AfterUpdate(args);
            // Lien de partage (sdrlink://… ou page de partage) : donné au SDRLink déjà ouvert, sinon ouvert par celui-ci (1.46).
            foreach (string a in args)
            {
                if (ShareLink.Parse(a) == null) continue;
                if (ShareLink.SendToRunning(a)) return 0;
                PendingShare = a;
                break;
            }
            // 1.80 : un seul SDRLink par dossier de données (deux se disputeraient le poste, les ports et les réglages).
            // Déjà ouvert : sa fenêtre vient au premier plan et ce lancement s'arrête. Après une mise à jour automatique,
            // l'ancienne version est déjà attendue (AfterUpdate) ; on lui laisse encore 15 s pour libérer le verrou.
            // Les copies d'essai (autre SDRLINK_DATA) ont leur propre verrou.
            if (!TakeInstanceLock(JustUpdated ? 15000 : 0))
            {
                ShareLink.SendToRunning(ShareLink.ShowRequest);
                return 0;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // Langue lue dès le départ pour que les messages de vérification soient dans la bonne langue.
            try { Lang.Code = Settings.Load().Language; } catch { }
            if (!Prerequisites.CheckDotNet()) return 1;
            Prerequisites.InstallEmbeddedLibraries();
            Run();
            return 0;
        }

        static System.Threading.Mutex instanceLock;   // gardé jusqu'à la fin du processus

        static bool TakeInstanceLock(int waitMs)
        {
            try
            {
                instanceLock = new System.Threading.Mutex(false, @"Local\SDRLink.instance." + ShareLink.DataKey);
                try { return instanceLock.WaitOne(waitMs); }
                catch (System.Threading.AbandonedMutexException) { return true; }   // l'autre s'est arrêté brutalement : verrou repris
            }
            catch (Exception) { return true; }   // verrou impossible : on ne bloque pas le lancement
        }

        // Méthode séparée : les types WebView2 ne doivent être résolus qu'une fois les DLL intégrées disponibles.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Run()
        {
            if (!Prerequisites.CheckWebView2()) return;
            Log.Reset();
            StartLog.Header();   // 1.86 : ordinateur et heure de lancement
            // Erreur imprévue dans la fenêtre : notée en entier dans le journal et signalée dans la barre d'état,
            // au lieu de la boîte « Unhandled exception » de .NET.
            MainForm form = null;
            Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e)
            {
                Log.Write("Erreur inattendue : " + e.Exception);
                if (form != null) form.ShowError(e.Exception.Message);
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { Log.Write("Erreur fatale : " + e.ExceptionObject); };
            ShareLink.RegisterProtocol(Application.ExecutablePath);
            form = new MainForm();
            Application.Run(form);
        }
    }
}
