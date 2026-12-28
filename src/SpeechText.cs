using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace SDRLink
{
    // Voix (1.90) : ce qui est dit, dans la langue de SDRLink. Les mots de tous les jours (mégahertz, mètres, émission…) viennent de
    // data\voix-mots.txt, une ligne par mot et une colonne par langue ; « [a;b;c] » = formes d'une unité selon le nombre qui précède.
    // Les autres phrases sont celles de SDRLink (Lang.T). En français, les mots sont ceux de la voix enregistrée F5PBG.
    public static class SpeechText
    {
        static Dictionary<string, string[]> rows;
        static string[] codes;

        public static string Raw(string fr) { return W(fr); }

        static string W(string fr)
        {
            lock (typeof(SpeechText))
            {
                if (rows == null)
                {
                    Dictionary<string, string[]> d = new Dictionary<string, string[]>();
                    using (StreamReader r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("voix-mots.txt"), Encoding.UTF8))
                    {
                        string s;
                        while ((s = r.ReadLine()) != null)
                        {
                            if (s.Length == 0) continue;
                            string[] c = s.Split('|');
                            if (codes == null) codes = c; else d[c[0]] = c;
                        }
                    }
                    rows = d;
                }
                int col = Math.Max(0, Array.IndexOf(codes, Lang.Code));
                return rows[fr][col];
            }
        }

        // Mot ou phrase de la table, unités accordées ; args : {0}, {1}.
        public static string Say(string fr, params object[] args)
        {
            return Units(args.Length > 0 ? string.Format(CultureInfo.InvariantCulture, W(fr), args) : W(fr));
        }

        static bool Digits(string w) { foreach (char c in w) if (c < '0' || c > '9') return false; return w.Length > 0; }

        // « 3 [megaherc;megaherce;megaherców;megaherca] » -> « 3 megaherce »
        public static string Units(string s)
        {
            for (int a; (a = s.IndexOf('[')) >= 0; )
            {
                int z = s.IndexOf(']', a), n;
                string[] f = s.Substring(a + 1, z - a - 1).Split(';'), w = s.Substring(0, a).Trim().Split(' ');
                int k = w.Length - 1;
                if (!Digits(w[k]) || !int.TryParse(w[k], NumberStyles.None, CultureInfo.InvariantCulture, out n)) n = -1;
                while (k > 0 && (w[k] == W("zéro") || Digits(w[k]))) k--;
                bool dec = k < w.Length - 1 && string.Join(" ", w, 0, k + 1).EndsWith(" " + W("virgule"), StringComparison.Ordinal);
                s = s.Substring(0, a) + f[Math.Min(f.Length - 1, Form(Lang.Code, n, dec))] + s.Substring(z + 1);
            }
            return s;
        }

        static int Form(string code, int n, bool dec)      // n = -1 : aucun nombre devant
        {
            int d = n % 10, h = n % 100;
            bool few = d >= 2 && d <= 4 && (h < 12 || h > 14);
            switch (code)
            {
                case "pl": return dec ? 3 : n == 1 ? 0 : few ? 1 : 2;
                case "cs": case "sk": return dec ? 3 : n == 1 ? 0 : n >= 2 && n <= 4 ? 1 : 2;
                case "sl": return dec ? 4 : h == 1 ? 0 : h == 2 ? 1 : h == 3 || h == 4 ? 2 : 3;
                case "hr": return dec ? 1 : d == 1 && h != 11 ? 0 : few ? 1 : 2;
                case "ro": return dec || n <= 0 ? 1 : n == 1 ? 0 : h >= 1 && h <= 19 ? 1 : 2;
            }
            return n == 1 && !dec ? 0 : 1;
        }

        // ------------------------------------------------------------ fréquence : « 14 mégahertz 230 virgule 5 » ; les zéros se disent (7,090 = « 7 mégahertz zéro 90 »)
        static string Zeros(string s)
        {
            string z = "";
            while (s.Length > 1 && s[0] == '0') { z += W("zéro") + " "; s = s.Substring(1); }
            return z + (s == "0" ? W("zéro") : s);
        }

        // Hertz après la virgule, sans zéros inutiles ; au-dessous de 10 Hz, rien (le calage d'un WebSDR n'est pas plus fin).
        static string Hz(long h)
        {
            h = h / 10 * 10;
            return h > 0 ? " " + W("virgule") + " " + Zeros(h.ToString("000", CultureInfo.InvariantCulture).TrimEnd('0')) : "";
        }

        public static string Freq(long hz)
        {
            if (hz <= 0) return Say("fréquence inconnue");
            long m = hz / 1000000, k = hz / 1000 % 1000;
            string s = m > 0
                ? m + " " + W("mégahertz") + " " + Zeros(k.ToString("000", CultureInfo.InvariantCulture)) + Hz(hz % 1000)
                : hz / 1000 + Hz(hz % 1000) + " " + W("kilohertz");
            return Units(s);
        }

        // « 20 mètres », « 70 centimètres », « 27 mégahertz » ; "" hors des bandes de SDRLink.
        public static string Band(int i)
        {
            if (i < 0) return "";
            string n = Bands.Name(i);
            return Units(n == "70cm" ? "70 " + W("centimètres") : n == "27" ? "27 " + W("mégahertz") : n + " " + W("mètres"));
        }

        // ------------------------------------------------------------ mode : « USB » -> « U S B », « CW-R » -> « C W R », « DATA-U » -> « data U »
        public static string Mode(string m)
        {
            if (string.IsNullOrEmpty(m)) return Say("mode inconnu");
            StringBuilder b = new StringBuilder();
            foreach (string w in m.Split(new[] { '-', ' ', '/' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (b.Length > 0) b.Append(' ');
                if (w == "DATA") b.Append("data");
                else if (w.Length > 4 || w != w.ToUpperInvariant()) b.Append(w);
                else for (int i = 0; i < w.Length; i++) b.Append(i > 0 ? " " : "").Append(w[i]);
            }
            return b.ToString();
        }

        public static string Time(DateTime utc) { return utc.Minute > 0 ? Say("{0} heures {1}, U T C", utc.Hour, utc.Minute) : Say("{0} heures, U T C", utc.Hour); }

        // Touche d'un raccourci : « Ctrl+Maj+F5 » -> « contrôle majuscule F 5 ».
        public static string Keys(string keysText)
        {
            string s = keysText.Replace("Ctrl+", Say("contrôle") + " ").Replace(Lang.T("Maj", "Shift") + "+", Say("majuscule") + " ").Replace("+", " ");
            return Regex.Replace(s, @"\bF(\d)", "F $1");
        }

        // ------------------------------------------------------------ message ou libellé de SDRLink -> phrase à dire
        static readonly Regex Signs = new Regex(@"[«»“”„""▾▸▴▲▼►▶◀◄■●★☆✓✔⚠⇄☑☐…]", RegexOptions.CultureInvariant);

        public static string Message(string text)
        {
            string s = Regex.Replace(text ?? "", @"https?://(?:www\.)?([^\s/:]+)\S*", "$1").Replace("\r", " ").Replace("\n", " ");
            if (s.Length > 90) s = Regex.Replace(s, @"\s*\([^()]*\)", "");      // message long : les précisions entre parenthèses se lisent à l'écran
            s = Signs.Replace(s, " ").Replace("→", ",").Replace(" · ", ", ").Replace(" | ", ", ");
            s = Regex.Replace(s, @"(\d)\s?%", m => m.Groups[1].Value + " " + Say("pour cent"));
            s = Regex.Replace(s, @"(\d)\s?kHz\b", m => m.Groups[1].Value + " " + Units(m.Groups[1].Value + " " + W("kilohertz")).Substring(2));
            s = Regex.Replace(s, @"(\d)\s?MHz\b", m => m.Groups[1].Value + " " + Units(m.Groups[1].Value + " " + W("mégahertz")).Substring(2));
            s = Regex.Replace(s, @"\s+", " ").Trim(' ', ',', ';', ':', '.');
            if (s.Length > 220)
            {
                int cut = s.LastIndexOfAny(new[] { '.', ';', ':', ',' }, 200);
                s = s.Substring(0, cut > 60 ? cut : 200);
            }
            return s;
        }
    }
}
