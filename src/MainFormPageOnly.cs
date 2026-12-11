using System.Windows.Forms;

namespace SDRLink
{
    // ---------------------------------------------------------------- Page du WebSDR seule (1.77)
    // Option au clic droit sur un rond (partage, +, −) de la page, désactivée au départ : toutes les lignes de SDRLink
    // (connexion, paramètres, Hamlib, synchro, PTT / fréquences, WebSDR, son) et la barre d'état sont masquées ; il ne reste
    // que la page du WebSDR, qui prend toute la fenêtre. Les ronds restent sur la page : le même clic droit fait tout revenir.
    // Sans effet en affichage mini (pas de page) ; l'affichage ptt garde son propre fonctionnement.
    public partial class MainForm
    {
        bool PageOnlyShown { get { return settings.PageOnly && WantedView != 2; } }

        ToolStripMenuItem PageOnlyMenuItem()
        {
            ToolStripMenuItem it = new ToolStripMenuItem(Lang.T("Masquer tout SDRLink sauf la page du WebSDR", "Hide all of SDRLink except the WebSDR page"));
            it.Checked = settings.PageOnly;
            it.Click += delegate { SetPageOnly(!settings.PageOnly); };
            return it;
        }

        void SetPageOnly(bool on)
        {
            settings.PageOnly = on;
            settings.Save();
            Log.Write("Page du WebSDR seule : " + (on ? "oui" : "non"));
            ApplyPageOnly();
            if (!on) ShowStatus(Lang.T("Toutes les lignes de SDRLink sont revenues", "All SDRLink rows are back"));
        }

        void ApplyPageOnly()
        {
            if (mainTable == null) return;
            bool hide = PageOnlyShown, top = WantedView == 0;
            mainTable.SuspendLayout();
            rowConn.Visible = rowParams.Visible = top && !hide;
            rowHamlib.Visible = top && IfaceSel == 4 && !hide;
            rowSync.Visible = rowDisplay.Visible = rowUrl.Visible = !hide;
            mainTable.ResumeLayout(true);
            if (!pttView) strip.Visible = !hide;
            PlacePageButtons();
        }
    }
}
