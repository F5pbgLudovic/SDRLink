using System;

namespace SDRLink
{
    // Touche MONI du poste (1.74) : interface facultative des postes / interfaces qui savent la lire et la commander.
    // Sert à l'option « Désactiver le Monitoring lorsque écoute le poste sur PC » (clic droit sur Mute TX) : sur le FT-2000 de
    // F5PBG, MONI allumé + BF à 0 = un relais du monitoring claque à chaque passage en émission.
    public interface IRigMoni
    {
        // 1 = MONI allumé, 0 = éteint, -1 = non lisible (poste ou interface).
        int ReadMoni();
        void SetMoni(bool on);
    }
}
