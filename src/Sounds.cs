using System;
using System.IO;
using System.Media;

// Sons synthétisés : aucun fichier audio à fournir.
static class Sounds
{
    const int Rate = 22050;
    static SoundPlayer player;

    public static void Play(string name, double volume)
    {
        double len = name == "purr" ? 2.2 : name == "swat" ? 0.12 : name == "dizzy" ? 0.9 : 0.55;
        int n = (int)(len * Rate);
        var ms = new MemoryStream();
        var w = new BinaryWriter(ms);
        w.Write(0x46464952); w.Write(36 + n * 2); w.Write(0x45564157); w.Write(0x20746D66); w.Write(16);
        w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write(0x61746164); w.Write(n * 2);
        var rnd = new Random();
        double ph = 0, low = 0;
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / n, sec = (double)i / Rate, env = Math.Sin(Math.PI * t), v;
            double noise = rnd.NextDouble() * 2 - 1;
            if (name == "swat") { low += (noise - low) * 0.35; v = low * env * (1 - t); }
            else if (name == "purr") { low += (noise - low) * 0.06; v = low * 2.2 * env * (0.55 + 0.45 * Math.Sin(sec * 2 * Math.PI * 25)); }
            else
            {
                double f = name == "dizzy" ? 520 - 260 * t + 45 * Math.Sin(sec * 45) : 480 + 330 * Math.Sin(Math.PI * Math.Pow(t, 0.7)) - 120 * t;
                ph += 2 * Math.PI * f / Rate;
                v = (Math.Sin(ph) + 0.5 * env * Math.Sin(2 * ph) + 0.3 * env * Math.Sin(3 * ph)) * 0.45 * Math.Pow(env, 0.6);
            }
            w.Write((short)(Math.Max(-1, Math.Min(1, v * volume)) * 32000));
        }
        ms.Position = 0;
        try { player = new SoundPlayer(ms); player.Play(); }
        catch (InvalidOperationException) { } // pas de sortie audio
    }
}
