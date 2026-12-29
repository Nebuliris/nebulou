using System;
using System.IO;
using System.Media;
using System.Reflection;

// Vrais sons d'animaux intégrés à l'application (dossier sons/), et sons synthétisés pour le reste.
// Mêmes règles et mêmes recettes que site/js/sons.js.
static class Sounds
{
    const int Rate = 22050;
    static SoundPlayer lecteur;

    // quoi : patte, ronron, etourdi, reveil ou cri
    public static void Jouer(string quoi, Animal a, double volume)
    {
        bool voix = quoi == "cri" || quoi == "reveil"; if (quoi == "reveil") volume *= 0.6;
        string vrai = voix ? a.CriSon : quoi;
        byte[] son = vrai != "" && Existe(vrai) ? Enregistrement(vrai, volume) : Synthese(voix ? a.CriType : quoi, a.CriHauteur, volume);
        try { lecteur = new SoundPlayer(new MemoryStream(son)); lecteur.Play(); }
        catch (InvalidOperationException) { } // pas de sortie audio
    }

    public static bool Existe(string nom) { return Assembly.GetExecutingAssembly().GetManifestResourceInfo(nom + ".wav") != null; }

    // Fichiers WAV en 16 bits : l'en-tête fait 44 octets, les échantillons suivent
    public static byte[] Enregistrement(string nom, double volume)
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(nom + ".wav"))
        {
            var o = new byte[s.Length]; int lu = 0; while (lu < o.Length) lu += s.Read(o, lu, o.Length - lu);
            for (int i = 44; i + 1 < o.Length; i += 2) { short v = (short)(BitConverter.ToInt16(o, i) * volume); o[i] = (byte)v; o[i + 1] = (byte)(v >> 8); }
            return o;
        }
    }

    public static byte[] Synthese(string type, double h, double volume)
    {
        double duree = type == "ronron" ? 2.2 : type == "patte" ? 0.12 : type == "etourdi" ? 0.9 : type == "ouaf" ? 0.2 : type == "couic" ? 0.22 : type == "tic" ? 0.3 : type == "grr" ? 0.7 : 0.55;
        int n = (int)(duree * Rate);
        var ms = new MemoryStream(44 + n * 2); var w = new BinaryWriter(ms);
        w.Write(0x46464952); w.Write(36 + n * 2); w.Write(0x45564157); w.Write(0x20746D66); w.Write(16);
        w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write(0x61746164); w.Write(n * 2);
        var alea = new Random(); double ph = 0, bas = 0;
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / n, s = (double)i / Rate, env = Math.Sin(Math.PI * t), bruit = alea.NextDouble() * 2 - 1, f, v;
            switch (type)
            {
                case "patte": bas += (bruit - bas) * 0.35; v = bas * env * (1 - t); break;
                case "ronron": bas += (bruit - bas) * 0.06; v = bas * 2.2 * env * (0.55 + 0.45 * Math.Sin(s * 2 * Math.PI * 25)); break;
                case "etourdi": f = 520 - 260 * t + 45 * Math.Sin(s * 45); ph += 2 * Math.PI * f / Rate; v = Math.Sin(ph) * 0.45 * Math.Pow(env, 0.6); break;
                case "ouaf": f = h * (330 - 190 * t); ph += 2 * Math.PI * f / Rate; bas += (bruit - bas) * 0.3; v = (Math.Sin(ph) + 0.6 * Math.Sin(2 * ph) + 0.4 * Math.Sin(3 * ph) + bas) * 0.42 * Math.Pow(1 - t, 1.4) * Math.Min(1, t * 25); break;
                case "couic": f = h * (1500 + 700 * Math.Sin(Math.PI * t)); ph += 2 * Math.PI * f / Rate; v = Math.Sin(ph) * 0.3 * env; break;
                case "grr": f = h * (105 - 25 * t); ph += 2 * Math.PI * f / Rate; bas += (bruit - bas) * 0.12; v = (Math.Sin(ph) + 0.7 * Math.Sin(2 * ph) + 0.5 * Math.Sin(3 * ph) + bas * 2) * 0.32 * Math.Pow(env, 0.5) * (0.6 + 0.4 * Math.Sin(s * 2 * Math.PI * 28)); break;
                case "tic": f = s % 0.1; v = f < 0.012 ? Math.Sin(f * 2 * Math.PI * 1900 * h) * (1 - f / 0.012) * 0.6 : 0; break;
                default: f = h * (480 + 330 * Math.Sin(Math.PI * Math.Pow(t, 0.7)) - 120 * t); ph += 2 * Math.PI * f / Rate; v = (Math.Sin(ph) + 0.5 * env * Math.Sin(2 * ph) + 0.3 * env * Math.Sin(3 * ph)) * 0.45 * Math.Pow(env, 0.6); break;
            }
            w.Write((short)(Math.Max(-1, Math.Min(1, v * volume)) * 32000));
        }
        return ms.ToArray();
    }
}
