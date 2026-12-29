using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;

// Contrôles intégrés : Nebulou.exe --test resultat.txt, --parite formes.txt ou --planche poses.png
static class Tests
{
    static StringBuilder log; static int echecs;
    static void Verifier(string nom, bool ok) { log.AppendLine((ok ? "OK     " : "ECHEC  ") + nom); if (!ok) echecs++; }
    static string Refus(string json) { try { Animal.Analyser(json); return null; } catch (FichierInvalide e) { return e.Message; } }

    // Milieu de la forme visible, en pixels (0,5 = centre du premier pixel)
    static double[] Centre(Bitmap b)
    {
        double l = 1e9, t = 1e9, r = -1, d = -1;
        for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++) if (b.GetPixel(x, y).A > 60) { l = Math.Min(l, x); r = Math.Max(r, x + 1); t = Math.Min(t, y); d = Math.Max(d, y + 1); }
        return new[] { (l + r) / 2, (t + d) / 2 };
    }

    public static int Lancer(string chemin)
    {
        log = new StringBuilder(); echecs = 0; Settings.Dossier = Path.Combine(Path.GetTempPath(), "NebulouTest" + Guid.NewGuid().ToString("N"));
        Menagerie.Charger(); Verifier("16 animaux intégrés", Menagerie.Tous.Count == 16); Verifier("16 animations", Bib.Liste.Count == 16);

        // Repère : le pixel de clic est au centre du dessin, aux trois échelles d'affichage
        foreach (int c in new[] { 32, 40, 48 }) foreach (int genre in new[] { 0, 1 })
        {
            bool ok = true;
            for (double t = 0.4; t <= 2; t += 0.1) { int n = Native.CoteRepere(c, t); using (var b = Native.DessinerRepere(n, genre, "#F2674A", "#FFFFFF")) { var m = Centre(b); ok &= n % 2 == 1 && Math.Abs(m[0] - n / 2 - 0.5) <= 0.5 && Math.Abs(m[1] - n / 2 - 0.5) <= 0.5; } }
            Verifier("clic au centre du repère, échelle " + c * 100 / 32 + " %, " + (genre == 0 ? "patte" : "point"), ok);
        }
        IntPtr cur = Native.CreerCurseur(new Settings()); Native.ICONINFO i; Native.GetIconInfo(cur, out i); int cote = Native.CoteRepere(Native.GetSystemMetrics(13), 0.8);
        Verifier("point actif du vrai curseur Windows", i.xHot == cote / 2 && i.yHot == cote / 2 && !i.fIcon); Native.DeleteObject(i.mask); Native.DeleteObject(i.color); Native.DestroyIcon(cur);

        // Fichiers abîmés : un message, jamais un plantage
        string bon = Bib.Ressource("renard.animal"); Verifier("fichier correct accepté", Refus(bon) == null);
        Verifier("vide", Refus("") != null); Verifier("tronqué", Refus(bon.Substring(0, bon.Length / 2)) != null); Verifier("autre JSON", Refus("{\"a\":1}") != null); Verifier("liste", Refus("[1,2]") != null);
        Verifier("couleur fausse", (Refus(bon.Replace("#E2642B", "rouge")) ?? "").Contains("couleurs.pelage")); Verifier("nombre géant", (Refus(bon.Replace("\"longueur\": 35.3", "\"longueur\": 1e300")) ?? "").Contains("corps.longueur"));
        Verifier("texte à la place d'un nombre", Refus(bon.Replace("\"longueur\": 35.3", "\"longueur\": \"42\"")) != null); Verifier("id dangereux", Refus(bon.Replace("\"id\": \"renard\"", "\"id\": \"../../x\"")) != null);
        Verifier("anciens champs de son ignorés", Refus(bon.Replace("\"cri\": {", "\"cri\": {\"type\": \"ouaf\", \"hauteur\": 1.2, \"son\": \"renard\", ")) == null);
        Verifier("version future", (Refus(bon.Replace("\"version\": 1", "\"version\": 2")) ?? "").Contains("récente"));
        var alea = new Random(7); int autres = 0;
        for (int k = 0; k < 4000; k++)
        {
            var c = bon.ToCharArray(); for (int j = alea.Next(1, 6); j > 0; j--) c[alea.Next(c.Length)] = (char)alea.Next(32, 126);
            try { var a = Animal.Analyser(new string(c)); new Rig().Construire(a, new Acteur(a).Pose, 45, new OptionsRig()); } catch (FichierInvalide) { } catch (Exception e) { if (autres++ == 0) log.AppendLine(e.ToString()); }
        }
        Verifier("4 000 fichiers abîmés au hasard", autres == 0);

        // Ajout, rechargement et retrait d'un animal
        string f = Path.Combine(Path.GetTempPath(), "essai.animal"); File.WriteAllText(f, bon.Replace("\"id\": \"renard\"", "\"id\": \"mon-renard\""));
        var ajout = Menagerie.Ajouter(f); Menagerie.Charger(); Verifier("animal ajouté puis retrouvé au redémarrage", Menagerie.Trouver("mon-renard").Ajoute && Menagerie.Tous.Count == 17);
        Menagerie.Retirer(Menagerie.Trouver("mon-renard")); Menagerie.Charger(); Verifier("animal retiré", Menagerie.Tous.Count == 16); File.Delete(f);
        string msg = null; File.WriteAllBytes(f, new byte[] { 0x50, 0x4B, 3, 4, 0xFF, 0xFE, 0, 0 }); try { Menagerie.Ajouter(f); } catch (FichierInvalide e) { msg = e.Message; } Verifier("fichier binaire refusé", msg != null); File.Delete(f);

        // Réglages repris de l'ancien nom, sans jamais écraser les nouveaux
        string v1 = Settings.Dossier + "-ancien", v2 = Settings.Dossier + "-nouveau"; Directory.CreateDirectory(Path.Combine(v1, "animaux")); File.WriteAllText(Path.Combine(v1, "reglages.txt"), "Animal=ours");
        Settings.Reprendre(v1, v2); Verifier("réglages repris de Chat Curseur", File.ReadAllText(Path.Combine(v2, "reglages.txt")) == "Animal=ours" && Directory.Exists(Path.Combine(v2, "animaux")) && !Directory.Exists(v1));
        Directory.CreateDirectory(v1); File.WriteAllText(Path.Combine(v1, "reglages.txt"), "Animal=panda"); Settings.Reprendre(v1, v2); Verifier("réglages récents gardés", File.ReadAllText(Path.Combine(v2, "reglages.txt")) == "Animal=ours");
        Directory.Delete(v1, true); Directory.Delete(v2, true);
        Verifier("fichier d'animal à l'ancien format accepté", Refus(bon.Replace("nebulou/animal", "chat-curseur/animal")) == null);

        // Réglages
        var s = new Settings { Taille = 1.35, Animal = "ours", Boule = false }; s.Enregistrer(); var s2 = Settings.Charger(); Verifier("réglages relus", s2.Taille == 1.35 && s2.Animal == "ours" && !s2.Boule);
        File.WriteAllText(Path.Combine(Settings.Dossier, "reglages.txt"), "Taille=abc\r\nContourColor=xx\r\nContour=99\r\nn'importe quoi"); s2 = Settings.Charger(); Verifier("réglages abîmés ignorés", s2.Taille == 0.8 && s2.ContourColor == "#FFFFFF" && s2.Contour == 6);

        // Deux écrans d'échelles différentes : l'animal rejoint toujours la souris
        var jeu = new Comportement(Menagerie.Tous[0]); s = new Settings(); var g = new Entree { X = 900, Y = 500, Droite = 1920, BasEcran = 1080 }; for (int k = 0; k < 200; k++) jeu.Pas(1 / 60.0, g, 0.8, s);
        g = new Entree { X = -2000, Y = -300, Gauche = -2560, Haut = -400, Droite = 0, BasEcran = 1040 }; for (int k = 0; k < 200; k++) jeu.Pas(1 / 60.0, g, 1.2, s);
        Verifier("passe d'un écran à l'autre", Math.Abs(jeu.X - g.X) < 80 && jeu.Y > -400 && jeu.Y < 1040);

        try { Directory.Delete(Settings.Dossier, true); } catch (IOException) { }
        File.WriteAllText(chemin, log.ToString(), Encoding.UTF8);
        return echecs;
    }

    /* ---------- Parité avec le moteur du site ---------- */
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static void Ecrire(TextWriter w, Rig r)
    {
        double a = 0, b = 0; int c = 0, n = 0;
        foreach (var l in new[] { r.Formes, r.Effets }) foreach (var f in l)
        {
            n++; c = (c * 31 + f.C + (int)f.G) % 1000003; double k = n;
            if (f.Pts != null) { foreach (var p in f.Pts) a += p * k; b += f.Largeur * k; } else { a += (f.X1 + f.Y1 * 2 + f.R1 * 3) * k; b += (f.X2 + f.Y2 * 2 + f.R2 * 3 + f.Angle) * k; }
            b += f.Alpha * k;
        }
        w.WriteLine(string.Format(Inv, "{0} {1} {2:F4} {3:F4}", n, c, a, b));
    }
    public static void Parite(string chemin)
    {
        Menagerie.Charger(); var rig = new Rig();
        using (var w = new StreamWriter(chemin))
        {
            foreach (var A in Menagerie.Tous) foreach (var an in Bib.Liste) for (int d = 0; d < 8; d++)
            {
                var a = new Acteur(A); a.Cap = a.CapCible = d * 45 + 3; if (an.Base != null) a.Reagir(an.Id); else a.Jouer(an.Id);
                for (int k = 0; k < 24; k++) { a.Avancer(an.Duree / 20); if (k % 4 == 3) { rig.Construire(A, a.Pose, a.Cap, new OptionsRig { Temps = a.Temps }); Ecrire(w, rig); } }
            }
            // Un scénario de souris complet
            var jeu = new Comportement(Menagerie.Tous[0]); var s = new Settings();
            for (int k = 0; k < 4200; k++)
            {
                double t = k / 60.0; var e = new Entree { X = 960, Y = 540, Droite = 1920, BasEcran = 1080 };
                if (t < 12) { e.X = 960 + 700 * Math.Sin(t * 1.1); e.Y = 540 + 400 * Math.Cos(t * 1.7); }
                else if (t < 14) e.X = 960 + 130 * (k / 5 % 2);
                else if (t > 20 && t < 23) e.X = 960 + 60 * Math.Abs((t * 2) % 2 - 1);
                else if (t > 27 && t < 29) { e.Bas = true; e.X = 960 + (t - 27) * 200; }
                else if (t > 31 && t < 32) e.Molette = k % 6 == 0 ? -1 : 0;
                e.ClicG = k == 2050; e.ClicD = k == 2100; e.ClicM = k == 2150; e.Volume = k == 2220; e.Attente = t > 40 && t < 43;
                jeu.Pas(1 / 60.0, e, 1.25, s);
                if (k % 10 == 0) { rig.Construire(jeu.Acteur.Animal, jeu.Acteur.Pose, jeu.Acteur.Cap, new OptionsRig { Temps = jeu.Acteur.Temps, Visee = true, ViseeX = jeu.ViseeX, ViseeY = jeu.ViseeY, RegardLacet = jeu.Regard }); w.Write(jeu.Acteur.Id + string.Format(Inv, " {0:F3} {1:F3} ", jeu.X, jeu.Y)); Ecrire(w, rig); }
            }
        }
    }

    // Tous les animaux dans toutes les animations
    public static void Planche(string chemin)
    {
        Menagerie.Charger(); const int cw = 170, ch = 165; var rig = new Rig(); double[] t = { .3, .1, .25, .45, .45, .45, .3, .3, .1, .6, .3, .3, .3, .5, .35, .45 };
        using (var b = new Bitmap(cw * 16, ch * 16, PixelFormat.Format32bppPArgb)) using (var g = Graphics.FromImage(b)) using (var p = new Peintre())
        {
            g.Clear(Color.FromArgb(120, 160, 170));
            for (int r = 0; r < 16; r++) for (int c = 0; c < 16; c++)
            {
                var a = Menagerie.Tous[r]; var pose = new double[Canal.N]; Bib.Echantillonner(Bib.Liste[c], t[c], a, pose, false); rig.Construire(a, pose, 45, new OptionsRig { Temps = 0.8 });
                g.ResetTransform(); g.TranslateTransform(cw * c + cw / 2, ch * r + ch * 0.86f); p.Peindre(g, rig, 0xFFFFFF, 0, true);
            }
            b.Save(chemin, ImageFormat.Png);
        }
    }
    // Part d'un cœur de processeur utilisée par l'animal, avec une souris simulée (la vraie ne bouge pas)
    public static void Mesurer(string chemin)
    {
        Menagerie.Charger(); bool bouge = true; var b = new StringBuilder(); var moi = System.Diagnostics.Process.GetCurrentProcess();
        Familier.Simulation = delegate(double t) { return bouge ? new Native.POINT { X = 900 + (int)(500 * Math.Sin(t * 1.3)), Y = 500 + (int)(250 * Math.Cos(t * 1.9)) } : new Native.POINT { X = 900, Y = 500 }; };
        var f = new Familier(new Settings { Animal = "tigre" }, Menagerie.Trouver("tigre"));
        Action<string, int> phase = delegate(string nom, int ms)
        {
            moi.Refresh(); var c = moi.TotalProcessorTime; long i = f.Images; var h = System.Diagnostics.Stopwatch.StartNew(); System.Threading.Thread.Sleep(ms); moi.Refresh();
            b.AppendLine(string.Format(Inv, "{0} : {1:F1} % d'un coeur, {2:F0} images/s", nom, (moi.TotalProcessorTime - c).TotalMilliseconds / h.Elapsed.TotalMilliseconds * 100, (f.Images - i) / h.Elapsed.TotalSeconds));
        };
        System.Threading.Thread.Sleep(2000); phase("en mouvement", 8000); bouge = false; System.Threading.Thread.Sleep(1500); phase("assis", 2500); System.Threading.Thread.Sleep(5500); phase("endormi", 5000);
        b.AppendLine("absent des captures : " + f.CacheAuxCaptures);
        f.Arreter(); Native.RendrePointeurs(); File.WriteAllText(chemin, b.ToString(), Encoding.UTF8);
    }

    // Icône de l'application
    public static void Icone(string chemin)
    {
        Menagerie.Charger(); int[] tailles = { 16, 24, 32, 48, 64, 256 }; var pngs = new byte[tailles.Length][]; var rig = new Rig(); var a = Menagerie.Tous[0];
        var pose = new double[Canal.N]; Bib.Echantillonner(Bib.Trouver("assis"), 0, a, pose, false); rig.Construire(a, pose, 90, new OptionsRig { Temps = 1 });
        for (int i = 0; i < tailles.Length; i++) using (var b = new Bitmap(tailles[i], tailles[i], PixelFormat.Format32bppPArgb)) using (var g = Graphics.FromImage(b)) using (var p = new Peintre()) using (var m = new MemoryStream())
        {
            float n = tailles[i], e = n / 80f; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
            using (var f = new SolidBrush(Color.FromArgb(0xF2, 0x67, 0x4A))) using (var c = new System.Drawing.Drawing2D.GraphicsPath()) { c.AddEllipse(0, 0, n, n); g.FillPath(f, c); g.SetClip(c); }
            g.TranslateTransform(n / 2, n * 1.17f); g.ScaleTransform(e, e); rig.Ombre = null; p.Peindre(g, rig, 0xFFFFFF, 0, true); b.Save(m, ImageFormat.Png); pngs[i] = m.ToArray();
        }
        using (var w = new BinaryWriter(File.Create(chemin)))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)tailles.Length); int pos = 6 + 16 * tailles.Length;
            for (int i = 0; i < tailles.Length; i++) { w.Write((byte)(tailles[i] & 255)); w.Write((byte)(tailles[i] & 255)); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(pngs[i].Length); w.Write(pos); pos += pngs[i].Length; }
            foreach (var x in pngs) w.Write(x);
        }
    }
}
