using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SDRLink
{
    // Ordres parlés (1.90, repris de HamRadioLink) : les mots de chaque langue, et ses nombres.
    // « | » sépare plusieurs façons de dire ; « * » marque la place du nom ou de la valeur (« turn * off », « schalte * aus »).
    public class VoicePack
    {
        public string Code;
        public string Show, Put, Up, Down, TurnOn, TurnOff, On, Off;      // demander, régler, augmenter, baisser, mettre en marche, arrêter ; marche, arrêt après le nom
        public string Mode, Go, Band, Freq, Higher, Lower, Place;         // devant un mode ; devant une bande ou un VFO ; « * mètres » ; devant une fréquence ; « monte de * » ; « aller sur * » (une touche, une fenêtre)
        public string Article, To, By, And = "", Minus;                   // articles permis devant un nom ; « à » ; « de » (baisse de 10) ; mot entre centaines et unités
        public string Yes, No, Repeat, Quiet, Help, Undo, Units, Drop; public string[] Modes;      // Units : « nom français=façons de dire » ; Drop : petits mots sans importance
        public bool Wide;                                                 // langue parlée aussi en Amérique : limites de bandes les plus larges
        string[] ones, tens, hundred; string thousand, thousands, hundredWord;
        static readonly Dictionary<string, VoicePack> all = new Dictionary<string, VoicePack>();
        public static VoicePack Get(string code) { lock (all) { VoicePack p; if (!all.TryGetValue(code, out p)) { p = Make(code); p.Code = code; p.Ready(); all[code] = p; } return p; } }
        static VoicePack Make(string code) { switch (code) { case "fr": return Fr(); case "de": return De(); case "es": return Es(); case "it": return It(); case "pt": return Pt(); } return En(); }

        // ------------------------------------------------------------ français
        static VoicePack Fr()
        {
            VoicePack p = new VoicePack();
            p.Show = "donne-moi *|dis-moi *|demande *|quelle est *|quel est *"; p.Put = "mets *|règle *"; p.Up = "augmente *|monte *"; p.Down = "baisse *|diminue *|descends *"; p.TurnOn = "active *|allume *|remets *"; p.TurnOff = "coupe *|désactive *|arrête *"; p.On = "marche|en marche"; p.Off = "arrêt|à l'arrêt";
            p.Mode = "mode *|passe en *|passe en mode *|mets le mode *"; p.Go = "passe sur *|passe sur les *|va sur *|va sur les *|aller sur *|aller sur les *"; p.Band = "* mètres|bande des * mètres|bande * mètres|les * mètres"; p.Freq = "fréquence *|la fréquence *|va sur *|aller sur *|passe sur *|mets la fréquence à *"; p.Higher = "monte de *"; p.Lower = "descends de *";
            p.Place = "aller sur *|va sur *|aller à *|va à *|aller au *|va au *|aller aux *|va aux *|aller dans *|va dans *"; p.Article = "le|la|les"; p.To = "à"; p.By = "de"; p.Minus = "moins"; p.Yes = "oui|confirme"; p.No = "non"; p.Repeat = "répète"; p.Quiet = "silence|tais-toi"; p.Help = "aide"; p.Undo = "annule"; p.Drop = "le|la|les|l|du|de|des|d|en";
            p.Units = "pour cent=pour cent;megahertz=mégahertz;kilohertz=kilohertz;hertz=hertz;virgule=virgule|point";
            p.Modes = new string[] { "U S B|bande latérale supérieure", "L S B|bande latérale inférieure", "B L U|phonie", "C W|télégraphie", "A M", "F M", "R T T Y|télétype", "data|numérique" };
            p.ones = "zéro,un,deux,trois,quatre,cinq,six,sept,huit,neuf,dix,onze,douze,treize,quatorze,quinze,seize,dix-sept,dix-huit,dix-neuf".Split(','); p.tens = ",,vingt,trente,quarante,cinquante,soixante,soixante,quatre-vingt,quatre-vingt".Split(','); p.hundredWord = "cent"; p.thousand = p.thousands = "mille"; return p;
        }
        // Belgique, Suisse et Luxembourg seulement : septante, huitante, octante, nonante (ailleurs, ces mots en plus se confondraient avec les autres)
        static readonly bool Septante = Array.IndexOf(new string[] { "BE", "CH", "LU" }, RegionInfo.CurrentRegion.TwoLetterISORegionName) >= 0;
        // ------------------------------------------------------------ anglais
        static VoicePack En()
        {
            VoicePack p = new VoicePack(); p.Wide = true;
            p.Show = "what is *|what's *|give me *|tell me *|read *"; p.Put = "set *|put *|change *"; p.Up = "increase *|raise *|turn up *|turn * up"; p.Down = "decrease *|lower *|reduce *|turn down *|turn * down"; p.TurnOn = "turn on *|turn * on|switch on *|switch * on|enable *|activate *"; p.TurnOff = "turn off *|turn * off|switch off *|switch * off|disable *"; p.On = "on"; p.Off = "off";
            p.Mode = "mode *|* mode|set mode to *|switch to *|change to *"; p.Go = "go to *|switch to *|change to *|select *"; p.Band = "* meters|* meter|* meter band"; p.Freq = "frequency *|set frequency to *|go to *|tune to *"; p.Higher = "up *|go up *|move up *|* up|* higher"; p.Lower = "down *|go down *|move down *|* down|* lower";
            p.Place = "go to *|jump to *"; p.Article = "the|my"; p.To = "to"; p.By = "by"; p.And = "and"; p.Minus = "minus"; p.Yes = "yes|confirm"; p.No = "no"; p.Repeat = "repeat|say again"; p.Quiet = "silence|be quiet"; p.Help = "help"; p.Undo = "undo|cancel"; p.Drop = "the|my|by";
            p.Units = "watts=watts|watt;pour cent=percent;megahertz=megahertz;kilohertz=kilohertz;hertz=hertz;virgule=point|decimal;decibels=decibels|D B;millisecondes=milliseconds;mots par minute=words per minute|W P M";
            p.Modes = new string[] { "U S B|upper sideband", "L S B|lower sideband", "S S B|phone", "C W|telegraphy", "A M", "F M", "R T T Y|teletype", "data|digital" };
            p.ones = "zero,one,two,three,four,five,six,seven,eight,nine,ten,eleven,twelve,thirteen,fourteen,fifteen,sixteen,seventeen,eighteen,nineteen".Split(','); p.tens = ",,twenty,thirty,forty,fifty,sixty,seventy,eighty,ninety".Split(','); p.hundredWord = "hundred"; p.thousand = "one thousand|a thousand"; p.thousands = "thousand";
            return p;
        }
        // ------------------------------------------------------------ allemand
        static VoicePack De()
        {
            VoicePack p = new VoicePack();
            p.Show = "wie ist *|was ist *|wie hoch ist *|sag mir *|nenne *|lies *"; p.Put = "stelle *|stell *|setze *"; p.Up = "erhöhe *|* erhöhen"; p.Down = "verringere *|senke *|reduziere *|* verringern|* senken"; p.TurnOn = "schalte * ein|schalte * an|* einschalten|aktiviere *"; p.TurnOff = "schalte * aus|* ausschalten|deaktiviere *"; p.On = "ein|an"; p.Off = "aus";
            p.Mode = "Betriebsart *|Modus *|schalte auf *|wechsle zu *|wechsle auf *"; p.Go = "gehe auf *|geh auf *|wechsle auf *|schalte auf *|auf *"; p.Band = "* Meter|* Meter Band"; p.Freq = "Frequenz *|Frequenz auf *|gehe auf *|geh auf *"; p.Higher = "hoch um *|rauf um *|* höher|* hoch|* rauf"; p.Lower = "runter um *|* tiefer|* runter";
            p.Place = "gehe zu *|geh zu *|gehe zur *|gehe zum *|gehe auf *|geh auf *"; p.Article = "den|die|das"; p.To = "auf"; p.By = "um"; p.Minus = "minus"; p.Yes = "ja|bestätigen"; p.No = "nein"; p.Repeat = "wiederholen|noch einmal"; p.Quiet = "Ruhe|sei still"; p.Help = "Hilfe"; p.Undo = "rückgängig|zurücknehmen"; p.Drop = "den|die|das|der|um|mir";
            p.Units = "watts=Watt;pour cent=Prozent;megahertz=Megahertz;kilohertz=Kilohertz;hertz=Hertz;virgule=Komma|Punkt;decibels=Dezibel;millisecondes=Millisekunden;mots par minute=Wörter pro Minute";
            p.Modes = new string[] { "U S B|oberes Seitenband", "L S B|unteres Seitenband", "S S B|Phonie", "C W|Telegrafie", "A M", "F M", "R T T Y|Funkfernschreiben", "Daten|digital" };
            p.ones = "null,eins,zwei,drei,vier,fünf,sechs,sieben,acht,neun,zehn,elf,zwölf,dreizehn,vierzehn,fünfzehn,sechzehn,siebzehn,achtzehn,neunzehn".Split(','); p.tens = ",,zwanzig,dreißig,vierzig,fünfzig,sechzig,siebzig,achtzig,neunzig".Split(','); p.hundredWord = "hundert"; p.thousand = "tausend|ein tausend"; p.thousands = "tausend";
            return p;
        }
        // ------------------------------------------------------------ espagnol
        static VoicePack Es()
        {
            VoicePack p = new VoicePack(); p.Wide = true;
            p.Show = "dime *|dame *|cuál es *|lee *"; p.Put = "pon *|ajusta *|fija *"; p.Up = "aumenta *|sube *"; p.Down = "baja *|reduce *|disminuye *"; p.TurnOn = "activa *|enciende *|conecta *"; p.TurnOff = "desactiva *|apaga *|quita *"; p.On = "activado|activada|encendido|encendida"; p.Off = "desactivado|desactivada|apagado|apagada";
            p.Mode = "modo *|pasa a *|cambia a *|pasa a modo *"; p.Go = "pasa a *|ve a *|cambia a *"; p.Band = "* metros|banda de * metros"; p.Freq = "frecuencia *|frecuencia a *|ve a *|sintoniza *"; p.Higher = "sube *|* arriba"; p.Lower = "baja *|* abajo";
            p.Place = "ve a *|ve al *|ir a *|ir al *"; p.Article = "el|la"; p.To = "a"; p.By = "en"; p.Minus = "menos"; p.Yes = "sí|confirma"; p.No = "no"; p.Repeat = "repite|repetir"; p.Quiet = "silencio|cállate"; p.Help = "ayuda"; p.Undo = "anula|deshacer|cancela"; p.Drop = "el|la|los|las|en|de|del";
            p.Units = "watts=vatios|vatio|watts;pour cent=por ciento;megahertz=megahercios|megahertz;kilohertz=kilohercios|kilohertz;hertz=hercios|hertz;virgule=coma|punto;decibels=decibelios;millisecondes=milisegundos;mots par minute=palabras por minuto";
            p.Modes = new string[] { "U S B|banda lateral superior", "L S B|banda lateral inferior", "S S B|fonía", "C W|telegrafía", "A M", "F M", "R T T Y|teletipo", "datos|digital" };
            p.ones = "cero,uno,dos,tres,cuatro,cinco,seis,siete,ocho,nueve,diez,once,doce,trece,catorce,quince,dieciséis,diecisiete,dieciocho,diecinueve".Split(','); p.tens = ",,veinte,treinta,cuarenta,cincuenta,sesenta,setenta,ochenta,noventa".Split(','); p.hundred = "cien,ciento,doscientos,trescientos,cuatrocientos,quinientos,seiscientos,setecientos,ochocientos,novecientos".Split(','); p.thousand = p.thousands = "mil";
            return p;
        }
        // ------------------------------------------------------------ italien
        static VoicePack It()
        {
            VoicePack p = new VoicePack();
            p.Show = "dimmi *|dammi *|qual è *|leggi *"; p.Put = "imposta *|metti *|regola *"; p.Up = "aumenta *|alza *"; p.Down = "abbassa *|riduci *|diminuisci *"; p.TurnOn = "attiva *|accendi *|inserisci *"; p.TurnOff = "disattiva *|spegni *|togli *"; p.On = "acceso|accesa|attivo"; p.Off = "spento|spenta|disattivato";
            p.Mode = "modo *|passa a *|passa in *"; p.Go = "passa a *|passa ai *|vai a *|vai ai *"; p.Band = "* metri|banda dei * metri"; p.Freq = "frequenza *|frequenza a *|vai a *|sintonizza *"; p.Higher = "sali di *|su di *|* più su"; p.Lower = "scendi di *|giù di *|* più giù";
            p.Place = "vai a *|vai al *|vai alla *|vai ai *|vai alle *|vai su *|vai sul *|vai sulla *"; p.Article = "il|lo|la"; p.To = "a"; p.By = "di"; p.Minus = "meno"; p.Yes = "sì|conferma"; p.No = "no"; p.Repeat = "ripeti"; p.Quiet = "silenzio"; p.Help = "aiuto"; p.Undo = "annulla"; p.Drop = "il|lo|la|l|i|gli|le|di|del|dello|della|dell|dei|d";
            p.Units = "watts=watt;pour cent=per cento;megahertz=megahertz;kilohertz=kilohertz;hertz=hertz;virgule=virgola|punto;decibels=decibel;millisecondes=millisecondi;mots par minute=parole al minuto";
            p.Modes = new string[] { "U S B|banda laterale superiore", "L S B|banda laterale inferiore", "S S B|fonia", "C W|telegrafia", "A M", "F M", "R T T Y|telescrivente", "dati|digitale" };
            p.ones = "zero,uno,due,tre,quattro,cinque,sei,sette,otto,nove,dieci,undici,dodici,tredici,quattordici,quindici,sedici,diciassette,diciotto,diciannove".Split(','); p.tens = ",,venti,trenta,quaranta,cinquanta,sessanta,settanta,ottanta,novanta".Split(','); p.hundredWord = "cento"; p.thousand = "mille"; p.thousands = "mila";
            return p;
        }
        // ------------------------------------------------------------ portugais du Brésil (le seul que Windows sache écouter)
        static VoicePack Pt()
        {
            VoicePack p = new VoicePack(); p.Wide = true;
            p.Show = "diga *|me diga *|qual é *|leia *"; p.Put = "ajuste *|ajusta *|coloque *"; p.Up = "aumente *|aumenta *"; p.Down = "abaixe *|abaixa *|diminua *|reduza *"; p.TurnOn = "ligue *|liga *|ative *|ativa *"; p.TurnOff = "desligue *|desliga *|desative *|desativa *"; p.On = "ligado|ligada|ativado"; p.Off = "desligado|desligada|desativado";
            p.Mode = "modo *|passe para *|mude para *"; p.Go = "passe para *|mude para *|vá para *"; p.Band = "* metros|faixa de * metros|banda de * metros"; p.Freq = "frequência *|frequência para *|vá para *|sintonize *"; p.Higher = "suba *|sobe *|* acima"; p.Lower = "desça *|desce *|* abaixo";
            p.Place = "vá para *|ir para *|vá em *"; p.Article = "o|a"; p.To = "para"; p.By = "em"; p.And = "e"; p.Minus = "menos"; p.Yes = "sim|confirma"; p.No = "não"; p.Repeat = "repita|repetir"; p.Quiet = "silêncio"; p.Help = "ajuda"; p.Undo = "desfaça|desfazer|cancele"; p.Drop = "o|a|os|as|do|da|de|em|me";
            p.Units = "watts=watts|watt;pour cent=por cento;megahertz=megahertz;kilohertz=quilohertz|kilohertz;hertz=hertz;virgule=vírgula|ponto;decibels=decibéis;millisecondes=milissegundos;mots par minute=palavras por minuto";
            p.Modes = new string[] { "U S B|banda lateral superior", "L S B|banda lateral inferior", "S S B|fonia", "C W|telegrafia", "A M", "F M", "R T T Y|teletipo", "dados|digital" };
            p.ones = "zero,um,dois,três,quatro,cinco,seis,sete,oito,nove,dez,onze,doze,treze,quatorze,quinze,dezesseis,dezessete,dezoito,dezenove".Split(','); p.tens = ",,vinte,trinta,quarenta,cinquenta,sessenta,setenta,oitenta,noventa".Split(','); p.hundred = "cem,cento,duzentos,trezentos,quatrocentos,quinhentos,seiscentos,setecentos,oitocentos,novecentos".Split(','); p.thousand = p.thousands = "mil";
            return p;
        }

        // ------------------------------------------------------------ nombres : nombre -> mots
        // façons de dire un nombre de 0 à 99, la plus courante d'abord
        public List<string> Low(int n)
        {
            List<string> r = new List<string>(); int d = n / 10, u = n % 10; if (n < 20) r.Add(ones[n]);
            else if (Code == "fr")
            {
                int v = d == 7 || d == 9 ? u + 10 : u; r.Add(v == 0 ? tens[d] + (d == 8 ? "s" : "") : tens[d] + ((v == 1 || v == 11) && d < 8 ? " et " : "-") + ones[v]);
                if (Septante && d >= 7) foreach (string b in d == 7 ? new string[] { "septante" } : d == 8 ? new string[] { "huitante", "octante" } : new string[] { "nonante" }) r.Add(b + (u == 0 ? "" : u == 1 ? " et un" : "-" + ones[u]));
            }
            else if (u == 0) r.Add(tens[d]);
            else switch (Code)
            {
                case "de": r.Add((u == 1 ? "ein" : ones[u]) + "und" + tens[d]); break;
                case "es": if (d == 2) r.Add("veinti" + (u == 2 ? "dós" : u == 3 ? "trés" : u == 6 ? "séis" : ones[u])); else r.Add(tens[d] + " y " + ones[u]); if (u == 1) r.Add(d == 2 ? "veintiún" : tens[d] + " y un"); break;
                case "it": r.Add((u == 1 || u == 8 ? tens[d].Substring(0, tens[d].Length - 1) : tens[d]) + (u == 3 ? "tré" : ones[u])); break;
                case "pt": r.Add(tens[d] + " e " + ones[u]); break;
                default: r.Add(tens[d] + " " + ones[u]); break;
            }
            string more = Code == "en" ? (n == 0 ? "oh" : "") : Code == "de" ? (n == 1 ? "ein" : n == 2 ? "zwo" : "") : Code == "fr" ? "" : Code == "es" || Code == "it" ? (n == 1 ? "un" : "") : n == 1 ? "uma" : n == 2 ? "duas" : n == 6 ? "meia" : n == 14 ? "catorze" : ""; if (more.Length > 0) r.Add(more); return r;
        }
        // k centaines : seules (« cien », « cem »), ou suivies de quelque chose (« ciento », « cento »)
        public string Hundreds(int k, bool alone) { if (hundred != null) return k == 1 ? hundred[alone ? 0 : 1] : hundred[k]; return k == 1 ? (Code == "it" || Code == "fr" ? hundredWord : Code == "de" ? "hundert|ein hundert" : "one hundred|a hundred|hundred") : ones[k] + " " + hundredWord; }
        public string OneThousand { get { return thousand; } } public string Thousands { get { return thousands; } } public string HundredWord { get { return hundredWord; } }
        static string First(string list) { int i = list.IndexOf('|'); return i < 0 ? list : list.Substring(0, i); }
        // nombre de 0 à 9999, la façon la plus courante
        public string Spell(int n)
        {
            if (n < 100) return Low(n)[0]; string link = And.Length > 0 && Code == "pt" ? " " + And + " " : " "; if (n < 1000) return First(Hundreds(n / 100, n % 100 == 0)) + (n % 100 == 0 ? "" : link + Low(n % 100)[0]);
            return (n < 2000 ? First(thousand) : ones[n / 1000] + " " + thousands) + (n % 1000 == 0 ? "" : " " + Spell(n % 1000));
        }
        public string SpellAll(string s) { return Regex.Replace(s, @"\d+", delegate(Match m) { int n; return int.TryParse(m.Value, out n) && n < 10000 ? Spell(n) : m.Value; }); }

        // ------------------------------------------------------------ texte reconnu -> mots simples : minuscules sans accents, petits mots retirés, sigles recollés (« U S B » = « usb »), unités sous leur nom interne, « à » = « @ »
        HashSet<string> drop, to; List<KeyValuePair<string, string>> units; Dictionary<string, int> low, high;
        static string Bare(string w) { StringBuilder b = new StringBuilder(); foreach (char c in w.ToLowerInvariant().Replace("ß", "ss").Normalize(NormalizationForm.FormD)) if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(c)) b.Append(c); return b.ToString(); }
        public string Fold(string s)
        {
            StringBuilder b = new StringBuilder(" "); bool prev = false;
            foreach (string w in (s ?? "").Replace('’', ' ').Replace('\'', ' ').Replace('-', ' ').Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                bool one = w.Length == 1 && char.IsUpper(w[0]); string k = Bare(w); if (k.Length == 0) continue; if (!one && to.Contains(k)) { b.Append("@ "); prev = false; continue; } if (!one && drop.Contains(k)) { prev = false; continue; }      // « A » d'un sigle, mais « a » petit mot
                if (hundredWord != null && Code != "en" && Code != "fr" && k.Length > hundredWord.Length) k = k.Replace(hundredWord, " " + hundredWord + " ").Trim(); if (one && prev) b.Length--; b.Append(k).Append(' '); prev = one;
            }
            string t = b.ToString(); if (units != null) foreach (KeyValuePair<string, string> u in units) t = t.Replace(u.Key, u.Value); return t.Trim();
        }
        void Ready()
        {
            drop = new HashSet<string>(Array.ConvertAll(Drop.Split('|'), Bare)); to = new HashSet<string>(Array.ConvertAll(To.Split('|'), Bare)); List<KeyValuePair<string, string>> l = new List<KeyValuePair<string, string>>();
            foreach (string p in Units.Split(';')) { int i = p.IndexOf('='); foreach (string s in p.Substring(i + 1).Split('|')) l.Add(new KeyValuePair<string, string>(" " + Fold(s) + " ", " " + p.Substring(0, i) + " ")); } l.Sort(delegate(KeyValuePair<string, string> a, KeyValuePair<string, string> z) { return z.Key.Length.CompareTo(a.Key.Length); });
            low = new Dictionary<string, int>(); for (int n = 0; n < 100; n++) foreach (string s in Low(n)) low[Fold(s)] = n; high = new Dictionary<string, int>(); if (hundred != null) for (int k = 0; k < 10; k++) high[Fold(hundred[k])] = Math.Max(1, k); units = l;
        }
        // une liste de mots ou de tournures, simplifiés une seule fois ; la plus longue d'abord
        readonly Dictionary<string, string[]> keys = new Dictionary<string, string[]>();
        string[] Keys(string list)
        {
            lock (keys) { string[] k; if (keys.TryGetValue(list, out k)) return k; List<string> l = new List<string>(); foreach (string s in list.Split('|')) { int i = s.IndexOf('*'); l.Add(i < 0 ? Fold(s) : Fold(s.Substring(0, i)) + "*" + Fold(s.Substring(i + 1))); } l.Sort(delegate(string a, string z) { return z.Length.CompareTo(a.Length); }); return keys[list] = l.ToArray(); }
        }
        public bool Is(string t, string list) { return Array.IndexOf(Keys(list), t) >= 0; }
        // la phrase suit-elle une de ces tournures ? t devient ce qui est à la place de « * »
        public bool Fit(ref string t, string list)
        {
            foreach (string k in Keys(list))
            {
                int i = k.IndexOf('*'); string a = k.Substring(0, i), z = k.Substring(i + 1), x = t; if (a.Length > 0) { if (!x.StartsWith(a + " ", StringComparison.Ordinal)) continue; x = x.Substring(a.Length + 1); } if (z.Length > 0) { if (!x.EndsWith(" " + z, StringComparison.Ordinal)) continue; x = x.Substring(0, x.Length - z.Length - 1); }
                if (x.Length > 0) { t = x; return true; }
            }
            return false;
        }

        // ------------------------------------------------------------ mots -> nombre. Les mots a à z (exclu) forment-ils exactement un nombre ? Rend -1 si non
        int Two(List<string> m, int a, int z) { int v; return z > a && z - a < 5 && low.TryGetValue(string.Join(" ", m.GetRange(a, z - a).ToArray()), out v) ? v : -1; }
        int Skip(List<string> m, int i, int z) { return And.Length > 0 && i < z - 1 && m[i] == And ? i + 1 : i; }
        public int Num(List<string> m, int a, int z)
        {
            if (z <= a) return -1; int v; if (z - a == 1 && m[a].Length < 6 && int.TryParse(m[a], out v)) return v;
            for (int i = a; i < z; i++) if (m[i] == thousands || (m[i] == thousand && i == a)) { int g = i == a || (i == a + 1 && m[a] == "a") ? 1 : Num(m, a, i), r = i + 1 == z ? 0 : Num(m, Skip(m, i + 1, z), z); return g < 1 || g > 999 || r < 0 || r > 999 || (i + 1 < z && r == 0) ? -1 : g * 1000 + r; }
            if (hundred != null) { int h; if (!high.TryGetValue(m[a], out h)) return Two(m, a, z); int r = a + 1 == z ? 0 : Two(m, Skip(m, a + 1, z), z); return r < 0 || (a + 1 < z && r == 0) ? -1 : h * 100 + r; }
            for (int i = a; i < z; i++) if (m[i] == hundredWord) { int g = i == a || (i == a + 1 && m[a] == "a") ? 1 : Two(m, a, i), r = i + 1 == z ? 0 : Two(m, Skip(m, i + 1, z), z); return g < 1 || (g > 9 && (Code != "en" || g % 10 == 0)) || r < 0 || (i + 1 < z && r == 0) ? -1 : g * 100 + r; }      // « twenty four hundred » = 2400
            return Two(m, a, z);
        }
        // nombre de mégahertz ou de mètres : en anglais, « one forty four » = 144, « four thirty two » = 432, « one sixty » = 160
        public int Mega(List<string> m, int a, int z) { int v = Num(m, a, z); if (v >= 0 || Code != "en" || z - a < 2) return v; int h = Two(m, a, a + 1), r = Two(m, a + 1, z); return h > 0 && h < 10 && r > 9 ? h * 100 + r : -1; }
        public List<string> MegaWays(int n) { if (n < 100) return Low(n); List<string> r = new List<string>(); foreach (string h in Hundreds(n / 100, n % 100 == 0).Split('|')) r.Add(h + (n % 100 == 0 ? "" : (Code == "pt" ? " e " : " ") + Low(n % 100)[0])); if (Code == "en" && n % 100 > 9) r.Add(ones[n / 100] + " " + Low(n % 100)[0]); return r; }
    }
}
