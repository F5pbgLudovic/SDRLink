using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace SDRLink
{
    // 1.90 : la voix. SDRLink dit à voix haute la fréquence, la bande, le mode, l'émission, le WebSDR ouvert, ses messages et
    // l'élément choisi avec Tab, et répond aux touches « Dire… ». Bouton « Voix » (après « Raccourcis ») : tous les réglages et la
    // liste des commandes. La voix ne fait que lire : rien n'est jamais envoyé au poste ni au WebSDR.
    public partial class MainForm
    {
        const int GVoice = 7;                       // groupe « Voix » de la fenêtre « Raccourcis »
        const int StillFreq = 600, StillMsg = 350;  // durée (ms) sans changement avant de dire une fréquence, un message
        Button btnVoice;
        Form voiceForm;
        Action voiceFormRefresh;
        Timer voiceTimer;

        // Annonces, une case chacune ; celles que l'opérateur ne veut pas sont dans settings.VoiceMute.
        static readonly string[] VoiceKinds = { "freq", "band", "mode", "tx", "sdr", "msg", "tab", "win" };

        static string VoiceKindName(string kind)
        {
            switch (kind)
            {
                case "freq": return Lang.T("Fréquence, quand elle ne bouge plus", "Frequency, once it stops moving");
                case "band": return Lang.T("Changement de bande", "Band change");
                case "mode": return Lang.T("Mode", "Mode");
                case "tx": return Lang.T("Émission (écoute au casque)", "Transmit (headphones)");
                case "sdr": return Lang.T("WebSDR prêt", "WebSDR ready");
                case "msg": return Lang.T("Messages de SDRLink (ligne du bas)", "SDRLink messages (bottom line)");
                case "win": return Lang.T("SDRLink choisi avec Alt+Tab", "SDRLink reached with Alt+Tab");
                default: return Lang.T("Bouton ou case choisi avec Tab", "Button or box reached with Tab");
            }
        }

        bool VoiceWants(string kind) { return Voice.On && !settings.VoiceMute.Contains(kind); }

        // ------------------------------------------------------------ mise en place

        void BuildVoiceButton(FlowLayoutPanel row)
        {
            btnVoice = Btn("Voix", "Voice", delegate { ShowVoice(); });
            Tr(delegate
            {
                tips.SetToolTip(btnVoice, Lang.T("SDRLink dit à voix haute la fréquence, le mode et ses messages : réglages et liste des commandes (clic droit : couleur du bouton)",
                    "SDRLink says the frequency, the mode and its messages aloud: settings and list of commands (right-click: button colour)"));
                if (voiceForm != null && !voiceForm.IsDisposed) voiceForm.Close();
            });
            btnVoice.Tag = Theme.Custom;
            AddColorMenu(btnVoice, Slot("VoiceOff", () => Lang.T("Couleur voix désactivée", "Colour when the voice is off")),
                Slot("VoiceOn", () => Lang.T("Couleur voix activée", "Colour when the voice is on")));
            Tr(UpdateVoiceButton);
            row.Controls.Add(btnVoice);
        }

        // Rouge quand la voix est activée ; les deux couleurs se choisissent au clic droit.
        void UpdateVoiceButton()
        {
            if (btnVoice == null) return;
            int c = ColorOf(settings.VoiceOn ? "VoiceOn" : "VoiceOff");
            if (c < 0 && settings.VoiceOn) c = 0xB41E1E;
            if (c < 0) Theme.StyleButton(btnVoice); else PaintCustom(btnVoice, c);
        }

        // Commandes de la voix, données aussi à la fenêtre « Raccourcis » (groupe « Voix ») ; touche proposée la première fois.
        static readonly string[] VoiceIds = { "v-on", "v-freq", "v-mode", "v-volume", "v-sdr", "v-rig", "v-all", "v-stop", "v-keys", "v-time", "v-phones", "v-again" };
        static readonly Keys[] VoiceKeys =
        {
            Keys.Control | Keys.F12, Keys.F5, Keys.F6, Keys.F7, Keys.F8, Keys.F9, Keys.F11, Keys.F12,
            Keys.Shift | Keys.F5, Keys.Shift | Keys.F6, Keys.Shift | Keys.F7, Keys.Shift | Keys.F11
        };

        static string VoiceCmdName(string id)
        {
            switch (id)
            {
                case "v-on": return Lang.T("Voix : marche ou arrêt", "Voice: on or off");
                case "v-freq": return Lang.T("Dire la fréquence", "Say the frequency");
                case "v-mode": return Lang.T("Dire le mode", "Say the mode");
                case "v-volume": return Lang.T("Dire le volume du WebSDR", "Say the WebSDR volume");
                case "v-sdr": return Lang.T("Dire le WebSDR ouvert", "Say which WebSDR is open");
                case "v-rig": return Lang.T("Dire l'état du poste", "Say the rig status");
                case "v-all": return Lang.T("Tout dire", "Say everything");
                case "v-stop": return Lang.T("Faire taire la voix", "Silence the voice");
                case "v-keys": return Lang.T("Dire la liste des touches", "Say the list of keys");
                case "v-time": return Lang.T("Dire l'heure UTC", "Say the UTC time");
                case "v-phones": return Lang.T("Écoute au casque : oui ou non", "Headphones: yes or no");
                default: return Lang.T("Répéter la dernière phrase", "Repeat the last sentence");
            }
        }

        static bool IsVoiceCmd(string id) { return id.StartsWith("v-", StringComparison.Ordinal); }

        // Appelée par InitShortcuts.
        void AddVoiceCmds()
        {
            foreach (string id in VoiceIds)
            {
                string v = id;
                AddCmd(GVoice, v, () => VoiceCmdName(v), null, delegate { VoiceRun(v); }, false, false, false);
            }
        }

        void InitVoice()
        {
            VoiceSettings();
            InitNav();
            Voice.On = settings.VoiceOn;
            voiceTimer = new Timer { Interval = 150 };
            voiceTimer.Tick += delegate { VoiceTick(); };
            if (Voice.On) voiceTimer.Start();
            string test = Environment.GetEnvironmentVariable("SDRLINK_TEST_VOICE");      // essai, copie isolée : ouvre la fenêtre
            if (Environment.GetEnvironmentVariable("SDRLINK_DATA") != null && test != null)
                Shown += delegate
                {
                    Timer tm = new Timer { Interval = 3000 };
                    tm.Tick += delegate { tm.Stop(); tm.Dispose(); ShowVoice(); if (test == "tout") foreach (string id in VoiceIds) if (id != "v-on" && id != "v-stop" && id != "v-phones") Log.Write("Essai voix " + id + " : " + VoiceAnswer(id)); };
                    tm.Start();
                };
        }

        // Réglages recopiés pour le fil de la voix.
        void VoiceSettings()
        {
            Voice.Id = settings.VoiceId;
            Voice.OutId = settings.VoiceOutId;
            Voice.Speed = settings.VoiceSpeed;
            Voice.Volume = settings.VoiceVolume;
            Voice.Headset = settings.VoicePhones;
            VoiceGuards();
        }

        void VoiceGuards()
        {
            Voice.TxCardId = settings.TuneCardId ?? "";
            Voice.CableName = cableSink != null ? cableSink.DeviceName ?? "" : "";
            Voice.OnAir = Transmitting || tuneTone != null;
        }

        void SetVoiceOn(bool on)
        {
            if (settings.VoiceOn == on) return;
            settings.VoiceOn = on;
            UpdateVoiceButton();
            VoiceGuards();
            Log.Write("Voix : " + (on ? "activée" : "coupée"));
            if (on)
            {
                Voice.On = true;
                if (!settings.VoiceKeysGiven) { settings.VoiceKeysGiven = true; VoiceProposeKeys(); }
                VoiceBase();
                voiceTimer.Start();
                Voice.Say(SpeechText.Say("voix activée") + ".", Voice.Ask, null);
            }
            else
            {
                voiceTimer.Stop();
                navRing.Hide();
                Voice.Stop();
                Voice.On = false;
                Voice.Say(SpeechText.Say("voix coupée") + ".", Voice.Ask, null);
            }
            settings.Save();
            if (voiceFormRefresh != null) voiceFormRefresh();
        }

        // Seulement sur une commande sans touche, jamais à la place d'un raccourci déjà donné. Rend le nombre de touches posées.
        int VoiceProposeKeys()
        {
            int n = 0;
            for (int i = 0; i < VoiceIds.Length; i++)
            {
                if (settings.Shortcuts.ContainsKey(VoiceIds[i]) || settings.Shortcuts.ContainsValue((int)VoiceKeys[i]) || ShortcutProblem(VoiceKeys[i], false) != null) continue;
                settings.Shortcuts[VoiceIds[i]] = (int)VoiceKeys[i];
                n++;
            }
            return n;
        }

        string VoiceKeyOf(string id) { int k; return settings.Shortcuts.TryGetValue(id, out k) ? KeysText((Keys)k) : ""; }

        // ------------------------------------------------------------ suivi : 7 fois par seconde, seulement quand la voix est en marche

        long vFreq, vFreqSaid;
        string vMode, vModeSaid;
        int vBandSaid = -1;
        DateTime vFreqAt, vModeAt, vTxAt, vMsgAt, vSaidAt;
        bool vTx, vTxSaid, vRigOnline;
        string vMsg, vMsgSaid;
        bool vMsgAlert;

        long VoiceFreq() { return CurrentFreq(); }

        // Mode dit : celui du poste quand SDRLink le suit, sinon celui du WebSDR.
        string VoiceMode()
        {
            if (!SdrAlone && worker != null && rigF > 0 && !string.IsNullOrEmpty(rigM)) return Modes.Display(rigM);
            string fam = Modes.SdrFamily(sdrM);
            string m = fam != "" ? fam.ToUpperInvariant() : (sdrM ?? "").ToUpperInvariant();
            return sdrKind != "" && m != "" ? m : null;
        }

        // Ce que l'opérateur a déjà sous les yeux ou sous les doigts n'est pas une nouveauté.
        void VoiceBase()
        {
            vFreq = vFreqSaid = VoiceFreq();
            vBandSaid = Bands.At(vFreq);
            vMode = vModeSaid = VoiceMode();
            vTx = vTxSaid = Transmitting;
            vRigOnline = rigOnline;
            vMsg = null;
        }

        void VoiceTick()
        {
            DateTime now = DateTime.UtcNow;
            VoiceGuards();
            ScreenReader.Poll();
            VoiceSwitching();
            NavTick();
            NavMark();
            // ---- émission : dite au casque seulement (Voice se tait au haut-parleur) ; le retour en réception n'est jamais dit
            bool tx = Transmitting;
            if (tx != vTx) { vTx = tx; vTxAt = now; }
            if (vTx != vTxSaid && (now - vTxAt).TotalMilliseconds >= 150)
            {
                vTxSaid = vTx;
                if (vTx && VoiceWants("tx")) Voice.Say(SpeechText.Say("émission") + ".", Voice.Info, "tx");
            }
            if (orderBusy || oState != OSt.Idle) return;      // un ordre parlé est en cours : c'est lui qui dira le résultat
            // ---- message de SDRLink : le dernier d'une rafale
            if (vMsg != null && (now - vMsgAt).TotalMilliseconds >= StillMsg)
            {
                string t = vMsg; bool alert = vMsgAlert;
                vMsg = null; vMsgAlert = false;
                if (t != vMsgSaid || (now - vSaidAt).TotalSeconds > 10)
                {
                    vMsgSaid = t; vSaidAt = now;
                    // Enregistrement en cours : les annonces iraient dans l'enregistrement des haut-parleurs.
                    if (alert || recorder == null) Voice.Say((alert ? SpeechText.Say("attention") + ". " : "") + SpeechText.Message(t) + ".", alert ? Voice.Alert : Voice.Info, "msg");
                }
            }
            if (tx) return;      // split, décalage : en émission la fréquence lue peut être une autre
            long f = VoiceFreq();
            string m = VoiceMode();
            if (f != vFreq) { vFreq = f; vFreqAt = now; }
            if (m != vMode) { vMode = m; vModeAt = now; }
            if (WheelActive || SdrWheelActive || (scanning && !scanHolding)) return;      // le scan passe d'une fréquence à l'autre : dite quand il s'arrête sur un signal
            bool freqNew = vFreq > 0 && Math.Abs(vFreq - vFreqSaid) >= 10 && (now - vFreqAt).TotalMilliseconds >= StillFreq;
            bool modeNew = vMode != null && vMode != vModeSaid && (now - vModeAt).TotalMilliseconds >= StillFreq;
            if (!freqNew && !modeNew) return;
            if (freqNew && vMode != vModeSaid && !modeNew) return;      // le mode bouge encore : tout sera dit en une phrase
            List<string> say = new List<string>();
            if (freqNew)
            {
                int band = Bands.At(vFreq);
                if (band != vBandSaid && VoiceWants("band")) say.Add(band >= 0 ? SpeechText.Band(band) : SpeechText.Say("hors bande amateur"));
                vBandSaid = band;
                if (VoiceWants("freq")) say.Add(SpeechText.Freq(vFreq));
                vFreqSaid = vFreq;
            }
            if (modeNew)
            {
                if (VoiceWants("mode")) say.Add(SpeechText.Mode(vMode));
                vModeSaid = vMode;
            }
            if (say.Count > 0 && recorder == null) Voice.Say(string.Join(", ", say.ToArray()) + ".", Voice.Info, "freq", worker != null && rigOnline && !SdrAlone);
        }

        // Appelée par ShowStatus pour chaque message montré (un type de message masqué n'est pas dit non plus).
        void VoiceStatus(string text)
        {
            if (orderBusy) orderMsg = text;
            if (!Voice.On) return;
            bool lost = vRigOnline && !rigOnline && worker != null;
            vRigOnline = rigOnline;
            if (!VoiceWants("msg") && !lost) return;
            vMsg = text; vMsgAt = DateTime.UtcNow;
            if (lost) vMsgAlert = true;
        }

        // Page d'un WebSDR reconnue par SDRLink.
        void VoiceSdrReady()
        {
            if (!VoiceWants("sdr") || recorder != null) return;
            string s = Lang.F("WebSDR prêt : {0}", "WebSDR ready: {0}", VoiceSdrName()), id = Voice.VoiceId;
            // voix enregistrée qui n'a pas le nom de la station : l'annonce reste dans cette voix, sans le nom (F9 le dit)
            if (VoiceWords.Is(id) && VoiceWords.Plan(s, id.Substring(VoiceWords.Prefix.Length)) == null) s = s.Substring(0, s.IndexOf(':')).Trim();
            Voice.Say(s + ".", Voice.Info, "sdr");
        }

        string VoiceSdrName()
        {
            string u = web.Source != null ? web.Source.ToString() : "";
            return SpeechText.Message(u.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? NearbyName(u) : "");
        }

        // ------------------------------------------------------------ commandes « Dire… »

        void VoiceRun(string id)
        {
            if (id == "v-on") { SetVoiceOn(!settings.VoiceOn); return; }
            if (id == "v-stop") { Voice.Stop(); return; }
            VoiceGuards();
            if (id == "v-phones")
            {
                settings.VoicePhones = Voice.Headset = !settings.VoicePhones;
                settings.Save();
                if (voiceFormRefresh != null) voiceFormRefresh();
            }
            Voice.Say(VoiceAnswer(id), Voice.Ask, null);
        }

        string VoiceVolumeText() { return VoiceVolumeText(trkVolume.Value); }
        static string VoiceVolumeText(int v) { return SpeechText.Say("volume") + " " + v + " " + SpeechText.Units(v + " " + SpeechText.Raw("pour cent")).Substring(v.ToString().Length + 1); }

        string VoiceAnswer(string id)
        {
            string none = Lang.T("Aucun WebSDR ouvert", "No WebSDR open") + ".";
            switch (id)
            {
                case "v-freq": return SdrAlone && OrderBothHeard() ? OrderFreqText(1) + " " + OrderFreqText(2) : OrderFreqText(0);      // synchro désactivée : les deux fréquences
                case "v-band": { int b = Bands.At(VoiceFreq()); return (b >= 0 ? SpeechText.Band(b) : SpeechText.Say("hors bande amateur")) + "."; }
                case "v-mode": return SpeechText.Mode(VoiceMode()) + ".";
                case "v-volume": return VoiceVolumeText() + ".";
                case "v-sdr": return sdrKind == "" ? none : "WebSDR : " + VoiceSdrName() + ".";
                case "v-rig":
                    if (worker == null) return SpeechText.Say("aucun poste connecté") + ".";
                    return SpeechText.Say("poste") + " : " + SpeechText.Message(lastRigMsg) + ".";
                case "v-all":
                    return VoiceAnswer("v-freq") + " " + VoiceAnswer("v-mode") + " " + VoiceAnswer("v-sdr") + " " + VoiceAnswer("v-volume") + " " + VoiceAnswer("v-rig")
                        + (scanning ? " " + Lang.T("Scan en cours", "Scan running") + "." : "");
                case "v-keys":
                {
                    string s = SpeechText.Say("liste des touches") + ". ";
                    foreach (string v in VoiceIds)
                    {
                        string k = VoiceKeyOf(v);
                        if (k.Length > 0) s += SpeechText.Keys(k) + " : " + SpeechText.Message(VoiceCmdName(v)) + ". ";
                    }
                    return s.Trim();
                }
                case "v-time": return SpeechText.Time(DateTime.UtcNow) + ".";
                case "v-phones":
                    return (settings.VoicePhones ? Lang.T("Écoute au casque : la voix parle aussi pendant l'émission", "Headphones: the voice also speaks while transmitting")
                        : Lang.T("Écoute au haut-parleur : la voix se tait pendant l'émission", "Loudspeaker: the voice is silent while transmitting")) + ".";
                case "v-again": return Voice.Last.Length > 0 ? Voice.Last : SpeechText.Say("rien à répéter") + ".";
            }
            return "";
        }

        // ------------------------------------------------------------ élément choisi au clavier, résultat d'un raccourci

        // Nom d'un bouton, d'une case, d'une liste… : celui de la fenêtre « Raccourcis », son texte, ou le libellé posé devant lui.
        string VoiceNameOf(Control c)
        {
            if (!string.IsNullOrEmpty(c.AccessibleName)) return c.AccessibleName;
            foreach (ShortcutCmd s in shortcutCmds) if (s.Ctrl == c) return s.Name();
            bool box = c is ComboBox || c is TextBoxBase || c is TrackBar || c is UpDownBase;
            if (!box && Regex.IsMatch(c.Text, @"\w")) return c.Text;
            if (c.Parent != null)
                for (int i = c.Parent.Controls.GetChildIndex(c) - 1; i >= 0; i--)
                {
                    Label l = c.Parent.Controls[i] as Label;
                    if (l != null && Regex.IsMatch(l.Text, @"\w")) return l.Text;
                    if (box) break;
                }
            string t = tips.GetToolTip(c) ?? "";
            int cut = t.IndexOfAny(new[] { '(', ':', '.', ';', '\n' });
            return cut > 5 ? t.Substring(0, cut) : t;
        }

        static string VoiceStateOf(Control c)
        {
            CheckBox b = c as CheckBox;
            CheckButton k = c as CheckButton;
            TrackBar t = c as TrackBar;
            if (b != null || k != null) return SpeechText.Say((b != null ? b.Checked : k.Checked) ? "marche" : "arrêt");
            if (t != null) return t.Value.ToString();
            if (c is ComboBox || c is TextBoxBase || c is UpDownBase) return c.Text;
            return "";
        }

        string VoiceDescribe(Control c)
        {
            string s = SpeechText.Message(c == web ? Lang.T("Page du WebSDR", "WebSDR page") : VoiceNameOf(c)), v = c == web ? "" : SpeechText.Message(VoiceStateOf(c));
            if (v.Length > 0) s += ", " + v;
            return s + ".";
        }

        Control FocusedControl()
        {
            Control c = ActiveControl;
            while (c is ContainerControl && !(c is UpDownBase) && ((ContainerControl)c).ActiveControl != null) c = ((ContainerControl)c).ActiveControl;
            return c;
        }

        Control vFocus;
        string vFocusState;

        // Touche tapée dans la fenêtre, laissée à Windows : on dit ensuite où l'on est, ou ce qui a changé.
        void VoiceKeyTyped(Keys key)
        {
            if (!VoiceWants("tab")) return;
            Keys code = key & Keys.KeyCode;
            bool move = code == Keys.Tab, change = code == Keys.Space || code == Keys.Up || code == Keys.Down || code == Keys.Left || code == Keys.Right || code == Keys.PageUp || code == Keys.PageDown || code == Keys.Home || code == Keys.End;
            if (!move && !change || (key & (Keys.Control | Keys.Alt)) != 0) return;
            if (move) Voice.Hush(Voice.Info);
            VoiceLater(move ? 60 : 300, delegate
            {
                Control c = FocusedControl();
                if (c == null || c.IsDisposed || recorder != null) return;
                string state = VoiceStateOf(c);
                if (c != vFocus || move) Voice.Say(VoiceDescribe(c), Voice.Info, "tab");
                else if (state != vFocusState && state.Length > 0) Voice.Say(SpeechText.Message(state) + ".", Voice.Info, "tab");
                vFocus = c;
                vFocusState = state;
            });
        }

        void VoiceLater(int ms, Action a)
        {
            Timer t = new Timer { Interval = ms };
            t.Tick += delegate { t.Stop(); t.Dispose(); if (!IsDisposed && Voice.On) a(); };
            t.Start();
        }

        // Après un raccourci : si SDRLink n'a rien affiché, la voix dit elle-même le bouton et son nouvel état.
        void VoiceAfterCmd(ShortcutCmd c)
        {
            if (!Voice.On || orderBusy || IsVoiceCmd(c.Id) || !VoiceWants("msg")) return;
            if (c.Id == "volup" || c.Id == "voldown") { Voice.Say(VoiceVolumeText() + ".", Voice.Info, "tab"); return; }
            if (c.Ctrl == null || c.Id == "ptt" || c.Id == "voice" || c.Id.StartsWith("mode", StringComparison.Ordinal)) return;      // fréquence, mode, émission : dits par leur propre annonce
            DateTime at = DateTime.UtcNow;
            VoiceLater(450, delegate { if (vMsgAt < at.AddMilliseconds(-50) && (navWin == IntPtr.Zero || navWin == Handle) && PlusMenu() == null && recorder == null && !c.Ctrl.IsDisposed) Voice.Say(VoiceDescribe(c.Ctrl), Voice.Info, "tab"); });
        }

        // ------------------------------------------------------------ fenêtre « Voix »

        // Touches proposées pour les ordres parlés : seules, elles servent peu.
        static readonly int[] OrderKeys = { 0x5D, 0xA3, 0x91, 0x13, 0x7C, 0x7D, 0x7E, 0x7F };
        static string OrderKeyName(int vk)
        {
            return vk == 0x5D ? Lang.T("Menu (à gauche de Ctrl droite)", "Menu (left of the right Ctrl)") : vk == 0xA3 ? Lang.T("Ctrl droite", "Right Ctrl") : vk == 0x13 ? "Pause" : KeyName((Keys)vk);
        }

        void ShowOrderList(Form owner)
        {
            VoiceOrders v = new VoiceOrders(OrdersLang, OrderHas, OrderPlace);
            Form f = new Form { Text = "SDRLink : " + Lang.T("Liste des ordres…", "List of orders…").TrimEnd('…'), Font = Font, Icon = Icon, ShowInTaskbar = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterParent, KeyPreview = true };
            float z = ScreenDpi() / 96f;
            f.ClientSize = new Size((int)(640 * z), Math.Min((int)(700 * z), WorkArea.Height - (int)(80 * z)));
            TextBox t = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, Text = v.Guide(), AccessibleName = f.Text };
            f.Controls.Add(t);
            f.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) f.Close(); };
            Theme.Apply(f);
            f.Shown += delegate { t.Select(0, 0); };
            f.Show(owner);
        }

        class VoiceOut { public string Id, Name; public override string ToString() { return Name; } }

        void ShowVoice()
        {
            if (voiceForm != null && !voiceForm.IsDisposed)
            {
                if (voiceForm.WindowState == FormWindowState.Minimized) voiceForm.WindowState = FormWindowState.Normal;
                voiceForm.Activate();
                return;
            }
            VoiceGuards();
            Form f = new Form
            {
                Text = Lang.T("SDRLink : la voix", "SDRLink: the voice"), Font = Font, Icon = Icon, ShowInTaskbar = false, MinimizeBox = false, MaximizeBox = false,
                FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.Manual, KeyPreview = true
            };
            float z = ScreenDpi() / 96f;
            int wide = (int)(620 * z);
            TableLayoutPanel t = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, Padding = new Padding(12), Location = new Point(0, 0) };
            Action<Control, int> add = delegate(Control c, int top) { c.Margin = new Padding(0, top, 0, 0); t.Controls.Add(c); };

            FlowLayoutPanel head = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            CheckBox on = new CheckBox { AutoSize = true, Text = Lang.T("Activer la voix", "Turn the voice on"), Checked = settings.VoiceOn, Margin = new Padding(0, 5, 20, 0) };
            on.Font = new Font(Font, FontStyle.Bold);
            Func<string, Button> mk = text => new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size((int)(90 * z), (int)(28 * z)), Margin = new Padding(0, 0, 8, 0) };
            Button bTest = mk(Lang.T("Écouter un essai", "Play a sample")), bHush = mk(Lang.T("Faire taire", "Silence"));
            head.Controls.AddRange(new Control[] { on, bTest, bHush });
            add(head, 0);

            TableLayoutPanel g = new TableLayoutPanel { AutoSize = true, ColumnCount = 4 };
            Func<string, Label> lab = text => new Label { AutoSize = true, Text = text, Margin = new Padding(0, 7, 6, 0) };
            ComboBox cbVoice = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = (int)(210 * z), AccessibleName = Lang.T("Voix", "Voice") };
            ComboBox cbOut = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = (int)(210 * z), DropDownWidth = (int)(380 * z), AccessibleName = Lang.T("Sortie son :", "Sound output:") };
            Func<int, int, int, string, TrackBar> bar = (min, max, val, name) => new TrackBar { AutoSize = false, TickStyle = TickStyle.None, Minimum = min, Maximum = max, Value = Math.Max(min, Math.Min(max, val)), SmallChange = Math.Max(1, (max - min) / 16), LargeChange = Math.Max(1, (max - min) / 5), Size = new Size((int)(150 * z), (int)(28 * z)), AccessibleName = name };
            TrackBar tSpeed = bar(-8, 8, settings.VoiceSpeed, Lang.T("Vitesse :", "Speed:")), tVol = bar(5, 100, settings.VoiceVolume, Lang.T("Volume :", "Volume:"));
            g.Controls.Add(lab(Lang.T("Voix :", "Voice:")), 0, 0); g.Controls.Add(cbVoice, 1, 0); g.Controls.Add(lab(Lang.T("Vitesse :", "Speed:")), 2, 0); g.Controls.Add(tSpeed, 3, 0);
            g.Controls.Add(lab(Lang.T("Sortie son :", "Sound output:")), 0, 1); g.Controls.Add(cbOut, 1, 1); g.Controls.Add(lab(Lang.T("Volume :", "Volume:")), 2, 1); g.Controls.Add(tVol, 3, 1);
            add(g, 8);
            CheckBox phones = new CheckBox { AutoSize = true, Checked = settings.VoicePhones, Text = Lang.T("J'écoute au casque : la voix parle aussi pendant l'émission", "I use headphones: the voice also speaks while transmitting") };
            add(phones, 6);
            Label info = new Label { AutoSize = true, Tag = Theme.Custom, MaximumSize = new Size(wide, 0) };
            add(info, 4);

            Label h1 = new Label { AutoSize = true, Tag = Theme.Custom, Font = new Font(Font, FontStyle.Bold), ForeColor = Theme.RigFreq, Text = Lang.T("Annonces : ce que SDRLink dit de lui-même", "Announcements: what SDRLink says by itself") };
            add(h1, 10);
            TableLayoutPanel kinds = new TableLayoutPanel { AutoSize = true, ColumnCount = 2 };
            foreach (string kind in VoiceKinds)
            {
                string k = kind;
                CheckBox c = new CheckBox { AutoSize = true, Text = VoiceKindName(k), Checked = !settings.VoiceMute.Contains(k), Margin = new Padding(0, 2, 24, 0) };
                c.CheckedChanged += delegate
                {
                    settings.VoiceMute.Remove(k);
                    if (!c.Checked) settings.VoiceMute.Add(k);
                    settings.Save();
                };
                kinds.Controls.Add(c);
            }
            add(kinds, 2);

            // ---- ordres parlés
            Label h3 = new Label { AutoSize = true, Tag = Theme.Custom, Font = h1.Font, ForeColor = Theme.RigFreq, Text = Lang.T("Ordres parlés : tenir la touche, parler après le bip, lâcher", "Spoken orders: hold the key, speak after the beep, release") };
            add(h3, 10);
            FlowLayoutPanel oHead = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            CheckBox oOn = new CheckBox { AutoSize = true, Text = Lang.T("Activer les ordres parlés", "Turn spoken orders on"), Checked = settings.OrdersOn, Margin = new Padding(0, 5, 20, 0) };
            Button bList = mk(Lang.T("Liste des ordres…", "List of orders…"));
            oHead.Controls.AddRange(new Control[] { oOn, bList });
            add(oHead, 2);
            TableLayoutPanel og = new TableLayoutPanel { AutoSize = true, ColumnCount = 4 };
            Func<string, string, ComboBox> box = (name, dummy) => new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = (int)(210 * z), DropDownWidth = (int)(330 * z), AccessibleName = name };
            ComboBox cbKey = box(Lang.T("Touche :", "Key:"), ""), cbLang = box(Lang.T("Langue :", "Language:"), ""), cbMic = box(Lang.T("Micro :", "Microphone:"), "");
            cbLang.Width = (int)(130 * z);
            og.Controls.Add(lab(Lang.T("Touche :", "Key:")), 0, 0); og.Controls.Add(cbKey, 1, 0); og.Controls.Add(lab(Lang.T("Langue :", "Language:")), 2, 0); og.Controls.Add(cbLang, 3, 0);
            og.Controls.Add(lab(Lang.T("Micro :", "Microphone:")), 0, 1); og.Controls.Add(cbMic, 1, 1);
            add(og, 2);
            Label oInfo = new Label { AutoSize = true, Tag = Theme.Custom, MaximumSize = new Size(wide, 0) };
            add(oInfo, 2);

            Label h2 = new Label { AutoSize = true, Tag = Theme.Custom, Font = h1.Font, ForeColor = Theme.RigFreq, Text = Lang.T("Commandes (double-clic ou Entrée : essayer)", "Commands (double-click or Enter: try)") };
            add(h2, 10);
            ListView lv = new ListView { View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false, HeaderStyle = ColumnHeaderStyle.Nonclickable, AccessibleName = h2.Text };
            lv.Columns.Add(Lang.T("Commande", "Command"), wide * 62 / 100);
            lv.Columns.Add(Lang.T("Touche", "Key"), wide * 33 / 100);
            foreach (string id in VoiceIds) { ListViewItem it = new ListViewItem(VoiceCmdName(id)) { Tag = id }; it.SubItems.Add(""); lv.Items.Add(it); }
            add(lv, 4);
            FlowLayoutPanel foot = new FlowLayoutPanel { AutoSize = true, WrapContents = true, MaximumSize = new Size(wide, 0) };
            Button bKeys = mk(Lang.T("Changer une touche…", "Change a key…")), bDef = mk(Lang.T("Mettre les touches proposées", "Use the suggested keys")), bClose = mk(Lang.T("Fermer", "Close"));
            foot.Controls.AddRange(new Control[] { bKeys, bDef, bClose });
            add(foot, 8);
            f.Controls.Add(t);

            bool filling = true;
            List<Voice.Installed> voices = Voice.Voices();
            foreach (Voice.Installed v in voices) cbVoice.Items.Add(v.Name.Replace("Microsoft ", ""));
            string cur = Voice.VoiceId;
            cbVoice.SelectedIndex = voices.Count == 0 ? -1 : Math.Max(0, voices.FindIndex(v => v.Id == cur));
            cbVoice.Enabled = voices.Count > 0;
            cbOut.Items.Add(new VoiceOut { Id = "", Name = Lang.T("Sortie par défaut de Windows", "Windows default output") });
            try
            {
                foreach (AudioEndpoints.Endpoint e in AudioEndpoints.All())
                    if (!e.Capture && !Voice.IsTxCard(e.Id) && !Voice.IsCable(e.FullName)) cbOut.Items.Add(new VoiceOut { Id = e.Id, Name = e.FullName });
            }
            catch (Exception ex) { Log.Write("Voix : liste des sorties son impossible : " + ex.Message); }
            int sel = 0;
            for (int i = 1; i < cbOut.Items.Count; i++) if (((VoiceOut)cbOut.Items[i]).Id == settings.VoiceOutId) sel = i;
            if (sel == 0 && settings.VoiceOutId.Length > 0) { cbOut.Items.Add(new VoiceOut { Id = settings.VoiceOutId, Name = settings.VoiceOutName }); sel = cbOut.Items.Count - 1; }      // carte choisie, débranchée en ce moment
            cbOut.SelectedIndex = sel;

            foreach (int k in OrderKeys) cbKey.Items.Add(OrderKeyName(k));
            if (Array.IndexOf(OrderKeys, settings.OrdersKey) < 0) settings.OrdersKey = OrderKeys[0];
            cbKey.SelectedIndex = Array.IndexOf(OrderKeys, settings.OrdersKey);
            cbLang.Items.Add(Lang.T("Automatique", "Automatic"));
            foreach (string c in VoiceOrders.Langs) cbLang.Items.Add(Lang.Names[Array.IndexOf(Lang.Codes, c)]);
            cbLang.SelectedIndex = Array.IndexOf(VoiceOrders.Langs, settings.OrdersLang) + 1;
            cbMic.Items.Add(new VoiceOut { Id = "", Name = Lang.T("Micro par défaut de Windows", "Windows default microphone") });
            try { foreach (AudioEndpoints.Endpoint e in AudioEndpoints.All()) if (e.Capture && e.Id != settings.RecCardId) cbMic.Items.Add(new VoiceOut { Id = e.Id, Name = e.FullName }); }
            catch (Exception ex) { Log.Write("Ordres parlés : liste des micros impossible : " + ex.Message); }
            int mic = 0;
            for (int i = 1; i < cbMic.Items.Count; i++) if (((VoiceOut)cbMic.Items[i]).Id == settings.OrdersMicId) mic = i;
            if (mic == 0 && settings.OrdersMicId.Length > 0) { cbMic.Items.Add(new VoiceOut { Id = settings.OrdersMicId, Name = settings.OrdersMicName }); mic = cbMic.Items.Count - 1; }
            cbMic.SelectedIndex = mic;

            string shown = null, oShown = null;
            Action state = delegate
            {
                string ot = settings.OrdersOn ? earTrouble : null, os = ot != null ? Lang.F("Écoute impossible : {0}", "Listening not possible: {0}", ot)
                    : Lang.T("Jamais d'émission à la voix. Le micro n'est ouvert que pendant que la touche est tenue ; rien ne part sur Internet. Coupez le VOX du poste.",
                        "Never any transmission by voice. The microphone is open only while the key is held; nothing goes over the Internet. Turn the rig's VOX off.");
                if (os != oShown) { oShown = os; oInfo.Text = os; oInfo.ForeColor = ot != null ? (Theme.Dark ? Color.FromArgb(255, 120, 110) : Color.Firebrick) : Theme.Fore; }
                string e = voices.Count == 0 ? Voice.NoVoice : Voice.Error;
                string s = e != null ? Lang.F("Voix impossible : {0}", "Voice not possible: {0}", e)
                    : ScreenReader.Name != null ? Lang.F("{0} est en marche : la voix de SDRLink est prioritaire, elle l'interrompt.", "{0} is running: the SDRLink voice has priority and interrupts it.", ScreenReader.Name)
                    : Lang.T("Au haut-parleur, la voix se tait pendant l'émission : le micro la reprendrait. Elle se tait aussi pendant un enregistrement (REC), sauf pour vous répondre.",
                        "On a loudspeaker the voice is silent while transmitting: the microphone would pick it up. It is also silent during a recording (REC), except to answer you.");
                if (s == shown) return;
                shown = s;
                info.Text = s;
                info.ForeColor = e != null ? (Theme.Dark ? Color.FromArgb(255, 120, 110) : Color.Firebrick) : Theme.Fore;
            };
            Action refresh = delegate
            {
                filling = true;
                on.Checked = settings.VoiceOn;
                phones.Checked = settings.VoicePhones;
                foreach (ListViewItem it in lv.Items) { string k = VoiceKeyOf((string)it.Tag); if (it.SubItems[1].Text != k) it.SubItems[1].Text = k; }
                filling = false;
                state();
            };
            Action save = delegate { settings.Save(); VoiceSettings(); };
            on.CheckedChanged += delegate { if (!filling) SetVoiceOn(on.Checked); };
            phones.CheckedChanged += delegate { if (!filling) { settings.VoicePhones = phones.Checked; save(); } };
            cbVoice.SelectedIndexChanged += delegate { if (!filling && cbVoice.SelectedIndex >= 0) { settings.VoiceId = voices[cbVoice.SelectedIndex].Id; save(); } };
            cbOut.SelectedIndexChanged += delegate { if (filling) return; VoiceOut o = (VoiceOut)cbOut.SelectedItem; settings.VoiceOutId = o.Id; settings.VoiceOutName = o.Id.Length > 0 ? o.Name : ""; save(); };
            tSpeed.ValueChanged += delegate { settings.VoiceSpeed = tSpeed.Value; save(); };
            tVol.ValueChanged += delegate { settings.VoiceVolume = tVol.Value; save(); };
            oOn.CheckedChanged += delegate { SetOrdersOn(oOn.Checked); };
            Action again = delegate { settings.Save(); if (settings.OrdersOn) { OrdersStop(); earFalls = 0; OrdersOpen(); } };
            cbKey.SelectedIndexChanged += delegate { if (!filling) { settings.OrdersKey = OrderKeys[cbKey.SelectedIndex]; again(); } };
            cbLang.SelectedIndexChanged += delegate { if (!filling) { settings.OrdersLang = cbLang.SelectedIndex > 0 ? VoiceOrders.Langs[cbLang.SelectedIndex - 1] : ""; again(); } };
            cbMic.SelectedIndexChanged += delegate { if (filling) return; VoiceOut o = (VoiceOut)cbMic.SelectedItem; settings.OrdersMicId = o.Id; settings.OrdersMicName = o.Id.Length > 0 ? o.Name : ""; settings.Save(); };
            bList.Click += delegate { ShowOrderList(f); };
            bTest.Click += delegate { VoiceGuards(); Voice.Say(SpeechText.Say(VoiceWords.Is(Voice.VoiceId) ? "voix activée" : "essai de la voix") + ". " + SpeechText.Band(Bands.At(14230000)) + ", " + SpeechText.Freq(14230000) + ", " + SpeechText.Mode("USB") + ".", Voice.Ask, null); };
            bHush.Click += delegate { Voice.Stop(); };
            Action run = delegate { if (lv.SelectedItems.Count > 0) VoiceRun((string)lv.SelectedItems[0].Tag); };
            lv.DoubleClick += delegate { run(); };
            lv.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.Handled = e.SuppressKeyPress = true; run(); } };
            bKeys.Click += delegate
            {
                string id = lv.SelectedItems.Count > 0 ? (string)lv.SelectedItems[0].Tag : VoiceIds[0];
                ShowShortcuts();
                SelectShortcutCmd(id);
            };
            bDef.Click += delegate { int n = VoiceProposeKeys(); if (n > 0) settings.Save(); Log.Write("Voix : " + n + " touches proposées posées"); refresh(); };
            bClose.Click += delegate { f.Close(); };
            f.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) f.Close(); };
            f.Activated += delegate { refresh(); };      // retour de la fenêtre « Raccourcis »
            Timer tm = new Timer { Interval = 500 };
            tm.Tick += delegate { state(); };
            f.FormClosed += delegate { tm.Dispose(); if (voiceForm == f) { voiceForm = null; voiceFormRefresh = null; } };

            Theme.Apply(f);
            lv.BackColor = Theme.InputBack;
            lv.ForeColor = Theme.InputFore;
            lv.HandleCreated += delegate { if (Theme.Dark) try { SetWindowTheme(lv.Handle, "DarkMode_Explorer", null); } catch { } };
            refresh();
            lv.Width = wide;
            lv.CreateControl();
            lv.Height = (lv.Items.Count > 0 ? lv.GetItemRect(0).Height : (int)(20 * z)) * VoiceIds.Length + (int)(34 * z);
            f.ClientSize = t.GetPreferredSize(Size.Empty);
            f.AutoSize = true;
            f.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Rectangle area = WorkArea;
            f.Location = new Point(Math.Max(area.Left, Math.Min(area.Right - f.Width, Left + (Width - f.Width) / 2)), Math.Max(area.Top, Math.Min(area.Bottom - f.Height, Top + (Height - f.Height) / 2)));
            voiceForm = f;
            voiceFormRefresh = refresh;
            tm.Start();
            f.Show(this);
        }
    }
}
