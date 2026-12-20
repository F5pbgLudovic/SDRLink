using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace SDRLink
{
    // 1.86 : interface « wfview Client » sans liaison : fenêtre d'aide non bloquante (comme l'aide OmniRig), précédée de la
    // raison trouvée par SDRLink : wfview lancé ou non sur ce PC, port qui refuse ou ne répond pas, wfview qui répond sans
    // fréquence (pas relié au poste ou au serveur wfview). Le diagnostic tourne hors de la fenêtre (délais réseau).
    public partial class MainForm
    {
        bool wfviewHelpShown;   // aide déjà montrée pour cette connexion
        Form wfviewHelp;

        static bool IsLocalHost(string h)
        {
            h = (h ?? "").Trim().ToLowerInvariant();
            return h == "127.0.0.1" || h == "localhost" || h == "::1" || h == "";
        }

        // Raisons trouvées, dans l'ordre où on les vérifie. ok : wfview donne une fréquence (la liaison marche maintenant).
        static List<string> WfviewDiagnose(string host, int port, out bool ok)
        {
            ok = false;
            List<string> r = new List<string>();
            if (IsLocalHost(host))
            {
                string name = Environment.GetEnvironmentVariable("SDRLINK_TEST_WFVIEW") ?? "wfview";
                Process[] ps = Process.GetProcessesByName(name);
                bool running = ps.Length > 0;
                foreach (Process p in ps) p.Dispose();
                if (!running) r.Add(Lang.T("wfview n'est pas lancé sur ce PC (aucun programme wfview.exe en cours).",
                                           "wfview is not running on this PC (no wfview.exe program running)."));
            }
            using (TcpClient c = new TcpClient())
            {
                try
                {
                    IAsyncResult ar = c.BeginConnect(host, port, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(2500))
                    {
                        r.Add(Lang.F("Aucune réponse de {0}:{1} en 2,5 s : adresse fausse, PC éteint, ou port bloqué par un pare-feu.",
                                     "No answer from {0}:{1} within 2.5 s: wrong address, computer switched off, or port blocked by a firewall.", host, port));
                        return r;
                    }
                    c.EndConnect(ar);
                }
                catch (SocketException ex)
                {
                    if (ex.SocketErrorCode == SocketError.ConnectionRefused)
                        r.Add(Lang.F("Le port {1} de {0} refuse la connexion : le serveur RigCtld de wfview n'est pas activé, ou il utilise un autre port.",
                                     "Port {1} of {0} refuses the connection: the wfview RigCtld server is not enabled, or it uses another port.", host, port));
                    else if (ex.SocketErrorCode == SocketError.HostNotFound || ex.SocketErrorCode == SocketError.NoData)
                        r.Add(Lang.F("Adresse inconnue : {0}.", "Unknown address: {0}.", host));
                    else
                        r.Add(Lang.F("Port {1} de {0} inaccessible ({2}).", "Port {1} of {0} not reachable ({2}).", host, port, ex.Message));
                    return r;
                }
                catch (Exception ex)
                {
                    r.Add(Lang.F("Port {1} de {0} inaccessible ({2}).", "Port {1} of {0} not reachable ({2}).", host, port, ex.Message));
                    return r;
                }
                // Port ouvert : wfview connaît-il la fréquence du poste ? (« f » : lecture seule, rien n'est envoyé au poste)
                string line = null;
                try
                {
                    NetworkStream s = c.GetStream();
                    s.ReadTimeout = 2500;
                    byte[] q = Encoding.ASCII.GetBytes("f\n");
                    s.Write(q, 0, q.Length);
                    line = new StreamReader(s, Encoding.ASCII).ReadLine();
                }
                catch (Exception) { }
                double hz;
                if (line != null && double.TryParse(line.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out hz) && hz > 0)
                {
                    ok = true;
                    r.Add(Lang.F("wfview répond maintenant avec la fréquence {0} kHz : la liaison fonctionne.", "wfview now answers with the frequency {0} kHz: the link works.",
                        (hz / 1000).ToString("0.###", CultureInfo.InvariantCulture)));
                }
                else
                    r.Add(Lang.F("Le port {1} de {0} est ouvert, mais wfview ne donne pas de fréquence ({2}) : il n'est pas relié au poste (poste ou serveur wfview éteint, liaison réseau coupée).",
                                 "Port {1} of {0} is open, but wfview gives no frequency ({2}): it is not linked to the rig (rig or wfview server switched off, network link down).",
                                 host, port, line == null ? Lang.T("aucune réponse", "no answer") : "« " + line.Trim() + " »"));
            }
            return r;
        }

        // offline : appelée au démarrage sans réponse, SDRLink est passé en déconnecté pour cette session.
        void ShowWfviewHelp(bool offline)
        {
            wfviewHelpShown = true;
            string host = settings.WfviewHost;
            int port = settings.WfviewPort;
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok;
                List<string> why;
                try { why = WfviewDiagnose(host, port, out ok); }
                catch (Exception ex) { why = new List<string> { ex.Message }; ok = false; }
                Log.Write("Aide wfview Client affichée ; diagnostic : " + string.Join(" | ", why.ToArray()));
                BeginInvokeSafe(delegate { BuildWfviewHelp(offline, host, port, why, ok); });
            });
        }

        void BuildWfviewHelp(bool offline, string host, int port, List<string> why, bool ok)
        {
            if (IsDisposed) return;
            if (wfviewHelp != null && !wfviewHelp.IsDisposed) { wfviewHelp.Close(); wfviewHelp = null; }
            Form f = new Form();
            f.Text = Lang.T("SDRLink : pas de liaison avec wfview Client", "SDRLink: no link with wfview Client");
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.MaximizeBox = f.MinimizeBox = false;
            f.Font = Font;
            f.Icon = Icon;
            const int W = 600;
            int y = 14;
            Func<string, bool, Label> add = delegate(string text, bool bold)
            {
                Label l = new Label { AutoSize = true, MaximumSize = new Size(W - 28, 0), Location = new Point(14, y), Text = text };
                if (bold) l.Font = new Font(f.Font, FontStyle.Bold);
                f.Controls.Add(l);
                y += l.PreferredSize.Height + 8;
                return l;
            };
            add(Lang.F("SDRLink n'arrive pas à dialoguer avec le poste par wfview ({0}:{1}).", "SDRLink cannot talk to the rig through wfview ({0}:{1}).", host, port), true);
            if (offline) add(Lang.T("SDRLink passe en « déconnecté » pour cette session (le WebSDR reste utilisable seul). Au prochain démarrage, la case « Connexion auto au démarrage » relancera la connexion.",
                "SDRLink switches to “disconnected” for this session (the WebSDR can still be used on its own). At the next start, the “Auto-connect at startup” box will try to connect again."), false);
            add(Lang.T("Raison trouvée :", "Reason found:"), true);
            foreach (string w in why)
            {
                Label l = add("• " + w, false);
                l.ForeColor = ok ? Theme.RigFreq : Theme.Dark ? Color.FromArgb(255, 120, 110) : Color.Firebrick;   // rouge lisible aussi sur fond sombre
                l.Tag = Theme.Custom;
            }
            y += 4;
            add(Lang.T("À vérifier dans wfview Client :", "Things to check in wfview Client:"), true);
            add(Lang.T("1. wfview est lancé sur ce PC et relié au poste (ou au serveur wfview qui est au poste) avant de cliquer sur « Connecter » : il doit afficher la fréquence du poste.",
                       "1. wfview is running on this PC and linked to the rig (or to the wfview server at the rig) before you click “Connect”: it must show the rig frequency."), false);
            add(Lang.T("2. Dans wfview : Settings > External Control, cochez « Enable RigCtld » ; le port (4533 par défaut) doit être le même que le Port de SDRLink ; laissez le port série virtuel sur « None ».",
                       "2. In wfview: Settings > External Control, tick “Enable RigCtld”; the port (4533 by default) must be the same as SDRLink's Port; leave the virtual serial port on “None”."), false);
            add(Lang.T("3. Dans SDRLink : Hôte 127.0.0.1 si wfview tourne sur ce PC ; sinon l'adresse du PC de wfview, dont le pare-feu doit laisser passer ce port.",
                       "3. In SDRLink: Host 127.0.0.1 if wfview runs on this PC; otherwise the address of the wfview computer, whose firewall must let this port through."), false);
            add(Lang.T("4. wfview en client : le serveur wfview et le poste doivent être allumés, et la liaison réseau établie. Si le serveur est éteint, wfview Client ne peut pas donner la fréquence du poste.",
                       "4. wfview as a client: the wfview server and the rig must be switched on, and the network link up. If the server is off, wfview Client cannot give the rig frequency."), false);
            if (offline) add(Lang.T("Ensuite, cliquez sur « Connecter ».", "Then click “Connect”."), false);
            else add(Lang.T("Ensuite, cliquez sur le bouton « Connexion... » pour arrêter, puis sur « Connecter ».",
                       "Then click the “Connecting...” button to stop, then click “Connect”."), false);
            y += 6;
            Button close = new Button { Text = Lang.T("Fermer", "Close"), DialogResult = DialogResult.Cancel };
            int cw = Math.Max(110, TextRenderer.MeasureText(close.Text, f.Font).Width + 30);
            close.SetBounds(W - 14 - cw, y, cw, 30);
            close.Click += delegate { f.Close(); };
            f.Controls.Add(close);
            f.CancelButton = f.AcceptButton = close;
            f.ClientSize = new Size(W, y + 44);
            Theme.Apply(f);
            f.FormClosed += delegate { if (wfviewHelp == f) wfviewHelp = null; };
            wfviewHelp = f;
            ShowFloating(f, null);
        }
    }
}
