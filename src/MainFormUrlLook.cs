using System;
using System.Drawing;
using System.Windows.Forms;

namespace SDRLink
{
    // « WebSDR : » en tête de la ligne du WebSDR (1.91) : clic droit = caractères gras, couleur du texte, et couleurs
    // (fond, texte) de la liste déroulante placée à sa droite ; celle qui s'ouvre et les propositions les reprennent.
    public partial class MainForm
    {
        Label lblUrl;

        void BuildUrlLabel(FlowLayoutPanel row)
        {
            lblUrl = Lbl("WebSDR :", "WebSDR:");
            ContextMenuStrip m = new ContextMenuStrip();
            ToolStripMenuItem bold = new ToolStripMenuItem();
            m.Items.Add(bold);
            m.Opening += delegate { bold.Text = Lang.T("Caractères gras", "Bold text"); bold.Checked = settings.UrlBold; };
            bold.Click += delegate
            {
                settings.UrlBold = !settings.UrlBold;
                settings.Save();
                UrlLabelFont();
            };
            lblUrl.ContextMenuStrip = m;
            AddColorMenu(lblUrl, Slot("UrlLabel", () => Lang.T("Couleur de « WebSDR : »", "Colour of \"WebSDR:\"")),
                Slot("UrlBack", () => Lang.T("Couleur du fond de la liste", "List background colour")),
                Slot("UrlText", () => Lang.T("Couleur du texte de la liste", "List text colour")));
            row.Controls.Add(lblUrl);
        }

        // Police de la ligne (elle suit la taille du texte), en gras si c'est choisi.
        void UrlLabelFont()
        {
            if (lblUrl == null || lblUrl.Parent == null) return;
            Font f = lblUrl.Parent.Font;
            lblUrl.Font = settings.UrlBold ? new Font(f, f.Style | FontStyle.Bold) : f;
        }

        // Couleurs choisies, sinon celles du thème. Fond choisi seul : texte noir ou blanc, toujours lisible.
        void UpdateUrlLook()
        {
            if (lblUrl == null) return;
            int l = ColorOf("UrlLabel"), b = ColorOf("UrlBack"), t = ColorOf("UrlText");
            lblUrl.ForeColor = l < 0 ? Theme.Fore : Opaque(l);
            // Une liste « standard » ne colore pas son contour : style plat dès qu'un fond est choisi.
            FlatStyle style = Theme.Styled || b >= 0 ? FlatStyle.Flat : FlatStyle.Standard;
            if (cbUrl.FlatStyle != style) cbUrl.FlatStyle = style;
            cbUrl.BackColor = b < 0 ? Theme.InputBack : Opaque(b);
            cbUrl.ForeColor = t >= 0 ? Opaque(t) : b >= 0 ? Contrast(cbUrl.BackColor) : Theme.InputFore;
            UrlLabelFont();
        }
    }
}
