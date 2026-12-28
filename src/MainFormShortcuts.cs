using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace SDRLink
{
    // 1.87 : bouton « Raccourcis » (après « Câble SDRLINK »). La case met les raccourcis en service ; un clic sur le bouton ouvre la
    // liste des commandes de SDRLink, où l'on apprend un raccourci en tapant les touches, et où une case masque le bouton de la
    // commande (les commandes importantes restent toujours affichées). « Réinitialiser l'affichage » réaffiche tous les boutons
    // sans toucher aux raccourcis. Les raccourcis de Windows (et ceux pris par un autre logiciel) sont refusés.
    public partial class MainForm
    {
        // Une commande : nom affiché, bouton (ou case) éventuel, action.
        class ShortcutCmd
        {
            public string Id;
            public int Group;
            public Func<string> Name;
            public Control Ctrl;     // bouton à masquer (null : commande sans bouton)
            public Action Run;       // null : on « clique » sur Ctrl
            public bool Fixed;       // toujours affichée (commande importante, ou bouton affiché selon le contexte)
            public bool NoKey;       // bouton qui ouvre un menu à son emplacement : masquable, sans raccourci
            public bool Repeat;      // touche maintenue = commande répétée (fréquence, volume)
        }

        readonly List<ShortcutCmd> shortcutCmds = new List<ShortcutCmd>();
        Button btnShortcuts;
        Form shortcutForm;
        Keys lastShortcutKey;
        DateTime lastShortcutTime;

        static readonly MethodInfo ControlOnClick = typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic);

        void BuildShortcutsButton(FlowLayoutPanel row)
        {
            // 1.87 : bouton simple (sans case) ; la mise en service se fait dans la fenêtre.
            btnShortcuts = Btn("Raccourcis", "Shortcuts", delegate { ShowShortcuts(); });
            Tr(delegate
            {
                tips.SetToolTip(btnShortcuts, Lang.T("Liste des commandes de SDRLink, pour leur donner un raccourci clavier ou masquer leur bouton (clic droit : couleur du bouton)",
                    "List of SDRLink commands, to give them a keyboard shortcut or hide their button (right-click: button colour)"));
                if (shortcutForm != null && !shortcutForm.IsDisposed) shortcutForm.Close();   // rouverte dans la nouvelle langue au besoin
            });
            row.Controls.Add(Colorable("Shortcuts", btnShortcuts));
        }

        void SetShortcutsOn(bool on)
        {
            if (settings.ShortcutsOn == on) return;
            settings.ShortcutsOn = on;
            settings.Save();
            Log.Write("Raccourcis clavier : " + (on ? "en service" : "arrêtés"));
            ShowStatus(on ? Lang.T("Raccourcis clavier en service", "Keyboard shortcuts on") : Lang.T("Raccourcis clavier arrêtés", "Keyboard shortcuts off"));
        }

        Button KeyedButton(string key)
        {
            foreach (KeyValuePair<Button, string> p in plainColorKeys) if (p.Value == key) return p.Key;
            return null;
        }

        void AddCmd(int group, string id, Func<string> name, Control ctrl, Action run, bool isFixed, bool noKey, bool repeat)
        {
            if (ctrl == null && run == null) return;
            shortcutCmds.Add(new ShortcutCmd { Group = group, Id = id, Name = name, Ctrl = ctrl, Run = run, Fixed = isFixed, NoKey = noKey, Repeat = repeat });
        }

        // Liste des commandes, dans l'ordre des lignes de la fenêtre. Appelée à la fin de BuildUi (tous les boutons existent).
        void InitShortcuts()
        {
            const int G1 = 0, G2 = 1, G3 = 2, G4 = 3, G5 = 4, G6 = 5, G7 = 6;
            AddCmd(G1, "connect", () => Lang.T("Connecter", "Connect") + " / " + Lang.T("Déconnecter", "Disconnect"), btnConnect, null, true, false, false);
            AddCmd(G1, "autoconnect", () => Lang.T("Connexion auto au démarrage", "Auto-connect at startup"), chkAuto, null, false, false, false);
            AddCmd(G1, "vcom", () => Lang.T("Port COM virtuel…", "Virtual COM port…"), btnVcom, null, false, false, false);
            AddCmd(G1, "tci", () => Lang.T("Serveur TCI…", "TCI server…"), btnTci, null, false, false, false);
            AddCmd(G1, "log", () => Lang.T("Ouvrir le journal", "Open log"), KeyedButton("Log"), null, false, false, false);
            AddCmd(G1, "dark", () => Lang.T("Mode sombre", "Dark mode"), chkDark, null, false, false, false);
            AddCmd(G1, "palette", () => Lang.T("Palette des couleurs", "Colour palette"), btnPalette, null, false, true, false);
            AddCmd(G1, "look", () => Lang.T("Look ▾", "Look ▾"), KeyedButton("Look"), null, false, true, false);
            AddCmd(G1, "panel", () => Lang.T("Panneau de commande", "Control panel"), KeyedButton("Panel"), null, false, false, false);
            AddCmd(G1, "textsize", () => Lang.T("Taille du texte…", "Text size…"), KeyedButton("TextSize"), null, false, false, false);
            AddCmd(G1, "updates", () => Lang.T("Vérifier les mises à jour", "Check for updates"), chkUpdates, null, false, false, false);
            AddCmd(G1, "impexp", () => Lang.T("Import/Export ▾", "Import/Export ▾"), KeyedButton("ImportExport"), null, false, true, false);
            AddCmd(G1, "callsign", () => "Pseudo/Call", btnCallsign, null, false, false, false);

            AddCmd(G2, "cable", () => Lang.T("Câble SDRLINK ▾", "SDRLINK cable ▾"), btnCable, null, false, true, false);
            AddCmd(G2, "shortcuts", () => Lang.T("Raccourcis", "Shortcuts"), btnShortcuts, delegate { ShowShortcuts(); }, true, false, false);
            AddCmd(G2, "voice", () => Lang.T("Voix", "Voice"), btnVoice, delegate { ShowVoice(); }, false, false, false);

            for (int i = 0; i < 4; i++)
            {
                int d = i;
                AddCmd(G3, "sync" + i, () => Lang.T("Synchro :", "Sync:") + " " + (d < cbDirection.Items.Count ? cbDirection.Items[d].ToString() : ""), null,
                    delegate { if (d < cbDirection.Items.Count) cbDirection.SelectedIndex = d; }, false, false, false);
            }
            AddCmd(G3, "syncmode", () => Lang.T("Synchroniser le mode", "Sync mode"), chkMode, null, false, false, false);
            AddCmd(G3, "mutetx", () => Lang.T("Couper le son du WebSDR en émission", "Mute WebSDR while transmitting"), chkMute, null, true, false, false);
            AddCmd(G3, "notch", () => Lang.T("Notch auto (DNF)", "Auto notch (DNF)"), chkNotch, null, false, false, false);
            AddCmd(G3, "dnr", () => "DNR", btnDnr, null, false, false, false);
            AddCmd(G3, "scansetup", () => Lang.T("Conf scan", "Scan setup"), KeyedButton("ScanSetup"), null, false, false, false);
            AddCmd(G3, "scan", () => Lang.T("▶ Scan", "▶ Scan"), btnScan, null, false, false, false);

            AddCmd(G4, "ptt", () => "PTT", btnPtt, null, true, false, false);
            for (int i = 0; i < ModeButtonModes.Length; i++)
            {
                string mode = ModeButtonModes[i];
                AddCmd(G4, "mode" + mode, () => Lang.T("Mode", "Mode") + " " + ModeButtonText(mode, false), modeButtons[i], null, false, false, false);
            }
            AddCmd(G4, "frequp", () => Lang.T("Fréquence : un pas plus haut", "Frequency: one step up"), null, delegate { TuneByWheel(120, false); }, false, false, true);
            AddCmd(G4, "freqdown", () => Lang.T("Fréquence : un pas plus bas", "Frequency: one step down"), null, delegate { TuneByWheel(-120, false); }, false, false, true);
            AddCmd(G4, "stepup", () => Lang.T("Pas suivant (plus grand)", "Next step (larger)"), null, delegate { StepShortcut(+1); }, false, false, true);
            AddCmd(G4, "stepdown", () => Lang.T("Pas précédent (plus petit)", "Previous step (smaller)"), null, delegate { StepShortcut(-1); }, false, false, true);
            AddCmd(G4, "freqbox", () => Lang.T("Aller dans la case kHz", "Go to the kHz box"), null, delegate { if (cbFreq.CanFocus) { cbFreq.Focus(); cbFreq.SelectAll(); } }, false, false, false);
            AddCmd(G4, "keypad", () => Lang.T("Fréquence (kHz) :", "Frequency (kHz):").TrimEnd(' ', ':'), null, delegate { ShowFreqKeypad(false); }, false, false, false);
            AddCmd(G4, "qsy", () => "QSY", KeyedButton("Qsy"), null, false, false, false);
            AddCmd(G4, "save", () => "Save", KeyedButton("Save"), null, false, false, false);
            AddCmd(G4, "memories", () => Lang.T("Mémoires", "Memories"), KeyedButton("Memories"), null, false, false, false);
            AddCmd(G4, "memrecent", () => "▾ " + Lang.F("{0} dernières mémoires utilisées", "Last {0} memories used", MemoryBook.RecentSize), btnMemRecent, null, false, true, false);
            AddCmd(G4, "reduced", () => Lang.T("Affichage réduit", "Reduced view"), chkReduced, null, true, false, false);
            AddCmd(G4, "mini", () => Lang.T("Affichage mini", "Mini view"), chkMini, null, true, false, false);
            AddCmd(G4, "top", () => Lang.T("Avant plan", "Always on top"), chkTop, null, true, false, false);
            AddCmd(G4, "pttview", () => Lang.T("Affichage ptt", "PTT view"), chkPttView, null, true, false, false);
            AddCmd(G4, "tune", () => "TUNE", btnTune, null, false, false, false);

            AddCmd(G5, "urlbox", () => Lang.T("Aller dans la barre d'adresse du WebSDR", "Go to the WebSDR address bar"), null, delegate { if (cbUrl.CanFocus) { cbUrl.Focus(); cbUrl.SelectAll(); } }, false, false, false);
            AddCmd(G5, "go", () => Lang.T("Aller", "Go"), KeyedButton("Go"), null, false, false, false);
            AddCmd(G5, "back", () => Lang.T("◀ Retour", "◀ Back"), KeyedButton("Back"), null, false, false, false);
            AddCmd(G5, "reload", () => Lang.T("Recharger", "Reload"), KeyedButton("Reload"), null, false, false, false);
            AddCmd(G5, "favadd", () => Lang.T("★ Ajouter aux favoris", "★ Add to favorites"), KeyedButton("FavAdd"), null, false, false, false);
            AddCmd(G5, "favremove", () => Lang.T("Retirer des favoris", "Remove from favorites"), KeyedButton("FavRemove"), null, false, false, false);
            AddCmd(G5, "favmanage", () => Lang.T("Gérer les favoris…", "Manage favorites…"), KeyedButton("FavManage"), null, false, false, false);
            AddCmd(G5, "find", () => Lang.T("Rechercher des WebSDR…", "Find WebSDRs…"), KeyedButton("Find"), null, false, false, false);
            AddCmd(G5, "freedv", () => Lang.T("FreeDV auto", "FreeDV auto"), btnFreeDv, null, false, false, false);
            AddCmd(G5, "digi", () => Lang.T("Modes numériques", "Digital modes"), btnSstv, null, false, false, false);
            AddCmd(G5, "findmode", () => Lang.T("Mode ?", "Mode?"), btnFindMode, null, false, false, false);
            AddCmd(G5, "translate", () => Lang.T("Traduction", "Translation"), btnTr, null, false, false, false);

            AddCmd(G6, "mutesdr", () => Lang.T("Mute WebSDR", "Mute WebSDR"), btnMuteSdr, null, true, false, false);
            AddCmd(G6, "muterig", () => Lang.T("Mute TX", "Mute TRX"), btnMuteRig, null, true, false, false);
            AddCmd(G6, "swap", () => "⇄", btnMuteSwap, null, true, false, false);
            AddCmd(G6, "muteesdr", () => Lang.T("Mute ExpertSDR", "Mute ExpertSDR"), btnMuteEsdr, null, true, false, false);
            AddCmd(G6, "mutehdsdr", () => Lang.T("Mute HDSDR", "Mute HDSDR"), btnMuteHdsdr, null, true, false, false);
            AddCmd(G6, "volup", () => Lang.T("Volume WebSDR : plus fort", "WebSDR volume: louder"), null, delegate { trkVolume.Value = Math.Min(trkVolume.Maximum, trkVolume.Value + 2); }, false, false, true);
            AddCmd(G6, "voldown", () => Lang.T("Volume WebSDR : moins fort", "WebSDR volume: quieter"), null, delegate { trkVolume.Value = Math.Max(trkVolume.Minimum, trkVolume.Value - 2); }, false, false, true);
            AddCmd(G6, "rec", () => "REC", btnRec, null, false, false, false);
            AddCmd(G6, "reinit", () => Lang.T("Réinit WebSDR", "Reset WebSDR"), btnReinit, null, false, false, false);
            AddCmd(G6, "diversity", () => Lang.T("Diversité", "Diversity"), chkDiversity, null, false, false, false);
            AddCmd(G6, "eq", () => "EQ", btnEq, null, false, false, false);

            AddCmd(G7, "zoomin", () => Lang.T("Zoom de la page : agrandir", "Page zoom: larger"), null, delegate { StepPageZoom(+1); }, false, false, true);
            AddCmd(G7, "zoomout", () => Lang.T("Zoom de la page : réduire", "Page zoom: smaller"), null, delegate { StepPageZoom(-1); }, false, false, true);
            AddCmd(G7, "share", () => Lang.T("Partager la fréquence", "Share the frequency"), null, delegate { ShareFrequency(); }, false, false, false);
            AddVoiceCmds();   // 1.90

            // Raccourcis d'une commande disparue ou devenus interdits : oubliés.
            List<string> drop = new List<string>();
            foreach (KeyValuePair<string, int> p in settings.Shortcuts)
            {
                ShortcutCmd c = FindCmd(p.Key);
                if (c == null || c.NoKey || ShortcutProblem((Keys)p.Value, false) != null) drop.Add(p.Key);
            }
            foreach (string id in drop) settings.Shortcuts.Remove(id);
            ApplyHiddenCmds();
            HookPageShortcuts();
            // Essai : copie isolée seulement, ouvre la fenêtre (commande choisie : valeur de SDRLINK_TEST_SHORTCUTS) 3 s après l'ouverture.
            string test = Environment.GetEnvironmentVariable("SDRLINK_TEST_SHORTCUTS");
            if (Environment.GetEnvironmentVariable("SDRLINK_DATA") != null && test != null)
                Shown += delegate
                {
                    Timer tm = new Timer { Interval = 3000 };
                    tm.Tick += delegate
                    {
                        tm.Stop(); tm.Dispose(); ShowShortcuts(); SelectShortcutCmd(test);
                        if (Environment.GetEnvironmentVariable("SDRLINK_TEST_SHORTCUTS_CHECK") == null) return;
                        Keys C = Keys.Control, A = Keys.Alt, S = Keys.Shift;
                        foreach (Keys k in new[] { C | A | Keys.P, C | S | Keys.S, C | Keys.C, C | Keys.V, A | Keys.F4, A | Keys.Tab, C | A | Keys.E, C | A | Keys.D0,
                                                   C | A | Keys.D2, C | A | Keys.Up, Keys.F1, Keys.F10, Keys.F5, S | Keys.F5, Keys.P, S | Keys.P, C | Keys.Escape, A | Keys.Space, C | Keys.Up, A | Keys.Left, C | A | Keys.Delete })
                            Log.Write("Essai raccourci " + KeysText(k) + " -> " + (ShortcutProblem(k, true) ?? "accepté"));
                    };
                    tm.Start();
                };
        }

        static readonly bool testShortcutLog = Environment.GetEnvironmentVariable("SDRLINK_DATA") != null && Environment.GetEnvironmentVariable("SDRLINK_TEST_SHORTCUTS") != null;
        Action<string> selectShortcutCmd;
        void SelectShortcutCmd(string id) { if (selectShortcutCmd != null) selectShortcutCmd(id); }

        static string GroupName(int g)
        {
            switch (g)
            {
                case 0: return Lang.T("Ligne Interface", "Interface row");
                case 1: return Lang.T("Ligne Langue", "Language row");
                case 2: return Lang.T("Ligne Synchro", "Sync row");
                case 3: return Lang.T("Ligne PTT et fréquences", "PTT and frequency row");
                case 4: return Lang.T("Ligne WebSDR", "WebSDR row");
                case 5: return Lang.T("Ligne du son", "Audio row");
                case GVoice: return Lang.T("Voix", "Voice");
                default: return Lang.T("Page du WebSDR", "WebSDR page");
            }
        }

        ShortcutCmd FindCmd(string id)
        {
            foreach (ShortcutCmd c in shortcutCmds) if (c.Id == id) return c;
            return null;
        }

        void StepShortcut(int dir)
        {
            int i = cbStep.SelectedIndex + dir;
            if (i >= 0 && i < cbStep.Items.Count) cbStep.SelectedIndex = i;
            ShowStatus(Lang.T("Pas :", "Step:") + " " + cbStep.Text);
        }

        bool CmdHidden(ShortcutCmd c) { return c.Ctrl != null && !c.Fixed && settings.HiddenCmds.Contains(c.Id); }

        // Boutons masqués : rien d'autre dans SDRLink ne change la visibilité des boutons masquables (les autres sont « Fixed »).
        void ApplyHiddenCmds()
        {
            foreach (ShortcutCmd c in shortcutCmds)
            {
                if (c.Ctrl == null || c.Fixed) continue;
                bool show = !settings.HiddenCmds.Contains(c.Id);
                if (c.Ctrl.Visible != show || !show) c.Ctrl.Visible = show;
            }
        }

        // ------------------------------------------------------------ Touches

        const int WM_KEYDOWN = 0x100, WM_SYSKEYDOWN = 0x104;

        [DllImport("user32.dll")] static extern short GetKeyState(int vk);
        // RegisterHotKey / UnregisterHotKey : déclarés dans MainFormScan.cs.
        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint mapType);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetKeyNameText(int lParam, StringBuilder name, int size);
        [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int ToUnicodeEx(uint vk, uint scan, byte[] state, StringBuilder buf, int size, uint flags, IntPtr layout);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct LVITEM { public int mask, iItem, iSubItem, state, stateMask; public IntPtr pszText; public int cchTextMax, iImage; public IntPtr lParam; public int iIndent, iGroupId, cColumns; public IntPtr puColumns, piColFmt; public int iGroup; }
        [DllImport("user32.dll", EntryPoint = "SendMessageW")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, ref LVITEM l);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr hwnd, string app, string idList);

        static bool WinKeyDown { get { return GetKeyState(0x5B) < 0 || GetKeyState(0x5C) < 0; } }

        static bool IsModifierKey(Keys code)
        {
            return code == Keys.ControlKey || code == Keys.ShiftKey || code == Keys.Menu || code == Keys.LControlKey || code == Keys.RControlKey
                || code == Keys.LShiftKey || code == Keys.RShiftKey || code == Keys.LMenu || code == Keys.RMenu || code == Keys.LWin || code == Keys.RWin;
        }

        static string KeyName(Keys code)
        {
            if (code >= Keys.A && code <= Keys.Z) return ((char)code).ToString();
            if (code >= Keys.D0 && code <= Keys.D9) return ((char)code).ToString();
            if (code >= Keys.F1 && code <= Keys.F24) return "F" + (code - Keys.F1 + 1);
            if (code >= Keys.NumPad0 && code <= Keys.NumPad9) return "Num " + (code - Keys.NumPad0);
            uint scan = MapVirtualKey((uint)code, 0);
            bool ext = code == Keys.Prior || code == Keys.Next || code == Keys.End || code == Keys.Home || code == Keys.Left || code == Keys.Up
                || code == Keys.Right || code == Keys.Down || code == Keys.Insert || code == Keys.Delete || code == Keys.Divide || code == Keys.NumLock;
            StringBuilder sb = new StringBuilder(64);
            if (scan != 0 && GetKeyNameText((int)((scan << 16) | (ext ? 1u << 24 : 0u)), sb, sb.Capacity) > 0)
            {
                string s = sb.ToString();
                return s.Length > 1 ? s.Substring(0, 1).ToUpper() + s.Substring(1).ToLower() : s;
            }
            return code.ToString();
        }

        static string KeysText(Keys k)
        {
            if (k == Keys.None) return "";
            StringBuilder sb = new StringBuilder();
            if ((k & Keys.Control) != 0) sb.Append("Ctrl+");
            if ((k & Keys.Shift) != 0) sb.Append(Lang.T("Maj", "Shift")).Append('+');
            if ((k & Keys.Alt) != 0) sb.Append("Alt+");
            Keys code = k & Keys.KeyCode;
            if (code != Keys.None && !IsModifierKey(code)) sb.Append(KeyName(code));
            return sb.ToString();
        }

        // Caractère écrit par Ctrl+Alt+touche (= AltGr) sur le clavier en service, ou null.
        static string AltGrChar(Keys k)
        {
            try
            {
                byte[] state = new byte[256];
                state[0x11] = state[0xA2] = 0x80;   // Ctrl
                state[0x12] = state[0xA5] = 0x80;   // Alt (droite : AltGr)
                if ((k & Keys.Shift) != 0) state[0x10] = state[0xA0] = 0x80;
                uint vk = (uint)(k & Keys.KeyCode);
                StringBuilder sb = new StringBuilder(8);
                int n = ToUnicodeEx(vk, MapVirtualKey(vk, 0), state, sb, sb.Capacity, 4, GetKeyboardLayout(0));   // 4 : état du clavier inchangé
                if (n == 0) return null;
                string s = sb.ToString(0, Math.Abs(n));
                return s.Length > 0 && !char.IsControl(s[0]) ? s : null;
            }
            catch { return null; }
        }

        // Raccourci de Windows : description, ou null.
        static string WindowsUse(Keys k)
        {
            Keys code = k & Keys.KeyCode, mods = k & Keys.Modifiers;
            const Keys C = Keys.Control, A = Keys.Alt, S = Keys.Shift;
            string edit = Lang.T("copier, coller, annuler, écrire dans les cases", "copy, paste, undo, typing in boxes");
            string sw = Lang.T("passer d'une fenêtre à l'autre", "switch between windows");
            if (code == Keys.F1) return Lang.T("aide", "help");
            if (code == Keys.F10 && (mods == Keys.None || mods == S)) return Lang.T("menu de la fenêtre", "window menu");
            if (code == Keys.PrintScreen || code == Keys.Snapshot) return Lang.T("capture d'écran", "screenshot");
            if (code == Keys.F4 && (mods & (A | C)) != 0) return Lang.T("fermer la fenêtre", "close the window");
            if (code == Keys.Tab && (mods & A) != 0) return sw;
            if (code == Keys.Escape && (mods & A) != 0) return sw;
            if (code == Keys.Escape && mods == C) return Lang.T("menu Démarrer", "Start menu");
            if (code == Keys.Escape && mods == (C | S)) return Lang.T("Gestionnaire des tâches", "Task Manager");
            if ((code == Keys.Delete || code == Keys.End) && mods == (C | A)) return Lang.T("écran de sécurité de Windows", "Windows security screen");
            if (code == Keys.Space && (mods & A) != 0) return Lang.T("menu de la fenêtre", "window menu");
            if (code == Keys.Enter && (mods & A) != 0) return Lang.T("propriétés, plein écran", "properties, full screen");
            if ((code == Keys.Up || code == Keys.Down || code == Keys.Left || code == Keys.Right) && mods == (C | A))
                return Lang.T("rotation de l'écran", "screen rotation");
            if (mods == C || mods == (C | S))
            {
                if (code == Keys.A || code == Keys.C || code == Keys.V || code == Keys.X || code == Keys.Z || code == Keys.Y || code == Keys.Insert
                    || code == Keys.Back || code == Keys.Delete || code == Keys.Left || code == Keys.Right || code == Keys.Home || code == Keys.End)
                    return edit;
            }
            return null;
        }

        // null si le raccourci est permis ; sinon la raison (probeSystem : vérifier aussi qu'aucun logiciel ne l'a déjà pris).
        string ShortcutProblem(Keys k, bool probeSystem)
        {
            Keys code = k & Keys.KeyCode;
            string txt = KeysText(k);
            if (code == Keys.None || IsModifierKey(code)) return Lang.T("Il manque une touche en plus de Ctrl, Alt ou Maj.", "A key is missing besides Ctrl, Alt or Shift.");
            bool ctrl = (k & Keys.Control) != 0, alt = (k & Keys.Alt) != 0;
            bool fkey = code >= Keys.F1 && code <= Keys.F24;
            if (!ctrl && !alt && !fkey)
                return Lang.F("{0} : une touche seule ou avec Maj sert à écrire dans les cases (kHz, adresse…). Ajoutez Ctrl ou Alt, ou prenez une touche F2 à F12.",
                    "{0}: a key alone or with Shift is used to type in boxes (kHz, address…). Add Ctrl or Alt, or use a key F2 to F12.", txt);
            string win = WindowsUse(k);
            if (win != null) return Lang.F("{0} est un raccourci de Windows ({1}) : choisissez-en un autre.", "{0} is a Windows shortcut ({1}): choose another one.", txt, win);
            if (ctrl && alt)
            {
                string ch = AltGrChar(k);
                if (ch != null) return Lang.F("{0} écrit « {1} » sur ce clavier (comme AltGr) : choisissez-en un autre.", "{0} types \"{1}\" on this keyboard (like AltGr): choose another one.", txt, ch);
            }
            if (probeSystem && shortcutForm != null && !shortcutForm.IsDisposed)
            {
                uint mods = (alt ? 1u : 0) | (ctrl ? 2u : 0) | ((k & Keys.Shift) != 0 ? 4u : 0);
                const int probeId = 0xBE70;
                if (!RegisterHotKey(shortcutForm.Handle, probeId, mods, (uint)code))
                    return Lang.F("{0} est déjà pris par Windows ou par un autre logiciel ouvert : choisissez-en un autre.", "{0} is already taken by Windows or by another open program: choose another one.", txt);
                UnregisterHotKey(shortcutForm.Handle, probeId);
            }
            return null;
        }

        // Fenêtre principale, hors page du WebSDR.
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if ((msg.Msg == WM_KEYDOWN || msg.Msg == WM_SYSKEYDOWN) && TryShortcut(keyData, (((long)msg.LParam) & 0x40000000) != 0)) return true;
            if (msg.Msg == WM_KEYDOWN) VoiceKeyTyped(keyData);
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // Page du WebSDR : le contrôle WebView2 ne passe pas par ProcessCmdKey, il déclenche son KeyDown (touches Ctrl/Alt/F…).
        void HookPageShortcuts()
        {
            web.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyData == Keys.Escape && PlusMenu() != null) { EscKey(); e.Handled = true; return; }      // menu ouvert pendant que la page a le clavier
                if (TryShortcut(e.KeyData, false)) { e.Handled = true; e.SuppressKeyPress = true; }
                else if (e.KeyData == Keys.Escape) LeavePage();
            };
        }

        // Échap dans la page du WebSDR : le clavier revient sur « Mute WebSDR » (1.90). La page reçoit aussi la touche ; en plein écran, elle est pour elle seule.
        void LeavePage()
        {
            if (web.CoreWebView2 != null && web.CoreWebView2.ContainsFullScreenElement) return;
            BeginInvokeSafe(delegate
            {
                if (!btnMuteSdr.Visible || !btnMuteSdr.CanFocus) return;
                btnMuteSdr.Focus();
                navKeyed = true;
                vFocus = btnMuteSdr; vFocusState = VoiceStateOf(btnMuteSdr);
                NavRingWake(); NavMark();
                if (VoiceWants("tab")) { Voice.Hush(Voice.Info); NavTell(VoiceDescribe(btnMuteSdr)); }
            });
        }

        bool TryShortcut(Keys keyData, bool repeatFlag)
        {
            if (settings.Shortcuts.Count == 0) return false;
            if (IsModifierKey(keyData & Keys.KeyCode) || WinKeyDown) return false;
            ShortcutCmd cmd = null;
            foreach (KeyValuePair<string, int> p in settings.Shortcuts)
                if ((Keys)p.Value == keyData) { cmd = FindCmd(p.Key); break; }
            if (cmd == null || cmd.NoKey) return false;
            // Touches de la voix (1.90) : elles ne dépendent pas de la case des raccourcis ; voix coupée, elles gardent leur rôle habituel.
            if (IsVoiceCmd(cmd.Id) ? !settings.VoiceOn && cmd.Id != "v-on" : !settings.ShortcutsOn) return false;
            // Touche maintenue : seules fréquence, pas, volume et zoom se répètent (PTT, Tune… ne basculent qu'une fois).
            DateTime now = DateTime.UtcNow;
            bool repeat = repeatFlag
                || (keyData == lastShortcutKey && (now - lastShortcutTime).TotalMilliseconds < 350);
            lastShortcutKey = keyData;
            lastShortcutTime = now;
            if (repeat && !cmd.Repeat) return true;
            ShortcutCmd run = cmd;
            BeginInvokeSafe(delegate { RunCmd(run, keyData); });
            return true;
        }

        void RunCmd(ShortcutCmd c, Keys k)
        {
            try
            {
                if (!c.Repeat) Log.Write("Raccourci " + KeysText(k) + " : " + c.Name());
                VoiceAfterCmd(c);
                if (c.Run != null) { c.Run(); return; }
                if (!c.Ctrl.Enabled) { ShowStatus(Lang.F("Raccourci {0} : « {1} » n'est pas utilisable maintenant", "Shortcut {0}: \"{1}\" cannot be used now", KeysText(k), c.Name())); return; }
                CheckBox box = c.Ctrl as CheckBox;
                if (box != null) { box.Checked = !box.Checked; return; }
                ControlOnClick.Invoke(c.Ctrl, new object[] { EventArgs.Empty });   // aussi pour un bouton masqué (PerformClick l'ignorerait)
            }
            catch (Exception ex) { Log.Write("Raccourci " + KeysText(k) + " : erreur " + ex.Message); }
        }

        // ------------------------------------------------------------ Fenêtre « Raccourcis »

        class ShortcutWindow : Form
        {
            public Func<bool> Learning;
            public Func<Keys, bool> KeyHandler;   // true : touche prise (apprentissage en cours)
            protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
            {
                if ((msg.Msg == WM_KEYDOWN || msg.Msg == WM_SYSKEYDOWN) && KeyHandler != null && KeyHandler(keyData)) return true;
                if (keyData == Keys.Escape) { Close(); return true; }
                return base.ProcessCmdKey(ref msg, keyData);
            }
        }

        void ShowShortcuts()
        {
            if (shortcutForm != null && !shortcutForm.IsDisposed)
            {
                if (shortcutForm.WindowState == FormWindowState.Minimized) shortcutForm.WindowState = FormWindowState.Normal;
                shortcutForm.Activate();
                return;
            }
            ShortcutWindow f = new ShortcutWindow();
            f.Text = Lang.T("SDRLink : raccourcis clavier et boutons affichés", "SDRLink: keyboard shortcuts and shown buttons");
            f.Font = Font;
            f.Icon = Icon;
            f.ShowInTaskbar = false;
            f.MinimizeBox = false;
            f.KeyPreview = true;
            f.StartPosition = FormStartPosition.Manual;

            TableLayoutPanel t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(10) };
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label intro = new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 8) };
            intro.Text = Lang.T("Double-clic sur une commande (ou « Définir le raccourci ») puis tapez les touches voulues, par exemple Ctrl+Alt+P ou F5. Case cochée devant une commande : son bouton est masqué dans SDRLink ; la commande reste utilisable par son raccourci. Les commandes importantes restent toujours affichées.",
                "Double-click a command (or “Set shortcut”) then type the keys you want, for example Ctrl+Alt+P or F5. Box ticked in front of a command: its button is hidden in SDRLink; the command can still be used with its shortcut. Important commands are always shown.");
            t.Controls.Add(intro, 0, 0);

            ListView lv = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, CheckBoxes = true, MultiSelect = false, HideSelection = false };
            lv.Columns.Add(Lang.T("Commande (case cochée = bouton masqué)", "Command (box ticked = button hidden)"), 330);
            lv.Columns.Add(Lang.T("Raccourci", "Shortcut"), 150);
            lv.Columns.Add(Lang.T("Bouton", "Button"), 150);
            t.Controls.Add(lv, 0, 1);

            Label info = new Label { AutoSize = true, Margin = new Padding(0, 8, 0, 4), Tag = Theme.Custom };
            t.Controls.Add(info, 0, 2);

            CheckBox on = new CheckBox { AutoSize = true, Margin = new Padding(0, 2, 0, 6), Checked = settings.ShortcutsOn };
            on.Text = Lang.T("Raccourcis clavier en service", "Keyboard shortcuts on");
            t.Controls.Add(on, 0, 3);

            FlowLayoutPanel bar = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true, Margin = Padding.Empty };
            Func<string, Button> mk = delegate(string text)
            {
                Button b = new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(90, 28), Margin = new Padding(0, 0, 8, 0) };
                bar.Controls.Add(b);
                return b;
            };
            Button bSet = mk(Lang.T("Définir le raccourci…", "Set shortcut…"));
            Button bClear = mk(Lang.T("Effacer le raccourci", "Clear shortcut"));
            Button bReset = mk(Lang.T("Réinitialiser l'affichage", "Reset the display"));
            Button bClose = mk(Lang.T("Fermer", "Close"));
            ToolTip tt = new ToolTip();
            tt.SetToolTip(bReset, Lang.T("Réaffiche tous les boutons masqués ; les raccourcis sont gardés", "Shows all hidden buttons again; the shortcuts are kept"));
            t.Controls.Add(bar, 0, 4);
            f.Controls.Add(t);

            ShortcutCmd learning = null;
            bool filling = false;
            Color normalInfo = Color.Empty;
            Action<string, bool> say = delegate(string text, bool bad)
            {
                info.Text = text;
                info.ForeColor = bad ? (Theme.Dark ? Color.FromArgb(255, 120, 110) : Color.Firebrick) : learning != null ? Theme.RigFreq : Theme.Fore;
            };
            Func<ShortcutCmd, ListViewItem> itemOf = delegate(ShortcutCmd c)
            {
                foreach (ListViewItem it in lv.Items) if (it.Tag == c) return it;
                return null;
            };
            Action<ListViewItem> refreshItem = delegate(ListViewItem it)
            {
                ShortcutCmd c = (ShortcutCmd)it.Tag;
                int k;
                string key = c.NoKey ? Lang.T("(menu : pas de raccourci)", "(menu: no shortcut)") : settings.Shortcuts.TryGetValue(c.Id, out k) ? KeysText((Keys)k) : "";
                string btn = c.Ctrl == null ? Lang.T("pas de bouton", "no button") : c.Fixed ? Lang.T("toujours affiché", "always shown") : CmdHidden(c) ? Lang.T("masqué", "hidden") : Lang.T("affiché", "shown");
                it.SubItems[1].Text = key;
                it.SubItems[2].Text = btn;
                bool locked = c.Ctrl == null || c.Fixed;
                it.ForeColor = locked ? (Theme.Dark ? Color.FromArgb(160, 160, 160) : SystemColors.GrayText) : lv.ForeColor;
                filling = true;
                it.Checked = CmdHidden(c);
                filling = false;
            };
            Action hideHeadBoxes = delegate
            {
                if (!lv.IsHandleCreated) return;
                if (testShortcutLog) Log.Write("Essai fenêtre raccourcis : cases des titres retirées");
                bool was = filling;
                filling = true;   // sinon ItemCheck remettrait une case décochée
                foreach (ListViewItem it in lv.Items)
                    if (it.Tag == null)
                    {
                        LVITEM li = new LVITEM { stateMask = 0xF000, state = 0 };   // image d'état 0 : pas de case
                        SendMessage(lv.Handle, 0x102B, (IntPtr)it.Index, ref li);   // LVM_SETITEMSTATE
                    }
                filling = was;
            };
            Action fill = delegate
            {
                filling = true;
                lv.BeginUpdate();
                lv.Items.Clear();
                int group = -1;
                foreach (ShortcutCmd c in shortcutCmds)
                {
                    if (c.Group != group)
                    {
                        // Ligne de titre (sans case) : les groupes de la liste de Windows seraient illisibles en mode sombre.
                        group = c.Group;
                        ListViewItem head = new ListViewItem(GroupName(group));
                        head.SubItems.Add("");
                        head.SubItems.Add("");
                        head.Font = new Font(lv.Font, FontStyle.Bold);
                        head.ForeColor = Theme.RigFreq;
                        lv.Items.Add(head);
                    }
                    ListViewItem it = new ListViewItem(c.Name());
                    it.SubItems.Add("");
                    it.SubItems.Add("");
                    it.Tag = c;
                    lv.Items.Add(it);
                    refreshItem(it);
                }
                lv.EndUpdate();
                filling = false;
                hideHeadBoxes();
            };
            Action stopLearning = delegate { learning = null; bSet.Enabled = true; };
            Action startLearning = delegate
            {
                if (lv.SelectedItems.Count == 0) { say(Lang.T("Choisissez d'abord une commande dans la liste.", "First choose a command in the list."), true); return; }
                ShortcutCmd c = lv.SelectedItems[0].Tag as ShortcutCmd;
                if (c == null) { say(Lang.T("Choisissez d'abord une commande dans la liste.", "First choose a command in the list."), true); return; }
                if (c.NoKey)
                {
                    say(Lang.T("Ce bouton ouvre un menu à son emplacement : il peut être masqué, mais pas recevoir de raccourci.", "This button opens a menu where it stands: it can be hidden, but cannot get a shortcut."), true);
                    return;
                }
                learning = c;
                bSet.Enabled = false;
                lv.Focus();
                say(Lang.F("Tapez maintenant les touches du raccourci pour « {0} » (Échap : annuler).", "Now type the shortcut keys for \"{0}\" (Esc: cancel).", c.Name()), false);
            };

            f.Learning = () => learning != null;
            f.KeyHandler = delegate(Keys keyData)
            {
                if (testShortcutLog) Log.Write("Essai fenêtre raccourcis : touche " + keyData + ", contrôle actif " + (f.ActiveControl == null ? "aucun" : f.ActiveControl.GetType().Name));
                if (learning == null)
                {
                    if (keyData == Keys.Delete && f.ActiveControl == lv) { bClear.PerformClick(); return true; }
                    if (keyData == Keys.Enter && f.ActiveControl == lv) { startLearning(); return true; }
                    return false;
                }
                Keys code = keyData & Keys.KeyCode;
                if (keyData == Keys.Escape)
                {
                    stopLearning();
                    say(Lang.T("Apprentissage annulé.", "Learning cancelled."), false);
                    return true;
                }
                if (IsModifierKey(code))
                {
                    say(Lang.F("Tapez maintenant les touches du raccourci pour « {0} » (Échap : annuler).", "Now type the shortcut keys for \"{0}\" (Esc: cancel).", learning.Name()) + "   " + KeysText(keyData & Keys.Modifiers), false);
                    return true;
                }
                if (WinKeyDown)
                {
                    say(Lang.T("Les raccourcis avec la touche Windows sont réservés à Windows : choisissez-en un autre.", "Shortcuts with the Windows key are reserved for Windows: choose another one."), true);
                    return true;
                }
                string why = ShortcutProblem(keyData, true);
                if (why != null) { say(why + " " + Lang.T("(Échap : annuler)", "(Esc: cancel)"), true); return true; }
                ShortcutCmd target = learning;
                string owner = null;
                foreach (KeyValuePair<string, int> p in settings.Shortcuts)
                    if ((Keys)p.Value == keyData && p.Key != target.Id) { owner = p.Key; break; }
                if (owner != null)
                {
                    ShortcutCmd oc = FindCmd(owner);
                    string q = Lang.F("{0} est déjà le raccourci de « {1} ». Le donner à « {2} » à la place ?", "{0} is already the shortcut of \"{1}\". Give it to \"{2}\" instead?",
                        KeysText(keyData), oc != null ? oc.Name() : owner, target.Name());
                    stopLearning();
                    if (MessageBox.Show(f, q, "SDRLink", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    {
                        say(Lang.T("Raccourci non changé.", "Shortcut not changed."), false);
                        return true;
                    }
                    settings.Shortcuts.Remove(owner);
                    if (oc != null && itemOf(oc) != null) refreshItem(itemOf(oc));
                }
                stopLearning();
                settings.Shortcuts[target.Id] = (int)keyData;
                settings.Save();
                Log.Write("Raccourci " + KeysText(keyData) + " donné à « " + target.Name() + " »");
                if (itemOf(target) != null) refreshItem(itemOf(target));
                say(Lang.F("{0} : « {1} ».", "{0}: \"{1}\".", KeysText(keyData), target.Name())
                    + (settings.ShortcutsOn ? "" : " " + Lang.T("Les raccourcis sont arrêtés : cochez la case ci-dessous pour qu'ils agissent.", "Shortcuts are off: tick the box below so that they work.")), false);
                return true;
            };

            lv.ItemCheck += delegate(object s, ItemCheckEventArgs e)
            {
                if (filling) return;
                ShortcutCmd c = lv.Items[e.Index].Tag as ShortcutCmd;
                if (c == null) { e.NewValue = CheckState.Unchecked; return; }
                if (c.Ctrl == null || c.Fixed)
                {
                    e.NewValue = CheckState.Unchecked;
                    say(c.Ctrl == null ? Lang.T("Cette commande n'a pas de bouton à masquer.", "This command has no button to hide.")
                        : Lang.T("Commande importante : son bouton reste toujours affiché.", "Important command: its button is always shown."), true);
                    return;
                }
                bool hide = e.NewValue == CheckState.Checked;
                if (hide == CmdHidden(c)) return;   // case remise par la liste elle-même (création de la fenêtre) : rien ne change
                if (hide && !settings.HiddenCmds.Contains(c.Id)) settings.HiddenCmds.Add(c.Id);
                if (!hide) settings.HiddenCmds.Remove(c.Id);
                ApplyHiddenCmds();
                settings.Save();
                Log.Write("Bouton « " + c.Name() + " » " + (hide ? "masqué" : "affiché"));
                ListViewItem item = lv.Items[e.Index];
                BeginInvokeSafe(delegate { if (!item.ListView.IsDisposed) refreshItem(item); });
                say(hide ? Lang.F("Bouton « {0} » masqué.", "Button \"{0}\" hidden.", c.Name()) : Lang.F("Bouton « {0} » affiché.", "Button \"{0}\" shown.", c.Name()), false);
            };
            lv.DoubleClick += delegate { startLearning(); };
            lv.SelectedIndexChanged += delegate { if (learning != null) { stopLearning(); say("", false); } };
            bSet.Click += delegate { startLearning(); };
            bClear.Click += delegate
            {
                if (lv.SelectedItems.Count == 0) { say(Lang.T("Choisissez d'abord une commande dans la liste.", "First choose a command in the list."), true); return; }
                stopLearning();
                ShortcutCmd c = lv.SelectedItems[0].Tag as ShortcutCmd;
                if (c == null) return;
                if (settings.Shortcuts.Remove(c.Id))
                {
                    settings.Save();
                    Log.Write("Raccourci de « " + c.Name() + " » effacé");
                }
                refreshItem(lv.SelectedItems[0]);
                say(Lang.F("« {0} » n'a plus de raccourci.", "\"{0}\" has no shortcut any more.", c.Name()), false);
            };
            bReset.Click += delegate
            {
                stopLearning();
                settings.HiddenCmds.Clear();
                ApplyHiddenCmds();
                settings.Save();
                Log.Write("Raccourcis : tous les boutons réaffichés (raccourcis gardés)");
                fill();
                say(Lang.T("Tous les boutons sont de nouveau affichés ; les raccourcis sont gardés.", "All buttons are shown again; the shortcuts are kept."), false);
            };
            bClose.Click += delegate { f.Close(); };
            on.CheckedChanged += delegate { SetShortcutsOn(on.Checked); };
            f.FormClosed += delegate
            {
                tt.Dispose();
                if (shortcutForm == f) shortcutForm = null;
            };

            fill();
            say(Lang.T("Choisissez une commande, puis « Définir le raccourci ».", "Choose a command, then “Set shortcut”."), false);
            Theme.Apply(f);
            lv.BackColor = Theme.InputBack;
            lv.ForeColor = Theme.InputFore;
            // Sombre : thème sombre de Windows pour la liste (titres des groupes, en-têtes, barre de défilement lisibles).
            lv.HandleCreated += delegate
            {
                if (!Theme.Dark) return;
                try
                {
                    SetWindowTheme(lv.Handle, "DarkMode_Explorer", null);
                }
                catch { }
            };
            fill();
            Rectangle area = WorkArea;
            int w = Math.Min(area.Width, (int)(700 * ScreenDpi() / 96f)), h = Math.Min(area.Height, (int)(640 * ScreenDpi() / 96f));
            f.Size = new Size(w, h);
            f.MinimumSize = new Size(Math.Min(w, 520), Math.Min(h, 400));
            intro.MaximumSize = new Size(w - 50, 0);
            info.MaximumSize = new Size(w - 50, 0);
            f.Resize += delegate { intro.MaximumSize = info.MaximumSize = new Size(Math.Max(200, f.ClientSize.Width - 30), 0); };
            f.Location = new Point(Math.Max(area.Left, Math.Min(area.Right - f.Width, Left + (Width - f.Width) / 2)),
                                   Math.Max(area.Top, Math.Min(area.Bottom - f.Height, Top + (Height - f.Height) / 2)));
            selectShortcutCmd = delegate(string id)
            {
                foreach (ListViewItem it in lv.Items)
                    if (it.Tag is ShortcutCmd && ((ShortcutCmd)it.Tag).Id == id) { it.Selected = it.Focused = true; it.EnsureVisible(); lv.Focus(); }
            };
            shortcutForm = f;
            f.Shown += delegate
            {
                hideHeadBoxes();
                if (testShortcutLog)
                {
                    Timer tq = new Timer { Interval = 1500 };
                    tq.Tick += delegate
                    {
                        tq.Stop(); tq.Dispose();
                        if (lv.IsDisposed) return;
                        int st = (int)SendMessage(lv.Handle, 0x102C, IntPtr.Zero, (IntPtr)0xF000);   // LVM_GETITEMSTATE, 1re ligne (titre)
                        Log.Write("Essai fenêtre raccourcis : état de la case du 1er titre 1,5 s après = 0x" + st.ToString("X"));
                    };
                    tq.Start();
                }
            };
            f.Show(this);
            if (lv.Items.Count > 0) { lv.Items[0].Selected = true; lv.Focus(); }
        }

        float ScreenDpi()
        {
            try { using (Graphics g = CreateGraphics()) return g.DpiX; } catch { return 96f; }
        }
    }
}
