using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace SDRLink
{
    // Voix enregistrée fournie avec le programme (1.90, reprise de HamRadioLink 2.44) : tous les mots d'une voix dans un seul fichier compact, « data\<nom>.voix », rangé dans l'exe à la compilation. Huit fois moins lourd que les fichiers WAV.
    // Le son est gardé à 24 kHz (la voix n'a presque rien au-dessus de 12 kHz) et rendu à 48 kHz. Chaque échantillon est deviné à partir des 16 précédents ; seul l'écart est écrit, arrondi à un pas
    // qui suit la force du son toutes les 5 ms : le bruit d'arrondi reste caché sous la voix. Décodage en nombres entiers : même résultat sur tous les PC.
    public class VoiceFile
    {
        public const int Rate = 48000; const int P = 16, Frame = 480, Part = 120; const string Magic = "HRLVOIX1", Prefix = "mots-";      // trame de 20 ms, quatre pas de 5 ms
        class Word { public long At; public int Bytes, Count; }
        readonly Stream st; readonly Dictionary<string, Word> words = new Dictionary<string, Word>();
        public ICollection<string> Keys { get { return words.Keys; } }

        public VoiceFile(Stream s)
        {
            st = s; BinaryReader r = new BinaryReader(s, Encoding.UTF8); if (Encoding.ASCII.GetString(r.ReadBytes(8)) != Magic) throw new IOException("voix fournie illisible"); List<Word> l = new List<Word>(); int n = r.ReadInt32();
            for (int i = 0; i < n; i++) { Word w = new Word(); words[r.ReadString()] = w; w.Count = r.ReadInt32(); w.Bytes = r.ReadInt32(); l.Add(w); } long p = s.Position; foreach (Word w in l) { w.At = p; p += w.Bytes; }
        }

        // ------------------------------------------------------------ voix rangées dans l'exe
        static List<string> names; static readonly Dictionary<string, VoiceFile> own = new Dictionary<string, VoiceFile>(StringComparer.OrdinalIgnoreCase);
        public static List<string> Names { get { lock (own) { if (names == null) { names = new List<string>(); foreach (string r in Assembly.GetExecutingAssembly().GetManifestResourceNames()) if (r.StartsWith(Prefix, StringComparison.Ordinal)) names.Add(r.Substring(Prefix.Length)); } return names; } } }
        // null : pas de voix de ce nom dans l'exe
        public static VoiceFile Own(string name)
        {
            string n = Names.Find(delegate(string x) { return string.Equals(x, name, StringComparison.OrdinalIgnoreCase); }); if (n == null) return null;
            lock (own) { VoiceFile f; if (!own.TryGetValue(n, out f)) own[n] = f = new VoiceFile(Assembly.GetExecutingAssembly().GetManifestResourceStream(Prefix + n)); return f; }
        }

        // ------------------------------------------------------------ lecture d'un mot : son 16 bits mono, 48 kHz
        public short[] Sound(string key)
        {
            Word w = words[key]; byte[] d = new byte[w.Bytes]; lock (st) { st.Position = w.At; for (int p = 0; p < d.Length; ) { int k = st.Read(d, p, d.Length - p); if (k <= 0) throw new IOException("voix fournie tronquée"); p += k; } } return Double(Unpack(d, (w.Count + 1) / 2), w.Count);
        }
        class Bits
        {
            readonly byte[] d; int p; public Bits(byte[] b) { d = b; }
            int Bit() { int v = p >> 3 < d.Length ? d[p >> 3] >> (7 - (p & 7)) & 1 : 1; p++; return v; }
            public int Get(int n) { int v = 0; while (n-- > 0) v = v << 1 | Bit(); return v; }
            // petit nombre signé : zéros comptés puis k bits ; très grand : 18 bits tels quels
            public int Rice(int k) { int q = 0; while (q < 20 && Bit() == 0) q++; int u = q < 20 ? q << k | Get(k) : Get(18); return (u >> 1) ^ -(u & 1); }
        }
        static readonly int[] Quarter = { 16, 19, 23, 27 }; static int Step(int s) { return s == 0 ? 0 : Quarter[s & 3] << (s >> 2) >> 4; }      // pas d'arrondi : un quart d'octave par cran ; 0 = silence
        // longueur des petits nombres : suit la moyenne des derniers (m = 16 fois cette moyenne)
        static int Wide(int m) { int k = 0; while (k < 14 && (24 << k) < m) k++; return k; } static int Follow(int m, int q) { return m + (q < 0 ? -2 * q - 1 : 2 * q) - (m >> 4); }

        // le prédicteur d'une trame : 16 coefficients de réflexion, plus fins au début ; toujours stable, calculé en entiers
        static readonly int[] KBits = { 7, 7, 6, 6, 6, 6, 5, 5, 5, 5, 5, 5, 4, 4, 4, 4 }; static readonly int[][] KVal = MakeK();
        static int[][] MakeK() { int[][] t = new int[8][]; for (int b = 4; b < 8; b++) { int h = 1 << (b - 1); t[b] = new int[2 * h]; for (int i = 0; i < 2 * h; i++) t[b][i] = (int)Math.Round(32768 * Math.Sin(Math.PI / 2 * (i - h + 0.5) / h)); } return t; }
        static int[] Coefs(int[] code)
        {
            long[] a = new long[P], t = new long[P]; for (int m = 0; m < P; m++) { long k = KVal[KBits[m]][code[m]]; for (int i = 0; i < m; i++) t[i] = a[i] - (k * a[m - 1 - i] >> 15); for (int i = 0; i < m; i++) a[i] = t[i]; a[m] = k << 5; }
            int[] c = new int[P]; for (int i = 0; i < P; i++) c[i] = (int)(a[i] + 32 >> 6); return c;      // 14 bits après la virgule
        }
        static int Guess(int[] c, int[] y, int i) { long s = 8192; for (int t = 0; t < P; t++) s += (long)c[t] * y[i - 1 - t]; return (int)(s >> 14); }
        static int Clip(int v) { return v > 32767 ? 32767 : v < -32768 ? -32768 : v; }

        // y : P zéros, puis le son à 24 kHz
        static int[] Unpack(byte[] d, int n)
        {
            Bits b = new Bits(d); int[] y = new int[P + n], s = new int[Frame / Part], code = new int[P]; int m = 32;
            for (int f = 0; f < n; f += Frame)
            {
                int any = 0; for (int i = 0; i < s.Length; i++) any |= s[i] = b.Get(6); if (any == 0) continue; for (int i = 0; i < P; i++) code[i] = b.Get(KBits[i]); int[] c = Coefs(code);
                for (int i = f; i < Math.Min(n, f + Frame); i++) { int st = Step(s[(i - f) / Part]), q = 0; if (st > 0) { q = b.Rice(Wide(m)); m = Follow(m, q); } y[P + i] = st == 0 ? 0 : Clip(Guess(c, y, P + i) + q * st); }
            }
            return y;
        }
        // 24 -> 48 kHz : un échantillon sur deux est déjà là, l'autre est calculé à partir des 48 voisins
        const int Side = 24; static readonly double[] Half = MakeHalf();
        static double[] MakeHalf() { double[] h = new double[Side]; double t = 0; for (int i = 0; i < Side; i++) { double u = i + 0.5; h[i] = Math.Sin(Math.PI * u) / (Math.PI * u) * Kaiser(u / Side, 7); t += 2 * h[i]; } for (int i = 0; i < Side; i++) h[i] /= t; return h; }
        static double Kaiser(double u, double beta) { return u >= 1 ? 0 : Bessel(beta * Math.Sqrt(1 - u * u)) / Bessel(beta); } static double Bessel(double x) { double s = 1, t = 1; for (int k = 1; k < 30; k++) { t *= x / 2 / k * (x / 2 / k); s += t; } return s; }
        static short[] Double(int[] y, int count)
        {
            int n = y.Length - P; short[] r = new short[count]; for (int i = 0; i < count; i++)
            {
                int j = i >> 1; if ((i & 1) == 0) { r[i] = (short)y[P + j]; continue; } double v = 0; for (int k = 0; k < Side; k++) { int a = j - k, z = j + 1 + k; if (a >= 0) v += Half[k] * y[P + a]; if (z < n) v += Half[k] * y[P + z]; } r[i] = (short)Clip((int)Math.Round(v));
            }
            return r;
        }
    }
}
