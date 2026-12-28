using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SDRLink
{
    // Un ordre parlé, compris : quoi faire et avec quelle valeur.
    public class VoiceOrder
    {
        public enum Act { Read, Volume, Vary, Run, Switch, Freq, Shift, Mode, Band, Go, Talk }
        public Act Do; public string What = "";      // Read : commande de la voix (« v-freq »…) ; Run, Switch, Go : commande de SDRLink (« notch »…) ; Mode : « usb »… ; Talk : oui, non, annule, répète, silence, aide
        public double Value; public bool Bare;       // volume, écart, 1 = marche ; Bare : « augmente le volume », sans dire de combien
        public long Hz; public bool Doubt; public int Band = -1;      // fréquence, écart ou fréquence d'arrivée dans la bande ; Doubt : les mots dits peuvent vouloir dire plusieurs fréquences
        public int Who;      // fréquence du poste (1), du WebSDR (2), non précisé (0)
        public override string ToString() { return Short() + (Who == 1 ? " [radio]" : Who == 2 ? " [websdr]" : ""); }
        string Short()            // écriture courte (journal, essais)
        {
            switch (Do) { case Act.Read: return "lire " + What; case Act.Volume: return "volume " + Value; case Act.Vary: return "volume " + (Bare ? (Value > 0 ? "+" : "-") : (Value > 0 ? "+" : "") + Value); case Act.Run: return "commande " + What; case Act.Switch: return What + (Value > 0 ? " marche" : " arrêt");
                case Act.Freq: return "fréquence " + Hz + (Doubt ? " ?" : ""); case Act.Shift: return "décaler " + Hz; case Act.Mode: return "mode " + What; case Act.Band: return "bande " + Bands.Name(Band); case Act.Go: return "aller sur " + What; }
            return "dire " + What;
        }
    }

    // Ordres parlés (1.90, repris de HamRadioLink) : les phrases attendues, données au moteur de reconnaissance de Windows (norme SRGS), et le sens de la phrase reconnue, en six langues (celles que Windows sait écouter).
    // N'y sont pas, exprès : PTT, TUNE et tout ce qui met le poste en émission.
    public class VoiceOrders
    {
        public static readonly string[] Langs = { "fr", "en", "de", "es", "it", "pt" };
        public static bool Speaks(string code) { return Array.IndexOf(Langs, code) >= 0; }

        // Commandes de SDRLink que l'on peut dire : nom de la commande (fenêtre « Raccourcis »), genre, puis les façons de dire dans chaque langue, dans l'ordre de Langs.
        // Genre : « o » = marche ou arrêt (« notch marche », « coupe le notch ») ; « i » = pareil, mais le bouton coupe (Mute : « son du poste arrêt » l'enfonce) ; « a » = action ; « p » = endroit où aller seulement.
        static readonly string[] Table = {
            "scan|o|scan;balayage|scan;scanning|Suchlauf;Scan|escaneo;búsqueda|scansione;scan|varredura;busca",
            "notch|o|notch automatique;notch|auto notch;notch|automatischer Notch;Notch|notch automático;notch|notch automatico;notch|notch automático;notch",
            "dnr|o|réducteur de bruit;D N R|noise reduction;D N R|Rauschunterdrückung;D N R|reducción de ruido;D N R|riduzione del rumore;D N R|redução de ruído;D N R",
            "mutesdr|i|son du web S D R|web S D R sound;web S D R audio|web S D R Ton|sonido del web S D R|audio del web S D R|som do web S D R",
            "muterig|i|son du poste|radio sound;radio audio|Funkgerät Ton|sonido del equipo|audio della radio|som do rádio",
            "swap|a|inverse les sons;échange les sons|swap the sound;swap the audio|Ton umschalten|intercambia los sonidos|scambia l'audio|troque os sons",
            "diversity|o|diversité|diversity|Diversity|diversidad|diversità|diversidade",
            "translate|o|traduction|translation|Übersetzung|traducción|traduzione|tradução",
            "freedv|o|free D V|free D V|free D V|free D V|free D V|free D V",
            "rec|o|enregistrement|recording|Aufnahme|grabación|registrazione|gravação",
            "syncmode|o|synchro du mode|mode sync|Betriebsart Synchronisierung|sincronización del modo|sincronizzazione del modo|sincronização do modo",
            "findmode|a|identifie le mode;cherche le mode|identify the mode;find the mode|Betriebsart erkennen|identifica el modo|identifica il modo|identifique o modo",
            "digi|a|modes numériques|digital modes|digitale Betriebsarten|modos digitales|modi digitali|modos digitais",
            "eq|a|égaliseur|equalizer|Equalizer|ecualizador|equalizzatore|equalizador",
            "save|a|mets en mémoire;enregistre la fréquence|save the frequency;store the frequency|Frequenz speichern|guarda la frecuencia|salva la frequenza|salve a frequência",
            "memories|a|mémoires|memories|Speicher|memorias|memorie|memórias",
            "qsy|a|Q S Y|Q S Y|Q S Y|Q S Y|Q S Y|Q S Y",
            "scansetup|a|réglages du scan|scan setup;scan settings|Suchlauf Einstellungen|ajustes del escaneo|impostazioni della scansione|ajustes da varredura",
            "frequp|a|un pas plus haut;pas en haut|one step up;step up|ein Schritt höher|un paso arriba|un passo su|um passo acima",
            "freqdown|a|un pas plus bas;pas en bas|one step down;step down|ein Schritt tiefer|un paso abajo|un passo giù|um passo abaixo",
            "stepup|a|pas plus grand|larger step;bigger step|größerer Schritt|paso más grande|passo più grande|passo maior",
            "stepdown|a|pas plus petit|smaller step|kleinerer Schritt|paso más pequeño|passo più piccolo|passo menor",
            "reload|a|recharge la page|reload the page|Seite neu laden|recarga la página|ricarica la pagina|recarregue a página",
            "back|a|page précédente|previous page|vorherige Seite|página anterior|pagina precedente|página anterior",
            "reinit|a|réinitialise le web S D R|reset the web S D R|web S D R zurücksetzen|reinicia el web S D R|reimposta il web S D R|reinicie o web S D R",
            "favadd|a|ajoute aux favoris|add to favorites|zu Favoriten hinzufügen|añade a favoritos|aggiungi ai preferiti|adicione aos favoritos",
            "find|a|cherche un web S D R;recherche de web S D R|find a web S D R|web S D R suchen|busca un web S D R|cerca un web S D R|procure um web S D R",
            "share|a|partage la fréquence|share the frequency|Frequenz teilen|comparte la frecuencia|condividi la frequenza|compartilhe a frequência",
            "zoomin|a|agrandis la page|enlarge the page|Seite vergrößern|agranda la página|ingrandisci la pagina|aumente a página",
            "zoomout|a|réduis la page|shrink the page|Seite verkleinern|reduce la página|riduci la pagina|diminua a página",
            "sync0|a|synchro dans les deux sens|sync both ways|Synchronisierung in beide Richtungen|sincronización en ambos sentidos|sincronizzazione nei due sensi|sincronização nos dois sentidos",
            "sync1|a|synchro du poste vers le web S D R|sync from radio to web S D R|Synchronisierung vom Funkgerät zum web S D R|sincronización del equipo al web S D R|sincronizzazione dalla radio al web S D R|sincronização do rádio para o web S D R",
            "sync2|a|synchro du web S D R vers le poste|sync from web S D R to radio|Synchronisierung vom web S D R zum Funkgerät|sincronización del web S D R al equipo|sincronizzazione dal web S D R alla radio|sincronização do web S D R para o rádio",
            "sync3|a|synchro désactivée|sync disabled|Synchronisierung deaktiviert|sincronización desactivada|sincronizzazione disattivata|sincronização desativada",
            "dark|o|mode sombre|dark mode|dunkler Modus|modo oscuro|modo scuro|modo escuro",
            "top|o|avant plan|always on top|Vordergrund|primer plano|primo piano|primeiro plano",
            "reduced|o|affichage réduit|reduced view|reduzierte Ansicht|vista reducida|vista ridotta|exibição reduzida",
            "mini|o|affichage mini|mini view|Mini Ansicht|vista mini|vista mini|exibição mini",
            "shortcuts|a|raccourcis|shortcuts|Tastenkürzel|atajos|scorciatoie|atalhos",
            "voice|a|réglages de la voix|voice settings|Spracheinstellungen|ajustes de la voz|impostazioni della voce|ajustes da voz",
            "connect|a|connecte le poste;déconnecte le poste|connect the radio;disconnect the radio|Funkgerät verbinden;Funkgerät trennen|conecta el equipo;desconecta el equipo|collega la radio;scollega la radio|conecte o rádio;desconecte o rádio",
            "favmanage|a|favoris;gère les favoris|favorites;manage favorites|Favoriten|favoritos|preferiti|favoritos",
            "keypad|a|clavier de fréquence|frequency keypad|Frequenztastatur|teclado de frecuencia|tastierino della frequenza|teclado de frequência",
            "textsize|a|taille du texte|text size|Textgröße|tamaño del texto|dimensione del testo|tamanho do texto",
            "palette|a|palette des couleurs|color palette;colour palette|Farbpalette|paleta de colores|tavolozza dei colori|paleta de cores",
            "look|a|apparence|appearance|Aussehen|apariencia|aspetto|aparência",
            "panel|a|panneau de commande|control panel|Bedienfeld|panel de control|pannello di controllo|painel de controlo",
            "impexp|a|import export|import export|Import Export|importar exportar|importa esporta|importar exportar",
            "vcom|a|port com virtuel|virtual com port|virtueller COM Port|puerto com virtual|porta com virtuale|porta com virtual",
            "tci|a|serveur T C I|T C I server|T C I Server|servidor T C I|server T C I|servidor T C I",
            "cable|a|câble virtuel|virtual cable|virtuelles Kabel|cable virtual|cavo virtuale|cabo virtual",
            "callsign|a|pseudo|callsign;call sign|Rufzeichen|indicativo|nominativo|indicativo",
            "memrecent|a|dernières mémoires|recent memories;last memories|letzte Speicher|últimas memorias|ultime memorie|últimas memórias",
            "updates|a|mises à jour|updates;check for updates|Aktualisierungen|actualizaciones|aggiornamenti|atualizações",
            "closewin|a|ferme la fenêtre;ferme|close the window;close|Fenster schließen|cierra la ventana|chiudi la finestra|feche a janela",
            "freqbox|p|case de la fréquence|frequency box|Frequenzfeld|casilla de la frecuencia|casella della frequenza|caixa da frequência",
            "urlbox|p|adresse du web S D R|web S D R address|web S D R Adresse|dirección del web S D R|indirizzo del web S D R|endereço do web S D R" };
        // « Aller sur… » seulement : les autres éléments de la fenêtre (« c-… » : listes, curseurs, nombres) et, pour ceux du dessus, le nom écrit sur le bouton. PTT et TUNE y sont : on s'y place, rien n'est appuyé.
        static readonly string[] Spots = {
            "ptt|P T T|P T T|P T T|P T T|P T T|P T T",
            "tune|tune|tune|Tune|tune|tune|tune",
            "connect|connecter;déconnecter|connect;disconnect|Verbinden;Trennen|conectar;desconectar|connetti;disconnetti|conectar;desconectar",
            "autoconnect|connexion auto;connexion automatique;connexion auto au démarrage|auto connect;auto connect at startup|automatisch verbinden|conexión automática|connessione automatica|conexão automática",
            "log|journal;ouvrir le journal|log;open log|Protokoll|registro|registro|registo",
            "panel|panneau|panel|Bedienpult|panel|pannello|painel",
            "look|look|look|Look|look|look|look",
            "palette|palette|palette|Palette|paleta|tavolozza|paleta",
            "impexp|import|import|Import|importar|importa|importar",
            "updates|vérifier les mises à jour|check updates|Aktualisierungen suchen|buscar actualizaciones|cerca aggiornamenti|procurar atualizações",
            "callsign|indicatif;pseudo call|pseudo|Spitzname|seudónimo|soprannome|apelido",
            "cable|câble;câble S D R link|cable;S D R link cable|Kabel;S D R Link Kabel|cable;cable S D R link|cavo;cavo S D R link|cabo;cabo S D R link",
            "voice|voix;la voix|voice|Stimme|voz|voce|voz",
            "vcom|port com|com port|COM Port|puerto com|porta com|porta com",
            "syncmode|synchroniser le mode|sync mode|Betriebsart synchronisieren|sincronizar el modo|sincronizza il modo|sincronizar o modo",
            "mutetx|couper le son en émission;couper le son du web S D R en émission|mute while transmitting;mute web S D R while transmitting|beim Senden stummschalten|silenciar al transmitir|silenzia in trasmissione|silenciar na transmissão",
            "notch|notch auto;D N F|D N F|D N F|D N F|D N F|D N F",
            "scansetup|conf scan;configuration du scan|scan configuration|Scan Einstellungen|configuración del escaneo|configurazione della scansione|configuração da varredura",
            "modeUSB|mode U S B;U S B|U S B mode;U S B|Betriebsart U S B;U S B|modo U S B;U S B|modo U S B;U S B|modo U S B;U S B",
            "modeLSB|mode L S B;L S B|L S B mode;L S B|Betriebsart L S B;L S B|modo L S B;L S B|modo L S B;L S B|modo L S B;L S B",
            "modeAM|mode A M;A M|A M mode;A M|Betriebsart A M;A M|modo A M;A M|modo A M;A M|modo A M;A M",
            "modeFM|mode F M;F M|F M mode;F M|Betriebsart F M;F M|modo F M;F M|modo F M;F M|modo F M;F M",
            "modeDATA|mode digi;digi|digi mode;digi|Betriebsart digi;digi|modo digi;digi|modo digi;digi|modo digi;digi",
            "modeCW|mode C W;C W|C W mode;C W|Betriebsart C W;C W|modo C W;C W|modo C W;C W|modo C W;C W",
            "save|save|save|Save|save|save|save",
            "memrecent|dernières mémoires utilisées;vingt dernières mémoires|last memories used|zuletzt benutzte Speicher|últimas memorias usadas|ultime memorie usate|últimas memórias usadas",
            "pttview|affichage P T T|P T T view|P T T Ansicht|vista P T T|vista P T T|exibição P T T",
            "go|aller;bouton aller|go;go button|Los|ir|vai|ir",
            "back|retour|back|Zurück|atrás|indietro|voltar",
            "reload|recharger|reload|Neu laden|recargar|ricarica|recarregar",
            "favadd|ajouter aux favoris|add favorite|Favorit hinzufügen|añadir a favoritos|aggiungere ai preferiti|adicionar aos favoritos",
            "favremove|retirer des favoris|remove from favorites|aus Favoriten entfernen|quitar de favoritos|rimuovi dai preferiti|remover dos favoritos",
            "favmanage|gérer les favoris|favorites manager|Favoriten verwalten|gestionar favoritos|gestisci preferiti|gerir favoritos",
            "find|rechercher des web S D R;rechercher un web S D R|find web S D R|nach web S D R suchen|buscar web S D R|cercare web S D R|procurar web S D R",
            "freedv|free D V auto|free D V auto|free D V auto|free D V auto|free D V auto|free D V auto",
            "findmode|identifier le mode;reconnaissance du mode|mode finder|Betriebsart suchen|identificar el modo|identificare il modo|identificar o modo",
            "mutesdr|mute web S D R|mute web S D R|Mute web S D R|mute web S D R|mute web S D R|mute web S D R",
            "muterig|mute T X;mute poste|mute T X;mute radio;mute T R X|Mute T X;Mute Funkgerät|mute T X;mute equipo|mute T X;mute radio|mute T X;mute rádio",
            "muteesdr|mute expert S D R|mute expert S D R|Mute expert S D R|mute expert S D R|mute expert S D R|mute expert S D R",
            "mutehdsdr|mute H D S D R|mute H D S D R|Mute H D S D R|mute H D S D R|mute H D S D R|mute H D S D R",
            "swap|inversion des sons|sound swap|Ton Umschaltung|intercambio de sonidos|scambio audio|troca dos sons",
            "rec|REC|record|REC|REC|REC|REC",
            "reinit|réinit web S D R|web S D R reset|Reset web S D R|reiniciar web S D R|reset web S D R|reiniciar web S D R",
            "eq|E Q|E Q|E Q|E Q|E Q|E Q",
            "freqbox|kilohertz;saisie de la fréquence|kilohertz|Kilohertz|kilohercios|kilohertz|quilohertz",
            "urlbox|adresse;web S D R|address;web S D R|Adresse;web S D R|dirección;web S D R|indirizzo;web S D R|endereço;web S D R",
            "c-iface|interface|interface|Schnittstelle|interfaz|interfaccia|interface",
            "c-lang|langue|language|Sprache|idioma|lingua|idioma",
            "c-sync|synchro;synchronisation|sync;synchronization|Synchronisierung|sincronización|sincronizzazione|sincronização",
            "c-offset|décalage;décalage web S D R|offset;web S D R offset|Versatz;web S D R Versatz|desfase;desfase web S D R|scostamento;scostamento web S D R|desvio;desvio web S D R",
            "c-unmute|rétablir après;délai de rétablissement|unmute delay;restore after|Verzögerung|retardo del sonido|ritardo dell'audio|atraso do som",
            "c-step|pas;pas d'accord|step;tuning step|Schritt;Schrittweite|paso;paso de sintonía|passo;passo di sintonia|passo;passo de sintonia",
            "c-bw|bande passante;B P;filtre|bandwidth;filter|Bandbreite;Filter|ancho de banda;filtro|larghezza di banda;filtro|largura de banda;filtro",
            "c-favlist|liste des favoris;liste de favoris|favorites list|Favoritenliste|lista de favoritos|elenco dei preferiti|lista de favoritos",
            "c-vol|volume;volume du web S D R|volume;web S D R volume|Lautstärke;web S D R Lautstärke|volumen;volumen del web S D R|volume;volume del web S D R|volume;volume do web S D R",
            "c-volrig|volume du poste|radio volume|Funkgerät Lautstärke|volumen del equipo|volume della radio|volume do rádio",
            "c-volesdr|volume expert S D R|expert S D R volume|expert S D R Lautstärke|volumen expert S D R|volume expert S D R|volume expert S D R",
            "c-volhdsdr|volume H D S D R|H D S D R volume|H D S D R Lautstärke|volumen H D S D R|volume H D S D R|volume H D S D R",
            "c-page|page du web S D R;la page|web S D R page;web page|web S D R Seite|página del web S D R|pagina del web S D R|página do web S D R" };
        // mot que l'on peut mettre devant : « aller sur la touche PTT »
        static readonly string[] Kinds = { "touche|bouton|case", "button|key|box", "Taste|Schaltfläche|Knopf", "botón|tecla|casilla", "pulsante|tasto|casella", "botão|tecla|caixa" };
        // fréquence de qui (synchro désactivée : elles sont différentes) : mots du poste, mots du WebSDR, mots de liaison
        static readonly string[][] Whos = {
            new string[] { "radio|poste|transceiver", "web S D R", "de la|du|sur la|sur le|sur|pour la|pour le" }, new string[] { "radio|rig|transceiver", "web S D R", "of the|on the|for the|on|the" }, new string[] { "Funkgerät|Radio|Transceiver", "web S D R", "vom|am|im|auf dem|für das" },
            new string[] { "equipo|radio", "web S D R", "del|de la|en el|en la" }, new string[] { "radio|transceiver", "web S D R", "della|del|sulla|sul" }, new string[] { "rádio|transceptor", "web S D R", "do|no|para o" } };
        static string WhoRule(string code) { string[] w = Whos[Array.IndexOf(Langs, code)]; return Opt(Any(w[2])) + " " + Any(w[0] + "|" + w[1]); }
        public static string WhoName(string code, int who) { return who == 2 ? "WebSDR" : Whos[Array.IndexOf(Langs, code)][0].Split('|')[0]; }
        // Enlève de la phrase « du poste », « sur le web S D R »… ; 0 : la phrase ne le dit pas
        int TakeWho(ref string t)
        {
            for (int k = 0; k < 2; k++) foreach (string s in Whos[col][k].Split('|'))
            {
                string w = " " + pk.Fold(s) + " ", x = " " + t + " "; int i = x.IndexOf(w, StringComparison.Ordinal); if (i < 0) continue;
                List<string> a = Cut(x.Substring(0, i)); HashSet<string> link = new HashSet<string>(); link.Add("@"); foreach (string l in Whos[col][2].Split('|')) foreach (string y in Cut(pk.Fold(l))) link.Add(y);
                while (a.Count > 0 && link.Contains(a[a.Count - 1])) a.RemoveAt(a.Count - 1);
                a.AddRange(Cut(x.Substring(i + w.Length))); t = string.Join(" ", a.ToArray()); return k + 1;
            }
            return 0;
        }
        // Réponse à la question « radio ou WebSDR ? »
        public int WhoOnly(string phrase) { string t = pk.Fold(pk.SpellAll(phrase ?? "")); int k = TakeWho(ref t); return t.Length == 0 ? k : 0; }
        // lectures : commande de la voix, puis les façons de la demander
        static readonly string[] Asks = {
            "v-freq|fréquence;la fréquence|frequency;what frequency|Frequenz;welche Frequenz|frecuencia;qué frecuencia|frequenza;che frequenza|frequência;qual frequência",
            "v-mode|mode;le mode|mode;what mode|Betriebsart;Modus;welche Betriebsart|modo;qué modo|modo;che modo|modo;qual modo",
            "v-band|bande;la bande|band;what band|Band;welches Band|banda;qué banda|banda;che banda|faixa;banda;qual faixa",
            "v-volume|volume;le volume|volume;the volume|Lautstärke;die Lautstärke|volumen;el volumen|volume;il volume|volume;o volume",
            "v-sdr|web S D R;le web S D R|web S D R;which web S D R|web S D R;welcher web S D R|web S D R;qué web S D R|web S D R;che web S D R|web S D R;qual web S D R",
            "v-rig|poste;état du poste;l'état du poste|radio;radio status|Funkgerät;Status des Funkgeräts|equipo;estado del equipo|radio;stato della radio|rádio;estado do rádio",
            "v-all|état complet;l'état complet|full status;status|vollständiger Status;Status|estado completo;estado|stato completo;stato|estado completo;estado",
            "v-time|heure;l'heure;quelle heure est-il|time;what time is it|Uhrzeit;wie spät ist es|hora;qué hora es|ora;che ora è;che ore sono|hora;que horas são" };
        static readonly string[] Volume = { "volume", "volume", "Lautstärke", "volumen", "volume", "volume" };
        // fréquence prise en arrivant dans une bande, kHz
        static readonly Dictionary<string, int> Usual = new Dictionary<string, int> { { "160", 1840 }, { "80", 3700 }, { "60", 5357 }, { "40", 7100 }, { "30", 10120 }, { "20", 14200 }, { "17", 18130 }, { "15", 21250 }, { "12", 24950 }, { "10", 28500 }, { "6", 50150 }, { "4", 70200 }, { "2", 144300 }, { "70cm", 432200 } };
        static readonly string[] ModeIds = { "usb", "lsb", "blu", "cw", "am", "fm", "rtty", "data" };

        class Cmd { public string Id; public char Kind; public string[] Say, Keys, Go, GoKeys; }
        class Range { public int Index, Lo, Hi, Def, Name; public bool Cm; }      // limites en kHz ; Name : 20 (mètres), 70 (centimètres)
        readonly VoicePack pk; readonly int col; readonly List<Cmd> cmds = new List<Cmd>(); readonly List<Range> bands = new List<Range>();
        public string Code { get { return pk.Code; } }

        // has : les commandes que cette version de SDRLink possède ; places : celles où « aller sur » mène
        readonly Predicate<string> place;
        public VoiceOrders(string code, Predicate<string> has, Predicate<string> place)
        {
            pk = VoicePack.Get(code); col = Array.IndexOf(Langs, code); this.place = place;
            foreach (string row in Table) { string[] c = row.Split('|'); if (!has(c[0])) continue; Cmd x = new Cmd(); x.Id = c[0]; x.Kind = c[1][0]; x.Say = c[2 + col].Split(';'); x.Keys = Array.ConvertAll(x.Say, delegate(string s) { return pk.Fold(s); }); x.Go = x.Say; x.GoKeys = x.Keys; cmds.Add(x); }
            foreach (string row in Spots)
            {
                string[] c = row.Split('|'); if (!place(c[0])) continue; string[] say = c[1 + col].Split(';'); Cmd x = cmds.Find(delegate(Cmd y) { return y.Id == c[0]; });
                if (x == null) { x = new Cmd(); x.Id = c[0]; x.Kind = 'p'; x.Say = x.Keys = x.Go = x.GoKeys = new string[0]; cmds.Add(x); }
                List<string> l = new List<string>(x.Go), k = new List<string>(x.GoKeys); foreach (string s in say) { string f = pk.Fold(s); if (!k.Contains(f)) { l.Add(s); k.Add(f); } }
                x.Go = l.ToArray(); x.GoKeys = k.ToArray(); if (x.Say.Length == 0) { x.Say = x.Go; x.Keys = x.GoKeys; }
            }
            for (int i = 0; ; i++)
            {
                string n; try { n = Bands.Name(i); } catch (IndexOutOfRangeException) { break; } int d; if (!Usual.TryGetValue(n, out d) || Bands.Hi(i) <= 0) continue; Range r = new Range(); r.Index = i; r.Lo = (int)(Bands.Lo(i) / 1000); r.Hi = (int)(Bands.Hi(i) / 1000); r.Def = d; r.Cm = Bands.IsCm(i); r.Name = r.Cm ? 70 : int.Parse(n); bands.Add(r);
            }
        }
        string[] Ask(string row) { return row.Split('|')[1 + col].Split(';'); }
        public string NameOf(string id) { Cmd c = cmds.Find(delegate(Cmd x) { return x.Id == id; }); return c != null ? c.Say[0] : id; }

        // ------------------------------------------------------------ grammaire (norme SRGS) donnée au moteur de Windows
        static string Xml(string s) { return s.Replace("&", "&amp;").Replace("<", "&lt;"); }
        static string Any(IEnumerable<string> l) { StringBuilder b = new StringBuilder("<one-of>"); foreach (string s in l) b.Append("<item>" + s + "</item>"); return b.Append("</one-of>").ToString(); }
        static string Any(string list) { return Any(Xml(list).Split('|')); }
        static string Opt(string x) { return "<item repeat=\"0-1\">" + x + "</item>"; }
        static string Ref(string rule) { return "<ruleref uri=\"#" + rule + "\"/>"; }
        class Rules { readonly StringBuilder b = new StringBuilder(); readonly HashSet<string> had = new HashSet<string>(); public string Add(string id, string body) { if (had.Add(id)) b.Append("<rule id=\"" + id + "\">" + body + "</rule>\n"); return Ref(id); } public override string ToString() { return b.ToString(); } }
        static string Head(string lang) { return "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<grammar version=\"1.0\" xml:lang=\"" + lang + "\" root=\"ordre\" mode=\"voice\" xmlns=\"http://www.w3.org/2001/06/grammar\">\n"; }
        // « turn * off » et un nom -> les phrases possibles
        static string Star(string list, string inner) { return Any(Array.ConvertAll(Xml(list).Split('|'), delegate(string p) { return p.Replace("*", inner); })); }
        static string Heads(string list) { List<string> l = new List<string>(); foreach (string p in Xml(list).Split('|')) if (p.EndsWith(" *")) l.Add(p.Substring(0, p.Length - 2)); return Any(l); }      // seulement les mots placés devant
        List<string> Lows(int a, int z) { List<string> l = new List<string>(); for (int n = a; n <= z; n++) l.AddRange(pk.Low(n)); return l; }
        string Link(string more) { return pk.And.Length > 0 ? Opt(pk.And) + " " + more : more; }
        string Unit(string fr) { foreach (string p in pk.Units.Split(';')) if (p.StartsWith(fr + "=")) return p.Substring(fr.Length + 1); return fr; }
        bool Elide { get { return pk.Code == "it" || pk.Code == "fr"; } }
        // un nom, précédé ou non d'un article ; l' devant une voyelle (français, italien)
        string Named(IEnumerable<string> say) { List<string> l = new List<string>(), v = new List<string>(); foreach (string s in say) { l.Add(Xml(s)); if (Elide && "aeiouéèêàh".IndexOf(char.ToLowerInvariant(s[0])) >= 0) v.Add("l'" + Xml(s)); } string all = Opt(Any(pk.Article)) + " " + Any(l); return v.Count == 0 ? all : Any(new string[] { all, Any(v) }); }
        string Cents(Rules r, string n99)      // de 100 à 999
        {
            List<string> l = new List<string>(); for (int k = 1; k <= 9; k++) { if (pk.Hundreds(k, true) == pk.Hundreds(k, false)) l.Add(Any(pk.Hundreds(k, true)) + " " + Opt(Link(n99))); else { l.Add(pk.Hundreds(k, true)); l.Add(pk.Hundreds(k, false) + " " + Link(n99)); } } return r.Add("n100a999", Any(l));
        }
        // kHz possibles dans une bande : « deux cent trente », « deux trente », « zéro soixante-quatorze », « zéro sept quatre »
        string Khz(Rules r, int lo, int hi)
        {
            string n99 = r.Add("n1a99", Any(Lows(1, 99))), n9 = r.Add("n0a9", Any(Lows(0, 9))), n10 = r.Add("n10a99", Any(Lows(10, 99))), zero = Any(pk.Low(0)), all; List<string> l = new List<string>();
            for (int h = lo / 100; h <= hi / 100; h++)
            {
                if (h == 0) { l.Add(zero + " " + n99); l.Add(zero + " " + zero + " " + n9); l.Add(zero + " " + n9 + " " + n9); continue; }
                all = pk.Hundreds(h, true); if (all == pk.Hundreds(h, false)) l.Add(Any(all) + " " + Opt(Link(n99))); else { l.Add(all); l.Add(pk.Hundreds(h, false) + " " + Link(n99)); } l.Add(Any(pk.Low(h)) + " " + Any(new string[] { n10, n9 + " " + n9 }));
            }
            return r.Add("k" + lo + "a" + hi, Any(l) + Opt(Xml(Unit("virgule").Split('|')[0]) + " " + Opt(zero) + " " + n99));
        }
        void Freqs(Rules r, List<string> top)
        {
            string go = Opt(Heads(pk.Freq)), sep = Any(Unit("megahertz") + "|" + Unit("virgule")), mega = Any(Unit("megahertz")), kilo = Any(Unit("kilohertz")), all = Khz(r, 0, 999), n99 = r.Add("n1a99", Any(Lows(1, 99))); List<string> ham = new List<string>(), mhz = new List<string>();
            // dans une bande amateur : MHz et kHz se suivent, sans mot entre les deux ; seuls les kHz de la bande sont attendus
            foreach (Range b in bands) for (int m = b.Lo / 1000; m <= (b.Hi - 1) / 1000; m++) ham.Add(Any(pk.MegaWays(m)) + " " + Opt(sep) + " " + Khz(r, m == b.Lo / 1000 ? b.Lo % 1000 : 0, m == b.Hi / 1000 ? Math.Min(999, b.Hi % 1000) : 999));
            // anglais : les kHz en deux nombres, « thirty eight fifty » = 3850, « seventy two hundred » = 7200
            if (pk.Code == "en") { List<string> l = new List<string>(); foreach (int m in new int[] { 18, 19, 35, 36, 37, 38, 39, 70, 71, 72 }) l.Add(pk.Low(m)[0]); ham.Add(Any(l) + " " + Any(new string[] { r.Add("n10a99", Any(Lows(10, 99))), "oh " + r.Add("n0a9", Any(Lows(0, 9))), "hundred" })); }
            for (int m = 1; m <= 60; m++) mhz.AddRange(pk.MegaWays(m)); mhz.AddRange(pk.MegaWays(70)); for (int m = 144; m <= 440; m++) if (m <= 148 || m >= 430) mhz.AddRange(pk.MegaWays(m));
            string any = r.Add("mhz", Any(mhz)), who = Opt(r.Add("cible", WhoRule(pk.Code))); go += " " + who; top.Add(r.Add("amateur", go + " " + Any(ham) + " " + Opt(Any(new string[] { mega, kilo })) + " " + who));
            // ailleurs : « mégahertz » ou « virgule » obligatoire
            top.Add(r.Add("frequence", go + " " + any + " " + Any(new string[] { sep + " " + Any(new string[] { all, n99 }) + " " + Opt(mega), mega }) + " " + who));
            top.Add(r.Add("kilohertz", go + " " + Cents(r, n99) + " " + kilo + " " + who));
            List<string> tens = new List<string>(); for (int n = 10; n < 100; n += 10) tens.AddRange(pk.Low(n));
            string by = r.Add("ecart", Any(new string[] { n99 + " " + kilo, Any(new string[] { Any(tens), Cents(r, n99) }) + " " + Any(Unit("hertz")) })); top.Add(r.Add("decale", Any(new string[] { Star(pk.Higher, by), Star(pk.Lower, by) }) + " " + who));
        }
        // les phrases attendues ; lang = langue exacte du moteur (fr-FR, fr-CA…)
        public string Srgs(string lang)
        {
            Rules r = new Rules(); List<string> top = new List<string>(), onoff = new List<string>(), act = new List<string>(), go = new List<string>(); string to = Opt(Any(pk.To)), link = Any(pk.To + (pk.By.Length > 0 ? "|" + pk.By : ""));
            foreach (Cmd c in cmds) { if (c.Kind == 'o' || c.Kind == 'i') onoff.AddRange(c.Say); else if (c.Kind == 'a') act.AddRange(c.Say); if (place(c.Id)) go.AddRange(c.Go); }
            string n = r.Add("marche", Named(onoff)); top.Add(n + " " + Opt(Any(pk.On + "|" + pk.Off))); top.Add(Star(pk.TurnOn, n)); top.Add(Star(pk.TurnOff, n)); top.Add(r.Add("actions", Any(act.ConvertAll<string>(Xml)))); top.Add(r.Add("aller", Heads(pk.Place) + " " + Opt(Opt(Any(pk.Article)) + " " + Any(Kinds[col])) + " " + Named(go)));
            // volume du WebSDR
            string v = r.Add("volume", Named(new string[] { Volume[col] })), pc = r.Add("cent", Any(new string[] { r.Add("n1a99", Any(Lows(1, 99))), pk.Low(0)[0], Any(pk.Hundreds(1, true)) }) + " " + Opt(Any(Unit("pour cent"))));
            top.Add(Opt(Heads(pk.Put)) + " " + v + " " + to + " " + pc); top.Add(Any(new string[] { Heads(pk.Up), Heads(pk.Down) }) + " " + v + " " + Opt(link + " " + pc));
            foreach (string p in (pk.Up + "|" + pk.Down).Split('|')) if (!p.EndsWith("*")) top.Add(Xml(p).Replace("*", v));      // « turn * up », « * erhöhen »
            List<string> ask = new List<string>(); foreach (string s in Asks) foreach (string x in Ask(s)) ask.Add(Xml(x)); string what = r.Add("lectures", Any(ask)); top.Add(what); top.Add(Star(pk.Show, what));
            List<string> freq = new List<string>(Array.ConvertAll<string, string>(Ask(Asks[0]), Xml)); string cible = r.Add("cible", WhoRule(pk.Code)), whose = r.Add("frequencede", Any(pk.Code == "en" || pk.Code == "de" ? new string[] { Any(freq) + " " + cible, cible + " " + Any(freq) } : new string[] { Any(freq) + " " + cible })); top.Add(whose); top.Add(Star(pk.Show, whose));
            Freqs(r, top); List<string> bare = new List<string>(), full = new List<string>(); for (int i = 0; i < ModeIds.Length; i++) { if (ModeIds[i] == "rtty") continue; foreach (string s in pk.Modes[i].Split('|')) { full.Add(Xml(s)); if (i < 2 || (i > 2 && i < 6)) bare.Add(Xml(s)); } }
            top.Add(r.Add("mode", Any(new string[] { Star(pk.Mode, r.Add("modes", Any(full))), Any(bare) })));
            List<string> bn = new List<string>(); foreach (Range b in bands) if (b.Cm) bn.Add(Xml(pk.Low(70)[0] + " " + Cm)); else foreach (string x in pk.MegaWays(b.Name)) bn.Add(Star(pk.Band, x)); top.Add(r.Add("bande", Opt(Heads(pk.Go)) + " " + Any(bn) + " " + Opt(r.Add("cible", WhoRule(pk.Code)))));
            List<string> talk = new List<string>(); foreach (string s in new string[] { pk.Repeat, pk.Quiet, pk.Help, pk.Undo }) talk.AddRange(Xml(s).Split('|')); top.Add(r.Add("dire", Any(talk)));
            return Head(lang) + "<rule id=\"ordre\" scope=\"public\">" + Any(top) + "</rule>\n" + r + "</grammar>\n";
        }
        string Cm { get { return new string[] { "centimètres", "centimeters", "Zentimeter", "centímetros", "centimetri", "centímetros" }[col]; } }
        // réponses attendues après une question
        public static string SrgsReply(string code, string lang) { VoicePack p = VoicePack.Get(code); return Head(lang) + "<rule id=\"ordre\" scope=\"public\">" + Any(new string[] { Any(p.Yes + "|" + p.No), WhoRule(code) }) + "</rule>\n</grammar>\n"; }
        // « oui », « non », dans la langue des ordres
        public static string YesNo(string code, bool yes) { VoicePack p = VoicePack.Get(code); return (yes ? p.Yes : p.No).Split('|')[0]; }

        // ------------------------------------------------------------ sens d'une phrase ; null = pas un ordre connu
        static List<string> Cut(string t) { return new List<string>(t.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)); }
        VoiceOrder New(VoiceOrder.Act a, string what, double value) { VoiceOrder o = new VoiceOrder(); o.Do = a; o.What = what; o.Value = value; return o; }
        VoiceOrder Read(string q) { foreach (string s in Asks) foreach (string x in Ask(s)) if (pk.Fold(x) == q) return New(VoiceOrder.Act.Read, s.Substring(0, s.IndexOf('|')), 0); return null; }
        Cmd Find(string q, bool toggle) { return cmds.Find(delegate(Cmd c) { return (c.Kind == 'o' || c.Kind == 'i') == toggle && (toggle || c.Kind == 'a') && Array.IndexOf(c.Keys, q) >= 0; }); }
        VoiceOrder Spot(string q) { foreach (Cmd x in cmds) if (place(x.Id) && Array.IndexOf(x.GoKeys, q) >= 0) return New(VoiceOrder.Act.Go, x.Id, 0); return null; }
        // tous les « aller sur… » possibles : phrase, élément (liste montrée et essais)
        public List<KeyValuePair<string, string>> Goes() { string v = pk.Place.Split('|')[0]; v = char.ToUpper(v[0]) + v.Substring(1); List<KeyValuePair<string, string>> l = new List<KeyValuePair<string, string>>(); foreach (Cmd x in cmds) if (place(x.Id)) foreach (string s in x.Go) l.Add(new KeyValuePair<string, string>(v.Replace("*", s), x.Id)); return l; }
        VoiceOrder Vol(string q, bool up, bool down, bool put)
        {
            string k = pk.Fold(Volume[col]); if (q != k && !q.StartsWith(k + " ", StringComparison.Ordinal)) return null; q = q.Substring(k.Length).Trim(); if (q.Length == 0) { if (!up && !down) return null; VoiceOrder b = New(VoiceOrder.Act.Vary, "", up ? 1 : -1); b.Bare = true; return b; }
            bool to = q.StartsWith("@ "); if (to) q = q.Substring(2); if (q.EndsWith(" pour cent", StringComparison.Ordinal)) q = q.Substring(0, q.Length - 10); List<string> m = Cut(q); int n = pk.Num(m, 0, m.Count); if (n < 0 || n > 100) return null; return (up || down) && !to ? New(VoiceOrder.Act.Vary, "", up ? n : -n) : New(VoiceOrder.Act.Volume, "", n);
        }
        public VoiceOrder Parse(string phrase)
        {
            string t = pk.Fold(pk.SpellAll(phrase ?? "")); VoiceOrder o = Sense(t); if (o != null) return o;
            int who = TakeWho(ref t); if (who == 0 || (o = Sense(t)) == null) return null;
            if (o.Do != VoiceOrder.Act.Freq && o.Do != VoiceOrder.Act.Band && o.Do != VoiceOrder.Act.Shift && !(o.Do == VoiceOrder.Act.Read && o.What == "v-freq")) return null;
            o.Who = who; return o;
        }
        VoiceOrder Sense(string t)
        {
            string q; if (t.Length == 0) return null; VoiceOrder o; Cmd c;
            string[] talk = { "oui", pk.Yes, "non", pk.No, "répète", pk.Repeat, "silence", pk.Quiet, "aide", pk.Help, "annule", pk.Undo }; for (int i = 0; i < talk.Length; i += 2) if (pk.Is(t, talk[i + 1])) return New(VoiceOrder.Act.Talk, talk[i], 0);
            // commandes : le nom seul, puis avec marche ou arrêt
            if ((c = Find(t, false)) != null) return New(VoiceOrder.Act.Run, c.Id, Array.IndexOf(c.Keys, t)); if ((c = Find(t, true)) != null) return New(VoiceOrder.Act.Run, c.Id, 0);
            for (int k = 0; k < 2; k++)
            {
                foreach (string w in (k == 0 ? pk.On : pk.Off).Split('|')) { string e = " " + pk.Fold(w); if (t.EndsWith(e, StringComparison.Ordinal) && (c = Find(t.Substring(0, t.Length - e.Length), true)) != null) return New(VoiceOrder.Act.Switch, c.Id, k == 0 ? 1 : 0); }
                foreach (string w in (k == 0 ? pk.TurnOn : pk.TurnOff).Split('|')) { q = t; if (pk.Fit(ref q, w) && (c = Find(q, true)) != null) return New(VoiceOrder.Act.Switch, c.Id, k == 0 ? 1 : 0); }
            }
            if ((o = Read(t)) != null) return o; foreach (string p in pk.Show.Split('|')) { q = t; if (pk.Fit(ref q, p) && (o = Read(q)) != null) return o; }
            foreach (string p in pk.Place.Split('|')) { q = t; if (!pk.Fit(ref q, p)) continue; if (q.StartsWith("@ ")) q = q.Substring(2); if ((o = Spot(q)) != null) return o; foreach (string w in Kinds[col].Split('|')) { string e = pk.Fold(w) + " "; if (q.StartsWith(e, StringComparison.Ordinal) && (o = Spot(q.Substring(e.Length))) != null) return o; } }
            // volume
            if ((o = Vol(t, false, false, false)) != null) return o; foreach (string p in pk.Put.Split('|')) { q = t; if (pk.Fit(ref q, p) && (o = Vol(q, false, false, true)) != null) return o; }
            for (int k = 0; k < 2; k++) foreach (string p in (k == 0 ? pk.Up : pk.Down).Split('|')) { q = t; if (pk.Fit(ref q, p) && (o = Vol(q, k == 0, k == 1, false)) != null) return o; }
            // bande, mode, déplacement
            q = t; pk.Fit(ref q, pk.Go);
            for (int k = 0; k < 2; k++)
            {
                string b = k == 0 ? q : t, cm = " " + pk.Fold(Cm); if (b.EndsWith(cm, StringComparison.Ordinal)) { List<string> x = Cut(b.Substring(0, b.Length - cm.Length)); int n = pk.Num(x, 0, x.Count); if ((o = Band(n, true)) != null) return o; }
                foreach (string p in pk.Band.Split('|')) { string y = b; if (!pk.Fit(ref y, p)) continue; List<string> x = Cut(y); if ((o = Band(pk.Mega(x, 0, x.Count), false)) != null) return o; }
            }
            foreach (string p in ("*|" + pk.Mode).Split('|')) { q = t; if (p != "*" && !pk.Fit(ref q, p)) continue; for (int i = 0; i < ModeIds.Length; i++) if (ModeIds[i] != "rtty") foreach (string s in pk.Modes[i].Split('|')) if (pk.Fold(s) == q) return New(VoiceOrder.Act.Mode, ModeIds[i], 0); }
            for (int k = 0; k < 2; k++) { q = t; if (!pk.Fit(ref q, k == 0 ? pk.Higher : pk.Lower)) continue; List<string> m = Cut(q); string u = m[m.Count - 1]; int n = u == "kilohertz" || u == "hertz" ? pk.Num(m, 0, m.Count - 1) : -1; if (n > 0) { o = New(VoiceOrder.Act.Shift, "", 0); o.Hz = (k == 0 ? 1 : -1) * n * (u == "hertz" ? 1L : 1000L); return o; } }
            // fréquence
            q = t; pk.Fit(ref q, pk.Freq); if (q.StartsWith("@ ")) q = q.Substring(2); bool dt; long hz = Hertz(Cut(q), out dt); if (hz < 100000) return null; o = New(VoiceOrder.Act.Freq, "", 0); o.Hz = hz; o.Doubt = dt; return o;
        }
        VoiceOrder Band(int name, bool cm) { Range r = bands.Find(delegate(Range x) { return x.Name == name && x.Cm == cm; }); if (r == null) return null; VoiceOrder o = New(VoiceOrder.Act.Band, "", 0); o.Band = r.Index; o.Hz = r.Def * 1000L; return o; }

        // ------------------------------------------------------------ fréquence dite, en hertz
        // une lecture possible des kHz : les chiffres, et en combien de nombres les mots ont été coupés. La moins coupée est la bonne : « soixante-quatorze » = 74, pas 60 puis 14
        class Way { public string C; public double Hz; public int N; }
        List<Way> Digits(List<string> m, int a, int z) { List<Way> r = new List<Way>(); Digits(m, a, z, "", 0, r); return r; }
        void Digits(List<string> m, int a, int z, string head, int n, List<Way> r)
        {
            if (a == z) { if (head.Length > 0) { Way l = new Way(); l.C = head; l.N = n; r.Add(l); } return; }
            for (int e = a + 1; e <= z; e++) { int v = pk.Num(m, a, e); if (v >= 0 && (head + v).Length <= 3) Digits(m, e, z, head + v, n + 1, r); }
        }
        bool Ham(double hz) { if ((hz >= 135700 && hz <= 137800) || (hz >= 472000 && hz <= 479000)) return true; foreach (Range b in bands) if (hz >= b.Lo * 1000.0 && hz <= b.Hi * 1000.0) return true; return false; }
        static bool Sep(string s) { return s == "megahertz" || s == "virgule"; }
        // fin de la fréquence en kHz : trois chiffres = kHz, deux chiffres = kHz (« sept mégahertz quatre-vingt-dix »), un seul = centaines (« trois virgule sept »)
        static double Kilo(string c, bool comma) { double v = double.Parse(c, CultureInfo.InvariantCulture); return comma ? v * 1000 / Math.Pow(10, c.Length) : c.Length == 1 ? v * 100 : v; }
        long Hertz(List<string> m, out bool doubt)
        {
            doubt = false; if (m.Count > 0 && m[m.Count - 1] == "kilohertz") { int k = pk.Num(m, 0, m.Count - 1); if (k > 0) return k * 1000L; m.RemoveAt(m.Count - 1); }
            int s1 = m.FindIndex(Sep), s2 = s1 < 0 ? -1 : m.FindIndex(s1 + 1, Sep); List<Way> all = new List<Way>();
            if (s1 > 0 && s1 == m.Count - 1) { if (m[s1] != "megahertz") return 0; m.RemoveAt(s1); int n = pk.Mega(m, 0, m.Count); if (n > 0) return n * 1000000L; s1 = -1; }      // « quatorze mégahertz »
            if (s2 == m.Count - 1 && s2 > 0) { m.RemoveAt(s2); s2 = -1; }
            if (s1 > 0)
            {
                int g = pk.Mega(m, 0, s1), end = s2 > 0 ? s2 : m.Count; if (g > 0) foreach (Way l in Digits(m, s1 + 1, end)) { l.Hz = g * 1e6 + Kilo(l.C, m[s1] != "megahertz") * 1e3 + Fraction(m, s2); all.Add(l); }
                if (all.Count == 0) Split(m, s1, all, Fraction(m, s1));      // « quatorze deux cent trente virgule cinq » : la virgule est celle des kHz
            }
            else { Split(m, m.Count, all, 0); if (pk.Code != "fr") foreach (Way l in all) if (l.C.Length < 3) l.N += 2; if (pk.Code == "en") Pair(m, all); }      // « fifty one fifty » : 50 et 150, pas 51 et 50
            List<Way> good = all.FindAll(delegate(Way l) { return Ham(l.Hz); }); if (good.Count == 0) good = all; if (good.Count == 0) return 0;      // dans une bande amateur d'abord
            int min = int.MaxValue; foreach (Way l in good) min = Math.Min(min, l.N); good.RemoveAll(delegate(Way l) { return l.N > min; }); foreach (Way l in good) if (l.Hz != good[0].Hz) doubt = true; return (long)Math.Round(good[0].Hz);
        }
        // après la virgule des kHz : « virgule cinq » = 500 Hz
        double Fraction(List<string> m, int s) { if (s < 0) return 0; List<Way> c = Digits(m, s + 1, m.Count); return c.Count == 0 ? 0 : double.Parse(c[0].C, CultureInfo.InvariantCulture) * 1000 / Math.Pow(10, c[0].C.Length); }
        // sans mot entre MHz et kHz : tous les partages possibles
        void Split(List<string> m, int z, List<Way> r, double plus) { for (int k = z - 1; k > 0; k--) { int g = pk.Mega(m, 0, k); if (g > 0) foreach (Way l in Digits(m, k, z)) { l.Hz = g * 1e6 + Kilo(l.C, false) * 1e3 + plus; r.Add(l); } } }
        // anglais : une fréquence en kHz dite en deux nombres, « thirty eight fifty » = 3850 kHz, « eighteen hundred » = 1800 kHz
        void Pair(List<string> m, List<Way> r)
        {
            int n = pk.Num(m, 0, m.Count); if (n < 1800 || n > 7300) { n = -1; for (int k = 1; k < m.Count; k++) { int a = pk.Num(m, 0, k), b = pk.Num(m, k, m.Count); if (a > 17 && a < 73 && b > 9 && b < 100) n = a * 100 + b; if (a > 17 && a < 73 && k == m.Count - 2 && m[k] == "oh" && b < 0) { b = pk.Num(m, k + 1, m.Count); if (b > 0 && b < 10) n = a * 100 + b; } } }
            if (n > 0 && Ham(n * 1000.0)) { Way l = new Way(); l.C = n.ToString(CultureInfo.InvariantCulture); l.N = 1; l.Hz = n * 1000.0; r.Add(l); }
        }

        // ------------------------------------------------------------ liste des phrases, pour l'opérateur, dans la langue des ordres
        static readonly string[][] Guides = {
            new string[] { "Demander", "« Fréquence », « Mode », « Bande », « Volume », « Web S D R », « État du poste », « État complet », « Heure », « Quelle est la fréquence »", "Fréquence", "« 14 230 », « 14 mégahertz 230 », « 7 zéro 90 », « 21 virgule 285 », « Fréquence radio 7 074 », « Fréquence web S D R », « Monte de 5 kilohertz », « Descends de 500 hertz »\r\n    Hors des bandes amateur, dites « mégahertz » ou « virgule » : « 9 mégahertz 420 ».", "Bande", "« Bande des 40 mètres », « Passe sur 20 mètres »", "Mode", "« U S B », « Mode L S B », « Passe en C W », « A M », « F M », « Mode B L U », « Mode data »", "Volume du WebSDR", "« Volume 40 », « Augmente le volume », « Baisse le volume de 10 »", "Marche, arrêt", "« Notch marche », « Coupe le notch », « Coupe le son du poste » :", "Actions", "Dites seulement :", "Aller à un bouton", "« Aller sur notch », « Aller sur mémoires » : la fenêtre de SDRLink passe devant et ce bouton est choisi.", "Et aussi", "« Annule » (remet la valeur d'avant), « Répète », « Silence », « Aide »", "ou",
                "Dites fréquence, mode ou volume pour l'entendre. Dites une valeur pour la changer : 14 230, bande des 20 mètres, mode U S B, volume 40. Dites notch marche, ou coupe le notch. Annule, pour revenir en arrière. La liste complète est dans la fenêtre de la voix." },
            new string[] { "Ask", "“Frequency”, “Mode”, “Band”, “Volume”, “Web S D R”, “Radio status”, “Full status”, “Time”, “What is the frequency”", "Frequency", "“14 230”, “14 megahertz 230”, “7 oh 90”, “21 point 285”, “Frequency radio 7 oh 74”, “Web S D R frequency”, “Up 5 kilohertz”, “Down 500 hertz”\r\n    Outside the amateur bands, say “megahertz” or “point”: “9 megahertz 420”.", "Band", "“40 meters”, “Go to 20 meters”", "Mode", "“U S B”, “L S B mode”, “Switch to C W”, “A M”, “F M”, “S S B mode”, “Data mode”", "WebSDR volume", "“Volume 40”, “Increase the volume”, “Decrease the volume by 10”", "On, off", "“Notch on”, “Turn off the notch”, “Turn off the radio sound”:", "Actions", "Just say:", "Go to a button", "“Go to notch”, “Go to memories”: the SDRLink window comes to the front with this button selected.", "And also", "“Undo” (puts the previous value back), “Repeat”, “Silence”, “Help”", "or",
                "Say frequency, mode or volume to hear it. Say a value to change it: 14 230, 20 meters, U S B mode, volume 40. Say notch on, or turn off the notch. Undo, to go back. The full list is in the voice window." },
            new string[] { "Fragen", "„Frequenz“, „Betriebsart“, „Band“, „Lautstärke“, „Web S D R“, „Status des Funkgeräts“, „Vollständiger Status“, „Uhrzeit“, „Wie ist die Frequenz“", "Frequenz", "„14 230“, „14 Megahertz 230“, „7 null 90“, „21 Komma 285“, „Frequenz Funkgerät 7 null 74“, „Frequenz web S D R“, „Hoch um 5 Kilohertz“, „Runter um 500 Hertz“\r\n    Außerhalb der Amateurbänder sagen Sie „Megahertz“ oder „Komma“: „9 Megahertz 420“.", "Band", "„40 Meter“, „Gehe auf 20 Meter“", "Betriebsart", "„U S B“, „Betriebsart L S B“, „Schalte auf C W“, „A M“, „F M“, „Betriebsart S S B“, „Betriebsart Daten“", "WebSDR-Lautstärke", "„Lautstärke 40“, „Erhöhe die Lautstärke“, „Verringere die Lautstärke um 10“", "Ein, aus", "„Notch ein“, „Schalte den Notch aus“, „Funkgerät Ton aus“:", "Aktionen", "Sagen Sie nur:", "Zu einer Schaltfläche gehen", "„Gehe zu Notch“, „Gehe zu Speicher“: Das Fenster von SDRLink kommt nach vorn, diese Schaltfläche ist gewählt.", "Außerdem", "„Rückgängig“ (stellt den vorigen Wert wieder her), „Wiederholen“, „Ruhe“, „Hilfe“", "oder",
                "Sagen Sie Frequenz, Betriebsart oder Lautstärke, um sie zu hören. Sagen Sie einen Wert, um ihn zu ändern: 14 230, 20 Meter, Betriebsart U S B, Lautstärke 40. Sagen Sie Notch ein, oder schalte den Notch aus. Rückgängig, um zurückzugehen. Die vollständige Liste steht im Fenster der Stimme." },
            new string[] { "Preguntar", "«Frecuencia», «Modo», «Banda», «Volumen», «Web S D R», «Estado del equipo», «Estado completo», «Hora», «Dime la frecuencia»", "Frecuencia", "«14 230», «14 megahercios 230», «7 cero 90», «21 punto 285», «Frecuencia equipo 7 cero 74», «Frecuencia web S D R», «Sube 5 kilohercios», «Baja 500 hercios»\r\n    Fuera de las bandas de aficionados, diga «megahercios» o «punto»: «9 megahercios 420».", "Banda", "«40 metros», «Pasa a 20 metros»", "Modo", "«U S B», «Modo L S B», «Pasa a C W», «A M», «F M», «Modo S S B», «Modo datos»", "Volumen del WebSDR", "«Volumen 40», «Aumenta el volumen», «Baja el volumen en 10»", "Activar, desactivar", "«Notch activado», «Desactiva el notch», «Apaga el sonido del equipo»:", "Acciones", "Diga solo:", "Ir a un botón", "«Ve a notch», «Ve a memorias»: la ventana de SDRLink pasa delante con ese botón elegido.", "Y también", "«Anula» (vuelve al valor anterior), «Repite», «Silencio», «Ayuda»", "o",
                "Diga frecuencia, modo o volumen para oírlo. Diga un valor para cambiarlo: 14 230, 20 metros, modo U S B, volumen 40. Diga notch activado, o desactiva el notch. Anula, para volver atrás. La lista completa está en la ventana de la voz." },
            new string[] { "Chiedere", "«Frequenza», «Modo», «Banda», «Volume», «Web S D R», «Stato della radio», «Stato completo», «Ora», «Dimmi la frequenza»", "Frequenza", "«14 230», «14 megahertz 230», «7 zero 90», «21 virgola 285», «Frequenza radio 7 zero 74», «Frequenza web S D R», «Sali di 5 kilohertz», «Scendi di 500 hertz»\r\n    Fuori dalle bande amatoriali, dica «megahertz» o «virgola»: «9 megahertz 420».", "Banda", "«40 metri», «Passa ai 20 metri»", "Modo", "«U S B», «Modo L S B», «Passa a C W», «A M», «F M», «Modo S S B», «Modo dati»", "Volume del WebSDR", "«Volume 40», «Aumenta il volume», «Abbassa il volume di 10»", "Accendere, spegnere", "«Notch acceso», «Disattiva il notch», «Spegni l'audio della radio»:", "Azioni", "Dica solo:", "Andare a un pulsante", "«Vai a notch», «Vai a memorie»: la finestra di SDRLink passa davanti con quel pulsante scelto.", "E anche", "«Annulla» (rimette il valore di prima), «Ripeti», «Silenzio», «Aiuto»", "o",
                "Dica frequenza, modo o volume per sentirlo. Dica un valore per cambiarlo: 14 230, 20 metri, modo U S B, volume 40. Dica notch acceso, o disattiva il notch. Annulla, per tornare indietro. L'elenco completo è nella finestra della voce." },
            new string[] { "Perguntar", "“Frequência”, “Modo”, “Faixa”, “Volume”, “Web S D R”, “Estado do rádio”, “Estado completo”, “Hora”, “Diga a frequência”", "Frequência", "“14 230”, “14 megahertz 230”, “7 zero 90”, “21 ponto 285”, “Frequência rádio 7 zero 74”, “Frequência web S D R”, “Suba 5 quilohertz”, “Desça 500 hertz”\r\n    Fora das faixas de radioamador, diga “megahertz” ou “ponto”: “9 megahertz 420”.", "Faixa", "“40 metros”, “Passe para 20 metros”", "Modo", "“U S B”, “Modo L S B”, “Passe para C W”, “A M”, “F M”, “Modo S S B”, “Modo dados”", "Volume do WebSDR", "“Volume 40”, “Aumente o volume”, “Abaixe o volume em 10”", "Ligar, desligar", "“Notch ligado”, “Desligue o notch”, “Desligue o som do rádio”:", "Ações", "Diga só:", "Ir para um botão", "“Vá para notch”, “Vá para memórias”: a janela do SDRLink passa para a frente com esse botão escolhido.", "E também", "“Desfaça” (volta ao valor anterior), “Repita”, “Silêncio”, “Ajuda”", "ou",
                "Diga frequência, modo ou volume para ouvir. Diga um valor para mudar: 14 230, 20 metros, modo U S B, volume 40. Diga notch ligado, ou desligue o notch. Desfaça, para voltar atrás. A lista completa está na janela da voz." } };
        public string Guide()
        {
            string[] g = Guides[col]; StringBuilder b = new StringBuilder(), on = new StringBuilder(), act = new StringBuilder(), go = new StringBuilder(); string was = null;
            foreach (KeyValuePair<string, string> p in Goes()) { if (p.Value != was) go.Append("\r\n    " + p.Key); else go.Append(", " + g[18] + " " + p.Key.Substring(pk.Place.IndexOf('*'))); was = p.Value; }
            foreach (Cmd c in cmds) { if (c.Kind == 'p') continue; string n = "\r\n    " + c.Say[0] + (c.Say.Length > 1 ? " (" + g[18] + " " + string.Join(", ", c.Say, 1, c.Say.Length - 1) + ")" : ""); (c.Kind == 'a' ? act : on).Append(n); }
            for (int i = 0; i < 18; i += 2) b.Append(g[i] + "\r\n    " + g[i + 1] + (i == 10 ? on.ToString() : i == 12 ? act.ToString() : i == 14 ? go.ToString() : "") + "\r\n\r\n"); return b.ToString().TrimEnd();
        }
        public static string HelpText(string code) { return Guides[Array.IndexOf(Langs, code)][19]; }
    }
}
