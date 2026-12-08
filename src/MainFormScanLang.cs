using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Threading;
using System.Windows.Forms;

namespace SDRLink
{
    // ---------------------------------------------------------------- Détection sur la voix du scan (1.74)
    // Clic droit sur Scan > Détection sur la voix : arrêtée par défaut. En marche, le son du WebSDR (et l'écoute du poste sur
    // le PC) est coupé pendant tout le scan. Sur chaque signal (S/N au-dessus du seuil de « Conf scan »), le scan s'arrête,
    // revient de « Pas en arrière », écoute 4 s, vérifie que cela ressemble à de la parole, puis demande la langue aux moteurs
    // (ScanLang : Gemini, Groq, Whisper hors ligne, dans cet ordre). Langue choisie : arrêt du scan et retour du son.
    // Autre langue, pas de parole : le scan repart, et la fréquence est passée sans écoute pendant 3 minutes.
    public partial class MainForm
    {
        const double LangListenSec = 4;            // son écouté sur chaque signal
        const int LangSettleMs = 500;              // après le retour en arrière : le son de la nouvelle fréquence arrive
        const int LangSkipSec = 180;               // fréquence jugée (autre langue) : passée sans écoute pendant 3 minutes

        LangCapture langCap;
        int langPhase;                             // 0 scan, 1 écoute du son, 2 attente de la réponse d'un moteur
        int langGen;
        DateTime langListenAt;
        long langHz;
        string langWhat = "";
        readonly Dictionary<long, DateTime> langSkip = new Dictionary<long, DateTime>();

        bool LangScan { get { return scanning && settings.ScanLangOn; } }

        string ScanLangCode { get { return settings.ScanLang.Length > 0 ? settings.ScanLang : Lang.Code; } }

        bool LangUse(int e) { return e < settings.ScanLangUse.Length ? settings.ScanLangUse[e] == '1' : true; }

        void SetLangUse(int e, bool on)
        {
            char[] c = (settings.ScanLangUse + "111").Substring(0, ScanLang.Engines).ToCharArray();
            c[e] = on ? '1' : '0';
            settings.ScanLangUse = new string(c);
            settings.Save();
        }

        // Réception écoutée par le scan sur la voix : choisie au départ du scan comme l'écoute habituelle (la même que les
        // décodeurs : poste, WebSDR, ExpertSDR ou ColibrinanoLink, HDSDR), gardée jusqu'à l'arrêt. -3 : pas de scan sur la voix.
        int scanSrc = -3;
        SnrMeter scanSnr;            // S/N de cette réception hors WebSDR (sur le WebSDR : l'analyseur de la page)
        bool scanRigSilenced, scanEsdrSilenced, scanHdsdrSilenced;
        int scanEsdrHow;             // 1 muet dans le mélangeur, 2 -60 dB dans le mélangeur, 3 muet par TCI, 4 volume TCI à 0
        int scanEsdrVolBefore = -1;
        int scanEsdrLevelBefore = -1, scanHdsdrLevelBefore = -1;   // volume dans le mélangeur (%) avant le scan

        // Son coupé, réception écoutée, prélèvement du son et lecture du S/N selon l'état du scan et de l'option.
        void LangScanChanged()
        {
            bool on = LangScan;
            if (on && scanSrc == -3)
            {
                scanSrc = PickScanSource();
                scanSnr = scanSrc == 0 || scanSrc < 0 ? null : new SnrMeter();
                Log.Write("Scan sur la voix : réception écoutée " + FreeDvSourceName(scanSrc));
                ScanSilence(true);
            }
            else if (!on && scanSrc != -3)
            {
                ScanSilence(false);
                scanSrc = -3;
                scanSnr = null;
            }
            ApplyVolume();
            UpdateRigMonitor();
            UpdateFreeDv();   // capture de la réception écoutée (comme les décodeurs), ou libérée
            UpdatePageTap();
            if (LangScan) SnrStart();
            else if (scanning && scanRun != null && scanRun.PauseSec <= 0) SnrStop();
        }

        // Réception de l'écoute habituelle : le poste (carte son de REC, Mute TX non actif), le WebSDR (Mute WebSDR non actif),
        // ExpertSDR ou ColibrinanoLink (non coupé), HDSDR (non coupé). ColibrinanoLink et HDSDR : capture d'un programme,
        // possible seulement sous Windows 11 ; sous Windows 10, la réception suivante.
        int PickScanSource()
        {
            if (diversity != null) return PickFreeDvSource();
            if (worker != null && rigAfSupported == 1 && !rigMuted && settings.RecCardId.Length > 0) return 1;
            if (!sdrMuted && web.CoreWebView2 != null) return 0;
            if (EsdrAvailable && !esdrMuted && esdrPids.Count > 0) return 2;
            if (!esdrMuted && esdrPids.Count == 0 && colibriPids.Count > 0)
            {
                if (AudioTap.ProcessCaptureWorks) return 4;
                Log.Write("Scan sur la voix : ColibrinanoLink écouté mais son non capturable sous Windows 10");
                ShowStatus(Lang.T("Détection sur la voix : le son de ColibrinanoLink ne peut être écouté par SDRLink que sous Windows 11 ; la détection écoute une autre réception",
                    "Voice detection: SDRLink can only listen to ColibrinanoLink's sound on Windows 11; detection listens to another reception"));
            }
            return PickFreeDvSource();
        }

        // Pendant le scan sur la voix : tout ce que SDRLink sait faire taire se tait (le WebSDR et l'écoute du poste sur le PC le
        // sont par ApplyVolume / RigMonitorMuted), sans toucher aux Mute ni aux volumes de SDRLink ; la réception écoutée garde
        // son son pour la détection (poste : BF à 0, la carte son de REC reçoit toujours ; ExpertSDR : son TCI ; programme capturé :
        // -60 dB, rattrapé par la détection). Rien pendant la diversité (elle gère déjà ces sorties).
        void ScanSilence(bool on)
        {
            if (on)
            {
                if (diversity != null) return;
                if (worker != null && rigAfSupported == 1 && !rigMuted && !RigSpeakerSilenced) { worker.SetAfGain(0); scanRigSilenced = true; }
                if ((esdrPids.Count > 0 || colibriPids.Count > 0) && !esdrMuted)
                {
                    try
                    {
                        if (esdrWin && scanSrc == 4)
                        {
                            scanEsdrLevelBefore = AudioEndpoints.ProcessVolume(IsExpertSdr, null);
                            if (AudioEndpoints.ProcessLevel(IsExpertSdr, 0.001f)) scanEsdrHow = 2;
                        }
                        else if (esdrWin) { if (AudioEndpoints.ProcessMute(IsExpertSdr, true).HasValue) scanEsdrHow = 1; }
                        else if (esdrTci != null && esdrTci.Connected)
                        {
                            // Son d'ExpertSDR par le poste ou ASIO : s'il est la réception écoutée, volume à 0 (la coupure TCI peut
                            // aussi taire le flux TCI) ; sinon coupure TCI.
                            if (scanSrc == 2) { scanEsdrVolBefore = esdrTci.VolumePercent >= 0 ? esdrTci.VolumePercent : trkEsdrVolume.Value; esdrTci.SetVolumePercent(0); scanEsdrHow = 4; }
                            else { esdrTci.SetMute(true); scanEsdrHow = 3; }
                        }
                    }
                    catch (Exception ex) { Log.Write("Scan sur la voix, " + EsdrName + " : " + ex.Message); }
                    scanEsdrSilenced = scanEsdrHow != 0;
                }
                if (hdsdrWin && !hdsdrMuted && hdsdrPids.Count > 0)
                {
                    try
                    {
                        scanHdsdrLevelBefore = AudioEndpoints.ProcessVolume(IsHdsdr, null);
                        scanHdsdrSilenced = AudioEndpoints.ProcessLevel(IsHdsdr, 0.001f);
                    }
                    catch (Exception ex) { Log.Write("Scan sur la voix, HDSDR : " + ex.Message); }
                }
                Log.Write("Scan sur la voix : coupé WebSDR" + (scanRigSilenced ? ", poste (BF 0)" : "") + (scanEsdrSilenced ? ", " + EsdrName + " (" + scanEsdrHow + ")" : "") + (scanHdsdrSilenced ? ", HDSDR" : ""));
                return;
            }
            if (scanRigSilenced)
            {
                scanRigSilenced = false;
                if (worker != null && rigAfSupported == 1 && !divRigSilenced) worker.SetAfGain(rigMuted || monRigSilenced ? 0 : trkRigVolume.Value);
            }
            if (scanEsdrSilenced)
            {
                try
                {
                    if (scanEsdrHow == 2) AudioEndpoints.ProcessVolume(IsExpertSdr, scanEsdrLevelBefore >= 0 ? scanEsdrLevelBefore : trkEsdrVolume.Value);
                    else if (scanEsdrHow == 1) AudioEndpoints.ProcessMute(IsExpertSdr, esdrMuted);
                    else if (esdrTci != null && esdrTci.Connected)
                    {
                        if (scanEsdrHow == 4) esdrTci.SetVolumePercent(scanEsdrVolBefore >= 0 ? scanEsdrVolBefore : trkEsdrVolume.Value);
                        else esdrTci.SetMute(esdrMuted);
                    }
                }
                catch { }
                scanEsdrSilenced = false;
                scanEsdrHow = 0;
            }
            if (scanHdsdrSilenced)
            {
                scanHdsdrSilenced = false;
                try { AudioEndpoints.ProcessVolume(IsHdsdr, scanHdsdrLevelBefore >= 0 ? scanHdsdrLevelBefore : trkHdsdrVolume.Value); } catch { }
            }
            Log.Write("Scan sur la voix : sons rendus");
        }

        void LangStop()
        {
            langPhase = 0;
            langCap = null;
            langGen++;
        }

        // ---------------------------------------------------------------- Menu (clic droit sur Scan)

        ToolStripMenuItem LangMenu()
        {
            string code = ScanLangCode;
            ToolStripMenuItem root = new ToolStripMenuItem(Lang.T("Détection sur la voix", "Voice detection") + "  —  "
                + (settings.ScanLangOn ? ScanLang.LangName(code) : Lang.T("arrêtée", "off")));
            root.ToolTipText = Lang.T("Le scan, son coupé, ne s'arrête que sur une voix dans la langue choisie.", "The scan, muted, only stops on a voice in the chosen language.");
            ToolStripItemCollection d = root.DropDownItems;

            ToolStripMenuItem on = new ToolStripMenuItem(Lang.F("En marche : arrêt seulement sur une voix en {0}, son coupé pendant le scan",
                "On: stop only on a voice in {0}, muted while scanning", ScanLang.LangName(code))) { Checked = settings.ScanLangOn };
            on.Click += delegate { SetLangScan(!settings.ScanLangOn); };
            d.Add(on);

            ToolStripMenuItem langs = new ToolStripMenuItem(Lang.F("Langue : {0}", "Language: {0}", ScanLang.LangName(code)));
            for (int i = 0; i < Lang.Codes.Length; i++)
            {
                string c = Lang.Codes[i];
                ToolStripMenuItem li = new ToolStripMenuItem(Lang.Names[i]) { Checked = c == code };
                li.Click += delegate
                {
                    settings.ScanLang = c;
                    settings.Save();
                    langSkip.Clear();   // les fréquences jugées l'ont été pour l'ancienne langue
                    Log.Write("Scan sur la voix : langue " + c);
                    ShowStatus(Lang.F("Détection sur la voix : langue {0}", "Voice detection: language {0}", ScanLang.LangName(c)));
                };
                langs.DropDownItems.Add(li);
            }
            d.Add(langs);
            d.Add(new ToolStripSeparator());

            d.Add(new ToolStripMenuItem(Lang.T("Moteurs, essayés dans l'ordre (quota atteint : le suivant prend le relais) :", "Engines, tried in order (quota reached: the next one takes over):")) { Enabled = false });
            bool gk = Translator.Unprotect(settings.TrKey).Length > 0, qk = Translator.Unprotect(settings.ScanGroqKey).Length > 0, mk = ScanLang.ModelReady;
            string[] state =
            {
                gk ? Lang.T("clé de la Traduction", "Translation key") : Lang.T("pas de clé : Traduction > Paramètres", "no key: Translation > Settings"),
                qk ? Lang.T("clé gratuite enregistrée", "free key saved") : Lang.T("pas de clé", "no key"),
                mk ? Lang.T("sans limite, sans Internet", "no limit, no Internet") : downloading ? Lang.T("téléchargement en cours", "downloading") : Lang.T("modèle de 142 Mo à télécharger", "142 MB model to download"),
            };
            for (int e = 0; e < ScanLang.Engines; e++)
            {
                int ee = e;
                ToolStripMenuItem it = new ToolStripMenuItem((e + 1) + ". " + ScanLang.EngineName(e) + "  —  " + state[e]) { Checked = LangUse(e) };
                it.Click += delegate { SetLangUse(ee, !LangUse(ee)); };
                d.Add(it);
            }
            d.Add(new ToolStripSeparator());
            d.Add(new ToolStripMenuItem(Lang.T("Clé Google Gemini (celle de la Traduction)…", "Google Gemini key (the Translation one)…"), null, delegate { OpenTranslateSettings(); }));
            d.Add(new ToolStripMenuItem(Lang.T("Clé Groq gratuite…", "Free Groq key…"), null, delegate { OpenGroqKey(); }));
            ToolStripMenuItem dl = new ToolStripMenuItem(mk ? Lang.T("Modèle Whisper hors ligne : téléchargé", "Offline Whisper model: downloaded")
                : downloading ? Lang.T("Modèle Whisper hors ligne : téléchargement en cours…", "Offline Whisper model: downloading…")
                : Lang.T("Télécharger le modèle Whisper hors ligne (142 Mo)…", "Download the offline Whisper model (142 MB)…"), null, delegate { DownloadWhisperModel(); });
            dl.Enabled = !mk && !downloading;
            d.Add(dl);
            return root;
        }

        void SetLangScan(bool on)
        {
            settings.ScanLangOn = on;
            settings.Save();
            langSkip.Clear();
            Log.Write("Scan sur la voix : " + (on ? "en marche (" + ScanLangCode + ", moteurs " + settings.ScanLangUse + ")" : "arrêtée"));
            if (scanning && langPhase != 0) LangResume();   // écoute en cours : le scan repart
            LangStop();
            LangScanChanged();
            if (!on) { ShowStatus(Lang.T("Détection sur la voix arrêtée", "Voice detection off")); return; }
            string none = LangNoEngine();
            ShowStatus(none ?? Lang.F("Détection sur la voix : le scan ne s'arrêtera que sur une voix en {0}, son coupé pendant le scan",
                "Voice detection: the scan will only stop on a voice in {0}, muted while scanning", ScanLang.LangName(ScanLangCode)));
            if (none != null && !ScanLang.ModelReady && !downloading && LangUse(2)
                && MessageBox.Show(this, none + "\n\n" + Lang.T("Télécharger maintenant le modèle Whisper hors ligne (142 Mo, une seule fois) ? Il fonctionne sans Internet et sans limite.",
                    "Download the offline Whisper model now (142 MB, only once)? It works without Internet and without limit."),
                    "SDRLink", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                DownloadWhisperModel(true);
        }

        // Aucun moteur utilisable : la raison ; sinon null.
        string LangNoEngine()
        {
            bool ok = (LangUse(0) && Translator.Unprotect(settings.TrKey).Length > 0)
                || (LangUse(1) && Translator.Unprotect(settings.ScanGroqKey).Length > 0)
                || (LangUse(2) && ScanLang.ModelReady);
            return ok ? null : Lang.T("Détection sur la voix : aucun moteur prêt (clé Gemini, clé Groq ou modèle Whisper hors ligne : clic droit sur Scan > Détection sur la voix)",
                "Voice detection: no engine ready (Gemini key, Groq key or offline Whisper model: right-click Scan > Voice detection)");
        }

        // ---------------------------------------------------------------- Écoute d'un signal

        // Appelé par OnSnr après HoldOnSignal : écoute de la fréquence où le scan est revenu.
        void LangListen(string seen, double snr)
        {
            langHz = settings.ScanType == 0 ? scanHz : scanMems[scanIndex].Hz;
            langWhat = scanWhat;
            DateTime t;
            if (langSkip.TryGetValue(langHz, out t) && (DateTime.UtcNow - t).TotalSeconds < LangSkipSec)
            {
                LangResume();   // déjà jugée il y a peu : pas de nouvelle écoute
                return;
            }
            langPhase = 1;
            langCap = null;
            langGen++;
            langListenAt = DateTime.UtcNow.AddMilliseconds(LangSettleMs);
            Log.Write("Scan sur la voix : signal sur " + seen + " (S/N " + snr.ToString("0.0", CultureInfo.InvariantCulture) + " dB), écoute de " + langWhat);
            status.Text = Lang.F("Scan : écoute de {0} ({1} ?)", "Scan: listening to {0} ({1}?)", langWhat, ScanLang.LangName(ScanLangCode));
        }

        // Toutes les lectures du S/N pendant l'écoute ; vrai tant qu'une écoute est en cours.
        bool LangTick()
        {
            if (langPhase == 0) return false;
            if (langPhase == 2) return true;
            DateTime now = DateTime.UtcNow;
            if (now < langListenAt) return true;
            if (langCap == null) { langCap = new LangCapture(LangListenSec); return true; }
            if (!langCap.Full)
            {
                // Pas de son de la page (page rechargée, son arrêté) : on n'attend pas plus du double.
                if ((now - langListenAt).TotalSeconds > LangListenSec * 2) { Log.Write("Scan sur la voix : pas de son de la page"); LangResume(); }
                return true;
            }
            float[] pcm = langCap.Take();
            langCap = null;
            // Niveau ramené près du maximum (une réception à -60 dB pendant le scan est rattrapée), gain limité à 3000.
            float peak = 0;
            foreach (float v in pcm) peak = Math.Max(peak, Math.Abs(v));
            if (peak > 1e-7f) { float g = Math.Min(3000f, 0.5f / peak); for (int i = 0; i < pcm.Length; i++) pcm[i] *= g; }
            double spread;
            if (!ScanLang.LooksLikeSpeech(pcm, out spread))
            {
                Log.Write("Scan sur la voix : " + langWhat + " : pas de parole (écart " + spread.ToString("0.0", CultureInfo.InvariantCulture) + " dB)");
                langSkip[langHz] = now.AddSeconds(LangSkipSec / 3 - LangSkipSec);   // porteuse, mode numérique : réécoutée dans 1 minute
                LangResume();
                return true;
            }
            langPhase = 2;
            int gen = langGen;
            long hz = langHz;
            string target = ScanLangCode;
            bool[] use = new bool[ScanLang.Engines];
            for (int e = 0; e < use.Length; e++) use[e] = LangUse(e);
            string gKey = Translator.Unprotect(settings.TrKey), gModel = settings.TrModel, qKey = Translator.Unprotect(settings.ScanGroqKey);
            status.Text = Lang.F("Scan : quelle langue sur {0} ?", "Scan: which language on {0}?", langWhat);
            Thread th = new Thread(delegate()
            {
                ScanLang.Result r;
                try { r = ScanLang.Detect(pcm, target, use, gKey, gModel, qKey); }
                catch (Exception ex) { r = new ScanLang.Result { Problem = ex.Message }; }
                BeginInvokeSafe(delegate { OnLangResult(gen, hz, target, r); });
            }) { IsBackground = true, Name = "Scan sur la voix" };
            th.Start();
            return true;
        }

        void OnLangResult(int gen, long hz, string target, ScanLang.Result r)
        {
            if (!scanning || gen != langGen || langPhase != 2) return;
            if (r.Lang == null)
            {
                Log.Write("Scan sur la voix : aucun moteur n'a répondu (" + r.Problem + ")");
                ShowStatus(Lang.F("Détection sur la voix : aucun moteur disponible ({0})", "Voice detection: no engine available ({0})", r.Problem));
                LangResume();
                return;
            }
            string heard = r.Lang.Length > 0 ? r.Lang : "-";
            Log.Write("Scan sur la voix : " + langWhat + " = " + heard + " (" + ScanLang.EngineName(r.Engine) + (r.Detail.Length > 0 ? " " + r.Detail : "") + ", " + r.Ms + " ms"
                + (r.Problem != null ? " ; sautés : " + r.Problem : "") + ")");
            langSkip[hz] = DateTime.UtcNow;   // jugée : passée pendant 3 minutes (aussi après un arrêt, pour que la reprise aille plus loin)
            if (r.Lang.Length > 0 && ScanLang.Same(r.Lang, target))
            {
                string what = langWhat;
                StopScan(Lang.F("voix en {0} sur {1} ({2})", "{0} voice on {1} ({2})", ScanLang.LangName(target), what, ScanLang.EngineName(r.Engine)));
                return;
            }
            LangResume();
        }

        // Le scan repart après la fréquence où le signal a été vu.
        void LangResume()
        {
            langPhase = 0;
            langCap = null;
            if (!scanning) return;
            scanHz = holdFromHz; scanIndex = holdFromIdx;
            ScanNext();
            scanTimer.Stop();
            scanTimer.Start();
        }

        // ---------------------------------------------------------------- Clé Groq

        void OpenGroqKey()
        {
            using (Form f = new Form())
            {
                f.Text = Lang.T("Clé Groq gratuite", "Free Groq key");
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = f.MinimizeBox = false;
                f.ShowInTaskbar = false;
                f.StartPosition = FormStartPosition.CenterParent;
                f.AutoScaleMode = AutoScaleMode.Font;
                f.ClientSize = new Size(520, 170);
                Label l = new Label { AutoSize = false, Location = new Point(12, 10), Size = new Size(496, 52),
                    Text = Lang.T("Groq Whisper reconnaît la langue quand le quota gratuit de Google est atteint. Clé gratuite (compte Groq) : console.groq.com/keys. Elle est enregistrée chiffrée pour votre compte Windows.",
                        "Groq Whisper recognizes the language when the Google free quota is reached. Free key (Groq account): console.groq.com/keys. It is saved encrypted for your Windows account.") };
                LinkLabel link = new LinkLabel { Text = "https://console.groq.com/keys", AutoSize = true, Location = new Point(12, 66) };
                link.LinkClicked += delegate { try { Process.Start("https://console.groq.com/keys"); } catch { } };
                TextBox tb = new TextBox { Location = new Point(12, 92), Width = 496, UseSystemPasswordChar = true, Text = Translator.Unprotect(settings.ScanGroqKey) };
                Button ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(342, 130), Size = new Size(80, 27) };
                Button cancel = new Button { Text = Lang.T("Annuler", "Cancel"), DialogResult = DialogResult.Cancel, Location = new Point(428, 130), Size = new Size(80, 27) };
                f.Controls.AddRange(new Control[] { l, link, tb, ok, cancel });
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                Theme.Apply(f);
                if (f.ShowDialog(this) != DialogResult.OK) return;
                settings.ScanGroqKey = Translator.Protect(tb.Text.Trim());
                settings.Save();
                ScanLang.ResetRests();
                Log.Write("Scan sur la voix : clé Groq " + (tb.Text.Trim().Length > 0 ? "enregistrée" : "effacée"));
                ShowStatus(tb.Text.Trim().Length > 0 ? Lang.T("Clé Groq enregistrée", "Groq key saved") : Lang.T("Clé Groq effacée", "Groq key cleared"));
            }
        }

        // ---------------------------------------------------------------- Modèle Whisper hors ligne

        volatile bool downloading, closingDownload;

        void DownloadWhisperModel(bool asked = false)
        {
            if (downloading || ScanLang.ModelReady) return;
            if (!asked && MessageBox.Show(this, Lang.F("Télécharger le modèle Whisper « base » (142 Mo, une seule fois) depuis huggingface.co ?\n\nIl sera rangé dans :\n{0}",
                    "Download the Whisper \"base\" model (142 MB, only once) from huggingface.co?\n\nIt will be stored in:\n{0}", ScanLang.ModelPath),
                    "SDRLink", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            downloading = true;
            Log.Write("Scan sur la voix : téléchargement du modèle Whisper (" + ScanLang.ModelUrl + ")");
            Thread th = new Thread(delegate()
            {
                string err = ScanLang.DownloadModel(got => BeginInvokeSafe(delegate
                {
                    status.Text = Lang.F("Modèle Whisper : {0} / 142 Mo", "Whisper model: {0} / 142 MB", got >> 20);   // sans remplir l'historique
                }), () => closingDownload);
                BeginInvokeSafe(delegate
                {
                    downloading = false;
                    Log.Write("Scan sur la voix : modèle Whisper " + (err == null ? "téléchargé et vérifié (SHA-256)" : "non téléchargé : " + err));
                    ShowStatus(err == null ? Lang.T("Modèle Whisper hors ligne téléchargé et vérifié : la détection sur la voix marche sans Internet", "Offline Whisper model downloaded and checked: voice detection works without Internet")
                        : Lang.F("Modèle Whisper non téléchargé : {0}", "Whisper model not downloaded: {0}", err));
                });
            }) { IsBackground = true, Name = "Modèle Whisper" };
            th.Start();
        }
    }
}
