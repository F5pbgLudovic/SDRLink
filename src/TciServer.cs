using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace SDRLink
{
    // Serveur TCI embarqué (1.71) : SDRLink tient le poste (CAT direct, OmniRig, HRD…) et le présente à d'autres logiciels
    // (logiciel de journal, JTDX, MSHV…) comme un serveur TCI d'ExpertSDR / Thetis : WebSocket, commandes texte « nom:args; ».
    //  - Fréquence, mode, PTT, Tune, puissance (drive), volume : passés au poste par SDRLink (chacun désactivable).
    //  - Son de réception (audio_start) : entrée de la carte son du poste (celle de REC), flux binaire TCI.
    //  - Son d'émission (trx:0,true,tci) : flux binaire du client, joué sur la carte son d'émission du poste (celle de Tune).
    //  - Les autres commandes du protocole (filtres, AGC, NB, NR, spots, CW…) sont retenues et renvoyées telles quelles : le
    //    client les voit acceptées, mais le poste n'est pas touché. IQ : non disponible (pas de récepteur SDR derrière).
    // Désactivé par défaut ; écoute seulement le PC lui-même sauf si « réseau local » est coché.
    public class TciServer : IDisposable
    {
        public readonly int Port;
        readonly bool lan;
        readonly List<TcpListener> listeners = new List<TcpListener>();
        volatile bool running;
        readonly object gate = new object();
        readonly List<Client> clients = new List<Client>();

        // Autorisations (fenêtre « Serveur TCI »).
        public volatile bool AllowTuning = true, AllowPtt = true, AllowPower, AllowVolume, AllowRxAudio = true, AllowTxAudio;
        // Cartes son (identifiants Windows) : entrée du poste (REC) et sortie d'émission du poste (Tune) ; vide = aucune.
        public Func<string> RxCard = delegate { return ""; };
        public Func<string> TxCard = delegate { return ""; };

        // Demandes des clients (appelées depuis le fil réseau).
        public event Action<long> FreqRequested;
        public event Action<string> ModeRequested;        // mode normalisé (Modes.*)
        public event Action<bool> PttRequested;
        public event Action<bool> TuneRequested;
        public event Action<int> DriveRequested;           // %
        public event Action<int> VolumeRequested;          // %
        public event Action<int> ClientsChanged;           // nombre de clients
        public event Action<string> Problem;               // message pour la barre d'état (son)

        // État présenté aux clients.
        long freq, freqB;
        string mode = "usb";
        bool tx, tune;
        int drive = -1;
        readonly Dictionary<string, string> store = new Dictionary<string, string>();
        int audioRate = 48000;

        Client txOwner;            // client qui a mis le PTT (trx:0,true)
        bool txFromTci;            // … et qui envoie le son par TCI
        RigMonitor rxCapture, txPlay;
        readonly FloatQueue txQueue = new FloatQueue(48000 * 2);
        Thread chrono;

        public TciServer(int port, bool lan)
        {
            Port = port;
            this.lan = lan;
            foreach (string s in new[] { "split_enable:0", "rit_enable:0", "xit_enable:0", "rx_mute:0", "lock:0", "sql_enable:0", "mon_enable", "mute" })
                store[s] = s.Contains(":") ? s.Substring(s.IndexOf(':') + 1) + ",false" : "false";
            store["rit_offset:0"] = "0,0";
            store["xit_offset:0"] = "0,0";
            store["rx_enable:0"] = "0,true";
            store["if:0,0"] = "0,0,0";
            store["if:0,1"] = "0,1,0";
            store["iq_samplerate"] = "48000";
            store["volume"] = "0";
        }

        public int ClientCount { get { lock (gate) return clients.Count; } }

        [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetHandleInformation(IntPtr h, int mask, int flags);

        // 1.78 : prise non transmise aux programmes lancés par SDRLink (nouvelle version après une mise à jour, rigctld…).
        // Sinon le programme lancé garde le port ouvert après la fermeture de SDRLink, et le serveur TCI ne peut plus démarrer.
        static void NoInherit(Socket s)
        {
            try { SetHandleInformation(s.Handle, 1, 0); } catch { }   // HANDLE_FLAG_INHERIT
        }

        [DllImport("ws2_32.dll")] static extern int getsockname(IntPtr s, byte[] name, ref int len);
        [DllImport("ws2_32.dll")] static extern int getsockopt(IntPtr s, int level, int opt, ref int val, ref int len);
        [DllImport("ws2_32.dll")] static extern int closesocket(IntPtr s);

        // 1.78 : jusqu'à la 1.77, la mise à jour lançait la nouvelle version en lui transmettant les prises de l'ancienne :
        // la nouvelle gardait ainsi, sans le savoir, l'écoute TCI de l'ancienne, et son propre serveur ne pouvait pas démarrer.
        // Appelé quand SDRLink n'a aucun serveur TCI ouvert : ferme les prises en écoute sur ce port trouvées dans ce processus
        // (poignées parcourues une à une ; getsockname échoue sans dommage sur ce qui n'est pas une prise). Renvoie leur nombre.
        public static int CloseInheritedListeners(int port)
        {
            int n = 0;
            try
            {
                byte[] addr = new byte[128];
                for (long h = 4; h < 0x20000; h += 4)
                {
                    IntPtr s = new IntPtr(h);
                    int len = addr.Length;
                    if (getsockname(s, addr, ref len) != 0 || len < 4) continue;
                    int fam = addr[0] | addr[1] << 8;
                    if (fam != 2 && fam != 23) continue;   // AF_INET, AF_INET6
                    if ((addr[2] << 8 | addr[3]) != port) continue;
                    int on = 0, ol = 4;
                    if (getsockopt(s, 0xffff, 0x0002, ref on, ref ol) != 0 || on == 0) continue;   // SO_ACCEPTCONN : en écoute
                    if (closesocket(s) == 0) n++;
                }
            }
            catch { }
            return n;
        }

        // Ouvre le port (exception si déjà pris).
        public void Start()
        {
            if (lan)
            {
                TcpListener l = new TcpListener(IPAddress.IPv6Any, Port);
                try { l.Server.DualMode = true; l.Start(); }
                catch { l = new TcpListener(IPAddress.Any, Port); l.Start(); }
                listeners.Add(l);
            }
            else
            {
                TcpListener l = new TcpListener(IPAddress.Loopback, Port);
                l.Start();
                listeners.Add(l);
                // « localhost » donne parfois ::1 d'abord : on écoute aussi là (sans erreur si IPv6 est absent).
                try { TcpListener l6 = new TcpListener(IPAddress.IPv6Loopback, Port); l6.Start(); listeners.Add(l6); } catch { }
            }
            foreach (TcpListener l in listeners) NoInherit(l.Server);
            running = true;
            foreach (TcpListener l in listeners)
            {
                TcpListener ll = l;
                Thread t = new Thread(delegate() { AcceptLoop(ll); });
                t.IsBackground = true;
                t.Name = "Serveur TCI";
                t.Start();
            }
            Log.Write("Serveur TCI : port " + Port + (lan ? " (réseau local)" : " (ce PC seulement)"));
        }

        public void Dispose()
        {
            running = false;
            foreach (TcpListener l in listeners) { try { l.Stop(); } catch { } }
            listeners.Clear();
            List<Client> all;
            lock (gate) { all = new List<Client>(clients); }
            foreach (Client c in all) c.Close();
            StopTxAudio();
            StopRxCapture();
            Log.Write("Serveur TCI arrêté");
        }

        void AcceptLoop(TcpListener l)
        {
            while (running)
            {
                TcpClient tc;
                try { tc = l.AcceptTcpClient(); }
                catch { if (!running) return; Thread.Sleep(200); continue; }
                NoInherit(tc.Client);
                Client c = new Client(this, tc);
                Thread t = new Thread(c.Run);
                t.IsBackground = true;
                t.Name = "Client TCI";
                t.Start();
            }
        }

        // ---- État du poste (fil de l'interface) : annoncé aux clients seulement s'il change.

        public void SetRigState(long f, string normalizedMode)
        {
            List<string> msgs = new List<string>();
            lock (gate)
            {
                if (f > 0 && f != freq)
                {
                    freq = f;
                    msgs.Add("dds:0," + f + ";");
                    msgs.Add("vfo:0,0," + f + ";");
                    if (!SplitOn()) { freqB = f; msgs.Add("vfo:0,1," + f + ";"); }
                }
                string m = ToTci(normalizedMode);
                if (m != null && m != mode) { mode = m; msgs.Add("modulation:0," + m + ";"); }
            }
            Broadcast(msgs);
        }

        public void SetTx(bool on, bool tuning)
        {
            List<string> msgs = new List<string>();
            lock (gate)
            {
                if (on != tx) { tx = on; msgs.Add("trx:0," + B(on) + ";"); }
                if (tuning != tune) { tune = tuning; msgs.Add("tune:0," + B(tuning) + ";"); }
                if (!on && txOwner != null) { txOwner = null; txFromTci = false; }
            }
            if (!on) StopTxAudio();
            Broadcast(msgs);
        }

        // Puissance actuelle en % (après réglage par SDRLink) ; -1 = inconnue.
        public void SetDrive(int pct)
        {
            lock (gate) { if (pct == drive) return; drive = pct; }
            if (pct >= 0) Broadcast(new List<string> { "drive:0," + pct + ";", "tune_drive:0," + pct + ";" });
        }

        bool SplitOn() { string v; return store.TryGetValue("split_enable:0", out v) && v.EndsWith("true"); }

        static string B(bool b) { return b ? "true" : "false"; }

        // ---- Modes : SDRLink ↔ TCI.

        public static string ToTci(string m)
        {
            switch (m)
            {
                case Modes.LSB: return "lsb";
                case Modes.USB: return "usb";
                case Modes.CW: case Modes.CWR: return "cw";
                case Modes.AM: return "am";
                case Modes.FM: return "nfm";
                case Modes.RTTY: case Modes.DATAL: return "digl";
                case Modes.RTTYR: case Modes.DATAU: return "digu";
            }
            return null;
        }

        public static string FromTci(string m)
        {
            switch ((m ?? "").ToLowerInvariant())
            {
                case "lsb": return Modes.LSB;
                case "usb": return Modes.USB;
                case "cw": return Modes.CW;
                case "am": case "sam": case "dsb": case "drm": return Modes.AM;
                case "fm": case "nfm": case "wfm": return Modes.FM;
                case "digl": return Modes.DATAL;
                case "digu": case "spec": return Modes.DATAU;
            }
            return null;
        }

        // ---- Messages d'accueil d'un nouveau client.

        List<string> Welcome()
        {
            List<string> l = new List<string>();
            lock (gate)
            {
                l.Add("protocol:ExpertSDR3,1.9;");
                l.Add("device:SDRLink;");
                l.Add("receive_only:false;");
                l.Add("trx_count:1;");
                l.Add("channels_count:2;");
                l.Add("vfo_limits:10000,500000000;");
                l.Add("if_limits:-48000,48000;");
                l.Add("modulations_list:AM,SAM,DSB,LSB,USB,CW,NFM,WFM,DIGL,DIGU,SPEC,DRM;");
                l.Add("audio_samplerate:" + audioRate + ";");
                foreach (KeyValuePair<string, string> kv in store)
                {
                    int i = kv.Key.IndexOf(':');
                    l.Add((i < 0 ? kv.Key : kv.Key.Substring(0, i)) + ":" + kv.Value + ";");
                }
                if (freq > 0)
                {
                    l.Add("dds:0," + freq + ";");
                    l.Add("vfo:0,0," + freq + ";");
                    l.Add("vfo:0,1," + (freqB > 0 ? freqB : freq) + ";");
                }
                l.Add("modulation:0," + mode + ";");
                l.Add("trx:0," + B(tx) + ";");
                l.Add("tune:0," + B(tune) + ";");
                if (drive >= 0) { l.Add("drive:0," + drive + ";"); l.Add("tune_drive:0," + drive + ";"); }
                l.Add("start;");
                l.Add("ready;");
            }
            return l;
        }

        void Broadcast(List<string> msgs)
        {
            if (msgs.Count == 0) return;
            List<Client> all;
            lock (gate) all = new List<Client>(clients);
            foreach (Client c in all) foreach (string m in msgs) c.SendText(m);
        }

        void Broadcast(string msg) { Broadcast(new List<string> { msg }); }

        // Nombre d'arguments d'index (récepteur, voie) de chaque commande : en dessous, c'est une question.
        static int IndexArgs(string cmd)
        {
            switch (cmd)
            {
                case "vfo": case "if": case "rx_channel_enable": case "rx_volume": case "rx_balance": case "rx_smeter":
                case "vfo_lock": case "rx_channel_sensors":
                    return 2;
                case "volume": case "mon_volume": case "mon_enable": case "mute": case "iq_samplerate": case "audio_samplerate":
                case "cw_macros_speed": case "cw_macros_delay": case "cw_keyer_speed": case "audio_stream_sample_type":
                case "audio_stream_channels": case "audio_stream_samples": case "tx_stream_audio_buffering": case "digl_offset":
                case "digu_offset": case "app_focus": case "spot_clear": case "cw_macros_stop": case "keyer": case "cw_msg":
                case "cw_macros": case "spot": case "spot_delete": case "rx_sensors_enable": case "tx_sensors_enable":
                    return 0;
            }
            return 1;
        }

        static bool ParseBool(string s) { s = (s ?? "").Trim().ToLowerInvariant(); return s == "true" || s == "1"; }

        static bool TryLong(string s, out long v)
        {
            double d;
            v = 0;
            if (!double.TryParse((s ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return false;
            v = (long)Math.Round(d);
            return true;
        }

        void Raise<T>(Action<T> h, T v) { if (h != null) { try { h(v); } catch (Exception ex) { Log.Write("Serveur TCI : " + ex.Message); } } }

        // ---- Commandes d'un client.

        void Handle(Client c, string text)
        {
            text = text.Trim();
            if (text.Length == 0) return;
            int colon = text.IndexOf(':');
            string cmd = (colon < 0 ? text : text.Substring(0, colon)).Trim().ToLowerInvariant();
            string[] a = colon < 0 ? new string[0] : text.Substring(colon + 1).Split(',');
            for (int i = 0; i < a.Length; i++) a[i] = a[i].Trim();
            long v;
            switch (cmd)
            {
                case "start": c.SendText("start;"); return;
                case "stop": c.SendText("stop;"); return;
                case "vfo":
                case "dds":
                    {
                        int need = cmd == "vfo" ? 3 : 2;
                        int ch = cmd == "vfo" && a.Length > 1 && a[1] == "1" ? 1 : 0;
                        if (a.Length >= need && TryLong(a[need - 1], out v))
                        {
                            if (ch == 1)
                            {
                                lock (gate) freqB = v;
                                Broadcast("vfo:0,1," + v + ";");
                                return;
                            }
                            if (!AllowTuning) { c.SendText(cmd == "vfo" ? "vfo:0,0," + freq + ";" : "dds:0," + freq + ";"); return; }
                            lock (gate) { freq = v; if (!SplitOn()) freqB = v; }
                            Broadcast(new List<string> { "dds:0," + v + ";", "vfo:0,0," + v + ";" });
                            Raise(FreqRequested, v);
                            return;
                        }
                        long f;
                        lock (gate) f = ch == 1 ? (freqB > 0 ? freqB : freq) : freq;
                        c.SendText(cmd == "vfo" ? "vfo:" + (a.Length > 0 ? a[0] : "0") + "," + ch + "," + f + ";" : "dds:" + (a.Length > 0 ? a[0] : "0") + "," + f + ";");
                        return;
                    }
                case "modulation":
                    if (a.Length >= 2)
                    {
                        string n = FromTci(a[1]);
                        if (n == null || !AllowTuning) { c.SendText("modulation:0," + mode + ";"); return; }
                        lock (gate) mode = ToTci(n);
                        Broadcast("modulation:0," + mode + ";");
                        Raise(ModeRequested, n);
                        return;
                    }
                    c.SendText("modulation:" + (a.Length > 0 ? a[0] : "0") + "," + mode + ";");
                    return;
                case "trx":
                    if (a.Length >= 2)
                    {
                        bool on = ParseBool(a[1]);
                        if (!AllowPtt) { c.SendText("trx:0," + B(tx) + ";"); return; }
                        bool fromTci = on && a.Length >= 3 && a[2].ToLowerInvariant() == "tci";
                        lock (gate)
                        {
                            txOwner = on ? c : null;
                            txFromTci = fromTci && AllowTxAudio;
                            tx = on;
                        }
                        if (on && fromTci && AllowTxAudio) StartChrono(c);
                        if (!on) StopTxAudio();
                        Broadcast("trx:0," + B(on) + ";");
                        Raise(PttRequested, on);
                        return;
                    }
                    c.SendText("trx:" + (a.Length > 0 ? a[0] : "0") + "," + B(tx) + ";");
                    return;
                case "tune":
                    if (a.Length >= 2)
                    {
                        bool on = ParseBool(a[1]);
                        if (!AllowPtt) { c.SendText("tune:0," + B(tune) + ";"); return; }
                        lock (gate) tune = on;
                        Broadcast("tune:0," + B(on) + ";");
                        Raise(TuneRequested, on);
                        return;
                    }
                    c.SendText("tune:" + (a.Length > 0 ? a[0] : "0") + "," + B(tune) + ";");
                    return;
                case "drive":
                case "tune_drive":
                    {
                        // TCI 1.5 : « drive:50; » ; depuis 1.6 : « drive:0,50; » (question : « drive; » ou « drive:0; »).
                        string val = a.Length >= 2 ? a[1] : a.Length == 1 && a[0] != "0" && a[0] != "1" ? a[0] : null;
                        if (val != null && TryLong(val, out v))
                        {
                            int p = (int)Math.Max(0, Math.Min(100, v));
                            if (!AllowPower) { if (drive >= 0) c.SendText(cmd + ":0," + drive + ";"); return; }
                            lock (gate) drive = p;
                            Broadcast(new List<string> { "drive:0," + p + ";", "tune_drive:0," + p + ";" });
                            Raise(DriveRequested, p);
                            return;
                        }
                        if (drive >= 0) c.SendText(a.Length == 0 ? cmd + ":" + drive + ";" : cmd + ":0," + drive + ";");
                        return;
                    }
                case "volume":
                case "rx_volume":
                    {
                        int need = cmd == "volume" ? 1 : 3;
                        if (a.Length >= need && TryLong(a[need - 1], out v))
                        {
                            Generic(c, cmd, a);
                            // -60 dB (muet) à 0 dB (maximum), comme ExpertSDR et Thetis.
                            if (AllowVolume) Raise(VolumeRequested, (int)Math.Round((Math.Max(-60, Math.Min(0, v)) + 60) * 100 / 60.0));
                            return;
                        }
                        Generic(c, cmd, a);
                        return;
                    }
                case "audio_start":
                    if (!AllowRxAudio || RxCard().Length == 0)
                    {
                        c.SendText("audio_stop:0;");
                        Report(RxCard().Length == 0 ? Lang.T("Serveur TCI : son demandé, mais aucune carte son du poste n'est choisie (clic droit sur REC)", "TCI server: audio requested, but no rig sound card is chosen (right-click REC)") : null);
                        return;
                    }
                    c.Audio = true;
                    c.SendText("audio_start:0;");
                    UpdateRxCapture();
                    return;
                case "audio_stop":
                    c.Audio = false;
                    c.SendText("audio_stop:0;");
                    UpdateRxCapture();
                    return;
                case "audio_samplerate":
                    if (a.Length >= 1 && TryLong(a[0], out v))
                    {
                        if (v != 8000 && v != 12000 && v != 24000 && v != 48000) { c.SendText("audio_samplerate:" + audioRate + ";"); return; }
                        bool changed;
                        lock (gate) { changed = audioRate != (int)v; audioRate = (int)v; }
                        Broadcast("audio_samplerate:" + v + ";");
                        if (changed) { StopRxCapture(); UpdateRxCapture(); }
                        return;
                    }
                    c.SendText("audio_samplerate:" + audioRate + ";");
                    return;
                case "audio_stream_sample_type":
                    if (a.Length >= 1)
                    {
                        int t = SampleType(a[0]);
                        if (t >= 0) c.Format = t;
                    }
                    c.SendText("audio_stream_sample_type:" + SampleTypeName(c.Format) + ";");
                    return;
                case "audio_stream_channels":
                    if (a.Length >= 1 && TryLong(a[0], out v) && (v == 1 || v == 2)) c.Channels = (int)v;
                    c.SendText("audio_stream_channels:" + c.Channels + ";");
                    return;
                case "audio_stream_samples":
                    if (a.Length >= 1 && TryLong(a[0], out v)) c.Samples = (int)Math.Max(64, Math.Min(16384, v));
                    c.SendText("audio_stream_samples:" + c.Samples + ";");
                    return;
                case "iq_start":
                    // Pas de récepteur SDR derrière SDRLink : pas d'IQ.
                    c.SendText("iq_stop:" + (a.Length > 0 ? a[0] : "0") + ";");
                    return;
                case "iq_stop":
                    c.SendText("iq_stop:" + (a.Length > 0 ? a[0] : "0") + ";");
                    return;
                case "rx_smeter":
                case "tx_power":
                case "tx_swr":
                    // Mesures non lues par SDRLink : pas de réponse (un client attend la suivante).
                    return;
                case "split_enable":
                    Generic(c, cmd, a);
                    if (a.Length >= 2 && !ParseBool(a[1])) { long f; lock (gate) { freqB = freq; f = freq; } if (f > 0) Broadcast("vfo:0,1," + f + ";"); }
                    return;
            }
            Generic(c, cmd, a);
        }

        // Toute autre commande : un réglage est retenu et renvoyé à tous (le client le voit accepté) ; une question reçoit la
        // dernière valeur connue.
        void Generic(Client c, string cmd, string[] a)
        {
            int idx = IndexArgs(cmd);
            if (a.Length > idx)
            {
                string key = idx == 0 ? cmd : cmd + ":" + string.Join(",", a, 0, idx);
                string val = string.Join(",", a);
                lock (gate) store[key] = val;
                Broadcast(cmd + ":" + val + ";");
                return;
            }
            string k = a.Length == 0 ? cmd : cmd + ":" + string.Join(",", a);
            string s;
            bool known;
            lock (gate) known = store.TryGetValue(k, out s);
            if (known) c.SendText(cmd + ":" + s + ";");
        }

        void Report(string msg)
        {
            if (msg == null) return;
            Log.Write(msg);
            Action<string> h = Problem;
            if (h != null) h(msg);
        }

        // ---- Son de réception : une capture de la carte du poste, partagée entre les clients qui l'ont demandée.

        void UpdateRxCapture()
        {
            bool want;
            lock (gate) want = running && AllowRxAudio && clients.Exists(x => x.Audio);
            string card = RxCard();
            if (!want || card.Length == 0) { StopRxCapture(); return; }
            lock (gate)
            {
                if (rxCapture != null && rxCapture.CaptureId == card) return;
            }
            StopRxCapture();
            int rate;
            lock (gate) rate = audioRate;
            RigMonitor m = new RigMonitor(card, rate, delegate(float[] st, int frames) { OnRxAudio(st, frames, rate); });
            m.Problem += msg => Report(msg == null ? null : Lang.F("Serveur TCI : carte son du poste indisponible ({0})", "TCI server: rig sound card unavailable ({0})", msg));
            lock (gate) rxCapture = m;
            m.Begin();
        }

        void StopRxCapture()
        {
            RigMonitor m;
            lock (gate) { m = rxCapture; rxCapture = null; }
            if (m != null) m.Stop();
        }

        void OnRxAudio(float[] st, int frames, int rate)
        {
            List<Client> l;
            lock (gate) l = clients.FindAll(x => x.Audio);
            foreach (Client c in l) c.QueueRx(st, frames, rate);
        }

        // ---- Son d'émission : le serveur cadence le client (TX_CHRONO), qui répond par des paquets de son (TX_AUDIO_STREAM).

        void StartChrono(Client c)
        {
            StopTxAudio();
            txQueue.Clear();
            Thread t = new Thread(delegate()
            {
                Stopwatch sw = Stopwatch.StartNew();
                long sentFrames = 0;
                while (running)
                {
                    int rate, n;
                    lock (gate)
                    {
                        if (txOwner != c || !txFromTci) break;
                        rate = audioRate;
                    }
                    n = c.Samples;
                    // Deux paquets d'avance, puis au rythme du son.
                    while (sentFrames < (long)(sw.Elapsed.TotalSeconds * rate) + 2L * n)
                    {
                        c.SendBinary(Packet(0, rate, 3, n * 2, 3, 2, new byte[n * 2 * 4]));
                        sentFrames += n;
                    }
                    Thread.Sleep(5);
                }
            });
            t.IsBackground = true;
            t.Name = "TCI émission";
            lock (gate) chrono = t;
            t.Start();
            Log.Write("Serveur TCI : émission avec le son du client");
        }

        void OnTxAudio(Client c, int rate, float[] mono, int n)
        {
            lock (gate) { if (txOwner != c || !txFromTci || !tx) return; }
            string card = TxCard();
            if (card.Length == 0) { Report(Lang.T("Serveur TCI : son d'émission reçu, mais aucune carte son d'émission n'est choisie (clic droit sur Tune)", "TCI server: transmit audio received, but no transmit sound card is chosen (right-click Tune)")); return; }
            RigMonitor p;
            lock (gate) p = txPlay;
            if (p == null)
            {
                p = new RigMonitor(txQueue.Read, rate, card);
                p.Problem += msg => Report(msg == null ? null : Lang.F("Serveur TCI : carte son d'émission indisponible ({0})", "TCI server: transmit sound card unavailable ({0})", msg));
                lock (gate) txPlay = p;
                p.Begin();
            }
            txQueue.Write(mono, n);
        }

        void StopTxAudio()
        {
            RigMonitor p;
            lock (gate) { p = txPlay; txPlay = null; chrono = null; }
            if (p != null) { p.Stop(); Log.Write("Serveur TCI : son d'émission arrêté"); }
            txQueue.Clear();
        }

        // ---- Flux binaires : en-tête de 16 entiers de 32 bits, puis les échantillons.
        //  récepteur, fréquence d'échantillonnage, format (0 int16, 1 int24, 2 int32, 3 float32), codec, crc, longueur
        //  (nombre de valeurs), type (0 IQ, 1 son reçu, 2 son émis, 3 cadence d'émission), voies, 8 réservés.

        static byte[] Packet(int rx, int rate, int format, int length, int type, int channels, byte[] data)
        {
            byte[] p = new byte[64 + data.Length];
            int[] h = { rx, rate, format, 0, 0, length, type, channels };
            for (int i = 0; i < h.Length; i++) BitConverter.GetBytes(h[i]).CopyTo(p, i * 4);
            Buffer.BlockCopy(data, 0, p, 64, data.Length);
            return p;
        }

        static int SampleType(string s)
        {
            switch ((s ?? "").ToLowerInvariant())
            {
                case "int16": return 0;
                case "int24": return 1;
                case "int32": return 2;
                case "float32": return 3;
            }
            return -1;
        }

        static string SampleTypeName(int t) { return t == 0 ? "int16" : t == 1 ? "int24" : t == 2 ? "int32" : "float32"; }

        static int BytesOf(int format) { return format == 0 ? 2 : format == 1 ? 3 : 4; }

        static void PutSample(byte[] b, int o, int format, float v)
        {
            if (format == 3) { BitConverter.GetBytes(v).CopyTo(b, o); return; }
            double d = Math.Max(-1.0, Math.Min(1.0, v));
            if (format == 0) { int s = (int)Math.Round(d * 32767); b[o] = (byte)s; b[o + 1] = (byte)(s >> 8); }
            else if (format == 1) { int s = (int)Math.Round(d * 8388607); b[o] = (byte)s; b[o + 1] = (byte)(s >> 8); b[o + 2] = (byte)(s >> 16); }
            else { int s = (int)Math.Round(d * 2147483647.0); BitConverter.GetBytes(s).CopyTo(b, o); }
        }

        static float GetSample(byte[] b, int o, int format)
        {
            if (format == 3) return BitConverter.ToSingle(b, o);
            if (format == 0) return BitConverter.ToInt16(b, o) / 32768f;
            if (format == 1) return ((b[o] << 8 | b[o + 1] << 16 | b[o + 2] << 24) >> 8) / 8388608f;
            return (float)(BitConverter.ToInt32(b, o) / 2147483648.0);
        }

        // ---- Un client WebSocket.

        class Client
        {
            readonly TciServer srv;
            readonly TcpClient tcp;
            NetworkStream ns;
            readonly object sendLock = new object();
            volatile bool closed;
            readonly string who;
            public volatile bool Audio;
            public volatile int Format = 3, Channels = 2, Samples = 2048;
            readonly List<float> rxPend = new List<float>();

            public Client(TciServer srv, TcpClient tcp)
            {
                this.srv = srv;
                this.tcp = tcp;
                tcp.NoDelay = true;
                try { who = tcp.Client.RemoteEndPoint.ToString(); } catch { who = "?"; }
            }

            public void Run()
            {
                try
                {
                    ns = tcp.GetStream();
                    if (!Handshake()) { Close(); return; }
                    lock (srv.gate) srv.clients.Add(this);
                    Log.Write("Serveur TCI : client " + who + " connecté");
                    srv.RaiseClients();
                    foreach (string m in srv.Welcome()) SendText(m);
                    List<byte> msg = new List<byte>();
                    int msgOp = 0;
                    while (!closed && srv.running)
                    {
                        byte[] head = ReadExact(2);
                        bool fin = (head[0] & 0x80) != 0;
                        int op = head[0] & 0x0F;
                        bool masked = (head[1] & 0x80) != 0;
                        long len = head[1] & 0x7F;
                        if (len == 126) { byte[] e = ReadExact(2); len = e[0] << 8 | e[1]; }
                        else if (len == 127) { byte[] e = ReadExact(8); len = 0; for (int i = 0; i < 8; i++) len = len << 8 | e[i]; }
                        if (len > 4 * 1024 * 1024) break;
                        byte[] mask = masked ? ReadExact(4) : null;
                        byte[] data = ReadExact((int)len);
                        if (mask != null) for (int i = 0; i < data.Length; i++) data[i] ^= mask[i & 3];
                        if (op == 8) { SendFrame(0x88, new byte[0]); break; }
                        if (op == 9) { SendFrame(0x8A, data); continue; }
                        if (op == 10) continue;
                        if (op != 0) { msg.Clear(); msgOp = op; }
                        msg.AddRange(data);
                        if (!fin) continue;
                        byte[] whole = msg.ToArray();
                        msg.Clear();
                        if (msgOp == 1)
                        {
                            foreach (string part in Encoding.UTF8.GetString(whole).Split(';'))
                                if (part.Trim().Length > 0) srv.Handle(this, part);
                        }
                        else if (msgOp == 2) OnBinary(whole);
                    }
                }
                catch { }
                Close();
            }

            bool Handshake()
            {
                List<byte> req = new List<byte>();
                while (req.Count < 16384)
                {
                    int b = ns.ReadByte();
                    if (b < 0) return false;
                    req.Add((byte)b);
                    int n = req.Count;
                    if (n >= 4 && req[n - 4] == 13 && req[n - 3] == 10 && req[n - 2] == 13 && req[n - 1] == 10) break;
                }
                string key = null;
                foreach (string line in Encoding.ASCII.GetString(req.ToArray()).Split(new[] { "\r\n" }, StringSplitOptions.None))
                {
                    int i = line.IndexOf(':');
                    if (i > 0 && line.Substring(0, i).Trim().Equals("Sec-WebSocket-Key", StringComparison.OrdinalIgnoreCase)) key = line.Substring(i + 1).Trim();
                }
                if (key == null) return false;
                string accept;
                using (SHA1 sha = SHA1.Create())
                    accept = Convert.ToBase64String(sha.ComputeHash(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
                byte[] resp = Encoding.ASCII.GetBytes("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + accept + "\r\n\r\n");
                lock (sendLock) ns.Write(resp, 0, resp.Length);
                return true;
            }

            byte[] ReadExact(int n)
            {
                byte[] b = new byte[n];
                int o = 0;
                while (o < n)
                {
                    int r = ns.Read(b, o, n - o);
                    if (r <= 0) throw new System.IO.EndOfStreamException();
                    o += r;
                }
                return b;
            }

            public void SendText(string s) { SendFrame(0x81, Encoding.UTF8.GetBytes(s)); }

            public void SendBinary(byte[] b) { SendFrame(0x82, b); }

            void SendFrame(byte first, byte[] data)
            {
                if (closed) return;
                byte[] head;
                if (data.Length < 126) head = new byte[] { first, (byte)data.Length };
                else if (data.Length < 65536) head = new byte[] { first, 126, (byte)(data.Length >> 8), (byte)data.Length };
                else
                {
                    head = new byte[10];
                    head[0] = first;
                    head[1] = 127;
                    long l = data.Length;
                    for (int i = 0; i < 8; i++) head[9 - i] = (byte)(l >> (8 * i));
                }
                try
                {
                    lock (sendLock)
                    {
                        ns.Write(head, 0, head.Length);
                        ns.Write(data, 0, data.Length);
                    }
                }
                catch { Close(); }
            }

            // Son reçu (stéréo flottant) : découpé en paquets de Samples trames, au format et au nombre de voies demandés.
            public void QueueRx(float[] st, int frames, int rate)
            {
                lock (rxPend)
                {
                    for (int i = 0; i < frames * 2; i++) rxPend.Add(st[i]);
                    // Client qui ne suit pas : on ne garde pas plus d'une seconde.
                    if (rxPend.Count > rate * 2) rxPend.RemoveRange(0, rxPend.Count - rate * 2);
                    int n = Samples, ch = Channels, fmt = Format, bs = BytesOf(fmt);
                    while (rxPend.Count >= n * 2)
                    {
                        byte[] d = new byte[n * ch * bs];
                        for (int i = 0; i < n; i++)
                        {
                            float l = rxPend[i * 2], r = rxPend[i * 2 + 1];
                            if (ch == 1) PutSample(d, i * bs, fmt, (l + r) * 0.5f);
                            else { PutSample(d, i * 2 * bs, fmt, l); PutSample(d, (i * 2 + 1) * bs, fmt, r); }
                        }
                        rxPend.RemoveRange(0, n * 2);
                        SendBinary(Packet(0, rate, fmt, n * ch, 1, ch, d));
                    }
                }
            }

            void OnBinary(byte[] b)
            {
                if (b.Length < 64) return;
                int rate = BitConverter.ToInt32(b, 4), fmt = BitConverter.ToInt32(b, 8), type = BitConverter.ToInt32(b, 24), ch = BitConverter.ToInt32(b, 28);
                if (type != 2) return;   // seul le son d'émission est attendu d'un client
                if (fmt < 0 || fmt > 3) fmt = 3;
                if (ch != 1 && ch != 2) ch = 2;
                if (rate < 8000 || rate > 192000) rate = 48000;
                int bs = BytesOf(fmt);
                int values = (b.Length - 64) / bs, frames = values / ch;
                if (frames <= 0) return;
                float[] mono = new float[frames];
                for (int i = 0; i < frames; i++)
                {
                    int o = 64 + i * ch * bs;
                    mono[i] = ch == 1 ? GetSample(b, o, fmt) : (GetSample(b, o, fmt) + GetSample(b, o + bs, fmt)) * 0.5f;
                }
                srv.OnTxAudio(this, rate, mono, frames);
            }

            public void Close()
            {
                if (closed) return;
                closed = true;
                try { tcp.Close(); } catch { }
                bool removed, wasTx;
                lock (srv.gate)
                {
                    removed = srv.clients.Remove(this);
                    wasTx = srv.txOwner == this;
                    if (wasTx) { srv.txOwner = null; srv.txFromTci = false; }
                }
                if (!removed) return;
                Log.Write("Serveur TCI : client " + who + " déconnecté");
                // Client parti en émission : retour en réception.
                if (wasTx) { srv.StopTxAudio(); srv.Raise(srv.PttRequested, false); }
                // Pas depuis le fil de la capture (fermeture pendant un envoi de son) : il attendrait sa propre fin.
                if (Audio) { Audio = false; ThreadPool.QueueUserWorkItem(delegate { srv.UpdateRxCapture(); }); }
                srv.RaiseClients();
            }
        }

        void RaiseClients() { Action<int> h = ClientsChanged; if (h != null) h(ClientCount); }

        // File de son mono (fil réseau → fil de la carte son).
        class FloatQueue
        {
            readonly float[] buf;
            int head, count;
            public FloatQueue(int cap) { buf = new float[cap]; }
            public void Clear() { lock (buf) { head = count = 0; } }
            public void Write(float[] x, int n)
            {
                lock (buf)
                {
                    for (int i = 0; i < n; i++)
                    {
                        if (count == buf.Length) { head = (head + 1) % buf.Length; count--; }
                        buf[(head + count) % buf.Length] = x[i];
                        count++;
                    }
                }
            }
            public int Read(float[] dst)
            {
                lock (buf)
                {
                    int n = Math.Min(count, dst.Length);
                    for (int i = 0; i < n; i++) dst[i] = buf[(head + i) % buf.Length];
                    head = (head + n) % buf.Length;
                    count -= n;
                    return n;
                }
            }
        }
    }
}
