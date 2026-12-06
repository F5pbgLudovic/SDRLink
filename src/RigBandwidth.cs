using System;
using System.Globalization;

namespace SDRLink
{
    // Bande passante de réception (1.72) : interface facultative des postes qui savent la régler.
    // hz = largeur voulue ; mode = mode du poste à ce moment (Modes.*). Le poste prend la largeur la plus proche qu'il connaît.
    public interface IRigBandwidth
    {
        void SetBandwidth(int hz, string mode);
    }

    // Commandes de largeur par famille de postes, d'après les tables de Hamlib (newcat.c, ft2000.c, icom.c, ts590.c,
    // ts480.c, ts2000.c, k3.c) ; la valeur la plus proche est choisie (Hamlib prend la suivante plus large).
    // Jamais essayé sur un vrai poste (1.72).
    public static class RigBandwidth
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static bool IsSsb(string m) { return m == Modes.LSB || m == Modes.USB; }
        static bool IsNarrowFamily(string m) { return m == Modes.CW || m == Modes.CWR || m == Modes.RTTY || m == Modes.RTTYR || m == Modes.DATAL || m == Modes.DATAU; }

        // Rang (1..n) de la valeur la plus proche ; table[0] inutilisé ; 0 dans la table = rang absent.
        public static int Nearest(int[] table, int hz)
        {
            int best = -1;
            for (int i = 1; i < table.Length; i++)
                if (table[i] > 0 && (best < 0 || Math.Abs(table[i] - hz) < Math.Abs(table[best] - hz))) best = i;
            return best;
        }

        // Valeur la plus proche d'une liste simple.
        static int NearestValue(int[] list, int hz)
        {
            int best = list[0];
            foreach (int v in list) if (Math.Abs(v - hz) < Math.Abs(best - hz)) best = v;
            return best;
        }

        // ---------------------------------------------------------------- Yaesu (protocole « newcat »)
        static readonly int[] YSsb950 = { 0, 200, 400, 600, 850, 1100, 1350, 1500, 1650, 1800, 1950, 2100, 2250, 2400, 2450, 2500, 2600, 2700, 2800, 2900, 3000 };
        static readonly int[] YCw950 = { 0, 0, 0, 100, 200, 300, 400, 500, 800, 1200, 1400, 1700, 2000, 2400 };
        static readonly int[] YSsb1200 = { 0, 200, 400, 600, 850, 1100, 1350, 1500, 1650, 1800, 1950, 2100, 2200, 2300, 2400, 2500, 2600, 2700, 2800, 2900, 3000, 3200, 3400, 3600, 3800, 4000 };
        static readonly int[] YSsb5000 = { 0, 200, 400, 600, 850, 1100, 1350, 1500, 1650, 1800, 1950, 2100, 2250, 2400, 0, 2500, 2600, 2700, 2800, 2900, 3000, 3200, 3400, 3600, 3800, 4000 };
        static readonly int[] YCw1200 = { 0, 50, 100, 150, 200, 250, 300, 350, 400, 450, 500, 800, 1200, 1400, 1700, 2000, 2400 };
        static readonly int[] YSsb991 = { 0, 200, 400, 600, 850, 1100, 1350, 1500, 1650, 1800, 1950, 2100, 2200, 2300, 2400, 2500, 2600, 2700, 2800, 2900, 3000, 3200 };
        static readonly int[] YCw991 = { 0, 50, 100, 150, 200, 250, 300, 350, 400, 450, 500, 800, 1200, 1400, 1700, 2000, 2400, 3000 };
        static readonly int[] YSsb101 = { 0, 300, 400, 600, 850, 1100, 1200, 1500, 1650, 1800, 1950, 2100, 2200, 2300, 2400, 2500, 2600, 2700, 2800, 2900, 3000, 3200, 3500, 4000 };
        static readonly int[] YSsbFtx1 = { 0, 300, 400, 600, 850, 1100, 1200, 1500, 1650, 1800, 1950, 2100, 2250, 2400, 2450, 2500, 2600, 2700, 2800, 2900, 3000, 3200, 3500, 4000 };
        static readonly int[] YCw101 = { 0, 50, 100, 150, 200, 250, 300, 350, 400, 450, 500, 600, 800, 1200, 1400, 1700, 2000, 2400, 3000, 3200, 3500, 4000 };
        static readonly int[] YSsb2000 = { 0, 400, 600, 800, 1000, 1200, 1400, 1600, 1800, 1900, 2000, 2100, 2150, 2200, 2300, 2350, 2400, 2500, 2600, 2700, 2800, 2900, 3000, 3100, 3200, 3300, 3400, 3500, 3600, 3700, 3800, 4000 };
        static readonly int[] YCw2000 = { 0, 50, 100, 150, 200, 350, 500, 700, 900, 1100, 1300, 1500, 1700, 1900, 2100, 2300, 2400, 2500, 2600, 2700, 2800, 2900, 3000, 3100, 3200, 3300, 3400, 3500, 3600, 3700, 3800, 4000 };
        static readonly int[] YRtty2000 = { 0, 50, 100, 150, 200, 220, 240, 260, 300, 325, 350, 375, 400, 420, 450, 475, 500, 600, 700, 800, 900, 1000, 1100, 1200, 1300, 1400, 1550, 1700, 1850, 2000, 2200, 2400 };
        // FT-450 et FTdx9000 : pas de table publiée, trois réglages seulement (Hamlib).
        static readonly int[] YSsb450 = { 0, 0, 0, 0, 0, 0, 0, 0, 1800, 0, 0, 0, 0, 0, 0, 0, 2400, 0, 0, 0, 0, 0, 0, 0, 0, 3000 };
        static readonly int[] YCw450 = { 0, 0, 0, 0, 0, 0, 500, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1800, 0, 0, 0, 0, 0, 0, 0, 2400 };

        static bool Has(string model, params string[] names) { foreach (string n in names) if (model == n) return true; return false; }

        // Commandes à envoyer (dans l'ordre), ou null si ce poste / ce mode n'a pas de réglage connu.
        public static string[] Yaesu(string model, string mode, int hz)
        {
            model = model ?? "";
            bool ssb = IsSsb(mode), nar = IsNarrowFamily(mode);
            bool naModel = Has(model, "FT-950", "FT-891", "FT-991/991A", "FTdx1200", "FTdx3000", "FTdx5000");
            if (mode == Modes.AM || mode == Modes.FM)
            {
                if (model == "FT-2000") return null;
                int normal = mode == Modes.AM ? (model == "FT-991/991A" ? 9000 : 6000) : (model == "FT-991/991A" ? 16000 : 12000);
                return new[] { hz < normal * 3 / 4 ? "NA01;" : "NA00;" };
            }
            if (!ssb && !nar) return null;
            int[] t;
            string pre;
            switch (model)
            {
                case "FT-950": t = ssb ? YSsb950 : YCw950; pre = "SH0"; break;
                case "FTdx1200": case "FTdx3000": t = ssb ? YSsb1200 : YCw1200; pre = "SH0"; break;
                case "FTdx5000": t = ssb ? YSsb5000 : YCw1200; pre = "SH0"; break;
                case "FT-991/991A": t = ssb ? YSsb991 : YCw991; pre = "SH0"; break;
                case "FT-891": t = ssb ? YSsb991 : YCw991; pre = "SH01"; break;
                case "FTdx101D/MP": case "FTdx10": case "FT-710": t = ssb ? YSsb101 : YCw101; pre = "SH00"; break;
                case "FTX-1": t = ssb ? YSsbFtx1 : YCw101; pre = "SH00"; break;
                case "FT-2000": t = ssb ? YSsb2000 : (mode == Modes.RTTY || mode == Modes.RTTYR) ? YRtty2000 : YCw2000; pre = "SH0"; break;
                case "FT-450/450D": case "FTdx9000": t = ssb ? YSsb450 : YCw450; pre = "SH0"; break;
                default: return null;
            }
            int i = Nearest(t, hz);
            if (i < 1) return null;
            string sh = pre + i.ToString("00", Inv) + ";";
            if (model == "FT-2000") return new[] { "NA00;", sh };
            if (naModel) return new[] { hz <= (ssb ? 1800 : 500) ? "NA01;" : "NA00;", sh };
            return new[] { sh };
        }

        // ---------------------------------------------------------------- Kenwood et Elecraft
        static readonly int[] KCw590 = { 50, 80, 100, 150, 200, 250, 300, 400, 500, 600, 1000, 1500, 2000, 2500 };
        static readonly int[] KRtty = { 250, 500, 1000, 1500 };
        static readonly int[] KSh590 = { 1000, 1200, 1400, 1600, 1800, 2000, 2200, 2400, 2600, 2800, 3000, 3400, 4000, 5000 };   // rang 00..13
        static readonly int[] KShAm = { 2500, 3000, 4000, 5000 };
        static readonly int[] KCw480 = { 50, 80, 100, 150, 200, 300, 400, 500, 600, 1000, 2000 };
        static readonly int[] KSh2000 = { 1400, 1600, 1800, 2000, 2200, 2400, 2600, 2800, 3000, 3400, 4000, 5000 };

        static int IndexOfNearest(int[] list, int hz) { int v = NearestValue(list, hz); return Array.IndexOf(list, v); }

        public static string Kenwood(string model, bool elecraft, bool vfoB, string mode, int hz)
        {
            model = model ?? "";
            if (elecraft)
            {
                if (model == "K2") return null;
                int v = Math.Max(1, Math.Min(9999, (hz + 5) / 10));
                return (vfoB ? "BW$" : "BW") + v.ToString("0000", Inv) + ";";
            }
            bool cw = mode == Modes.CW || mode == Modes.CWR, rtty = mode == Modes.RTTY || mode == Modes.RTTYR;
            bool ssb = IsSsb(mode) || mode == Modes.DATAL || mode == Modes.DATAU;
            switch (model)
            {
                case "TS-590S/SG":
                    if (cw) return "FW" + NearestValue(KCw590, hz).ToString("0000", Inv) + ";";
                    if (rtty) return "FW" + NearestValue(KRtty, hz).ToString("0000", Inv) + ";";
                    if (ssb) return "SH" + IndexOfNearest(KSh590, hz).ToString("00", Inv) + ";";
                    if (mode == Modes.AM) return "SH" + IndexOfNearest(KShAm, hz / 2).ToString("00", Inv) + ";";
                    return null;
                case "TS-480":
                    if (cw) return "FW" + NearestValue(KCw480, hz).ToString("0000", Inv) + ";";
                    if (rtty) return "FW" + NearestValue(KRtty, hz).ToString("0000", Inv) + ";";
                    if (ssb) return "SH" + IndexOfNearest(KSh590, hz).ToString("00", Inv) + ";";
                    if (mode == Modes.AM) return "SH" + IndexOfNearest(KShAm, hz / 2).ToString("00", Inv) + ";";
                    return null;
                case "TS-2000": case "TS-B2000":
                    if (cw) return "FW" + NearestValue(KCw480, hz).ToString("0000", Inv) + ";";
                    if (ssb) return "SH" + IndexOfNearest(KSh2000, hz).ToString("00", Inv) + ";";
                    if (mode == Modes.AM) return "SH" + IndexOfNearest(KShAm, hz / 2).ToString("00", Inv) + ";";
                    return null;
                case "TS-570":
                    if (cw || rtty) return "FW" + Math.Max(50, Math.Min(9999, hz)).ToString("0000", Inv) + ";";
                    return null;
                case "TS-870S":
                    if (cw || rtty) return "FW" + Math.Max(5, Math.Min(9999, hz / 10)).ToString("0000", Inv) + ";";
                    return null;
            }
            return null;
        }

        // ---------------------------------------------------------------- Icom (CI-V 1A 03 : largeur du filtre FI en cours)
        // Rang : 50 Hz par pas jusqu'à 500 Hz (00 à 09), puis 100 Hz par pas (10 = 600 Hz … 40 = 3600 Hz) ; AM : 200 Hz par
        // pas (00 = 200 Hz … 49 = 10 kHz). FM : pas de commande. IC-7200 : sous-commande 02. Postes sans DSP : refus du poste.
        public static byte[] Icom(string model, string mode, int hz)
        {
            model = model ?? "";
            if (model.StartsWith("Xiegu", StringComparison.Ordinal) || model.StartsWith("G90", StringComparison.Ordinal) || model.StartsWith("X", StringComparison.Ordinal)) return null;
            int idx;
            if (mode == Modes.FM) return null;
            if (mode == Modes.AM) idx = Math.Max(0, Math.Min(49, (int)Math.Round(hz / 200.0) - 1));
            else if (hz <= 525) idx = Math.Max(0, Math.Min(9, (int)Math.Round(hz / 50.0) - 1));
            else idx = Math.Max(10, Math.Min(40, (int)Math.Round(hz / 100.0) + 4));
            byte bcd = (byte)(((idx / 10) << 4) | (idx % 10));
            return new byte[] { 0x1A, (byte)(model == "IC-7200" ? 0x02 : 0x03), bcd };
        }

        // ---------------------------------------------------------------- TCI : bords du filtre (Hz) autour de la porteuse
        // Bande latérale : 100 Hz à 100 + largeur (négatifs en LSB / DIGL) ; CW, AM, FM : centré.
        public static void TciEdges(string mode, int hz, out int lo, out int hi)
        {
            bool lower = mode == Modes.LSB || mode == Modes.DATAL || mode == Modes.RTTY;
            bool side = lower || mode == Modes.USB || mode == Modes.DATAU || mode == Modes.RTTYR;
            if (side) { lo = 100; hi = 100 + hz; if (lower) { int t = lo; lo = -hi; hi = -t; } }
            else { lo = -hz / 2; hi = hz - hz / 2; }
        }

        // Hamlib (rigctld, wfview) : mode Hamlib du poste + largeur en Hz.
        public static string HamlibCommand(string hamlibMode, int hz)
        {
            return hamlibMode == null ? null : "M " + hamlibMode + " " + hz.ToString(Inv);
        }
    }
}
