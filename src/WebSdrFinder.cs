using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace SDRLink
{
    // Un récepteur trouvé dans les annuaires publics.
    public class FoundSdr
    {
        public string Name, Location, Type, Url, Users, Country;
        public double Lat, Lon, DistanceKm;
    }

    // Lecture des annuaires publics : websdr.org, KiwiSDR (kiwisdr.com via rx.linkfanel.net) et ReceiverBook.
    public static class WebSdrFinder
    {
        // Centre de la France : point de départ des distances quand la position de la station est inconnue.
        public const double CenterLat = 46.6, CenterLon = 2.4;

        const string WebSdrOrgUrl = "http://websdr.ewi.utwente.nl/~~websdrlistk?v=1&fmt=2&chseq=0";
        const string KiwiUrl = "http://rx.linkfanel.net/kiwisdr_com.js";
        const string ReceiverBookUrl = "https://www.receiverbook.de/map";

        // Télécharge et fusionne les trois annuaires ; une source en panne n'empêche pas les autres.
        public static List<FoundSdr> LoadAll(List<string> report)
        {
            List<FoundSdr> all = new List<FoundSdr>();
            Dictionary<string, bool> seen = new Dictionary<string, bool>();
            Load("websdr.org", WebSdrOrgUrl, ParseWebSdrOrg, all, seen, report);
            Load("KiwiSDR", KiwiUrl, ParseKiwi, all, seen, report);
            Load("ReceiverBook", ReceiverBookUrl, ParseReceiverBook, all, seen, report);
            foreach (FoundSdr s in all)
            {
                s.DistanceKm = Distance(CenterLat, CenterLon, s.Lat, s.Lon);
                s.Country = GuessCountry(s.Name + " " + s.Location + " " + s.Url, s.Lat, s.Lon);
            }
            all.Sort(delegate(FoundSdr a, FoundSdr b) { return a.DistanceKm.CompareTo(b.DistanceKm); });
            return all;
        }

        // Nom donné au favori d'un récepteur trouvé : nom de l'annuaire (90 caractères au plus) et pays.
        public static string FavoriteName(FoundSdr s)
        {
            string name = s.Name.Length > 90 ? s.Name.Substring(0, 90).Trim() + "…" : s.Name;
            if (s.Country != "" && name.IndexOf(s.Country, StringComparison.OrdinalIgnoreCase) < 0) name += " (" + s.Country + ")";
            return name;
        }

        // Distances recalculées depuis la position de la station (recherche de WebSDR, depuis la 1.30).
        public static void SetDistances(List<FoundSdr> list, double lat, double lon)
        {
            foreach (FoundSdr s in list) s.DistanceKm = Distance(lat, lon, s.Lat, s.Lon);
        }

        static void Load(string source, string url, Func<string, List<FoundSdr>> parse,
            List<FoundSdr> all, Dictionary<string, bool> seen, List<string> report)
        {
            try
            {
                List<FoundSdr> found = parse(Download(url));
                int added = 0;
                foreach (FoundSdr s in found)
                {
                    string key = UrlKey(s.Url);
                    if (key == null || seen.ContainsKey(key)) continue;
                    seen[key] = true;
                    all.Add(s);
                    added++;
                }
                report.Add(source + " : " + added);
            }
            catch (Exception ex)
            {
                string msg = ex.GetBaseException().Message;
                if (msg.Length > 100) msg = msg.Substring(0, 100) + "…";
                report.Add(source + " : " + Lang.T("indisponible", "unavailable") + " (" + msg + ")");
                Log.Write("Recherche WebSDR, source " + source + " en erreur : " + msg);
            }
        }

        static string Download(string url)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;   // TLS 1.2
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "SDRLink/1.0 (F5PBG)";
            req.Timeout = 30000;
            req.ReadWriteTimeout = 30000;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            using (WebResponse resp = req.GetResponse())
            using (StreamReader r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                return r.ReadToEnd();
        }

        static object Json(string text)
        {
            JavaScriptSerializer js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;
            return js.DeserializeObject(text);
        }

        static string Str(IDictionary d, string key)
        {
            object v = d.Contains(key) ? d[key] : null;
            return v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture).Trim();
        }

        static double Num(object v)
        {
            if (v == null) return double.NaN;
            try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); } catch { return double.NaN; }
        }

        // websdr.org : tableau JSON [{url, desc, qth, lat, lon, users}, ...] précédé d'un préfixe.
        static List<FoundSdr> ParseWebSdrOrg(string text)
        {
            List<FoundSdr> list = new List<FoundSdr>();
            foreach (object o in (object[])Json(text.Substring(text.IndexOf('['))))
            {
                IDictionary d = (IDictionary)o;
                FoundSdr s = new FoundSdr { Type = "websdr.org", Url = Str(d, "url"), Name = Str(d, "desc"), Location = Str(d, "qth"),
                    Users = Str(d, "users"), Lat = Num(d["lat"]), Lon = Num(d["lon"]) };
                if (!double.IsNaN(s.Lat)) list.Add(s);
            }
            return list;
        }

        // KiwiSDR : "var kiwisdr_com = [ {...}, ... ];" avec gps "(lat, lon)".
        static List<FoundSdr> ParseKiwi(string text)
        {
            List<FoundSdr> list = new List<FoundSdr>();
            int a = text.IndexOf('['), b = text.LastIndexOf(']');
            // Fichier JavaScript : virgules finales autorisées ("},\n]") mais refusées par le lecteur JSON.
            string json = System.Text.RegularExpressions.Regex.Replace(text.Substring(a, b - a + 1), ",\\s*([\\]}])", "$1");
            foreach (object o in (object[])Json(json))
            {
                IDictionary d = (IDictionary)o;
                if (Str(d, "offline") == "yes") continue;
                string[] gps = Str(d, "gps").Trim('(', ')').Split(',');
                double lat, lon;
                if (gps.Length < 2 || !double.TryParse(gps[0], NumberStyles.Float, CultureInfo.InvariantCulture, out lat)
                    || !double.TryParse(gps[1], NumberStyles.Float, CultureInfo.InvariantCulture, out lon)) continue;
                string users = Str(d, "users"), max = Str(d, "users_max");
                list.Add(new FoundSdr { Type = "KiwiSDR", Url = Str(d, "url"), Name = Str(d, "name"), Location = Str(d, "loc"),
                    Users = users + (max != "" ? "/" + max : ""), Lat = lat, Lon = lon });
            }
            return list;
        }

        // ReceiverBook : "var receivers = [ {label, location:{coordinates:[lon,lat]}, receivers:[{label,url,type}]} ];"
        static List<FoundSdr> ParseReceiverBook(string html)
        {
            List<FoundSdr> list = new List<FoundSdr>();
            int i = html.IndexOf("var receivers = ", StringComparison.Ordinal);
            if (i < 0) throw new Exception(Lang.T("format inattendu", "unexpected format"));
            int start = html.IndexOf('[', i), end = html.IndexOf('\n', start);
            string json = html.Substring(start, (end < 0 ? html.Length : end) - start).Trim().TrimEnd(';');
            foreach (object o in (object[])Json(json))
            {
                IDictionary site = (IDictionary)o;
                IDictionary loc = site["location"] as IDictionary;
                object[] coords = loc != null ? loc["coordinates"] as object[] : null;
                if (coords == null || coords.Length < 2) continue;
                object[] rx = site["receivers"] as object[];
                if (rx == null) continue;
                foreach (object r in rx)
                {
                    IDictionary d = (IDictionary)r;
                    list.Add(new FoundSdr { Type = Str(d, "type"), Url = Str(d, "url"), Name = Str(d, "label"), Location = Str(site, "label"),
                        Users = "", Lat = Num(coords[1]), Lon = Num(coords[0]) });
                }
            }
            return list;
        }

        // Clé de comparaison d'adresses (doublons entre annuaires, favoris) : hôte + port + chemin.
        // Les relais xxx.proxy.kiwisdr.com répondent sur le port 80 comme sur 8073 : le port n'y compte pas.
        public static string UrlKey(string url)
        {
            Uri u;
            if (!Uri.TryCreate((url ?? "").Trim(), UriKind.Absolute, out u)) return null;
            string host = u.Host.ToLowerInvariant();
            string port = host.EndsWith(".proxy.kiwisdr.com") ? "" : ":" + u.Port;
            return (host + port + u.AbsolutePath.TrimEnd('/')).ToLowerInvariant();
        }

        public static double Distance(double lat1, double lon1, double lat2, double lon2)
        {
            double r = Math.PI / 180, dLat = (lat2 - lat1) * r, dLon = (lon2 - lon1) * r;
            double h = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) + Math.Cos(lat1 * r) * Math.Cos(lat2 * r) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            return 6371 * 2 * Math.Asin(Math.Min(1, Math.Sqrt(h)));
        }

        // Pays estimé d'après le texte (nom, lieu, adresse) ; "" si rien de reconnaissable.
        static readonly string[][] Countries =
        {
            new[] { "France", "france", "french", "francia", ".fr/", ".fr:", " fr ", "(fr)", ", fr" },
            new[] { "Belgique", "belgi", ".be/", ".be:", "(be)", ", be" },
            new[] { "Luxembourg", "luxemb" },
            new[] { "Suisse", "switzerland", "suisse", "schweiz", "svizzera", ".ch/", ".ch:", "(ch)", ", ch" },
            new[] { "Allemagne", "germany", "deutschland", "allemagne", ".de/", ".de:", "(de)", ", de" },
            new[] { "Italie", "italy", "italia", "italie", ".it/", ".it:", "(it)", ", it" },
            new[] { "Espagne", "spain", "españa", "espana", "espagne", ".es/", ".es:", "(es)", ", es" },
            new[] { "Andorre", "andorra" },
            new[] { "Monaco", "monaco" },
            new[] { "Royaume-Uni", "united kingdom", "england", "scotland", "wales", " uk", "(uk)", ".uk/", ".uk:", "britain" },
            new[] { "Pays-Bas", "netherlands", "nederland", "holland", ", nl", "(nl)", ".nl/", ".nl:" },
            new[] { "Autriche", "austria", "österreich", ".at/", ".at:" },
            new[] { "Portugal", "portugal", ".pt/", ".pt:" },
            new[] { "Irlande", "ireland", ".ie/", ".ie:" },
        };

        // Pays estimé : d'abord d'après le texte (nom du pays, indicatif français), sinon d'après la position
        // (contour simplifié de la France métropolitaine et de la Corse). Les autres pays restent "" si le texte ne les cite pas.
        static string GuessCountry(string text, double lat, double lon)
        {
            string t = " " + (text ?? "").ToLowerInvariant() + " ";
            foreach (string[] c in Countries)
                for (int i = 1; i < c.Length; i++)
                    if (t.Contains(c[i])) return Lang.English ? EnglishName(c[0]) : c[0];
            if (FrenchCallsign.IsMatch(text ?? "") || InFrance(lat, lon)) return Lang.English ? "France" : "France";
            return "";
        }

        // Indicatifs français : F1ABC, F4JOY, F5PBG, TK5XX (Corse)...
        static readonly System.Text.RegularExpressions.Regex FrenchCallsign =
            new System.Text.RegularExpressions.Regex("\\b(F[1-9]|TK[0-9])[A-Z]{1,3}\\b");

        // Contour simplifié de la France métropolitaine (longitude, latitude), sens des aiguilles d'une montre.
        static readonly double[,] FranceOutline =
        {
            { 2.55, 51.09 }, { 4.15, 49.98 }, { 4.85, 50.15 }, { 5.82, 49.50 }, { 6.36, 49.46 }, { 8.23, 48.96 },
            { 7.58, 47.58 }, { 6.95, 47.30 }, { 6.10, 46.40 }, { 6.80, 46.40 }, { 7.03, 45.92 }, { 6.63, 45.10 },
            { 7.00, 44.25 }, { 7.53, 43.78 }, { 6.20, 43.05 }, { 5.00, 43.30 }, { 4.00, 43.45 }, { 3.10, 42.95 },
            { 3.17, 42.43 }, { 1.70, 42.50 }, { 0.00, 42.70 }, { -1.78, 43.37 }, { -1.25, 44.50 }, { -1.20, 46.20 },
            { -2.30, 47.10 }, { -4.80, 48.40 }, { -3.00, 48.85 }, { -1.60, 48.65 }, { -1.95, 49.70 }, { -1.00, 49.40 },
            { 0.20, 49.50 }, { 1.40, 50.10 }, { 1.60, 50.95 },
        };

        static bool InFrance(double lat, double lon)
        {
            if (lat >= 41.3 && lat <= 43.05 && lon >= 8.5 && lon <= 9.6) return true;   // Corse
            bool inside = false;
            int n = FranceOutline.GetLength(0);
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                double xi = FranceOutline[i, 0], yi = FranceOutline[i, 1], xj = FranceOutline[j, 0], yj = FranceOutline[j, 1];
                if ((yi > lat) != (yj > lat) && lon < (xj - xi) * (lat - yi) / (yj - yi) + xi) inside = !inside;
            }
            return inside;
        }

        static string EnglishName(string fr)
        {
            switch (fr)
            {
                case "Belgique": return "Belgium";
                case "Suisse": return "Switzerland";
                case "Allemagne": return "Germany";
                case "Italie": return "Italy";
                case "Espagne": return "Spain";
                case "Andorre": return "Andorra";
                case "Royaume-Uni": return "United Kingdom";
                case "Pays-Bas": return "Netherlands";
                case "Autriche": return "Austria";
                case "Irlande": return "Ireland";
            }
            return fr;
        }
    }

    // Fenêtre de recherche : liste filtrable, cases à cocher, ajout aux favoris.
    public class WebSdrSearchDialog : Form
    {
        readonly List<Favorite> favs;
        readonly Action<string> listen;
        readonly ListView view = new ListView();
        readonly NumericUpDown numDist = new NumericUpDown();
        readonly TextBox txtFilter = new TextBox();
        readonly ComboBox cbType = new ComboBox();
        readonly Label lblStatus = new Label();
        List<FoundSdr> found = new List<FoundSdr>();
        readonly Dictionary<string, bool> checkedKeys = new Dictionary<string, bool>();
        int sortColumn = 4;
        bool sortDesc;

        public int Added;
        public int TargetList;      // liste proposée pour les récepteurs ajoutés (choix demandé à chaque ajout)
        readonly string[] listNames;

        // Position de la station (depuis la 1.30) : les distances partent de là. Case vide = position de l'ordinateur
        // (localisation de Windows) ; sinon locator ou coordonnées tapés ; à défaut, centre de la France.
        readonly TextBox txtPos = new TextBox();
        readonly Label lblPos = new Label();
        double refLat = WebSdrFinder.CenterLat, refLon = WebSdrFinder.CenterLon;
        double pcLat, pcLon;
        bool pcKnown, pcBusy, posSilent;

        // Locator ou coordonnées tapés (vide = position de l'ordinateur), à retenir dans les réglages.
        public string Position { get { return txtPos.Text.Trim(); } }

        public WebSdrSearchDialog(List<Favorite> favorites, string[] listNames, Action<string> listen)
            : this(favorites, listNames, listen, "") { }

        public WebSdrSearchDialog(List<Favorite> favorites, string[] listNames, Action<string> listen, string position)
        {
            favs = favorites;
            this.listNames = listNames;
            this.listen = listen;
            Text = Lang.T("Rechercher des WebSDR proches de votre position", "Find WebSDRs near your position");
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            Font = new Font("Segoe UI", 9f);
            ClientSize = new Size(1060, 620);
            MinimumSize = new Size(760, 400);

            FlowLayoutPanel top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(6, 6, 6, 2) };
            numDist.Minimum = 50; numDist.Maximum = 20000; numDist.Increment = 100; numDist.Value = 1000; numDist.Width = 70;
            txtFilter.Width = 160;
            cbType.DropDownStyle = ComboBoxStyle.DropDownList;
            cbType.Width = 120;
            cbType.Items.AddRange(new object[] { Lang.T("Tous", "All"), "websdr.org", "KiwiSDR", "OpenWebRX", "WebSDR" });
            cbType.SelectedIndex = 0;
            txtPos.Width = 120;
            txtPos.Text = position ?? "";
            ToolTip tip = new ToolTip();
            tip.SetToolTip(txtPos, Lang.T("Votre locator (JN18du) ou vos coordonnées (48.85, 2.35). Vide : position de l'ordinateur (localisation de Windows).",
                                          "Your locator (JN18du) or your coordinates (48.85, 2.35). Empty: the computer's position (Windows location)."));
            top.Controls.Add(L(Lang.T("Position (Grid locator) :", "Position (Grid locator):")));
            top.Controls.Add(txtPos);
            Button pc = B(Lang.T("Position de l'ordinateur", "Computer's position"), delegate
            {
                posSilent = true; txtPos.Text = ""; posSilent = false;
                UpdatePosition(true);
            });
            pc.Margin = new Padding(4, 1, 2, 0);
            top.Controls.Add(pc);
            lblPos.AutoSize = true;
            lblPos.Margin = new Padding(4, 6, 12, 0);
            top.Controls.Add(lblPos);
            txtPos.TextChanged += delegate { if (!posSilent) UpdatePosition(false); };
            top.SetFlowBreak(lblPos, true);
            top.Controls.Add(L(Lang.T("Distance max par rapport à la position actuelle (km) :", "Max distance from the current position (km):")));
            top.Controls.Add(numDist);
            top.Controls.Add(L(Lang.T("Filtre :", "Filter:")));
            top.Controls.Add(txtFilter);
            top.Controls.Add(L(Lang.T("Type :", "Type:")));
            top.Controls.Add(cbType);
            numDist.ValueChanged += delegate { Fill(); };
            txtFilter.TextChanged += delegate { Fill(); };
            cbType.SelectedIndexChanged += delegate { Fill(); };

            view.Dock = DockStyle.Fill;
            view.View = View.Details;
            view.CheckBoxes = true;
            view.FullRowSelect = true;
            view.HideSelection = false;
            view.Columns.Add(Lang.T("Nom", "Name"), 330);
            view.Columns.Add(Lang.T("Lieu", "Location"), 190);
            view.Columns.Add(Lang.T("Pays", "Country"), 95);
            view.Columns.Add("Type", 85);
            view.Columns.Add("km", 55, HorizontalAlignment.Right);
            view.Columns.Add(Lang.T("Util.", "Users"), 55, HorizontalAlignment.Right);
            view.Columns.Add(Lang.T("Adresse", "Address"), 230);
            view.ColumnClick += delegate(object s, ColumnClickEventArgs e)
            {
                sortDesc = e.Column == sortColumn && !sortDesc;
                sortColumn = e.Column;
                Fill();
            };
            view.ItemChecked += delegate(object s, ItemCheckedEventArgs e)
            {
                string key = WebSdrFinder.UrlKey(((FoundSdr)e.Item.Tag).Url);
                if (e.Item.Checked) checkedKeys[key] = true; else checkedKeys.Remove(key);
                UpdateStatus();
            };
            view.DoubleClick += delegate { Listen(); };

            FlowLayoutPanel bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(6, 4, 6, 6) };
            bottom.Controls.Add(B(Lang.T("Écouter la sélection", "Listen to selection"), delegate { Listen(); }));
            bottom.Controls.Add(B(Lang.T("Tout cocher", "Check all"), delegate { SetAll(true); }));
            bottom.Controls.Add(B(Lang.T("Tout décocher", "Uncheck all"), delegate { SetAll(false); }));
            Button add = B(Lang.T("Ajouter les cochés aux favoris", "Add checked to favorites"), delegate { AddChecked(); });
            add.Font = new Font(Font, FontStyle.Bold);
            bottom.Controls.Add(add);
            bottom.Controls.Add(B(Lang.T("Actualiser", "Refresh"), delegate { StartLoading(); }));
            bottom.Controls.Add(B(Lang.T("Fermer", "Close"), delegate { Close(); }));
            lblStatus.AutoSize = true;
            lblStatus.Margin = new Padding(12, 8, 0, 0);
            bottom.Controls.Add(lblStatus);

            Controls.Add(view);
            Controls.Add(top);
            Controls.Add(bottom);
            Theme.Apply(this);
            Shown += delegate { UpdatePosition(false); StartLoading(); };
        }

        // Position de départ des distances : tapée (locator ou coordonnées), sinon celle de l'ordinateur (demandée à
        // Windows en arrière-plan, gardée pendant la fenêtre ; askComputer = la redemander), sinon centre de la France.
        void UpdatePosition(bool askComputer)
        {
            string t = txtPos.Text.Trim();
            double lat, lon;
            if (t != "")
            {
                if (GeoPosition.Parse(t, out lat, out lon))
                    SetReference(lat, lon, Lang.F("position tapée : {0}", "typed position: {0}", GeoPosition.ToLocator(lat, lon)), false);
                else
                {
                    lblPos.Text = Lang.T("position non reconnue : tapez un locator (JN18du) ou « latitude, longitude »",
                                         "position not recognised: type a locator (JN18du) or \"latitude, longitude\"");
                    lblPos.ForeColor = Theme.TxFreq;
                }
                return;
            }
            if (pcKnown && !askComputer)
            {
                SetReference(pcLat, pcLon, Lang.F("ordinateur : {0}", "computer: {0}", GeoPosition.ToLocator(pcLat, pcLon)), false);
                return;
            }
            if (pcBusy) return;
            pcBusy = true;
            lblPos.Text = Lang.T("recherche de la position de l'ordinateur…", "looking for the computer's position…");
            lblPos.ForeColor = Theme.Fore;
            Thread th = new Thread(delegate()
            {
                double a, b;
                bool ok = GeoPosition.FromWindows(10000, out a, out b);
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        pcBusy = false;
                        if (ok) { pcKnown = true; pcLat = a; pcLon = b; }
                        Log.Write(ok ? "Recherche WebSDR : position de l'ordinateur " + GeoPosition.ToLocator(a, b)
                                     : "Recherche WebSDR : position de l'ordinateur inconnue, centre de la France");
                        if (txtPos.Text.Trim() != "") return;     // une position a été tapée entre-temps
                        if (ok) SetReference(a, b, Lang.F("ordinateur : {0}", "computer: {0}", GeoPosition.ToLocator(a, b)), false);
                        else SetReference(WebSdrFinder.CenterLat, WebSdrFinder.CenterLon,
                            Lang.T("position de l'ordinateur inconnue (localisation de Windows désactivée ?) : centre de la France",
                                   "computer's position unknown (Windows location turned off?): centre of France"), true);
                    });
                }
                catch (InvalidOperationException) { }   // fenêtre fermée pendant la recherche
            });
            th.IsBackground = true;
            th.Start();
        }

        void SetReference(double lat, double lon, string label, bool warn)
        {
            refLat = lat;
            refLon = lon;
            lblPos.Text = label;
            lblPos.ForeColor = warn ? Theme.TxFreq : Theme.Fore;
            WebSdrFinder.SetDistances(found, refLat, refLon);
            Fill();
        }

        static Label L(string text)
        {
            return new Label { Text = text, AutoSize = true, Margin = new Padding(8, 6, 2, 0) };
        }

        static Button B(string text, EventHandler click)
        {
            Button b = new Button { Text = text, AutoSize = true, MinimumSize = new Size(80, 28) };
            b.Click += click;
            return b;
        }

        // Téléchargement en arrière-plan pour ne pas figer la fenêtre.
        void StartLoading()
        {
            lblStatus.Text = Lang.T("Recherche dans les annuaires (websdr.org, KiwiSDR, ReceiverBook)…", "Searching directories (websdr.org, KiwiSDR, ReceiverBook)…");
            view.Items.Clear();
            Cursor = Cursors.AppStarting;
            Thread t = new Thread(delegate()
            {
                List<string> report = new List<string>();
                List<FoundSdr> list = WebSdrFinder.LoadAll(report);
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        Cursor = Cursors.Default;
                        found = list;
                        WebSdrFinder.SetDistances(found, refLat, refLon);
                        sourcesReport = string.Join(", ", report.ToArray());
                        Log.Write("Recherche WebSDR : " + sourcesReport);
                        Fill();
                    });
                }
                catch (InvalidOperationException) { }   // fenêtre fermée pendant le chargement
            });
            t.IsBackground = true;
            t.Start();
        }

        string sourcesReport = "";

        bool IsFavorite(FoundSdr s)
        {
            return favs.Exists(delegate(Favorite f) { return f.Matches(s.Url); });
        }

        // Applique les filtres et le tri, sans perdre les cases déjà cochées.
        int hiddenFavs;   // récepteurs masqués parce qu'ils sont déjà en favoris (dans la distance et les filtres)

        void Fill()
        {
            int hidden = 0;
            string filter = txtFilter.Text.Trim().ToLowerInvariant();
            string type = cbType.SelectedIndex > 0 ? (string)cbType.SelectedItem : null;
            List<FoundSdr> shown = found.FindAll(delegate(FoundSdr s)
            {
                if (s.DistanceKm > (double)numDist.Value) return false;
                if (type != null && !string.Equals(s.Type, type, StringComparison.OrdinalIgnoreCase)) return false;
                if (filter != "" && !(s.Name + " " + s.Location + " " + s.Country + " " + s.Url).ToLowerInvariant().Contains(filter)) return false;
                if (IsFavorite(s)) { hidden++; return false; }   // déjà dans une liste de favoris : jamais proposé
                return true;
            });
            shown.Sort(delegate(FoundSdr a, FoundSdr b)
            {
                int c;
                switch (sortColumn)
                {
                    case 4: c = a.DistanceKm.CompareTo(b.DistanceKm); break;
                    case 5: c = UserCount(a).CompareTo(UserCount(b)); break;
                    default: c = string.Compare(Column(a, sortColumn), Column(b, sortColumn), StringComparison.OrdinalIgnoreCase); break;
                }
                return sortDesc ? -c : c;
            });

            view.BeginUpdate();
            view.Items.Clear();
            foreach (FoundSdr s in shown)
            {
                ListViewItem it = new ListViewItem(new[] { s.Name, s.Location, s.Country, s.Type,
                    Math.Round(s.DistanceKm).ToString(CultureInfo.InvariantCulture), s.Users, s.Url });
                it.Tag = s;
                it.Checked = checkedKeys.ContainsKey(WebSdrFinder.UrlKey(s.Url));
                view.Items.Add(it);
            }
            view.EndUpdate();
            hiddenFavs = hidden;
            UpdateStatus();
        }

        static string Column(FoundSdr s, int col)
        {
            switch (col)
            {
                case 0: return s.Name;
                case 1: return s.Location;
                case 2: return s.Country;
                case 3: return s.Type;
                default: return s.Url;
            }
        }

        static int UserCount(FoundSdr s)
        {
            int n;
            return int.TryParse((s.Users ?? "").Split('/')[0], out n) ? n : -1;
        }

        void UpdateStatus()
        {
            if (found.Count == 0 && sourcesReport == "") return;
            lblStatus.Text = Lang.F("{0} récepteur(s) affiché(s), {1} coché(s), {2} déjà en favoris masqué(s)   —   sources : ",
                                    "{0} receiver(s) shown, {1} checked, {2} already in favorites hidden   —   sources: ", view.Items.Count, checkedKeys.Count, hiddenFavs) + sourcesReport;
        }

        void SetAll(bool on)
        {
            view.BeginUpdate();
            foreach (ListViewItem it in view.Items) it.Checked = on;
            view.EndUpdate();
        }

        void Listen()
        {
            if (view.SelectedItems.Count == 0)
            {
                MessageBox.Show(this, Lang.T("Sélectionnez d'abord un récepteur dans la liste.", "Please select a receiver in the list first."), "SDRLink");
                return;
            }
            listen(((FoundSdr)view.SelectedItems[0].Tag).Url);
        }

        void AddChecked()
        {
            if (checkedKeys.Count == 0)
            {
                MessageBox.Show(this, Lang.T("Cochez d'abord les récepteurs à ajouter.", "Please check the receivers to add first."), "SDRLink");
                return;
            }
            int list = FavoriteEditDialog.AskList(this, Lang.T("Ajouter aux favoris", "Add to favorites"), listNames, TargetList);
            if (list < 0) return;
            TargetList = list;
            int n = 0;
            foreach (FoundSdr s in found)
            {
                // Déjà présent dans la liste choisie : pas ajouté une seconde fois.
                if (!checkedKeys.ContainsKey(WebSdrFinder.UrlKey(s.Url))
                    || favs.Exists(delegate(Favorite f) { return f.List == list && f.Matches(s.Url); })) continue;
                favs.Add(new Favorite(WebSdrFinder.FavoriteName(s), s.Url) { List = list });
                n++;
            }
            Added += n;
            checkedKeys.Clear();
            Fill();
            MessageBox.Show(this, Lang.F("{0} favori(s) ajouté(s) à « {1} ». Vous pouvez les renommer dans « Gérer les favoris… ».",
                                         "{0} favorite(s) added to \"{1}\". You can rename them in \"Manage favorites…\".", n, FavoritesDialog.ListLabel(listNames, list)), "SDRLink");
        }
    }
    // Premier démarrage (1.73), position de l'ordinateur inconnue : locator ou coordonnées demandés, ou (1.83) pays choisi
    // dans la liste (présélectionné d'après la région de Windows). Pas de bouton Annuler ni de croix : on ne peut que donner
    // une position reconnue (ou quitter SDRLink, qui redemandera).
    public class FirstRunPositionDialog : Form
    {
        readonly TextBox txt = new TextBox();
        readonly ComboBox cbCountry = new ComboBox();
        readonly Label lblCheck = new Label();
        readonly Button ok = new Button();
        bool accepted;
        string result = "";

        // Pays : code ISO, nom français, nom anglais, latitude, longitude (centre habité approximatif).
        static readonly object[][] CountryTable =
        {
            new object[] { "FR", "France", "France", 46.6, 2.4 },
            new object[] { "BE", "Belgique", "Belgium", 50.6, 4.6 },
            new object[] { "CH", "Suisse", "Switzerland", 46.9, 7.9 },
            new object[] { "LU", "Luxembourg", "Luxembourg", 49.7, 6.1 },
            new object[] { "MC", "Monaco", "Monaco", 43.7, 7.4 },
            new object[] { "AD", "Andorre", "Andorra", 42.5, 1.5 },
            new object[] { "DE", "Allemagne", "Germany", 51.0, 10.0 },
            new object[] { "AT", "Autriche", "Austria", 47.6, 14.1 },
            new object[] { "IT", "Italie", "Italy", 42.8, 12.5 },
            new object[] { "ES", "Espagne", "Spain", 40.2, -3.7 },
            new object[] { "PT", "Portugal", "Portugal", 39.6, -8.2 },
            new object[] { "GB", "Royaume-Uni", "United Kingdom", 52.8, -1.6 },
            new object[] { "IE", "Irlande", "Ireland", 53.2, -7.7 },
            new object[] { "NL", "Pays-Bas", "Netherlands", 52.2, 5.3 },
            new object[] { "DK", "Danemark", "Denmark", 55.9, 10.0 },
            new object[] { "NO", "Norvège", "Norway", 60.5, 9.0 },
            new object[] { "SE", "Suède", "Sweden", 59.5, 16.0 },
            new object[] { "FI", "Finlande", "Finland", 61.9, 25.0 },
            new object[] { "IS", "Islande", "Iceland", 64.5, -21.0 },
            new object[] { "EE", "Estonie", "Estonia", 58.7, 25.0 },
            new object[] { "LV", "Lettonie", "Latvia", 56.9, 24.6 },
            new object[] { "LT", "Lituanie", "Lithuania", 55.3, 23.9 },
            new object[] { "PL", "Pologne", "Poland", 52.1, 19.4 },
            new object[] { "CZ", "Tchéquie", "Czechia", 49.8, 15.5 },
            new object[] { "SK", "Slovaquie", "Slovakia", 48.7, 19.7 },
            new object[] { "HU", "Hongrie", "Hungary", 47.2, 19.4 },
            new object[] { "SI", "Slovénie", "Slovenia", 46.1, 14.8 },
            new object[] { "HR", "Croatie", "Croatia", 45.3, 15.9 },
            new object[] { "BA", "Bosnie-Herzégovine", "Bosnia and Herzegovina", 44.0, 17.8 },
            new object[] { "RS", "Serbie", "Serbia", 44.0, 20.9 },
            new object[] { "ME", "Monténégro", "Montenegro", 42.7, 19.4 },
            new object[] { "MK", "Macédoine du Nord", "North Macedonia", 41.6, 21.7 },
            new object[] { "AL", "Albanie", "Albania", 41.2, 20.0 },
            new object[] { "GR", "Grèce", "Greece", 39.0, 22.9 },
            new object[] { "BG", "Bulgarie", "Bulgaria", 42.7, 25.3 },
            new object[] { "RO", "Roumanie", "Romania", 45.9, 24.9 },
            new object[] { "MD", "Moldavie", "Moldova", 47.2, 28.5 },
            new object[] { "UA", "Ukraine", "Ukraine", 49.0, 31.3 },
            new object[] { "BY", "Biélorussie", "Belarus", 53.7, 27.9 },
            new object[] { "RU", "Russie", "Russia", 55.8, 37.6 },
            new object[] { "TR", "Turquie", "Turkey", 39.0, 32.0 },
            new object[] { "CY", "Chypre", "Cyprus", 35.1, 33.4 },
            new object[] { "MT", "Malte", "Malta", 35.9, 14.4 },
            new object[] { "IL", "Israël", "Israel", 31.8, 35.0 },
            new object[] { "MA", "Maroc", "Morocco", 32.0, -6.8 },
            new object[] { "DZ", "Algérie", "Algeria", 35.5, 3.0 },
            new object[] { "TN", "Tunisie", "Tunisia", 35.5, 9.9 },
            new object[] { "EG", "Égypte", "Egypt", 30.0, 31.2 },
            new object[] { "SN", "Sénégal", "Senegal", 14.5, -14.5 },
            new object[] { "CI", "Côte d'Ivoire", "Ivory Coast", 7.5, -5.5 },
            new object[] { "ZA", "Afrique du Sud", "South Africa", -28.5, 25.0 },
            new object[] { "RE", "La Réunion", "Réunion", -21.1, 55.5 },
            new object[] { "CA", "Canada", "Canada", 45.5, -75.0 },
            new object[] { "US", "États-Unis", "United States", 39.8, -95.0 },
            new object[] { "MX", "Mexique", "Mexico", 21.0, -100.0 },
            new object[] { "BR", "Brésil", "Brazil", -20.0, -46.0 },
            new object[] { "AR", "Argentine", "Argentina", -34.6, -60.0 },
            new object[] { "CL", "Chili", "Chile", -33.5, -70.7 },
            new object[] { "GP", "Guadeloupe", "Guadeloupe", 16.2, -61.5 },
            new object[] { "MQ", "Martinique", "Martinique", 14.6, -61.0 },
            new object[] { "GF", "Guyane", "French Guiana", 4.9, -52.3 },
            new object[] { "PF", "Polynésie française", "French Polynesia", -17.6, -149.5 },
            new object[] { "NC", "Nouvelle-Calédonie", "New Caledonia", -22.3, 166.5 },
            new object[] { "IN", "Inde", "India", 22.0, 79.0 },
            new object[] { "CN", "Chine", "China", 32.0, 112.0 },
            new object[] { "JP", "Japon", "Japan", 36.0, 138.5 },
            new object[] { "KR", "Corée du Sud", "South Korea", 36.5, 127.8 },
            new object[] { "TH", "Thaïlande", "Thailand", 15.0, 101.0 },
            new object[] { "AU", "Australie", "Australia", -33.0, 148.0 },
            new object[] { "NZ", "Nouvelle-Zélande", "New Zealand", -40.0, 175.0 },
        };

        sealed class CountryItem
        {
            public string Code, Name; public double Lat, Lon;
            public override string ToString() { return Name; }
        }

        // Langue de SDRLink d'après le pays (1.83) ; pays sans langue traduite : anglais.
        public static string LanguageOf(string country)
        {
            switch ((country ?? "").ToUpperInvariant())
            {
                case "FR": case "BE": case "CH": case "LU": case "MC": case "AD": case "MA": case "DZ": case "TN": case "SN": case "CI":
                case "RE": case "GP": case "MQ": case "GF": case "PF": case "NC": return "fr";
                case "DE": case "AT": return "de";
                case "ES": case "MX": case "AR": case "CL": return "es";
                case "IT": return "it";
                case "NL": return "nl";
                case "PT": case "BR": return "pt";
                case "PL": return "pl";
                case "CZ": return "cs";
                case "SK": return "sk";
                case "SI": return "sl";
                case "HR": case "BA": return "hr";
                case "HU": return "hu";
                case "RO": case "MD": return "ro";
                case "BG": return "bg";
                case "GR": case "CY": return "el";
                case "SE": return "sv";
                case "DK": return "da";
                case "NO": return "nb";
                case "FI": return "fi";
                case "EE": return "et";
                case "LV": return "lv";
                case "LT": return "lt";
            }
            return "en";
        }

        // Langue de Windows si SDRLink la connaît, sinon anglais (locator tapé sans pays choisi).
        static string WindowsLanguage()
        {
            string l = "en";
            try { l = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant(); } catch { }
            if (l == "no" || l == "nn") l = "nb";
            return Array.IndexOf(Lang.Codes, l) >= 0 ? l : "en";
        }

        // Fenêtre ouverte sans bloquer le fil de l'interface (la fenêtre principale garde sa croix pour quitter) ;
        // done(position « latitude, longitude » ou locator, code de langue) appelé au clic sur OK seulement.
        // Textes en français ET en anglais : la langue de la personne n'est pas encore connue.
        public static FirstRunPositionDialog Open(Form owner, Action<string, string> done)
        {
            FirstRunPositionDialog d = new FirstRunPositionDialog();
            d.done = done;
            d.owner = owner;
            d.Show(owner);
            d.CenterOnOwner();
            d.Activate();
            // Toujours au milieu de SDRLink, même si on déplace ou agrandit la fenêtre principale.
            EventHandler follow = delegate { d.CenterOnOwner(); };
            owner.Move += follow;
            owner.Resize += follow;
            d.SizeChanged += follow;
            d.FormClosed += delegate { owner.Move -= follow; owner.Resize -= follow; };
            return d;
        }

        Action<string, string> done;
        Form owner;
        string language = "en";

        // Centrée sur la fenêtre de SDRLink (Show non modal ignore CenterParent), sans sortir de l'écran.
        void CenterOnOwner()
        {
            if (IsDisposed || owner == null || owner.WindowState == FormWindowState.Minimized) return;
            Rectangle o = owner.Bounds;
            Rectangle wa = Screen.FromControl(owner).WorkingArea;
            int x = o.Left + (o.Width - Width) / 2, y = o.Top + (o.Height - Height) / 2;
            x = Math.Max(wa.Left, Math.Min(x, wa.Right - Width));
            y = Math.Max(wa.Top, Math.Min(y, wa.Bottom - Height));
            Location = new Point(x, y);
        }

        FirstRunPositionDialog()
        {
            Text = "SDRLink : votre position / your position";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ControlBox = false;
            MinimizeBox = MaximizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;   // jamais masquée par une autre fenêtre
            StartPosition = FormStartPosition.Manual;   // placée par CenterOnOwner
            Font = new Font("Segoe UI", 9.5f);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(14);

            FlowLayoutPanel p = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
            Label head = new Label { AutoSize = true, MaximumSize = new Size(500, 0), Margin = new Padding(0, 0, 0, 10),
                Text = "Premier démarrage : SDRLink va chercher les WebSDR proches de chez vous (moins de 2000 km) et les ranger dans la liste de favoris « À trier ». La position de l'ordinateur n'est pas connue : tapez votre locator (par exemple JN18du) ou vos coordonnées (par exemple 48.85, 2.35), ou choisissez votre pays. La langue de SDRLink suivra votre pays.\n\n"
                     + "First start: SDRLink will look for the WebSDRs near you (within 2000 km) and put them in the \"To sort\" favorites list. The computer's position is not known: type your locator (for example JN18du) or your coordinates (for example 48.85, 2.35), or choose your country. SDRLink's language will follow your country." };
            p.Controls.Add(head);
            p.Controls.Add(new Label { AutoSize = true, Text = "Position (Grid locator) :" });
            txt.Width = 200;
            p.Controls.Add(txt);
            p.Controls.Add(new Label { AutoSize = true, Margin = new Padding(3, 10, 3, 0), Text = "Pays / Country :" });
            cbCountry.DropDownStyle = ComboBoxStyle.DropDownList;
            cbCountry.Width = 300;
            cbCountry.MaxDropDownItems = 20;
            List<CountryItem> items = new List<CountryItem>();
            foreach (object[] c in CountryTable)
            {
                string fr = (string)c[1], en = (string)c[2];
                items.Add(new CountryItem { Code = (string)c[0], Name = fr == en ? en : en + " / " + fr, Lat = (double)c[3], Lon = (double)c[4] });
            }
            items.Sort(delegate(CountryItem a, CountryItem b) { return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); });
            cbCountry.Items.Add(new CountryItem { Code = "", Name = "(choisir / choose)" });
            foreach (CountryItem c in items) cbCountry.Items.Add(c);
            cbCountry.SelectedIndex = 0;
            // Pays supposé d'après la région de Windows.
            string region = "";
            try { region = RegionInfo.CurrentRegion.TwoLetterISORegionName; } catch { }
            for (int i = 1; i < cbCountry.Items.Count; i++)
                if (string.Equals(((CountryItem)cbCountry.Items[i]).Code, region, StringComparison.OrdinalIgnoreCase)) { cbCountry.SelectedIndex = i; break; }
            p.Controls.Add(cbCountry);
            lblCheck.AutoSize = true;
            lblCheck.MaximumSize = new Size(500, 0);
            lblCheck.Margin = new Padding(3, 8, 3, 10);
            p.Controls.Add(lblCheck);
            ok.Text = "OK";
            ok.AutoSize = true;
            ok.MinimumSize = new Size(90, 30);
            ok.Enabled = false;
            ok.Click += delegate
            {
                if (!Check()) return;
                accepted = true;
                Close();
                if (done != null) done(result, language);
            };
            p.Controls.Add(ok);
            Controls.Add(p);
            AcceptButton = ok;
            txt.TextChanged += delegate { Check(); };
            cbCountry.SelectedIndexChanged += delegate { Check(); };
            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                // Seule la fermeture de Windows ou de SDRLink (croix de la fenêtre principale) passe sans position.
                if (!accepted && e.CloseReason != CloseReason.WindowsShutDown && e.CloseReason != CloseReason.ApplicationExitCall
                    && e.CloseReason != CloseReason.FormOwnerClosing) e.Cancel = true;
            };
            Theme.Apply(this);
            Check();
        }

        // Essais seulement (SDRLINK_TEST_POS) : position tapée puis OK.
        public void TestAccept(string pos)
        {
            if (pos.Length == 2)   // code de pays : pays choisi dans la liste
            {
                txt.Text = "";
                for (int i = 1; i < cbCountry.Items.Count; i++)
                    if (((CountryItem)cbCountry.Items[i]).Code == pos.ToUpperInvariant()) cbCountry.SelectedIndex = i;
            }
            else txt.Text = pos;
            ok.PerformClick();
        }

        // Rappel visible (clic ailleurs dans SDRLink) : la fenêtre revient devant et clignote.
        public void Attention()
        {
            if (IsDisposed) return;
            CenterOnOwner();
            TopMost = true;
            Activate();
            FLASHWINFO f = new FLASHWINFO { hwnd = Handle, dwFlags = 3, uCount = 5, dwTimeout = 0 };   // FLASHW_ALL
            f.cbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf(f);
            FlashWindowEx(ref f);
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct FLASHWINFO { public uint cbSize; public IntPtr hwnd; public uint dwFlags; public uint uCount; public uint dwTimeout; }
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool FlashWindowEx(ref FLASHWINFO f);

        // Le locator ou les coordonnées tapés passent avant le pays choisi ; langue = celle du pays choisi, sinon de Windows.
        bool Check()
        {
            double lat, lon;
            string typed = txt.Text.Trim();
            CountryItem c = cbCountry.SelectedItem as CountryItem;
            bool hasCountry = c != null && c.Code != "";
            bool good = GeoPosition.Parse(typed, out lat, out lon);
            if (good) result = typed;
            else if (typed == "" && hasCountry)
            {
                good = true;
                lat = c.Lat; lon = c.Lon;
                result = lat.ToString("0.##", CultureInfo.InvariantCulture) + ", " + lon.ToString("0.##", CultureInfo.InvariantCulture);
            }
            language = hasCountry ? LanguageOf(c.Code) : WindowsLanguage();
            ok.Enabled = good;
            lblCheck.ForeColor = good ? Theme.Fore : Theme.TxFreq;
            string langName = Lang.Names[Math.Max(0, Array.IndexOf(Lang.Codes, language))];
            if (good) lblCheck.Text = (typed != "" ? "Reconnu / Recognised : " : "Pays / Country : " + c.Name + " ")
                                      + GeoPosition.ToLocator(lat, lon) + "\nLangue / Language : " + langName;
            else if (typed != "") lblCheck.Text = "Non reconnu : tapez un locator (JN18du) ou « latitude, longitude »\nNot recognised: type a locator (JN18du) or \"latitude, longitude\"";
            else lblCheck.Text = " ";
            return good;
        }
    }
}
