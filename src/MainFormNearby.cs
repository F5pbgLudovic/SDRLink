using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace SDRLink
{
    // ---------------------------------------------------------------- WebSDR qui ne répond plus (1.76)
    // La page ne s'ouvre pas (connexion refusée, délai dépassé, nom introuvable…) : SDRLink essaie en arrière-plan des
    // adresses voisines de la même machine (http ⇄ https, ports proches, ports habituels des WebSDR, sans port) et ne
    // retient qu'une page qui ressemble à un WebSDR. Trouvée : on propose de l'ouvrir et de corriger le favori (rien sans
    // accord). Rien trouvé : message clair. Une même adresse n'est recherchée qu'une fois toutes les 10 minutes.
    public partial class MainForm
    {
        readonly Dictionary<string, DateTime> nearbyTried = new Dictionary<string, DateTime>();
        bool nearbyRunning;

        static readonly int[] NearbyCommonPorts = { 8073, 8901, 8080, 8088, 8089, 8090, 8000, 8888 };
        static readonly string[] NearbyTitleMarkers = { "sdr", "openwebrx", "kiwi", "receiver", "récepteur" };
        static readonly string[] NearbyScriptMarkers = { "websdr", "kiwi", "openwebrx", "phantom", "spectrumwebsocket", "waterfall" };

        void OnNavCompletedNearby(CoreWebView2 core, CoreWebView2NavigationCompletedEventArgs e)
        {
            if (e.IsSuccess || nearbyRunning) return;
            switch (e.WebErrorStatus)
            {
                case CoreWebView2WebErrorStatus.CannotConnect:
                case CoreWebView2WebErrorStatus.ConnectionAborted:
                case CoreWebView2WebErrorStatus.ConnectionReset:
                case CoreWebView2WebErrorStatus.Disconnected:
                case CoreWebView2WebErrorStatus.Timeout:
                case CoreWebView2WebErrorStatus.ServerUnreachable:
                case CoreWebView2WebErrorStatus.HostNameNotResolved:
                    break;
                default: return;
            }
            Uri u;
            if (!Uri.TryCreate(core.Source ?? "", UriKind.Absolute, out u) || (u.Scheme != "http" && u.Scheme != "https")) return;
            string key = u.Scheme + "://" + u.Authority.ToLowerInvariant();
            DateTime last;
            if (nearbyTried.TryGetValue(key, out last) && DateTime.Now - last < TimeSpan.FromMinutes(10)) return;
            nearbyTried[key] = DateTime.Now;
            string name = NearbyName(u.AbsoluteUri);
            string why = NearbyWhy(e.WebErrorStatus);
            Log.Write("WebSDR sans réponse (" + e.WebErrorStatus + ") : " + u.AbsoluteUri + " ; recherche d'une adresse voisine");
            ShowStatus(Lang.F("« {0} » ne répond pas : recherche d'une adresse voisine…", "“{0}” is not answering: looking for a nearby address…", name));
            nearbyRunning = true;
            Thread t = new Thread(delegate()
            {
                string found = null;
                try { found = SearchNearby(u); }
                catch (Exception ex) { Log.Write("Recherche d'adresse voisine : " + ex.Message); }
                BeginInvokeSafe(delegate { nearbyRunning = false; NearbyDone(u, key, name, why, found); });
            });
            t.IsBackground = true;
            t.Start();
        }

        static string NearbyWhy(CoreWebView2WebErrorStatus st)
        {
            switch (st)
            {
                case CoreWebView2WebErrorStatus.Timeout: return Lang.T("délai dépassé", "timed out");
                case CoreWebView2WebErrorStatus.HostNameNotResolved: return Lang.T("adresse introuvable", "address not found");
                case CoreWebView2WebErrorStatus.ServerUnreachable:
                case CoreWebView2WebErrorStatus.Disconnected: return Lang.T("serveur injoignable", "server unreachable");
                default: return Lang.T("connexion refusée", "connection refused");
            }
        }

        // Nom du favori de cette adresse, sinon la machine.
        string NearbyName(string url)
        {
            Favorite f = settings.Favorites.Find(delegate(Favorite x) { return x.Matches(url); });
            return f != null ? f.Name : Favorite.HostOf(url);
        }

        // Adresse masquée (1.43) : seulement le protocole et le port, jamais la machine.
        string NearbyShow(string url)
        {
            Uri u;
            if (!settings.HideUrl) return url;
            return Uri.TryCreate(url, UriKind.Absolute, out u) ? u.Scheme + ", port " + u.Port : "***";
        }

        void NearbyDone(Uri u, string key, string name, string why, string found)
        {
            if (IsDisposed) return;
            // Autre page ouverte entre-temps : on ne dérange pas.
            Uri cur;
            CoreWebView2 core = web.CoreWebView2;
            if (core == null || !Uri.TryCreate(core.Source ?? "", UriKind.Absolute, out cur) || cur.Scheme + "://" + cur.Authority.ToLowerInvariant() != key)
            {
                Log.Write("Recherche d'adresse voisine : page changée, résultat ignoré (" + (found ?? "rien") + ")");
                return;
            }
            if (found == null)
            {
                Log.Write("Recherche d'adresse voisine : aucune pour " + u.AbsoluteUri);
                ShowStatus(Lang.F("« {0} » ne répond pas ({1}) : le WebSDR est arrêté ou a changé d'adresse (aucune adresse voisine ne répond)",
                    "“{0}” is not answering ({1}): the WebSDR is stopped or has moved (no nearby address answers)", name, why));
                return;
            }
            Log.Write("Recherche d'adresse voisine : WebSDR trouvé à " + found);
            List<Favorite> favs = settings.Favorites.FindAll(delegate(Favorite x) { return x.Matches(u.AbsoluteUri); });
            string text = Lang.F("« {0} » ne répond plus à son adresse ({1}), mais un WebSDR répond à une adresse voisine :\n\n{2}",
                "“{0}” no longer answers at its address ({1}), but a WebSDR answers at a nearby address:\n\n{2}",
                name, NearbyShow(u.AbsoluteUri), NearbyShow(found));
            text += "\n\n" + (favs.Count > 0 ? Lang.T("Ouvrir cette adresse et corriger le favori ?", "Open this address and correct the favourite?")
                                             : Lang.T("Ouvrir cette adresse ?", "Open this address?"));
            if (MessageBox.Show(this, text, "SDRLink", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                Log.Write("Recherche d'adresse voisine : refusée");
                return;
            }
            Uri nu = new Uri(found);
            foreach (Favorite f in favs)
            {
                Uri fu;
                if (!Uri.TryCreate(f.Url, UriKind.Absolute, out fu)) continue;
                UriBuilder b = new UriBuilder(fu) { Scheme = nu.Scheme, Host = nu.Host, Port = nu.IsDefaultPort ? -1 : nu.Port };
                Log.Write("Favori « " + f.Name + " » corrigé : " + f.Url + " → " + b.Uri.AbsoluteUri);
                f.Url = b.Uri.AbsoluteUri;
            }
            settings.LastUrl = found;   // relancé, SDRLink rouvre la bonne adresse
            if (favs.Count > 0)
            {
                settings.Save();
                RefillUrlCombo();
                ShowStatus(Lang.F("Favori « {0} » corrigé", "Favourite “{0}” corrected", name));
            }
            Navigate(found);
        }

        // Adresses voisines, de la plus probable à la moins probable ; chemin et paramètres de l'adresse d'origine gardés.
        static List<string> NearbyCandidates(Uri u)
        {
            List<string> list = new List<string>();
            Dictionary<string, bool> seen = new Dictionary<string, bool>();
            seen[u.Scheme + ":" + u.Port] = true;
            string other = u.Scheme == "http" ? "https" : "http";
            Action<string, int> add = delegate(string scheme, int port)
            {
                if (port <= 0 || port > 65535) return;
                if (seen.ContainsKey(scheme + ":" + port)) return;
                seen[scheme + ":" + port] = true;
                UriBuilder b = new UriBuilder(u) { Scheme = scheme, Port = port };
                if ((scheme == "http" && port == 80) || (scheme == "https" && port == 443)) b.Port = -1;
                list.Add(b.Uri.AbsoluteUri);
            };
            add(other, u.IsDefaultPort ? (other == "https" ? 443 : 80) : u.Port);
            for (int d = 1; d <= 5; d++) { add(u.Scheme, u.Port + d); add(u.Scheme, u.Port - d); }
            foreach (int p in NearbyCommonPorts) add(u.Scheme, p);
            add("http", 80);
            add("https", 443);
            return list;
        }

        // Toutes les adresses essayées en même temps (4 s chacune) ; la première de la liste qui ressemble à un WebSDR.
        static string SearchNearby(Uri u)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;   // TLS 1.2
            List<string> cands = NearbyCandidates(u);
            bool[] ok = new bool[cands.Count];
            List<Thread> threads = new List<Thread>();
            for (int i = 0; i < cands.Count; i++)
            {
                int k = i;
                Thread t = new Thread(delegate() { try { ok[k] = LooksLikeWebSdr(cands[k]); } catch { } });
                t.IsBackground = true;
                t.Start();
                threads.Add(t);
            }
            DateTime end = DateTime.Now.AddSeconds(8);
            foreach (Thread t in threads)
            {
                TimeSpan left = end - DateTime.Now;
                if (left > TimeSpan.Zero) t.Join(left);
            }
            for (int i = 0; i < cands.Count; i++) if (ok[i]) return cands[i];
            return null;
        }

        static bool LooksLikeWebSdr(string url)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Timeout = 4000;
            req.ReadWriteTimeout = 4000;
            req.AllowAutoRedirect = true;
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36 SDRLink";
            using (HttpWebResponse r = (HttpWebResponse)req.GetResponse())
            using (Stream s = r.GetResponseStream())
            {
                byte[] buf = new byte[256 * 1024];
                int n = 0, got;
                while (n < buf.Length && (got = s.Read(buf, n, buf.Length - n)) > 0) n += got;
                string html = Encoding.UTF8.GetString(buf, 0, n).ToLowerInvariant();
                // Seuls le titre et les scripts chargés comptent : une page qui parle d'OpenWebRX n'est pas un WebSDR.
                int t0 = html.IndexOf("<title"), t1 = t0 < 0 ? -1 : html.IndexOf("</title", t0);
                if (t1 > t0)
                {
                    string title = html.Substring(t0, t1 - t0);
                    foreach (string m in NearbyTitleMarkers) if (title.Contains(m)) return true;
                }
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(html, @"src\s*=\s*[""']([^""']+)"))
                    foreach (string k in NearbyScriptMarkers) if (m.Groups[1].Value.Contains(k)) return true;
            }
            return false;
        }

        void OpenPageInBrowser()
        {
            CoreWebView2 core = web.CoreWebView2;
            Uri u;
            if (core == null || !Uri.TryCreate(core.Source ?? "", UriKind.Absolute, out u) || (u.Scheme != "http" && u.Scheme != "https")) return;
            try { System.Diagnostics.Process.Start(u.AbsoluteUri); Log.Write("Page ouverte dans le navigateur"); }
            catch (Exception ex) { ShowStatus(ex.Message); }
        }
    }
}
