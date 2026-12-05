using System;

namespace SDRLink
{
    // Son du poste par TCI (1.68) : « Port TCI de l'émetteur-récepteur » choisi comme carte son du poste (clic droit sur
    // Mute TX > Carte son du poste…, ou clic droit sur REC). Le son de réception arrive alors du serveur TCI (AUDIO_START,
    // comme pour ExpertSDR) au lieu d'une entrée de Windows, pour l'écoute du poste sur le PC, REC, la diversité et les
    // décodeurs. Chacun ouvre sa propre liaison TCI, comme le ferait un logiciel numérique.
    public static class RigTci
    {
        public const string Id = "tci:";   // valeur de RecCardId pour ce choix
        // Hôte et port du serveur TCI, donnés par MainForm (interface TCI : ses réglages ; sinon le port TCI de l'émetteur, en local).
        public static Func<string> Host = () => "127.0.0.1";
        public static Func<int> Port = () => 40001;
        public static bool Is(string id) { return id == Id; }
        // Nom donné dans les messages (« l'émetteur-récepteur n'envoie pas de son par TCI »).
        public static string Name { get { return Lang.T("l'émetteur-récepteur", "the transceiver"); } }
    }

    // File du son TCI (mono flottant) lue au rythme de l'écoute du poste et de REC, qui tournent sur leur propre fil.
    public class TciAudioQueue
    {
        readonly AudioTap tap;
        readonly object gate = new object();
        readonly float[] buf = new float[48000 * 2];   // 2 s au plus à 48 kHz
        int head, count;
        public volatile int Rate = 48000;
        public readonly string Name;

        public TciAudioQueue(string name)
        {
            Name = name;
            tap = new AudioTap(RigTci.Port(), RigTci.Host(), name, Feed);
        }

        public event Action<string> Problem { add { tap.Problem += value; } remove { tap.Problem -= value; } }

        void Feed(int rate, float[] x, int n)
        {
            lock (gate)
            {
                Rate = rate;
                int cap = buf.Length;
                for (int i = 0; i < n; i++)
                {
                    if (count == cap) { head = (head + 1) % cap; count--; }
                    buf[(head + count) % cap] = x[i];
                    count++;
                }
            }
        }

        // Tout le son en attente (au plus dst.Length échantillons) ; 0 s'il n'y a rien.
        public int Read(float[] dst)
        {
            lock (gate)
            {
                int n = Math.Min(count, dst.Length);
                for (int i = 0; i < n; i++) dst[i] = buf[(head + i) % buf.Length];
                head = (head + n) % buf.Length;
                count -= n;
                return n;
            }
        }

        public void Stop() { tap.Stop(); }
    }
}
