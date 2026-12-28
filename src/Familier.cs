using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using Forms = System.Windows.Forms;

// La fenêtre transparente qui porte l'animal sur le bureau. Elle vit sur son propre thread :
// les clics la traversent, elle n'est jamais active et n'apparaît pas dans Alt + Tab.
class Familier : Forms.NativeWindow
{
    const double L = 300, H = 254, GX = 150, GY = 198; // cadre et point au sol, en unités
    volatile Settings reglages; volatile Animal animal; volatile bool pause, fini, changement = true;
    readonly Thread fil; readonly ManualResetEvent pret = new ManualResetEvent(false);
    public volatile bool CacheAuxCaptures; public event Action PauseChangee;
    public long Images; public static Func<double, Native.POINT> Simulation; // pour les mesures : souris simulée

    public Familier(Settings s, Animal a)
    {
        reglages = s.Copie(); animal = a;
        fil = new Thread(Boucle) { IsBackground = true, Name = "Animal", Priority = ThreadPriority.AboveNormal };
        fil.Start(); pret.WaitOne();
    }
    public bool Pause
    {
        get { return pause; }
        set
        {
            if (pause == value) return;
            pause = value;
            if (value) Native.RendrePointeurs(); else Native.PoserRepere(reglages);
            if (PauseChangee != null) PauseChangee();
        }
    }
    public void Appliquer(Settings s, Animal a, bool repere)
    {
        reglages = s.Copie(); animal = a; changement = true;
        if (repere && !pause) Native.PoserRepere(reglages);
    }
    public void Arreter() { fini = true; fil.Join(1000); }

    void Boucle()
    {
        // Couche transparente, traversée par les clics, hors barre des tâches, jamais activée, toujours au premier plan
        CreateHandle(new Forms.CreateParams { Caption = "Chat Curseur (animal)", Style = unchecked((int)0x80000000), ExStyle = 0x80000 | 0x20 | 0x80 | 0x08000000 | 0x8, X = -5000, Y = -5000, Width = 1, Height = 1 });
        Native.EcouterSouris(); Native.PoserRepere(reglages); pret.Set();

        var rig = new Rig(); var options = new OptionsRig(); var peintre = new Peintre(); Native.Toile toile = null;
        var jeu = new Comportement(animal); var montre = Stopwatch.StartNew();
        jeu.Son = delegate(string quoi) { var r = reglages; if (r.Son) Sounds.Jouer(quoi, animal, r.Volume); };
        double avant = 0, dessus = -1, attenteDepuis = -1, voixDepuis = -1, volumeLu = -1; bool visible = false, toucheVolume = false; int ax = 0, ay = 0;
        while (!fini)
        {
            Native.MSG m;
            while (Native.PeekMessage(out m, IntPtr.Zero, 0, 0, 1)) Native.DispatchMessage(ref m);
            if (pause)
            {
                if (visible) { Native.ShowWindow(Handle, 0); visible = false; }
                Thread.Sleep(40); avant = montre.Elapsed.TotalSeconds; ViderSouris(); continue;
            }
            Native.POINT p;
            if (Simulation != null) p = Simulation(montre.Elapsed.TotalSeconds);
            else if (!Native.GetCursorPos(out p)) { Thread.Sleep(100); continue; } // écran verrouillé
            double t = montre.Elapsed.TotalSeconds, dt = t - avant; string id = jeu.Acteur.Id;

            bool volume = Native.GetAsyncKeyState(0xAF) != 0 | Native.GetAsyncKeyState(0xAE) != 0 | Native.GetAsyncKeyState(0xAD) != 0;
            bool miaule = volume && (!toucheVolume || t - voixDepuis > 0.45);
            bool bouge = p.X != ax || p.Y != ay || Native.ActiviteEnAttente || miaule || changement;
            // Au repos, l'image change lentement : on dessine moins souvent, mais on réagit aussitôt
            double cadence = jeu.Acteur.Dessus != null ? 0.013 : id == "dort" ? 0.066 : id == "couche" || (id == "assis" && jeu.Repos > 0.6) ? 0.032 : 0.013;
            if (dt < (bouge ? 0.013 : cadence))
            {
                if (cadence > 0.02 && !bouge) Thread.Sleep(10); else Attendre();
                continue;
            }
            avant = t; ax = p.X; ay = p.Y; toucheVolume = volume; changement = false;
            var r2 = reglages; if (jeu.Acteur.Animal != animal) jeu.Acteur.Animal = animal;

            Native.RECT e; double echelle; Native.Ecran(p, out e, out echelle);
            double s = r2.Taille * echelle;
            if (Native.WindowsCharge()) { if (attenteDepuis < 0) attenteDepuis = t; } else attenteDepuis = -1;
            if (miaule) { voixDepuis = t; volumeLu = -1; }
            if (jeu.Acteur.DessusId == "miaule" && t - volumeLu > 0.1 || miaule) { options.Volume = Native.VolumeWindows(); volumeLu = t; }

            int bouton = Native.GetSystemMetrics(23) != 0 ? 2 : 1; // boutons inversés pour gauchers
            jeu.Pas(Math.Min(0.05, dt), new Entree
            {
                X = p.X, Y = p.Y, Molette = Native.PrendreMolette(), ClicG = Native.PrendreGauche(), ClicD = Native.PrendreDroite(), ClicM = Native.PrendreMilieu(),
                Bas = Native.GetAsyncKeyState(bouton) < 0, Attente = attenteDepuis >= 0 && t - attenteDepuis > 0.12, Volume = miaule,
                Gauche = e.L, Haut = e.T, Droite = e.R, BasEcran = e.B
            }, s, r2);

            options.Temps = jeu.Acteur.Temps; options.Visee = true; options.ViseeX = jeu.ViseeX; options.ViseeY = jeu.ViseeY; options.RegardLacet = jeu.Regard;
            options.Relief = r2.Relief; options.Pelage = Settings.Couleur(r2.PelageColor); options.Yeux = Settings.Couleur(r2.YeuxColor);
            rig.Construire(jeu.Acteur.Animal, jeu.Acteur.Pose, jeu.Acteur.Cap, options);

            int l = (int)Math.Ceiling(L * s) + 2, h = (int)Math.Ceiling(H * s) + 2;
            if (toile == null || toile.L != l || toile.H != h) { if (toile != null) toile.Dispose(); toile = new Native.Toile(l, h); }
            double ox = jeu.X - GX * s, oy = jeu.Y - GY * s; int x = (int)Math.Floor(ox), y = (int)Math.Floor(oy);
            var g = toile.G; g.ResetTransform(); g.Clear(Color.Transparent);
            g.TranslateTransform((float)(GX * s + ox - x), (float)(GY * s + oy - y)); g.ScaleTransform((float)s, (float)s); // la fraction de pixel évite les à-coups
            peintre.Peindre(g, rig, Settings.Couleur(r2.ContourColor), r2.Contour, r2.Relief);
            toile.Montrer(Handle, x, y); Images++;

            if (!visible)
            {
                Native.ShowWindow(Handle, 8); visible = true;
            }
            if (t - dessus > 1 || dessus < 0)
            {
                dessus = t; Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); // repasse au premier plan
                CacheAuxCaptures = Native.SetWindowDisplayAffinity(Handle, r2.DansCaptures ? 0u : 0x11u) && !r2.DansCaptures;
            }
            if (cadence < 0.02) Attendre();
        }
        if (toile != null) toile.Dispose();
        peintre.Dispose(); DestroyHandle();
    }
    static void ViderSouris() { Native.PrendreMolette(); Native.PrendreGauche(); Native.PrendreDroite(); Native.PrendreMilieu(); }
    // Attend la prochaine image de l'écran ; si Windows n'en affiche pas, une courte pause suffit
    static void Attendre()
    {
        long a = Stopwatch.GetTimestamp();
        if (Native.DwmFlush() != 0 || (Stopwatch.GetTimestamp() - a) * 1000 / Stopwatch.Frequency < 1) Thread.Sleep(1);
    }
}
