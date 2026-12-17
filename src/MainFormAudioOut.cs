using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Forms;

namespace SDRLink
{
    // 1.81 : carte son de sortie et renfort (0, +10, +20 dB) du WebSDR (clic droit sur Mute WebSDR) et du poste écouté sur le PC
    // (clic droit sur Mute TX).
    // WebSDR sur une autre carte : la page coupe son haut-parleur et recopie son son (après volume, Mute et renfort) vers SDRLink
    // (messages out|), qui le joue sur la carte choisie. Le moteur web ne peut pas choisir lui-même sa carte sans donner au
    // site l'accès au micro.
    public partial class MainForm
    {
        RigMonitor webOut;          // lecture du son du WebSDR sur la carte choisie
        int webOutRate;             // fréquence des blocs reçus de la page
        int webOutCtx = -1;         // contexte audio de la page suivi (une page peut en créer plusieurs)
        DateTime webOutCtxSeen;
        readonly Queue<float[]> webOutQueue = new Queue<float[]>();
        int webOutQueued;           // échantillons en attente
        float[] webOutPart;         // bloc entamé
        int webOutPartPos;
        bool webOutTrouble;

        static float BoostGain(int db) { return db >= 20 ? 10f : db >= 10 ? 3.1623f : 1f; }

        // Script de la page : autre carte ou non, et renfort (appelé avec chaque réglage du volume).
        string WebOutScript()
        {
            return string.Format(CultureInfo.InvariantCulture,
                "window.__sdrlink && window.__sdrlink.setOut && window.__sdrlink.setOut({0}, {1});",
                settings.WebOutId.Length > 0 ? "true" : "false", settings.WebBoost);
        }

        // Message out|contexte|fréquence|base64 (mono 16 bits).
        void OnWebOut(string msg)
        {
            if (settings.WebOutId.Length == 0) { StopWebOut(); return; }
            string[] p = msg.Split('|');
            int ctx, rate;
            if (p.Length < 4 || !int.TryParse(p[1], out ctx) || !int.TryParse(p[2], out rate) || rate < 8000) return;
            DateTime now = DateTime.UtcNow;
            if (ctx != webOutCtx)
            {
                if (webOutCtx >= 0 && (now - webOutCtxSeen).TotalMilliseconds < 500) return;   // un autre contexte joue encore
                webOutCtx = ctx;
            }
            webOutCtxSeen = now;
            byte[] b;
            try { b = Convert.FromBase64String(p[3]); } catch { return; }
            float[] f = new float[b.Length / 2];
            for (int i = 0; i < f.Length; i++) f[i] = (short)(b[2 * i] | b[2 * i + 1] << 8) / 32768f;
            if (testWebOut) TestWebOutLevel(f, now);
            if (webOut == null || rate != webOutRate || webOut.OutputId != settings.WebOutId) StartWebOut(rate);
            lock (webOutQueue)
            {
                webOutQueue.Enqueue(f);
                webOutQueued += f.Length;
                while (webOutQueued > rate / 2 && webOutQueue.Count > 1) webOutQueued -= webOutQueue.Dequeue().Length;   // 0,5 s au plus
            }
        }

        // Appelé par le fil audio : jusqu'à dst.Length échantillons, 0 = rien en attente.
        int WebOutFeed(float[] dst)
        {
            lock (webOutQueue)
            {
                int n = 0;
                while (n < dst.Length)
                {
                    if (webOutPart == null || webOutPartPos >= webOutPart.Length)
                    {
                        if (webOutQueue.Count == 0) break;
                        webOutPart = webOutQueue.Dequeue();
                        webOutQueued -= webOutPart.Length;
                        webOutPartPos = 0;
                    }
                    int k = Math.Min(dst.Length - n, webOutPart.Length - webOutPartPos);
                    Array.Copy(webOutPart, webOutPartPos, dst, n, k);
                    webOutPartPos += k;
                    n += k;
                }
                return n;
            }
        }

        void StartWebOut(int rate)
        {
            StopWebOut();
            webOutRate = rate;
            RigMonitor m = null;
            m = new RigMonitor(WebOutFeed, rate, settings.WebOutId, false);
            m.Problem += msg => BeginInvokeSafe(delegate { if (webOut == m) OnWebOutProblem(msg); });
            webOut = m;
            if (testWebOut) m.Gain = 0f;   // essai : silence numérique sur la carte, le niveau reçu est écrit dans le journal
            m.Begin();
            Log.Write("Son du WebSDR joué sur « " + settings.WebOutName + " » (" + rate + " Hz)");
        }

        void StopWebOut()
        {
            if (webOut == null) return;
            RigMonitor m = webOut;
            webOut = null;
            m.Stop();
            lock (webOutQueue) { webOutQueue.Clear(); webOutQueued = 0; webOutPart = null; }
            webOutCtx = -1;
        }

        void OnWebOutProblem(string msg)
        {
            if (msg == null)
            {
                if (webOutTrouble) ShowStatus(Lang.T("Son du WebSDR rétabli sur la carte choisie", "WebSDR sound back on the chosen sound card"));
                webOutTrouble = false;
                return;
            }
            webOutTrouble = true;
            Log.Write("Son du WebSDR : « " + settings.WebOutName + " » : " + msg);
            msg = CardProblemText(msg);
            ShowStatus(Lang.F("Son du WebSDR : carte son « {0} » indisponible ({1})", "WebSDR sound: sound card \"{0}\" not available ({1})", settings.WebOutName, msg));
        }

        // Carte tenue en mode exclusif par un autre logiciel (VoiceMeeter sur son câble, par exemple) : message clair.
        static string CardProblemText(string msg)
        {
            if (msg != null && msg.IndexOf("8889000A", StringComparison.OrdinalIgnoreCase) >= 0)
                return Lang.T("prise en exclusivité par un autre logiciel", "held in exclusive mode by another program");
            return msg;
        }

        // Essai sur copie isolée (SDRLINK_DATA + SDRLINK_TEST_WEBOUT) : crête et efficace des blocs reçus, une ligne par seconde.
        static readonly bool testWebOut = Environment.GetEnvironmentVariable("SDRLINK_DATA") != null
            && Environment.GetEnvironmentVariable("SDRLINK_TEST_WEBOUT") != null;
        float testPeak; double testSum; long testN; DateTime testStart;

        void TestWebOutLevel(float[] f, DateTime now)
        {
            foreach (float v in f) { float a = Math.Abs(v); if (a > testPeak) testPeak = a; testSum += v * v; testN++; }
            if (testStart == DateTime.MinValue) testStart = now;
            if ((now - testStart).TotalSeconds < 1) return;
            Log.Write(string.Format(CultureInfo.InvariantCulture, "Essai sortie WebSDR : crête {0:0.000} efficace {1:0.000} ({2} éch./s)",
                testPeak, Math.Sqrt(testSum / Math.Max(1, testN)), testN));
            testPeak = 0; testSum = 0; testN = 0; testStart = now;
        }

        // Gain du poste écouté sur le PC : Volume TX sur PC × renfort.
        void ApplyRigMonitorGain()
        {
            if (rigMonitor == null) return;
            rigMonitor.Gain = settings.RigMonitorVolume / 100f * BoostGain(settings.RigBoost);
            rigMonitor.SoftClip = settings.RigBoost > 0;
        }

        // ---------------------------------------------------------------- Menus (clic droit sur Mute WebSDR et Mute TX)

        void InitWebOutMenu()
        {
            ContextMenuStrip m = new ContextMenuStrip();
            m.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e) { e.Cancel = false; m.Items.Clear(); AddOutputItems(m, true); };
            m.Items.Add("-");
            btnMuteSdr.ContextMenuStrip = m;
        }

        // Deux sous-menus : carte son de sortie, renfort du son.
        void AddOutputItems(ToolStrip m, bool web)
        {
            string curId = web ? settings.WebOutId : settings.RigOutId, curName = web ? settings.WebOutName : settings.RigOutName;
            ToolStripMenuItem card = new ToolStripMenuItem(web
                ? Lang.T("Carte son du WebSDR", "WebSDR sound card")
                : Lang.T("Carte son de l'écoute du poste sur le PC", "Sound card for hearing the rig on the PC"));
            ToolStripMenuItem def = new ToolStripMenuItem(Lang.T("Sortie par défaut de Windows", "Windows default output"));
            def.Checked = curId.Length == 0;
            def.Click += delegate { SetOutputCard(web, "", ""); };
            card.DropDownItems.Add(def);
            card.DropDownItems.Add(new ToolStripSeparator());
            bool found = false;
            List<AudioEndpoints.Endpoint> all;
            try { all = AudioEndpoints.All(); } catch { all = new List<AudioEndpoints.Endpoint>(); }
            foreach (AudioEndpoints.Endpoint ep in all)
            {
                if (ep.Capture) continue;
                AudioEndpoints.Endpoint x = ep;
                ToolStripMenuItem it = new ToolStripMenuItem(x.FullName ?? x.Name ?? x.Id);
                it.Checked = x.Id == curId;
                if (it.Checked) found = true;
                it.Click += delegate { SetOutputCard(web, x.Id, x.FullName ?? x.Name ?? x.Id); };
                card.DropDownItems.Add(it);
            }
            if (curId.Length > 0 && !found)
            {
                ToolStripMenuItem gone = new ToolStripMenuItem(Lang.F("{0} (absente)", "{0} (not present)", curName));
                gone.Checked = true;
                gone.Enabled = false;
                card.DropDownItems.Add(gone);
            }
            m.Items.Add(card);

            int curDb = web ? settings.WebBoost : settings.RigBoost;
            ToolStripMenuItem boost = new ToolStripMenuItem(Lang.F("Renfort du son ({0})", "Sound boost ({0})", BoostText(curDb)));
            foreach (int db in new[] { 0, 10, 20 })
            {
                int d = db;
                ToolStripMenuItem it = new ToolStripMenuItem(BoostText(d));
                it.Checked = d == curDb;
                it.Click += delegate { SetBoost(web, d); };
                boost.DropDownItems.Add(it);
            }
            m.Items.Add(boost);
            if (web)
            {
                ToolStripMenuItem ll = new ToolStripMenuItem(Lang.T("Son sans perte (lossless) sur UberSDR", "Lossless sound on UberSDR"));
                ll.Checked = settings.WebLossless;
                ll.Click += delegate { SetWebLossless(!settings.WebLossless); };
                m.Items.Add(ll);
            }
        }

        // Son sans perte sur UberSDR (1.82) : la page garde son format de son dans localStorage (« ubersdr.v2.radio »,
        // audioFormat = « pcm-zstd » pour le lossless, « opus » sinon) et le lit au démarrage. Un script posé à la création
        // de chaque page y écrit le lossless avant les scripts de la page, seulement si ce réglage existe déjà (site UberSDR
        // déjà visité) ; à la première visite, le pont l'écrit dès que la page est reconnue et la recharge une fois.
        string losslessScript;

        const string LosslessJs = @"(function () {
  if (window.top !== window) return;
  window.__sdrlinkLossless = true;
  try {
    var k = 'ubersdr.v2.radio', r = localStorage.getItem(k);
    if (r == null) return;
    var o = JSON.parse(r);
    if (o && typeof o === 'object' && !Array.isArray(o) && o.audioFormat !== 'pcm-zstd') { o.audioFormat = 'pcm-zstd'; localStorage.setItem(k, JSON.stringify(o)); }
  } catch (e) { }
})();";

        async System.Threading.Tasks.Task ApplyLosslessScript()
        {
            Microsoft.Web.WebView2.Core.CoreWebView2 core = web.CoreWebView2;
            if (core == null) return;
            if (losslessScript != null) { core.RemoveScriptToExecuteOnDocumentCreated(losslessScript); losslessScript = null; }
            if (settings.WebLossless) losslessScript = await core.AddScriptToExecuteOnDocumentCreatedAsync(LosslessJs);
        }

        async void SetWebLossless(bool on)
        {
            settings.WebLossless = on;
            settings.Save();
            Log.Write("Son sans perte (lossless) sur UberSDR : " + (on ? "oui" : "non"));
            try { await ApplyLosslessScript(); } catch (Exception ex) { Log.Write("Lossless : script non installé : " + ex.Message); }
            // Page UberSDR ouverte : format changé tout de suite (réglage de la page écrit, puis page rechargée).
            if (web.CoreWebView2 != null)
                await web.CoreWebView2.ExecuteScriptAsync("window.__sdrlink && __sdrlink.setLossless && __sdrlink.setLossless(" + (on ? "true" : "false") + ");");
            ShowStatus(on ? Lang.T("Son sans perte (lossless) sur UberSDR : environ 2 fois plus de débit en BLU, 3 fois en AM et FM",
                                   "Lossless sound on UberSDR: about twice the bandwidth on SSB, three times on AM and FM")
                          : Lang.T("Son sans perte (lossless) sur UberSDR arrêté : son normal (Opus)", "Lossless sound on UberSDR off: normal sound (Opus)"));
        }

        static string BoostText(int db) { return db == 0 ? Lang.T("0 dB (aucun)", "0 dB (none)") : "+" + db + " dB"; }

        void SetOutputCard(bool web, string id, string name)
        {
            if (web) { settings.WebOutId = id; settings.WebOutName = name; }
            else { settings.RigOutId = id; settings.RigOutName = name; }
            settings.Save();
            string where = id.Length == 0 ? Lang.T("sortie par défaut de Windows", "Windows default output") : name;
            Log.Write("Carte son " + (web ? "du WebSDR" : "de l'écoute du poste") + " : " + (id.Length == 0 ? "sortie par défaut" : name));
            ShowStatus(web ? Lang.F("Son du WebSDR : {0}", "WebSDR sound: {0}", where)
                : Lang.F("Écoute du poste sur le PC : {0}", "Rig on the PC: {0}", where));
            if (web)
            {
                if (id.Length == 0) StopWebOut();
                ApplyVolume();
            }
            else
            {
                StopRigMonitor();
                UpdateRigMonitor();
                if (!settings.RigMonitor) ShowStatus(Lang.F("Écoute du poste sur le PC : {0} (cochez « Écouter aussi le poste sur le PC »)", "Rig on the PC: {0} (tick \"Also hear the rig on the PC\")", where));
            }
        }

        void SetBoost(bool web, int db)
        {
            if (web) settings.WebBoost = db; else settings.RigBoost = db;
            settings.Save();
            Log.Write("Renfort du son " + (web ? "du WebSDR" : "de l'écoute du poste") + " : " + db + " dB");
            ShowStatus(web ? Lang.F("Renfort du son du WebSDR : {0}", "WebSDR sound boost: {0}", BoostText(db))
                : Lang.F("Renfort du son du poste sur le PC : {0}", "Boost of the rig sound on the PC: {0}", BoostText(db)));
            if (web) ApplyVolume(); else ApplyRigMonitorGain();
        }
    }
}
