using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace SDRLink
{
    // 1.90 : les ordres parlés (repris de HamRadioLink) et l'annonce « SDRLink » dans la liste Alt + Tab.
    // L'opérateur tient une touche (Menu, à gauche de Ctrl droite), parle après le bip, lâche. SDRLink règle, relit, et dit ce qui a vraiment été pris.
    // Désactivés au départ. Le micro et la reconnaissance sont dans un programme à part (VoiceEar), qui dort tant que la touche n'est pas tenue ; ici, rien n'attend jamais.
    // Jamais de PTT, de Tune ni de passage en émission à la voix.
    public partial class MainForm
    {
        const double OrderSure = 0.50, OrderLow = 0.30;      // note du moteur : au-dessus, exécuté ; entre les deux, SDRLink demande « oui » ; en dessous, pas compris
        const int OrderAsk = 20000;                          // ms : durée d'une question
        enum OSt { Idle, Opening, Listening, Thinking }
        OSt oState; EarLink ear; bool earReady, earPhrases; string earLang, earTrouble; int earFalls, earBorn;
        VoiceOrders orders; KeyHold orderKey; Timer orderTimer; int orderTurn, orderAt, orderLevel; bool orderDown, orderBrief, orderDuck, orderBusy;
        static readonly bool orderTest = Environment.GetEnvironmentVariable("SDRLINK_DATA") != null;      // copie isolée : ni clavier ni micro, sauf le faux micro
        static int Since(int t) { return unchecked(Environment.TickCount - t); }

        // ------------------------------------------------------------ mise en route

        void InitOrders()
        {
            orderTimer = new Timer { Interval = 25 };
            orderTimer.Tick += delegate { OrderTick(); };
            if (settings.OrdersOn) OrderAfter(4000, OrdersOpen);
            if (!orderTest || Environment.GetEnvironmentVariable("SDRLINK_TEST_MICRO") == null) return;
            Timer t = new Timer { Interval = 200 };      // essai : le fichier « touche » du dossier de données tient lieu de touche
            string f = Path.Combine(Log.DataDir, "touche");
            t.Tick += delegate { if (!File.Exists(f)) return; File.Delete(f); OrderPressed(); };
            t.Start();
        }

        void OrderAfter(int ms, Action a)
        {
            Timer t = new Timer { Interval = ms };
            t.Tick += delegate { t.Stop(); t.Dispose(); if (!IsDisposed && !closingApp) a(); };
            t.Start();
        }

        // langue des ordres : celle choisie, sinon celle de SDRLink, sinon l'anglais (Windows n'écoute pas toutes les langues qu'il parle)
        string OrdersLang { get { string c = settings.OrdersLang; if (!VoiceOrders.Speaks(c)) c = Lang.Code; return VoiceOrders.Speaks(c) ? c : "en"; } }

        void SetOrdersOn(bool on)
        {
            if (settings.OrdersOn == on) return;
            settings.OrdersOn = on;
            settings.Save();
            Log.Write("Ordres parlés : " + (on ? "activés" : "arrêtés"));
            OrdersStop();
            earFalls = 0;
            if (on) OrdersOpen();
        }

        void OrdersStop()
        {
            OrderRest();
            orderQuestion = null;
            if (orderKey != null) { orderKey.Dispose(); orderKey = null; }
            EarLink e = ear;
            ear = null; earReady = earPhrases = false; earTrouble = null;
            if (e != null) e.Close(false);
        }

        void OrdersOpen()
        {
            if (!settings.OrdersOn || closingApp) return;
            if (!orderTest && (orderKey == null || orderKey.Vk != settings.OrdersKey))
            {
                if (orderKey != null) orderKey.Dispose();
                orderKey = new KeyHold(settings.OrdersKey, delegate { BeginInvokeSafe(OrderPressed); }, delegate(int ms) { BeginInvokeSafe(delegate { OrderReleased(ms); }); }, delegate { BeginInvokeSafe(delegate { OrderCancel("autre touche"); }); });
                orderKey.Start();
            }
            if (ear != null) return;
            earReady = earPhrases = false; earTrouble = null;
            string code = OrdersLang;
            orders = new VoiceOrders(code, OrderHas, OrderPlace);
            try
            {
                EarLink me = null;
                me = new EarLink(Application.ExecutablePath, code, delegate(string[] p) { BeginInvokeSafe(delegate { if (me == ear) OrderHeard(p); }); }, delegate { BeginInvokeSafe(delegate { if (me == ear) OrderFell(); }); });
                ear = me;
                earBorn = Environment.TickCount;
            }
            catch (Exception ex) { earTrouble = ex.Message; Log.Write("Ordres parlés : programme d'écoute impossible : " + ex.Message); }
        }

        bool OrderHas(string id) { return id == "closewin" || FindCmd(id) != null || OrderSpot(id) != null; }
        // Ordres qui ouvrent une fenêtre ou un menu : SDRLink passe devant, sinon elle s'ouvrirait derrière l'autre programme.
        static readonly string[] OrderOpens = { "digi", "eq", "save", "memories", "qsy", "scansetup", "favadd", "find", "share", "shortcuts", "voice", "favmanage", "keypad", "textsize", "palette", "look", "impexp", "vcom", "tci", "cable", "callsign", "memrecent", "updates" };
        bool OrderPlace(string id) { return OrderSpot(id) != null; }
        // L'élément de la fenêtre où mène « aller sur… » ; null : aucun.
        Control OrderSpot(string id)
        {
            switch (id)
            {
                case "freqbox": return cbFreq;
                case "urlbox": return cbUrl;
                case "c-iface": return cbInterface;
                case "c-lang": return cbLang;
                case "c-sync": return cbDirection;
                case "c-offset": return numOffset;
                case "c-unmute": return numUnmute;
                case "c-step": return cbStep;
                case "c-bw": return cbBw;
                case "c-favlist": return cbFavList;
                case "c-vol": return trkVolume;
                case "c-volrig": return trkRigVolume;
                case "c-volesdr": return trkEsdrVolume;
                case "c-volhdsdr": return trkHdsdrVolume;
                case "c-page": return web;
            }
            ShortcutCmd c = FindCmd(id == "modeDATA" ? "mode" + Modes.DATAU : id);
            return c != null ? c.Ctrl : null;
        }

        // Le programme d'écoute s'est arrêté.
        void OrderFell()
        {
            bool busy = oState != OSt.Idle;
            ear = null; earReady = false;
            OrderRest();
            if (earTrouble != null || !settings.OrdersOn) return;
            Log.Write("Ordres parlés : le programme d'écoute s'est arrêté");
            if (++earFalls <= 3) OrderAfter(1500, OrdersOpen);
            else earTrouble = Lang.T("le programme d'écoute s'arrête tout seul, voir le journal", "the listening program stops by itself, see the log");
            if (busy) OrderTell(Lang.T("L'écoute se prépare, un instant", "Listening is getting ready, one moment"));
        }

        void OrderStuck(string why) { Log.Write("Ordres parlés : " + why + ", programme d'écoute relancé"); ear.Close(true); OrderFell(); }

        static string OrderFile(string text)
        {
            string f = Path.Combine(Path.GetTempPath(), "sdrlink-ordres-" + Guid.NewGuid().ToString("N") + ".grxml");      // effacé par le programme d'écoute
            File.WriteAllText(f, text, new UTF8Encoding(false));
            return f;
        }

        // ------------------------------------------------------------ touche tenue

        void OrderPressed()
        {
            if (oState != OSt.Idle || !settings.OrdersOn) return;
            orderDown = true;
            if (orderTest) { OrderListen(); return; }
            int n = ++orderTurn;
            OrderAfter(KeyHold.Brief, delegate { if (orderDown && n == orderTurn && oState == OSt.Idle) OrderListen(); });      // appui bref ou combinaison : pas pour nous
        }

        void OrderReleased(int ms) { orderDown = false; orderBrief = ms < 400; }

        void OrderListen()
        {
            VoiceGuards();
            string no = OrderRefusal();
            if (no != null) { OrderTell(no); return; }
            if (orderQuestion != null && Since(orderQuestion.At) > OrderAsk) orderQuestion = null;
            Voice.Hold = true;
            OrderDuck(true);
            orderBrief = false;
            orderAt = Environment.TickCount;
            oState = OSt.Opening;
            ear.Send("ouvre", ++orderTurn, orderQuestion != null ? 1 : 0, settings.OrdersMicId, settings.RecCardId);
            orderTimer.Start();
        }

        string OrderRefusal()
        {
            if (earTrouble != null) return Lang.F("Écoute impossible : {0}", "Listening not possible: {0}", earTrouble);
            if (!earReady || !earPhrases || orderBusy) { if (ear == null) OrdersOpen(); return Lang.T("L'écoute se prépare, un instant", "Listening is getting ready, one moment"); }
            return Voice.OnAir ? Lang.T("Poste en émission : pas d'ordre parlé", "Rig transmitting: no spoken order") : null;
        }

        void OrderRest() { if (oState == OSt.Listening || oState == OSt.Thinking) ShowStatus(""); oState = OSt.Idle; Voice.Hold = false; orderLevel = 0; OrderDuck(false); }

        void OrderCancel(string why)
        {
            orderDown = false;
            if (oState != OSt.Opening && oState != OSt.Listening) return;
            Log.Write("Ordres parlés : abandonné, " + why);
            ear.Send("annule");
            OrderRest();
            ShowStatus("");
        }

        // Pendant que le micro écoute, le WebSDR et le poste écouté sur le PC se taisent : le micro les reprendrait. Pas pendant un enregistrement ni quand un logiciel de décodage reçoit le son.
        void OrderDuck(bool on)
        {
            if (on && (recorder != null || cableSink != null)) return;
            if (orderDuck == on) return;
            orderDuck = on;
            ApplyVolume(false);
            UpdateRigMonitor();
        }

        void OrderTick()
        {
            int now = Environment.TickCount;
            if (oState != OSt.Idle && oState != OSt.Thinking && Transmitting) { OrderCancel("poste en émission"); return; }
            switch (oState)
            {
                case OSt.Idle: orderTimer.Stop(); return;
                case OSt.Opening:
                    if (!orderDown) { OrderCancel("touche lâchée avant le bip"); OrderTell(Lang.T("Tenez la touche pendant que vous parlez", "Hold the key while you speak")); }
                    else if (Since(orderAt) > 5000) OrderStuck("le micro ne s'ouvre pas");
                    return;
                case OSt.Listening:
                    if (orderTest && Since(orderAt) > 300) orderDown = false;
                    if (!orderDown) { ear.Send("ferme"); oState = OSt.Thinking; orderAt = now; }
                    else if (Since(orderAt) > VoiceEar.MaxMs + 9000) OrderStuck("l'écoute ne se termine pas");
                    return;
                case OSt.Thinking: if (Since(orderAt) > 9000) OrderStuck("la reconnaissance ne répond pas"); return;
            }
        }

        // ------------------------------------------------------------ réponses du programme d'écoute

        void OrderHeard(string[] p)
        {
            switch (p[0])
            {
                case "pret":
                    earLang = p[1]; earReady = true;
                    ear.Send("reponses", OrderFile(VoiceOrders.SrgsReply(orders.Code, earLang)));
                    ear.Send("ordres", OrderFile(orders.Srgs(earLang)));
                    Log.Write("Ordres parlés : écoute prête en " + Since(earBorn) + " ms (" + earLang + ", programme " + ear.Pid + ")");
                    return;
                case "charge": if (p[1] == "1") earPhrases = true; return;
                case "absent": earTrouble = p[1]; Log.Write("Ordres parlés : " + p[1]); return;
                case "erreur":
                    Log.Write("Ordres parlés : erreur de la reconnaissance vocale : " + p[1]);
                    if (oState != OSt.Idle) { OrderRest(); OrderTell(Lang.T("Pas compris", "Not understood")); }
                    return;
            }
            if (oState == OSt.Idle || p[1] != orderTurn.ToString()) return;      // écoute abandonnée entre-temps
            switch (p[0])
            {
                case "ecoute":
                    oState = OSt.Listening; orderAt = Environment.TickCount;
                    Voice.Beep();
                    ShowStatus(Lang.T("Ordre parlé : parlez…", "Spoken order: speak…"));
                    vMsg = null;      // à lire seulement : dit à voix haute, il couvrirait la réponse
                    return;
                case "niveau": orderLevel = int.Parse(p[2]); return;
                case "refus": OrderRest(); Log.Write("Ordres parlés : micro : " + p[2]); OrderTell(Lang.F("Écoute impossible : {0}", "Listening not possible: {0}", p[2])); return;
                case "rien":
                    OrderRest();
                    Log.Write("Ordres parlés : rien entendu (" + p[2] + ")");
                    OrderTell(orderBrief || p[2] == "court" ? Lang.T("Tenez la touche pendant que vous parlez", "Hold the key while you speak")
                        : p[2] == "muet" ? Lang.T("Le micro ne donne aucun son : vérifiez qu'il n'est pas coupé", "The microphone gives no sound: check that it is not muted") : Lang.T("Je n'ai rien entendu", "I heard nothing"));
                    return;
                case "dit": OrderRest(); OrderUnderstand(p); return;
            }
        }

        // p : dit, numéro, durée de la reconnaissance, durée du son, crête, puis les phrases (« ? » devant : rejetée par le moteur ; « | » devant : autre lecture possible)
        void OrderUnderstand(string[] p)
        {
            earFalls = 0;
            Log.Write("Ordres parlés : entendu (" + p[3] + " ms de son, crête " + p[4] + ", compris en " + p[2] + " ms) : " + string.Join(" ; ", p, 5, p.Length - 5));
            List<VoiceOrder> l = new List<VoiceOrder>();
            double least = 1;
            for (int i = 5; i < p.Length; i++)
            {
                if (p[i].Length == 0 || p[i][0] == '|' || p[i][0] == '?') continue;
                int k = p[i].IndexOf(' ');
                double note = double.Parse(p[i].Substring(0, k), CultureInfo.InvariantCulture);
                VoiceOrder o = note >= OrderLow ? orders.Parse(p[i].Substring(k + 1)) : null;
                if (o != null) { l.Add(o); least = Math.Min(least, note); }
            }
            string yes = VoiceOrders.YesNo(orders.Code, true), no = VoiceOrders.YesNo(orders.Code, false), unknown = Lang.T("Pas compris", "Not understood");
            string talk = l.Count == 1 && l[0].Do == VoiceOrder.Act.Talk ? l[0].What : "";
            OrderPlan q = orderQuestion;
            bool asked = q != null;      // « annule » répond à la question, il n'annule pas l'ordre d'avant
            if (q != null && q.Who)      // « radio ou WebSDR ? »
            {
                int who = 0;
                for (int i = 5; i < p.Length; i++)
                {
                    if (p[i].Length == 0 || p[i][0] == '|' || p[i][0] == '?') continue;
                    int k = p[i].IndexOf(' ');
                    if (double.Parse(p[i].Substring(0, k), CultureInfo.InvariantCulture) >= OrderSure) who = orders.WhoOnly(p[i].Substring(k + 1));
                }
                if (who == 0 && (l.Count == 0 || talk == "oui")) { OrderAskWho(q); return; }
                if (who > 0)
                {
                    orderQuestion = null;
                    foreach (VoiceOrder o in q.List) if (OrderWhose(o)) o.Who = who;
                    if (q.Risky) OrderConfirm(q.List); else OrderRun(q.List, false);
                    return;
                }
                q = null;      // « non », ou un autre ordre
            }
            if (q != null && (l.Count == 0 || (talk == "oui" && least < OrderSure))) { OrderTell(unknown + ". " + Lang.F("Dites {0} ou {1}", "Say {0} or {1}", yes, no)); return; }
            orderQuestion = null;
            if (l.Count == 0) { OrderTell(unknown); return; }
            if (talk == "non" || talk == "annule" && asked) { OrderTell(Lang.T("Rien n'a été changé", "Nothing was changed")); return; }
            if (talk == "oui") { if (q != null) OrderRun(q.List, true); return; }
            // Phrase mal entendue ou aux effets gênants : confirmation d'abord.
            bool risky = least < OrderSure;
            foreach (VoiceOrder o in l) risky |= OrderRisky(o);
            risky &= !(l.Count == 1 && (l[0].Do == VoiceOrder.Act.Read || talk.Length > 0));
            foreach (VoiceOrder o in l) if (OrderWhose(o)) { if (OrderBothHeard()) { OrderAskWho(new OrderPlan { List = l, Who = true, Risky = risky }); return; } o.Who = sdrKind == "" ? 1 : 2; }
            if (risky) OrderConfirm(l); else OrderRun(l, false);
        }

        // « 7 mégahertz 74 ? Dites oui ou non »
        void OrderConfirm(List<VoiceOrder> l)
        {
            {
                orderQuestion = new OrderPlan { List = l, At = Environment.TickCount };
                List<string> t = new List<string>();
                foreach (VoiceOrder o in l) t.Add(OrderText(o));
                OrderTell(string.Join(", ", t.ToArray()) + " ? " + Lang.F("Dites {0} ou {1}", "Say {0} or {1}", VoiceOrders.YesNo(orders.Code, true), VoiceOrders.YesNo(orders.Code, false)));
            }
        }

        // Synchro désactivée : le poste et le WebSDR ont chacun leur fréquence. Un ordre qui la lit ou la change doit dire laquelle ; sinon, on le demande.
        bool OrderWhose(VoiceOrder o) { return SdrAlone && o.Who == 0 && (o.Do == VoiceOrder.Act.Freq || o.Do == VoiceOrder.Act.Band || o.Do == VoiceOrder.Act.Shift || o.Do == VoiceOrder.Act.Read && o.What == "v-freq"); }
        bool RigHeard { get { return worker != null && rigOnline && rigF > 0; } }
        bool OrderBothHeard() { return RigHeard && sdrKind != "" && sdrF > 0; }
        void OrderAskWho(OrderPlan q)
        {
            q.At = Environment.TickCount;
            orderQuestion = q;
            OrderTell(Lang.F("Dites {0} ou {1}", "Say {0} or {1}", VoiceOrders.WhoName(orders.Code, 1), VoiceOrders.WhoName(orders.Code, 2)));
        }
        // Fréquence du poste (1), du WebSDR (2), ou celle que SDRLink suit (0)
        long OrderFreq(int who) { return who == 1 ? (RigHeard ? rigF : 0) : who == 2 ? (sdrKind != "" ? sdrF - Offset : 0) : VoiceFreq(); }
        static string OrderWho(int who) { return who == 1 ? Lang.T("RADIO", "RIG").ToLowerInvariant() + " : " : who == 2 ? "WebSDR : " : ""; }
        string OrderFreqText(int who)
        {
            long f = OrderFreq(who); int b = Bands.At(f);
            if (f <= 0 && who > 0) return who == 1 ? SpeechText.Say("aucun poste connecté") + "." : Lang.T("Aucun WebSDR ouvert", "No WebSDR open") + ".";
            return OrderWho(who) + (b >= 0 ? SpeechText.Band(b) + ", " : "") + SpeechText.Freq(f) + ".";
        }

        class OrderPlan { public List<VoiceOrder> List; public int At; public bool Who, Risky; }
        OrderPlan orderQuestion;      // attend « oui » ou « non », ou « radio » ou « WebSDR »

        // Déconnexion, lecture douteuse d'une fréquence, forte hausse du volume.
        bool OrderRisky(VoiceOrder o)
        {
            switch (o.Do)
            {
                case VoiceOrder.Act.Freq: return o.Doubt;
                case VoiceOrder.Act.Volume: return o.Value - trkVolume.Value > 30;
                case VoiceOrder.Act.Vary: return o.Value > 30;
                case VoiceOrder.Act.Run: return o.What == "connect" && o.Value > 0 && worker != null;
            }
            return false;
        }

        // Un ordre, en mots, pour demander confirmation.
        string OrderText(VoiceOrder o)
        {
            switch (o.Do)
            {
                case VoiceOrder.Act.Freq: return OrderWho(o.Who) + SpeechText.Freq(o.Hz);
                case VoiceOrder.Act.Shift: return OrderWho(o.Who) + SpeechText.Freq(OrderFreq(o.Who) + o.Hz);
                case VoiceOrder.Act.Band: return OrderWho(o.Who) + SpeechText.Band(o.Band);
                case VoiceOrder.Act.Mode: return SpeechText.Mode(OrderMode(o.What) == Modes.DATAU ? "DATA" : OrderMode(o.What));
                case VoiceOrder.Act.Volume: return VoiceVolumeText((int)o.Value);
                case VoiceOrder.Act.Vary: return VoiceVolumeText(OrderVolume(o));
                case VoiceOrder.Act.Talk: return VoiceKeyword(o.What);
            }
            if (o.What == "closewin") return Lang.T("Fermer", "Close");
            if (o.What == "connect") return SpeechText.Message(o.Value > 0 ? Lang.T("Déconnecter", "Disconnect") : Lang.T("Connecter", "Connect"));
            bool same = orders.Code == Lang.Code;
            string n = same ? orders.NameOf(o.What) : SpeechText.Message(FindCmd(o.What) != null ? FindCmd(o.What).Name() : VoiceNameOf(OrderSpot(o.What)));
            return o.Do == VoiceOrder.Act.Switch ? n + ", " + SpeechText.Say(o.Value > 0 ? "marche" : "arrêt") : n;
        }
        string VoiceKeyword(string what) { return what == "annule" ? VoicePack.Get(orders.Code).Undo.Split('|')[0] : what; }

        // Réponse : dite, et montrée dans la ligne du bas.
        void OrderTell(string text, bool twin = false)
        {
            if (text.Length == 0) return;
            ShowStatus(text);
            vMsg = null;
            vMsgSaid = text; vSaidAt = DateTime.UtcNow;      // la ligne du bas ne le redit pas
            text = SpeechText.Message(text);
            Voice.Say(text + (text.EndsWith("?") ? "" : "."), Voice.Ask, null, twin);
        }

        // ------------------------------------------------------------ exécution, l'un après l'autre ; chaque réponse attend ce que le poste et le WebSDR ont vraiment pris

        class OrderPast { public Action Back; public Func<string> Text; }
        readonly List<OrderPast> orderPast = new List<OrderPast>();      // de quoi annuler les dix derniers ordres
        void OrderUndo(Action back, Func<string> text) { orderPast.Add(new OrderPast { Back = back, Text = text }); if (orderPast.Count > 10) orderPast.RemoveAt(0); }

        void OrderRun(List<VoiceOrder> l, bool confirmed)
        {
            orderBusy = true;
            Queue<VoiceOrder> todo = new Queue<VoiceOrder>(l);
            List<string> said = new List<string>();
            // seulement la fréquence ou le mode, et le poste a bougé : HamRadioLink va le dire aussi
            long rigWas = rigF; string modeWas = rigM;
            bool tune = l.TrueForAll(delegate(VoiceOrder x) { return x.Do == VoiceOrder.Act.Freq || x.Do == VoiceOrder.Act.Band || x.Do == VoiceOrder.Act.Shift || x.Do == VoiceOrder.Act.Mode || x.What == "annule"; });
            Action next = null;
            next = delegate
            {
                if (todo.Count == 0 || closingApp)
                {
                    orderBusy = false;
                    vFreq = vFreqSaid = VoiceFreq(); vBandSaid = Bands.At(vFreq); vMode = vModeSaid = VoiceMode();      // déjà dit par la réponse
                    if (said.Count > 0) OrderTell(string.Join(". ", said.ToArray()), tune && worker != null && rigOnline && (rigF != rigWas || rigM != modeWas));
                    return;
                }
                VoiceOrder o = todo.Dequeue();
                Action<string> done = delegate(string t) { t = (t ?? "").Trim().TrimEnd('.'); Log.Write("Ordres parlés : " + o + " -> " + t); if (t.Length > 0) said.Add(t); next(); };
                try { if (Transmitting && o.Do != VoiceOrder.Act.Read && o.Do != VoiceOrder.Act.Talk) done(Lang.T("Poste en émission : pas d'ordre parlé", "Rig transmitting: no spoken order")); else OrderDo(o, done); }
                catch (Exception ex) { Log.Write("Ordres parlés : " + o + " : " + ex); done(Lang.T("Rien n'a été changé", "Nothing was changed")); }
            };
            next();
        }

        // Attend que « ok » soit vrai (au moins least, au plus most ms), puis dit la phrase.
        void OrderSettle(int least, int most, Func<bool> ok, Func<string> text, Action<string> done)
        {
            int t0 = Environment.TickCount;
            Timer t = new Timer { Interval = 50 };
            t.Tick += delegate
            {
                int ms = Since(t0);
                if (!IsDisposed && !closingApp && (ms < least || (ms < most && !ok()))) return;
                t.Stop(); t.Dispose();
                if (!IsDisposed && !closingApp) done(text());
            };
            t.Start();
        }

        static readonly Dictionary<string, string> OrderModes = new Dictionary<string, string> { { "usb", Modes.USB }, { "lsb", Modes.LSB }, { "cw", Modes.CW }, { "am", Modes.AM }, { "fm", Modes.FM }, { "data", Modes.DATAU } };
        string OrderMode(string what)
        {
            if (what != "blu") return OrderModes[what];
            long f = VoiceFreq();
            return f > 0 && f < 10000000 && f / 1000000 != 5 ? Modes.LSB : Modes.USB;      // LSB sous 10 MHz, sauf sur 60 mètres
        }
        int OrderVolume(VoiceOrder o) { return Math.Max(0, Math.Min(100, o.Do == VoiceOrder.Act.Volume ? (int)o.Value : trkVolume.Value + (int)(o.Bare ? o.Value * 10 : o.Value))); }

        // Commande en marche ? null : elle n'a pas d'état connu. Pour les deux Mute, « marche » veut dire que le son passe.
        bool? OrderState(string id)
        {
            switch (id)
            {
                case "scan": return scanning;
                case "dnr": return settings.Dnr;
                case "mutesdr": return !sdrMuted;
                case "muterig": return !rigMuted;
                case "translate": return translator != null;
                case "freedv": return settings.FreeDvAuto;
                case "rec": return recorder != null;
                case "connect": return worker != null;
            }
            Control c = FindCmd(id).Ctrl;
            CheckBox b = c as CheckBox; CheckButton k = c as CheckButton;
            return b != null ? b.Checked : k != null ? k.Checked : (bool?)null;
        }

        string OrderStateText(string id)
        {
            bool? s = OrderState(id);
            if (id == "connect") return VoiceAnswer("v-rig");
            VoiceOrder o = new VoiceOrder { What = id };
            if (s == null) { o.Do = VoiceOrder.Act.Run; return OrderText(o); }
            o.Do = VoiceOrder.Act.Switch;
            bool invert = (id == "mutesdr" || id == "muterig") && orders.Code != Lang.Code;      // nom du bouton (« Mute ») et non du son
            o.Value = s.Value != invert ? 1 : 0;
            return OrderText(o);
        }

        // Le poste seul, synchro désactivée : le WebSDR ne bouge pas, un scan en cours continue sur lui.
        void OrderTuneRig(long hz, Action<string> done)
        {
            if (!RigHeard) { done(SpeechText.Say("aucun poste connecté")); return; }
            if (hz < 30000) { done(Lang.T("Rien n'a été changé", "Nothing was changed")); return; }
            long was = rigF; string mode = rigM;
            TuneRigOnly(hz);
            AddToHistory(hz);
            OrderUndo(delegate { if (SdrAlone) TuneRigOnly(was); else TuneBoth(was); }, () => OrderFreqText(1));
            OrderSettle(400, 3500, () => Math.Abs(rigF - hz) <= 50, delegate
            {
                int b = Bands.At(rigF);
                if (Math.Abs(rigF - hz) > 50) return OrderWho(1) + Lang.F("La fréquence est restée sur {0}", "The frequency stayed on {0}", SpeechText.Freq(rigF));
                return OrderWho(1) + (b >= 0 && b != Bands.At(was) ? SpeechText.Band(b) + ", " : "") + SpeechText.Freq(rigF) + (rigM != mode && rigM != null ? ", " + SpeechText.Mode(Modes.Display(rigM)) : "");
            }, done);
        }

        void OrderTune(long hz, int who, Action<string> done)
        {
            if (!SdrAlone) who = 0;      // synchro en marche : une seule fréquence
            if (who == 1) { OrderTuneRig(hz, done); return; }
            if (sdrKind == "" && (worker == null || !rigOnline)) { done(Lang.T("Aucun poste ni WebSDR connecté", "No rig or WebSDR connected")); return; }
            if (hz < 30000) { done(Lang.T("Rien n'a été changé", "Nothing was changed")); return; }
            long was = VoiceFreq(); string mode = VoiceMode();
            if (scanning) StopScan(null);
            TuneBoth(hz);
            AddToHistory(hz);
            if (was > 0) OrderUndo(delegate { TuneBoth(was); }, () => OrderFreqText(SdrAlone ? 2 : 0) + " " + VoiceAnswer("v-mode"));
            OrderSettle(400, 3500, () => Math.Abs(VoiceFreq() - hz) <= 50, delegate
            {
                long f = VoiceFreq(); int b = Bands.At(f); string m = VoiceMode();
                string t = OrderWho(who) + (b >= 0 && b != Bands.At(was) ? SpeechText.Band(b) + ", " : "") + SpeechText.Freq(f) + (m != mode && m != null ? ", " + SpeechText.Mode(m) : "");
                return Math.Abs(f - hz) <= 50 ? t : Lang.F("La fréquence est restée sur {0}", "The frequency stayed on {0}", SpeechText.Freq(f));
            }, done);
        }

        void OrderDo(VoiceOrder o, Action<string> done)
        {
            switch (o.Do)
            {
                case VoiceOrder.Act.Read: done(o.What == "v-freq" && o.Who > 0 ? OrderFreqText(o.Who) : VoiceAnswer(o.What)); return;
                case VoiceOrder.Act.Talk:
                    if (o.What == "silence") { Voice.Stop(); done(""); return; }
                    if (o.What == "répète") { done(VoiceAnswer("v-again")); return; }
                    if (o.What == "aide") { if (orders.Code == Lang.Code) { Voice.Say(VoiceOrders.HelpText(orders.Code), Voice.Ask, null); done(""); } else done(Lang.T("La liste des ordres est dans la fenêtre « Voix »", "The list of orders is in the \"Voice\" window")); return; }
                    if (o.What != "annule") { done(""); return; }
                    if (orderPast.Count == 0) { done(Lang.T("Rien à annuler", "Nothing to undo")); return; }
                    OrderPast a = orderPast[orderPast.Count - 1];
                    orderPast.RemoveAt(orderPast.Count - 1);
                    int n = orderPast.Count;
                    a.Back();
                    if (orderPast.Count > n) orderPast.RemoveRange(n, orderPast.Count - n);
                    OrderSettle(1000, 1000, () => true, a.Text, done);
                    return;
                case VoiceOrder.Act.Freq: case VoiceOrder.Act.Band: OrderTune(o.Hz, o.Who, done); return;
                case VoiceOrder.Act.Shift:
                    if (OrderFreq(SdrAlone ? o.Who : 0) <= 0) { done(SpeechText.Say("fréquence inconnue")); return; }
                    OrderTune(OrderFreq(SdrAlone ? o.Who : 0) + o.Hz, o.Who, done);
                    return;
                case VoiceOrder.Act.Volume: case VoiceOrder.Act.Vary:
                {
                    int was = trkVolume.Value;
                    trkVolume.Value = OrderVolume(o);
                    OrderUndo(delegate { trkVolume.Value = was; }, () => VoiceVolumeText(trkVolume.Value));
                    done(VoiceVolumeText(trkVolume.Value));
                    return;
                }
                case VoiceOrder.Act.Mode:
                {
                    if (sdrKind == "" && (worker == null || !rigOnline)) { done(Lang.T("Aucun poste ni WebSDR connecté", "No rig or WebSDR connected")); return; }
                    string mode = OrderMode(o.What), was = VoiceMode();
                    bool already = shownModeFamily != null && shownModeFamily.StartsWith(ModeKey(mode) + "|");      // un second clic sur CW ou DIGI passerait à l'autre bande latérale
                    if (already) { done(SpeechText.Mode(was)); return; }
                    string back = shownModeFamily != null ? shownModeFamily.Split('|')[0] : null;
                    OnModeButton(mode);
                    foreach (string m in ModeButtonModes) if (ModeKey(m) == back) { string old = m; OrderUndo(delegate { OnModeButton(old); }, () => VoiceAnswer("v-mode")); }
                    OrderSettle(400, 2500, () => VoiceMode() != was, () => SpeechText.Mode(VoiceMode()), done);
                    return;
                }
                case VoiceOrder.Act.Go: OrderGo(o.What, done); return;
            }
            if (o.What == "closewin") { IntPtr was = navWin; if (NavClose()) { OrderSettle(400, 400, () => true, () => navWin != was ? "" : Lang.T("Fermer", "Close"), done); return; } done(Lang.F("{0} : pas utilisable maintenant", "{0}: cannot be used now", Lang.T("Fermer", "Close"))); return; }
            // commandes de SDRLink
            ShortcutCmd c = FindCmd(o.What);
            string unusable = Lang.F("{0} : pas utilisable maintenant", "{0}: cannot be used now", OrderText(new VoiceOrder { Do = VoiceOrder.Act.Run, What = o.What == "connect" ? "voice" : o.What }));
            bool? now = OrderState(o.What);
            if (o.What == "connect" ? (o.Value > 0) != (now == true) : o.Do == VoiceOrder.Act.Switch && now == (o.Value > 0)) { done(OrderStateText(o.What)); return; }      // déjà fait
            if (c.Ctrl != null && !c.Ctrl.Enabled || o.What == "muterig" && (worker == null || rigAfSupported != 1)) { done(unusable); return; }
            bool opens = Array.IndexOf(OrderOpens, o.What) >= 0;
            if (opens && !Desk.Enabled(Handle)) { done(unusable); return; }      // une autre fenêtre attend d'abord une réponse
            orderMsg = null;
            if (opens && !orderTest) Desk.Front(Handle);
            navKeyed = true;
            IntPtr front = navWin;
            BeginInvokeSafe(delegate { RunCmd(c, Keys.None); });      // à part : une fenêtre qui attend une réponse ne doit pas retenir l'ordre
            if (now != null && o.What != "connect") { string id = o.What; bool to = !now.Value; OrderUndo(delegate { if (OrderState(id) == to) RunCmd(FindCmd(id), Keys.None); }, () => OrderStateText(id)); }
            if (o.What == "frequp" || o.What == "freqdown") { OrderSettle(700, 700, () => true, () => OrderFreqText(SdrAlone && sdrKind != "" ? 2 : 0), done); return; }
            // Le message que SDRLink vient d'afficher dit mieux le résultat (scan, mémoire…) ; sinon, le nom de la commande et son état.
            OrderSettle(600, 600, () => true, delegate
            {
                if (navWin != front && navWin != Handle && navWin != IntPtr.Zero && VoiceWants("tab")) return "";      // la fenêtre ouverte vient de dire son titre
                string m = orderMsg;
                return now != null && o.What != "scan" && o.What != "connect" ? OrderStateText(o.What) : !string.IsNullOrEmpty(m) ? SpeechText.Message(m) : OrderStateText(o.What);
            }, done);
        }

        string orderMsg;      // dernier message de la ligne du bas pendant un ordre

        // « aller sur… » : la fenêtre passe devant et l'élément est choisi, sans être actionné.
        void OrderGo(string id, Action<string> done)
        {
            Control t = OrderSpot(id);
            if (!t.Visible || !t.Enabled || !t.CanFocus || !Desk.Enabled(Handle)) { done(Lang.F("{0} : pas utilisable maintenant", "{0}: cannot be used now", OrderText(new VoiceOrder { Do = VoiceOrder.Act.Run, What = id }))); return; }
            if (!orderTest) Desk.Front(Handle);
            t.Focus();
            vFocus = t; vFocusState = VoiceStateOf(t); navWin = Handle;      // dit une seule fois
            NavRingWake(); NavMark();
            done(VoiceDescribe(t));
        }

        // ------------------------------------------------------------ Alt + Tab : « SDRLink » est dit dès que sa fenêtre est choisie dans la liste (c'est le moment de lâcher les touches), ou à l'arrivée si la liste a été trop brève

        const string WinKey = "fenetre"; static string WinName { get { string id = Voice.VoiceId; return VoiceWords.Is(id) && VoiceWords.Plan("SDRLink", id.Substring(VoiceWords.Prefix.Length)) != null ? "SDRLink" : "S D R Link"; } }      // épelé : les voix liraient « sdrlink » comme un mot
        bool winComing;
        int winListing, winListEnd = unchecked(Environment.TickCount - 100000);
        readonly object winGate = new object();
        bool winHere; int winHereAt;

        void WinTold(bool yes) { lock (winGate) { winHere = yes; winHereAt = Environment.TickCount; } }
        bool WinFresh() { lock (winGate) { if (winHere && Since(winHereAt) < 2000) return true; winHere = true; winHereAt = Environment.TickCount; return false; } }

        // WM_ACTIVATEAPP : 0 = un autre programme passe devant, 1 = SDRLink revient ; LParam = fil d'exécution de la fenêtre qui était devant
        void VoiceWindow(ref Message m)
        {
            if (m.Msg != 0x1C || voiceTimer == null) return;
            if (m.WParam == IntPtr.Zero) { WinTold(false); return; }
            if (winComing || !VoiceWants("win") || !(Volatile.Read(ref winListing) != 0 || Since(Volatile.Read(ref winListEnd)) < 400 || Desk.Lister((int)m.LParam.ToInt64()))) return;      // ni après un clic, ni quand un autre programme se ferme
            winComing = true;
            BeginInvokeSafe(delegate
            {
                winComing = false;
                if (Desk.Root(Desk.Fore()) != Handle || WinFresh()) return;
                Log.Write("Voix : arrivée par Alt + Tab");
                Voice.Hush(Voice.Info);
                Voice.Say(WinName + ".", Voice.Info, WinKey);
            });
        }

        // Appelée par VoiceTick : tant que la liste est à l'écran, elle est lue à part (elle est à Windows, SDRLink ne fait que la lire).
        void VoiceSwitching()
        {
            if (!VoiceWants("win") || !Desk.Switching() || Interlocked.CompareExchange(ref winListing, 1, 0) != 0) return;
            IntPtr h = Handle;
            WinTold(false);
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    List<string> names = Desk.Titles(h);
                    string was = null;
                    int still = 0;
                    while (Desk.Switching())
                    {
                        string s = Desk.Picked();
                        bool now = s != null && names.Contains(s), before = was != null && names.Contains(was);
                        still = s == was ? still + 1 : 0;
                        was = s;
                        if (now && !before) { Log.Write("Voix : liste Alt + Tab, SDRLink choisi"); Voice.Hush(Voice.Info); Voice.Say(WinName + ".", Voice.Info, WinKey); }
                        if (now) WinTold(true); else if (before) { WinTold(false); Voice.Drop(WinKey); }
                        Thread.Sleep(still < 100 ? 25 : 200);
                    }
                }
                catch (Exception ex) { Log.Write("Voix : liste Alt + Tab : " + ex.Message); }
                finally { Volatile.Write(ref winListEnd, Environment.TickCount); Interlocked.Exchange(ref winListing, 0); }
            });
        }
    }
}
