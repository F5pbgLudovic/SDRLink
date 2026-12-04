using System;
using System.Runtime.InteropServices;

namespace SDRLink
{
    // Look > « Empêcher l'écran de l'ordinateur de passer en veille » (1.66, décoché au départ).
    // Cochée : demande à Windows de garder l'écran allumé et l'ordinateur éveillé (SetThreadExecutionState, comme un
    // lecteur vidéo) et coupe l'écran de veille de Windows pour la session seulement (SystemParametersInfo sans écrire
    // dans le profil). Décochée ou SDRLink fermé : la demande est retirée et l'écran de veille revient comme avant la coche.
    public partial class MainForm
    {
        const uint ES_CONTINUOUS = 0x80000000, ES_SYSTEM_REQUIRED = 0x00000001, ES_DISPLAY_REQUIRED = 0x00000002;
        const uint SPI_GETSCREENSAVEACTIVE = 0x0010, SPI_SETSCREENSAVEACTIVE = 0x0011;

        [DllImport("kernel32.dll")]
        static extern uint SetThreadExecutionState(uint esFlags);
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
        static extern bool SpiGetBool(uint action, uint param, out bool value, uint winIni);
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
        static extern bool SpiSet(uint action, uint param, IntPtr value, uint winIni);

        bool awakeOn;            // demande en cours
        bool saverWasActive;     // écran de veille actif avant la coche (rendu tel quel au décochage)

        void SetKeepAwake(bool on)
        {
            settings.KeepAwake = on;
            settings.Save();
            Log.Write("Empêcher l'écran de passer en veille : " + (on ? "oui" : "non"));
            ApplyKeepAwake(on);
            ShowStatus(on
                ? Lang.T("L'écran de l'ordinateur ne passera plus en veille tant que SDRLink est ouvert", "The computer screen will not go to sleep while SDRLink is open")
                : Lang.T("Mise en veille de l'écran rendue à Windows, comme avant", "Screen sleep handed back to Windows, as before"));
        }

        // Appelée au démarrage (réglage enregistré), à la coche, au décochage et à la fermeture (false).
        void ApplyKeepAwake(bool on)
        {
            if (on == awakeOn) return;
            try
            {
                if (on)
                {
                    SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED | ES_DISPLAY_REQUIRED);
                    bool active;
                    saverWasActive = SpiGetBool(SPI_GETSCREENSAVEACTIVE, 0, out active, 0) && active;
                    if (saverWasActive) SpiSet(SPI_SETSCREENSAVEACTIVE, 0, IntPtr.Zero, 0);   // 0 : pas écrit dans le profil
                }
                else
                {
                    SetThreadExecutionState(ES_CONTINUOUS);
                    if (saverWasActive) SpiSet(SPI_SETSCREENSAVEACTIVE, 1, IntPtr.Zero, 0);
                    saverWasActive = false;
                }
                awakeOn = on;
                Log.Write("Veille de l'écran : " + (on ? "empêchée" : "rendue à Windows") + (on && saverWasActive ? " (écran de veille coupé pour la session)" : ""));
            }
            catch (Exception ex) { Log.Write("Veille de l'écran : " + ex.Message); }
        }
    }
}
