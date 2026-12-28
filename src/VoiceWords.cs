using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace SDRLink
{
    // Voix enregistrée mot à mot (1.90, reprise de HamRadioLink) : un dossier « voix\<nom> » à côté des réglages contient un fichier WAV par mot (16 bits, mono), nommé d'après le mot sans accents : « megahertz.wav », « deux_cent.wav », « boite_d_accord.wav ».
    // La phrase est assemblée à partir de ces fichiers. Un mot manque : null, et la phrase entière est dite par une voix de Windows.
    // 2.44 : la voix F5PBG est fournie, rangée dans l'exe (VoiceFile). Un dossier du même nom la complète : ses fichiers passent devant.
    public static class VoiceWords
    {
        public const string Prefix = "mots:"; public const int Least = 40;      // un dossier de moins de 40 mots n'est pas proposé comme voix
        public static bool Is(string voiceId) { return voiceId != null && voiceId.StartsWith(Prefix, StringComparison.Ordinal); }
        public static volatile string Missing;                        // mot absent de la dernière phrase demandée (journal), null = phrase complète
        static string Root { get { return Path.Combine(Log.DataDir, "voix"); } }

        // une voix = son dossier ; la liste des mots est relue quand le dossier change
        class Bank { public VoiceFile Own; public DateTime Stamp; public readonly Dictionary<string, string> Files = new Dictionary<string, string>(); public readonly Dictionary<string, short[]> Pcm = new Dictionary<string, short[]>(); public int Rate; public int Longest; }
        static readonly Dictionary<string, Bank> banks = new Dictionary<string, Bank>(StringComparer.OrdinalIgnoreCase);
        static Bank Load(string name)
        {
            string dir = Path.Combine(Root, name); lock (banks)
            {
                bool on = Directory.Exists(dir); VoiceFile own = null; try { own = VoiceFile.Own(name); } catch { } if (!on && own == null) { banks.Remove(name); return null; }
                Bank b; DateTime t = on ? Directory.GetLastWriteTimeUtc(dir) : DateTime.MinValue; if (banks.TryGetValue(name, out b) && b.Stamp == t) return b; b = new Bank(); b.Own = own; b.Stamp = t;
                if (own != null) foreach (string k in own.Keys) b.Files[k] = null; if (on) foreach (string f in Directory.GetFiles(dir, "*.wav")) b.Files[Path.GetFileNameWithoutExtension(f).ToLowerInvariant()] = f; foreach (string k in b.Files.Keys) b.Longest = Math.Max(b.Longest, k.Split('_').Length); banks[name] = b; return b;
            }
        }
        // voix fournies avec le programme, puis celles des dossiers
        static List<string> Folders() { List<string> r = new List<string>(); try { if (Directory.Exists(Root)) foreach (string d in Directory.GetDirectories(Root)) { string n = Path.GetFileName(d); Bank b = Load(n); if (b != null && b.Files.Count >= Least) r.Add(n); } } catch { } return r; }
        public static List<Voice.Installed> List()
        {
            List<string> l = new List<string>(VoiceFile.Names); foreach (string n in Folders()) if (!l.Exists(delegate(string x) { return string.Equals(x, n, StringComparison.OrdinalIgnoreCase); })) l.Add(n); return l.ConvertAll(delegate(string n) { Voice.Installed v = new Voice.Installed(); v.Id = Prefix + n; v.Name = n; return v; });
        }
        public static string First { get { return VoiceFile.Names.Count > 0 ? Prefix + VoiceFile.Names[0] : ""; } }      // voix fournie, pour un Windows sans voix française

        // voix rangée dans les réglages -> voix à utiliser : son dossier a changé de nom et il n'y en a qu'un, c'est lui ; plus de dossier du tout : la voix fournie
        public static string Real(string id)
        {
            if (!Is(id) || Load(id.Substring(Prefix.Length)) != null) return id; List<string> l = Folders(); return l.Count == 1 ? Prefix + l[0] : l.Count == 0 && VoiceFile.Names.Count > 0 ? First : id;
        }

        // ------------------------------------------------------------ phrase -> suite de mots enregistrés
        // un mot en clair -> nom de son fichier : sans accents, en minuscules, tout le reste en « _ »
        public static string Key(string s) { StringBuilder b = new StringBuilder(); foreach (char c in s.Normalize(NormalizationForm.FormD)) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) b.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '_'); return b.ToString(); }
        static readonly string[] Ones = "zéro,un,deux,trois,quatre,cinq,six,sept,huit,neuf,dix,onze,douze,treize,quatorze,quinze,seize,dix-sept,dix-huit,dix-neuf".Split(','), Tens = ",,vingt,trente,quarante,cinquante,soixante,soixante,quatre-vingt,quatre-vingt".Split(',');
        static string Two(int n) { if (n < 20) return Ones[n]; if (n == 80) return "quatre-vingts"; int d = n / 10, u = n % 10 + (d == 7 || d == 9 ? 10 : 0); return u == 0 ? Tens[d] : Tens[d] + ((u == 1 || u == 11) && d < 8 ? " et " : "-") + Ones[u]; }
        // 230 -> « deux cent », « trente » ; 2400 -> « deux mille », « quatre cent » ; 10489 -> « dix », « mille », « quatre cent », « quatre-vingt-neuf »
        public static List<string> Number(long n)
        {
            List<string> r = new List<string>(); if (n >= 1000) { long k = n / 1000; if (k == 1) r.Add("mille"); else if (k < 10) r.Add(Ones[k] + " mille"); else { r.AddRange(Number(k)); r.Add("mille"); } n %= 1000; if (n == 0) return r; }
            if (n >= 100) { r.Add(n < 200 ? "cent" : Ones[n / 100] + " cent"); n %= 100; if (n == 0) return r; } r.Add(Two((int)n)); return r;
        }
        // au singulier ou au pluriel, un mot se prononce pareil : « 1 heure » se dit avec l'enregistrement « heures »
        static string Take(Bank b, string k) { if (b.Files.ContainsKey(k)) return k; if (k.Length < 4) return null; string o = k.EndsWith("s") ? k.Substring(0, k.Length - 1) : k + "s"; return b.Files.ContainsKey(o) ? o : null; }
        // 1.90 : mot qui n'a pas son enregistrement mais que la voix sait dire quand même : unité abrégée, mot qui se prononce pareil (« arrêtée », « arrêter »), sigle épelé (« PTT »)
        static readonly string[] Units = { "hz", "hertz", "khz", "kilohertz", "mhz", "megahertz", "db", "decibels", "ms", "millisecondes", "min", "minutes", "aux", "au" };      // « aux.wav » : nom interdit par Windows
        static readonly HashSet<string> Spelled = new HashSet<string>("IA,USB,AM,CAT,RIT,XIT,OBS,AGC,OK,URL,API,UTC,IP,UDP,ID,RTTY,TCI,VFO,AFC,QSY,IOC,UOS,IPO,LSA,SHA,EQ,HDMI".Split(','));
        static List<string> Other(Bank b, string raw)
        {
            if (string.IsNullOrEmpty(raw)) return null; string k = Key(raw); int u = Array.IndexOf(Units, k); if (u >= 0 && u % 2 == 0 && b.Files.ContainsKey(Units[u + 1])) return new List<string> { Units[u + 1] };
            Match m = Regex.Match(raw, "^(.{2,}?)(ées|ée|és|é|er)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (m.Success) foreach (string end in new[] { "er", "ee", "ees" }) if (b.Files.ContainsKey(Key(m.Groups[1].Value) + end)) return new List<string> { Key(m.Groups[1].Value) + end };
            if (raw.Length < 2 || raw.Length > 4 || raw != raw.ToUpperInvariant() || raw.Length > 3 && !Spelled.Contains(raw) && raw.IndexOfAny("AEIOUYÉÈÊÀÂÎÔÛ".ToCharArray()) >= 0) return null;
            List<string> r = new List<string>(); foreach (char c in raw) { string q = Key(c.ToString()); if (!b.Files.ContainsKey(q)) return null; r.Add(q); } return r;
        }
        // noms des menus et des listes, écrits comme la voix sait les dire (la voix enregistrée est française)
        static readonly string[] Tongues = "français,anglais,allemand,espagnol,italien,néerlandais,portugais,polonais,tchèque,slovaque,slovène,croate,hongrois,roumain,bulgare,grec,suédois,danois,norvégien,finnois,estonien,letton,lituanien".Split(',');
        static readonly string[] Writes = { @"\bWin(?:dows )?3\.11\b", "Windows 3 point 11", @"\bSPDIF\b", "S P D I F", @"\bFTdx", "F T D X ", @"\b[Hh][Tt][Mm][Ll]?\b", "H T M L", @"\bcsv\b", "C S V", @"\btxt\b", "T X T", @"\bdBm\b", "D B M", @"(?<=\d )Mo\b", "mégaoctets", @"(?<=\d )km\b", "kilomètres", @"(?<=\d ?)cm\b", "centimètres", @"(?<=\d ?)m\b", "mètres", @"\bOFF\b", "arrêt", @"\bON\b", "marche" };
        static readonly Regex[] WriteRx = Array.ConvertAll(Writes, delegate(string s) { return new Regex(s, RegexOptions.CultureInvariant); });
        static string Names(string t)
        {
            t = Cards(t); for (int i = 0; i < Lang.Names.Length; i++) if (t.IndexOf(Lang.Names[i], StringComparison.Ordinal) >= 0) t = Regex.Replace(t, @"(?<!\w)" + Regex.Escape(Lang.Names[i]) + @"(?!\w)", Tongues[i]);
            for (int i = 0; i < Writes.Length; i += 2) t = WriteRx[i].Replace(t, Writes[i + 1]); return t;
        }
        // carte son dont Windows coupe le nom à 31 lettres (« Haut-parleurs (Realtek High Def ») : son nom entier
        static List<string> cards; static int cardsAt;
        static string Cards(string t)
        {
            int p = t.LastIndexOf('('); if (p < 0 || t.IndexOf(')', p) >= 0) return t;
            try { if (cards == null || unchecked(Environment.TickCount - cardsAt) > 30000) { List<string> l = new List<string>(); foreach (AudioEndpoints.Endpoint e in AudioEndpoints.All()) if (!string.IsNullOrEmpty(e.FullName)) l.Add(e.FullName); cards = l; cardsAt = Environment.TickCount; } } catch { return t; }
            string s = t.TrimEnd('.', ' '); foreach (string c in cards) { string h = c.Length > 31 ? c.Substring(0, 31).TrimEnd() : c; int at = s.LastIndexOf(h, StringComparison.Ordinal); if (h.Length > 20 && at >= 0 && at + h.Length == s.Length) return s.Substring(0, at) + c + "."; } return t;
        }
        class Piece { public string Key, Raw; public int Num; }            // Num : numéro du nombre d'où vient ce mot (0 = pas un nombre) ; Key null = pause courte, "" = pause longue
        static readonly Regex Tok = new Regex(@"\d+|[A-Za-zÀ-ÿ'’\-]+|[,;:.!?]", RegexOptions.CultureInvariant);
        // rend les clés des fichiers à enchaîner (null = virgule, "" = point) ; null si un mot n'est pas enregistré
        public static List<string> Plan(string text, string name) { Bank b = Load(name); return b == null ? null : Plan(text, b); }
        static List<string> Plan(string text, Bank b)
        {
            Missing = null; List<Piece> w = new List<Piece>(); int num = 0; text = Names(text);
            foreach (Match m in Tok.Matches(text))
            {
                string t = m.Value; char c = t[0]; if (char.IsDigit(c)) { long n; if (t.Length > 9 || !long.TryParse(t, out n)) { Missing = t; return null; } num++; foreach (string p in Number(n)) foreach (string q in Key(p).Split('_')) w.Add(new Piece { Key = q, Num = num }); }
                else if (char.IsLetter(c)) foreach (string q in t.Trim('-', '\'').Split('-')) { if (q.Length > 0) w.Add(new Piece { Key = Key(q), Raw = q, Num = 0 }); } else if (w.Count > 0 && !string.IsNullOrEmpty(w[w.Count - 1].Key)) w.Add(new Piece { Key = c == ',' ? null : "", Num = 0 });
            }
            // le plus long enregistrement qui convient à chaque endroit (« largeur du filtre » avant « largeur ») ; jamais à cheval sur deux nombres
            List<string> r = new List<string>(); for (int i = 0; i < w.Count; )
            {
                if (string.IsNullOrEmpty(w[i].Key)) { r.Add(w[i].Key); i++; continue; } string k = "", best = null; int len = 0, first = 0;
                for (int j = i; j < w.Count && j - i < b.Longest && !string.IsNullOrEmpty(w[j].Key); j++) { if (w[j].Num > 0) { if (first == 0) first = w[j].Num; else if (first != w[j].Num) break; } k += (j > i ? "_" : "") + w[j].Key; string f = Take(b, k); if (f != null) { best = f; len = j - i + 1; } }
                if (best == null) { List<string> o = Other(b, w[i].Raw); if (o == null) { Missing = w[i].Key; return null; } r.AddRange(o); i++; continue; } r.Add(best); i += len;
            }
            while (r.Count > 0 && string.IsNullOrEmpty(r[r.Count - 1])) r.RemoveAt(r.Count - 1);
            // « dix mille » : le « s » final ne se dit pas ; enregistrement « dix_ » s'il existe. Devant une unité, « di » seul se perdait dans le mot suivant (« 10 mégahertz ») : « dix » est dit en entier, puis vient un petit espace (voir Apart).
            // « soixante-dix » garde la forme courte partout : en entier, il ressemble à « soixante-dix-sept »
            for (int i = 0; i + 1 < r.Count; i++) { string k = r[i], n = r[i + 1]; if (string.IsNullOrEmpty(k) || string.IsNullOrEmpty(n) || !(k.EndsWith("six") || k.EndsWith("dix"))) continue; if (n != "mille" && (k != "soixante_dix" || n == "virgule" || n.Length < 3 || numKeys.Contains(n) || "aeiouyh".IndexOf(n[0]) >= 0)) continue; if (b.Files.ContainsKey(k + "_")) r[i] = k + "_"; }
            return r;
        }

        // ------------------------------------------------------------ assemblage du son
        static short[] Sound(Bank b, string key)
        {
            short[] s; lock (b.Pcm) if (b.Pcm.TryGetValue(key, out s)) return s; string f = b.Files[key]; int rate = VoiceFile.Rate; s = f == null ? b.Own.Sound(key) : ReadWave(f, out rate);
            if (s == null || s.Length == 0 || (b.Rate != 0 && b.Rate != rate)) throw new IOException("son illisible : " + (f == null ? key : Path.GetFileName(f)) + " (attendu : WAV 16 bits mono, même fréquence pour tous)"); b.Rate = rate; s = Lift(s, rate); lock (b.Pcm) b.Pcm[key] = s; return s;
        }
        // fichier WAV 16 bits mono ; null = autre chose
        public static short[] ReadWave(string file, out int rate)
        {
            byte[] d = File.ReadAllBytes(file); rate = 0; if (d.Length <= 44 || Encoding.ASCII.GetString(d, 0, 4) != "RIFF") return null;
            for (int p = 12; p + 8 <= d.Length; ) { string id = Encoding.ASCII.GetString(d, p, 4); int n = BitConverter.ToInt32(d, p + 4); if (n < 0) break; n = Math.Min(n, d.Length - p - 8); if (id == "fmt " && n >= 16) { if (BitConverter.ToInt16(d, p + 8) != 1 || BitConverter.ToInt16(d, p + 10) != 1 || BitConverter.ToInt16(d, p + 22) != 16) break; rate = BitConverter.ToInt32(d, p + 12); } else if (id == "data" && rate > 0) { short[] s = new short[n / 2]; Buffer.BlockCopy(d, p + 8, s, 0, s.Length * 2); return s; } p += 8 + n + (n & 1); } return null;
        }
        // consonnes faibles (« t », « k », « f »…) relevées de 8 dB au plus : seulement leurs aigus (au-dessus de 1200 Hz), et jamais après la dernière voyelle ; les voyelles, donc le timbre et la hauteur de la voix, ne changent pas
        static short[] Lift(short[] x, int rate)
        {
            int h = Math.Max(1, rate / 200), n = x.Length / h; if (n < 12) return x; double c = 1 - Math.Exp(-2 * Math.PI * 1200 / rate), y = 0, pe = 1; float[] hi = new float[x.Length]; for (int i = 0; i < x.Length; i++) { y += c * (x[i] - y); hi[i] = (float)(x[i] - y); }
            double[] e = new double[n], v = new double[n], g = new double[n + 2]; for (int i = 0; i < n; i++) { double a = 0, b = 0; for (int j = i * h; j < i * h + h; j++) { a += (double)x[j] * x[j]; b += (double)hi[j] * hi[j]; } e[i] = Math.Sqrt(a / h); v[i] = Math.Sqrt(b / h); pe = Math.Max(pe, e[i]); }
            int q = n - 1; while (q > 0 && !(e[q] > pe * 0.22 && v[q] < e[q] * 0.6)) q--;      // fin de la dernière voyelle
            for (int i = 0; i <= q; i++)
            {   // niveaux en dB sous la crête du mot : la tranche entière, ses aigus ; rien au-dessus de -10 (voyelle), rien sous -52 (silence), rien si les graves dominent (« m », « b »)
                double all = 20 * Math.Log10(e[i] / pe + 1e-5), top = 20 * Math.Log10(v[i] / pe + 1e-5); if (all > -10 || top < -52) continue; double k = Math.Max(0, Math.Min(8, -20 - top)) * Math.Min(1, (-10 - all) / 6);
                if (top < -44) k *= 1 - (-44 - top) / 8; if (all - top > 9) k *= Math.Max(0, 1 - (all - top - 9) / 6); g[i + 1] = k;
            }
            double[] s = new double[n]; bool any = false; for (int i = 0; i < n; i++) { s[i] = (g[i] + g[i + 1] + g[i + 2]) / 3; if (s[i] > 0) any = true; } if (!any) return x; short[] r = new short[x.Length];
            for (int i = 0; i < x.Length; i++) { double p = Math.Max(0, (i + 0.5) / h - 0.5); int a = Math.Min(n - 1, (int)p), z = Math.Min(n - 1, a + 1); double k = s[a] + (s[z] - s[a]) * Math.Min(1, p - a); r[i] = k <= 0 ? x[i] : (short)Math.Max(-32768, Math.Min(32767, Math.Round(x[i] + hi[i] * (Math.Pow(10, k / 20) - 1)))); } return r;
        }
        // phrase -> son ; null = un mot manque (Missing) ou un fichier est illisible
        public static short[] Make(string text, string voiceId, int speed, out int rate)
        {
            rate = 0; Bank b = Load(voiceId.Substring(Prefix.Length)); if (b == null) { Missing = "dossier de la voix absent"; return null; } List<string> l = Plan(text, b); if (l == null) return null; List<short[]> s = new List<short[]>();
            try { foreach (string k in l) s.Add(string.IsNullOrEmpty(k) ? null : Sound(b, k)); } catch (Exception ex) { Missing = ex.Message; return null; }
            rate = b.Rate; if (rate <= 0) { Missing = "phrase vide"; return null; } double f = Math.Pow(1.08, speed);
            Mix x = new Mix(rate); for (int i = 0; i < l.Count; i++)
            {
                if (s[i] == null) { x.Pause((l[i] == null ? 0.13 : 0.26) / f); continue; } bool linked = i + 1 < l.Count && s[i + 1] != null, after = i > 0 && s[i - 1] != null; Shape p = Look(b, s[i]);
                int a = after ? p.A : 0, z = linked ? p.Z : s[i].Length; short[] w = new short[z - a]; Array.Copy(s[i], a, w, 0, w.Length); w = Stretch(w, rate, f, linked ? p.Slow : null, a); double at = 0;
                // mélodie d'une phrase : la voix descend un peu du premier au dernier mot du groupe, et les petits mots (« de », « la ») sont dits moins fort que les autres
                int g0 = i, g1 = i; while (g0 > 0 && s[g0 - 1] != null) g0--; while (g1 + 1 < l.Count && s[g1 + 1] != null) g1++; if (g1 > g0) w = Tune(w, 1.025 - 0.045 * (i - g0) / (g1 - g0), Small.Contains(l[i]) ? 0.74 : 1);
                if (after) { int stop = Stop(l[i]); at = stop == 0 ? -0.022 : stop == 1 ? 0.012 : 0.034; if (Apart(l[i - 1], l[i])) at = Math.Max(at, 0) + 0.06; else if (p.HissA && Look(b, s[i - 1]).HissZ) at = 0.035; }      // deux souffles de suite (« mégahertz cent ») : séparés, sinon on n'en entend qu'un
                x.Add(w, at / f, after, linked);
            }
            return x.ToArray();
        }

        static readonly HashSet<string> Small = new HashSet<string>("de,du,des,la,le,les,et,ou,au,en,sur,par,pour,dans,que,qui,se,ce,ne,est,d_un,d_une,qu_un".Split(','));
        // relecture un peu plus vite (ton plus haut) ou plus lentement (ton plus bas), sans autre changement ; loud : force
        static short[] Tune(short[] x, double k, double loud)
        {
            int n = (int)((x.Length - 3) / k); if (n < 16) return x; short[] r = new short[n];
            for (int i = 0; i < n; i++) { double p = 1 + i * k; int j = Math.Min((int)p, x.Length - 3); double t = p - j, a = x[j - 1], b = x[j], c = x[j + 1], d = x[j + 2], v = b + 0.5 * t * (c - a + t * (2 * a - 5 * b + 4 * c - d + t * (3 * (b - c) + d - a))); r[i] = (short)Math.Max(-32768, Math.Min(32767, Math.Round(v * loud))); } return r;
        }

        // ------------------------------------------------------------ mots enchaînés (2.40)
        // Un mot enregistré seul finit par une voyelle longue qui s'éteint lentement : mis bout à bout, ces mots font parler « comme un robot ». Devant un autre mot, la fin qui s'éteint est coupée,
        // la dernière voyelle est raccourcie, et le mot suivant commence pendant que celui-ci finit. Le dernier mot d'un groupe (avant une virgule, un point) garde sa fin naturelle.
        // un nombre suivi de son unité (« dix mégahertz ») : petit espace, le nombre s'entend mieux ; pas après « un », « cinq », « sept », « huit », plus clairs enchaînés
        static bool Apart(string a, string b) { return numKeys.Contains(a) && !numKeys.Contains(b) && b != "virgule" && !(a.EndsWith("un") || a.EndsWith("cinq") || a.EndsWith("sept") || a.EndsWith("huit")); }
        class Shape { public int A, Z; public float[] Slow; public bool HissA, HissZ; }         // partie utile (échantillons) ; vitesse propre à chaque tranche de 5 ms du mot, 1 = inchangée ; souffle (« s », « f », « ch ») au début, à la fin
        static readonly Dictionary<short[], Shape> shapes = new Dictionary<short[], Shape>();
        static Shape Look(Bank b, short[] x)
        {
            Shape p; lock (shapes) if (shapes.TryGetValue(x, out p)) return p; int h = Math.Max(1, b.Rate / 200), n = x.Length / h; p = new Shape(); p.Z = x.Length; if (n < 12) return p; double[] e = new double[n], d = new double[n]; double pe = 1, pd = 1;
            for (int i = 0; i < n; i++) { double u = 0, v = 0; for (int j = i * h; j < i * h + h; j++) { double s = x[j], g = j > 0 ? s - x[j - 1] : 0; u += s * s; v += g * g; } e[i] = Math.Sqrt(u / h); d[i] = Math.Sqrt(v / h); pe = Math.Max(pe, e[i]); pd = Math.Max(pd, d[i]); }
            Func<int, bool> loud = delegate(int i) { return e[i] > pe * 0.063 || d[i] > pd * 0.10; }, vowel = delegate(int i) { return e[i] > pe * 0.22 && d[i] < e[i] * 0.35 * 48000 / b.Rate; };      // -24 dB du plus fort, ou des aigus : un « s », un « t » final est faible mais il compte ; voyelle = forte et sans aigus
            int a = 0, z = n - 1; while (a < z && !loud(a)) a++; while (z > a && !loud(z)) z--; p.A = Math.Max(0, a - 1) * h; p.Z = Math.Min(x.Length, (z + 3) * h);
            Func<int, bool> hiss = delegate(int i) { return i >= 0 && i < n && d[i] > e[i] * 0.3 * 48000 / b.Rate; }; int ha = 0, hz = 0; for (int i = 0; i < 6; i++) { if (hiss(a + 2 + i)) ha++; if (hiss(z - 1 - i)) hz++; } p.HissA = ha > 3; p.HissZ = hz > 3;
            // la dernière voyelle, à partir de ses 50 premières millisecondes : jusqu'à une fois et demie plus vite, mais jamais sous 120 ms (« deux », « cent » se perdraient).
            // Devant une consonne détachée, dite après un silence (« sept », « huit »), elle reste brève, 60 ms au moins : plus longue, « sept » devient « seize ».
            p.Slow = new float[n + 1]; for (int i = 0; i <= n; i++) p.Slow[i] = 0.97f; int q = z; while (q > a && !vowel(q)) q--; int r = q; while (r > a && (vowel(r - 1) || (r > a + 1 && vowel(r - 2)))) r--;
            int gap = 0; for (int i = q + 1; i <= z; i++) if (e[i] < pe * 0.035) gap++; else if (gap >= 6) break; else gap = 0; int len = q - r + 1, least = gap >= 6 && gap < z - q ? 12 : 24;
            if (len > least) { float v = (float)Math.Min(1.42, (len - 10.0) / Math.Max(1, least - 10)); for (int i = r + 10; i <= q; i++) p.Slow[i] = v; }
            lock (shapes) { if (shapes.Count > 600) shapes.Clear(); shapes[x] = p; } return p;
        }
        // mot qui commence par une consonne « à fermeture » : il lui faut un très court silence devant, sinon on ne l'entend plus. 2 : p, t, k ; 1 : b, d, g ; 0 : les autres. Lettre seule : son nom (« C » = « cé », « G » = « gé »).
        static int Stop(string k)
        {
            char c = k[0], n = k.Length > 1 ? k[1] : ' '; if (k.Length == 1) return "kpqt".IndexOf(c) >= 0 ? 2 : "bd".IndexOf(c) >= 0 ? 1 : 0;
            return "ptkq".IndexOf(c) >= 0 || (c == 'c' && "eiyh".IndexOf(n) < 0) ? 2 : c == 'b' || c == 'd' || (c == 'g' && "eiy".IndexOf(n) < 0) ? 1 : 0;
        }
        // morceaux mis bout à bout, chacun pouvant commencer avant la fin du précédent
        class Mix
        {
            readonly int rate; float[] buf = new float[96000]; int end; public Mix(int r) { rate = r; }
            public void Pause(double s) { end += (int)(s * rate); }
            // at : silence avant le morceau, en secondes (négatif = il commence avant la fin du précédent) ; soft, fade : montée au début, descente à la fin
            public void Add(short[] w, double at, bool soft, bool fade)
            {
                int p = Math.Max(0, end + (int)(at * rate)), up = soft ? Math.Min(w.Length / 4, at < 0 ? (int)(-at * rate) : rate / 400) : 0, down = fade ? Math.Min(w.Length / 4, rate / 45) : 0; if (p + w.Length > buf.Length) Array.Resize(ref buf, (p + w.Length) * 2);
                for (int i = 0; i < w.Length; i++) { double g = 1; if (i < up) g = Math.Sin(Math.PI / 2 * (i + 1) / up); int left = w.Length - i; if (left < down) g *= Math.Sin(Math.PI / 2 * left / down); buf[p + i] += (float)(w[i] * g); } end = p + w.Length;
            }
            public short[] ToArray() { short[] o = new short[Math.Min(end, buf.Length)]; for (int i = 0; i < o.Length; i++) o[i] = (short)Math.Max(-32768, Math.Min(32767, Math.Round(buf[i]))); return o; }
        }
        static readonly HashSet<string> numKeys = MakeNum(); static HashSet<string> MakeNum() { HashSet<string> h = new HashSet<string>(); for (int i = 0; i < 100; i++) h.Add(Key(Two(i))); for (int i = 1; i < 10; i++) { h.Add(Key((i > 1 ? Ones[i] + " " : "") + "cent")); h.Add(Key((i > 1 ? Ones[i] + " " : "") + "mille")); } return h; }

        // plus vite ou plus lentement sans changer la hauteur de la voix : morceaux de 25 ms, recollés là où les ondes se ressemblent (WSOLA)
        // slow : vitesse propre à chaque tranche de 5 ms, en plus de f (null = partout pareil) ; from : place du premier échantillon de x dans le mot entier
        public static short[] Stretch(short[] x, int rate, double f, float[] slow = null, int from = 0)
        {
            int W = rate / 40 * 2, H = W / 2, S = rate / 160, h5 = Math.Max(1, rate / 200); if (x.Length < 2 * W || (slow == null && Math.Abs(f - 1) < 0.01)) return x; double ease = Math.Pow(Math.Max(1, f), 4);      // voix déjà accélérée : la voyelle l'est moins en plus, sinon le mot perd en netteté
            Func<double, double> sp = delegate(double p0) { if (slow == null) return f; double v = slow[Math.Max(0, Math.Min(slow.Length - 1, (int)(p0 + from) / h5))]; return f * (v > 1 ? 1 + (v - 1) / ease : v); };
            double len = 0; for (int i = 0; i < x.Length; i += h5) len += Math.Min(h5, x.Length - i) / sp(i); int n = (int)len; double pos = -H * sp(0); double[] o = new double[n + 2 * W]; double[] w = new double[W]; for (int i = 0; i < W; i++) w[i] = 0.5 - 0.5 * Math.Cos(2 * Math.PI * (i + 0.5) / W); int prev = -H;
            for (int k = 0; k * H < n + H; k++)
            {
                int want = (int)Math.Round(pos), at = want; pos += H * sp(pos);
                if (k > 0)
                {   // suite naturelle du morceau précédent : le morceau choisi est celui qui lui ressemble le plus, à 6 ms près ; recherche grossière puis fine
                    int nat = prev + H; double best = double.MinValue; for (int pass = 0; pass < 2; pass++) { int c = at, st = pass == 0 ? 6 : 1, wd = pass == 0 ? S : 5; for (int d = -wd; d <= wd; d += st) { int p = (pass == 0 ? want : c) + d; double u = 0, e = 1; for (int i = 0; i < H; i += 4) { int a = p + i, z = nat + i; if (a < 0 || z < 0 || a >= x.Length || z >= x.Length) continue; u += (double)x[a] * x[z]; e += (double)x[a] * x[a]; } u /= Math.Sqrt(e); if (u > best) { best = u; at = p; } } }
                }
                for (int i = 0; i < W; i++) { int a = at + i, z = k * H + i - H; if (a >= 0 && a < x.Length && z >= 0 && z < o.Length) o[z] += x[a] * w[i]; } prev = at;
            }
            short[] r = new short[n]; for (int i = 0; i < n; i++) r[i] = (short)Math.Max(-32768, Math.Min(32767, Math.Round(o[i]))); int q = Math.Min(n / 4, rate / 100); for (int i = 0; i < q; i++) { r[n - 1 - i] = (short)(r[n - 1 - i] * i / q); } return r;
        }
    }
}
