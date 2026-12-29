using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using GdiBitmap = System.Drawing.Bitmap;

// Un animal dessiné dans l'interface, fixe ou animé.
class Apercu : Image
{
    public readonly Acteur Acteur; readonly Rig rig = new Rig(); readonly OptionsRig o = new OptionsRig();
    static readonly Peintre peintre = new Peintre();
    readonly int px; readonly double echelle, solX, solY; readonly GdiBitmap image; readonly System.Drawing.Graphics g; readonly WriteableBitmap surface;
    public string Boucle; double fin;                 // réaction rejouée en boucle
    public Point? Souris;

    // cote : taille affichée ; unites : largeur du cadre en unités d'animal ; sol : position du sol dans le cadre (0 à 1)
    public Apercu(Animal a, double cote, double unites, double sol, double dpi)
    {
        px = (int)Math.Round(cote * dpi); echelle = px / unites; solX = px / 2.0; solY = px * sol;
        Width = Height = cote; Stretch = Stretch.Fill; SnapsToDevicePixels = true;
        image = new GdiBitmap(px, px, System.Drawing.Imaging.PixelFormat.Format32bppPArgb); g = System.Drawing.Graphics.FromImage(image);
        surface = new WriteableBitmap(px, px, 96 * dpi, 96 * dpi, PixelFormats.Pbgra32, null); Source = surface;
        Acteur = new Acteur(a);
    }
    public void Jouer(string id)
    {
        var a = Bib.Trouver(id);
        if (a.Base != null) { Acteur.Jouer(a.Base.Id); Acteur.Reagir(id); } else { if (Acteur.Dessus != null) Acteur.Cesser(); Acteur.Jouer(id, true); }
        fin = Acteur.Temps + (a.Boucle ? id == "dort" ? 4 : 2.6 : a.Duree);
    }
    // Place directement l'animal au moment t d'une animation, sans fondu
    public void Figer(string id, double t)
    {
        var a = Bib.Trouver(id); if (a.Base != null) Acteur.Reagir(id); else Acteur.Jouer(id, true);
        Acteur.SansFondu(); Acteur.Avancer(0.2);
        Bib.Echantillonner(a, t, Acteur.Animal, Acteur.Pose, false);
    }
    public void Avancer(double dt)
    {
        if (Acteur.Temps >= fin && fin > 0)
        {
            fin = 0; if (Acteur.Dessus != null) Acteur.Cesser(); Acteur.Jouer("assis");
        }
        else if (Boucle != null && fin == 0 && Acteur.Temps > pause) { Jouer(Boucle); pause = fin + 0.5; }
        Acteur.Avancer(dt);
    }
    double pause;
    public void Dessiner(Settings s, bool personnalise)
    {
        o.Temps = Acteur.Temps; o.Relief = s.Relief; o.Pelage = personnalise ? Settings.Couleur(s.PelageColor) : -1; o.Yeux = personnalise ? Settings.Couleur(s.YeuxColor) : -1;
        o.Visee = Souris != null; if (Souris != null) { o.ViseeX = Souris.Value.X; o.ViseeY = Souris.Value.Y; }
        double vise = o.Visee ? Acteur.Ecart(Math.Atan2(o.ViseeY + 60, o.ViseeX) * 180 / Math.PI, Acteur.Cap) : 0, but = o.Visee && (Acteur.Id == "assis" || Acteur.Id == "couche") ? Math.Max(-30, Math.Min(30, vise * 0.3)) : 0;
        o.RegardLacet += (but - o.RegardLacet) * 0.12;
        rig.Construire(Acteur.Animal, Acteur.Pose, Acteur.Cap, o);
        g.ResetTransform(); g.Clear(System.Drawing.Color.Transparent);
        g.TranslateTransform((float)solX, (float)solY); g.ScaleTransform((float)echelle, (float)echelle);
        peintre.Peindre(g, rig, Settings.Couleur(s.ContourColor), s.Contour, s.Relief);
        g.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
        var d = image.LockBits(new System.Drawing.Rectangle(0, 0, px, px), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        try { surface.WritePixels(new Int32Rect(0, 0, px, px), d.Scan0, d.Stride * px, d.Stride); } finally { image.UnlockBits(d); }
    }
    public void Liberer() { g.Dispose(); image.Dispose(); }
}

class Fenetre
{
    public readonly Window W; readonly Settings s = Program.S; readonly Stopwatch montre = Stopwatch.StartNew();
    readonly Dictionary<string, object> noms = new Dictionary<string, object>();
    readonly List<Apercu> essais = new List<Apercu>(), grille = new List<Apercu>(), choix = new List<Apercu>();
    Apercu scene; string famille = "tous"; double avant; int tour; DispatcherTimer message, sauvegarde; double dpi = 1;
    static readonly string[][] SixEssais = { new[] { "patte-droite", "Clic", "0.45" }, new[] { "accroche", "Glisser", "0.2" }, new[] { "boule", "Molette", "0.1" }, new[] { "ronron", "Caresse", "0.3" }, new[] { "etourdi", "Secousse", "0.6" }, new[] { "dort", "Sieste", "0.3" } };

    T N<T>(string n) where T : class { return (T)W.FindName(n); }
    static Brush B(string c) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); b.Freeze(); return b; }
    static readonly Brush Encre = B("#2C1F4A"), Creux = B("#EBE1FA"), Carte = B("#FFF6EC");
    Animal Actuel { get { return Menagerie.Trouver(s.Animal); } }

    public Fenetre()
    {
        using (var f = Assembly.GetExecutingAssembly().GetManifestResourceStream("Fenetre.xaml")) W = (Window)XamlReader.Load(f);
        W.Width = Math.Min(W.Width, SystemParameters.WorkArea.Width - 20); W.Height = Math.Min(W.Height, SystemParameters.WorkArea.Height - 20);
        try { using (var i = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location)) W.Icon = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(i.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); }
        catch (ArgumentException) { }
        using (var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero)) dpi = Math.Max(1, g.DpiX / 96);

        W.SourceInitialized += delegate // barre de titre assortie au ciel ; Windows 10 ignore ce réglage
        {
            var h = new System.Windows.Interop.WindowInteropHelper(W).Handle; int fond = 0xEC9CA9, texte = 0x4A1F2C;
            Native.DwmSetWindowAttribute(h, 35, ref fond, 4); Native.DwmSetWindowAttribute(h, 36, ref texte, 4);
        };

        N<Button>("Ajouter").Click += delegate
        {
            using (var d = new Forms.OpenFileDialog { Title = "Ajouter un animal", Filter = "Fichier d'animal (*.animal)|*.animal|Tous les fichiers|*.*" })
                if (d.ShowDialog() == Forms.DialogResult.OK) Ajouter(new[] { d.FileName });
        };
        N<Button>("Retirer").Click += delegate { var a = Actuel; Menagerie.Retirer(a); Choisir(Menagerie.Tous[0]); Dire(a.Nom + " a été retiré."); };
        N<Button>("Toutes").Click += delegate { Page(true); };
        N<Button>("Retour").Click += delegate { Page(false); };
        var marche = N<CheckBox>("Marche"); marche.Click += delegate { Program.Animal.Pause = marche.IsChecked != true; };
        foreach (var o in new[] { "OngletPointeur", "OngletActions", "OngletGeneral" }) { string nom = o; N<RadioButton>(o).Checked += delegate { Reglages(nom); }; }
        W.DragEnter += Survol; W.DragOver += Survol;
        W.DragLeave += delegate { N<Border>("Depot").Visibility = Visibility.Collapsed; };
        W.Drop += delegate(object x, DragEventArgs e) { N<Border>("Depot").Visibility = Visibility.Collapsed; var f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f != null) Ajouter(f); };

        // Fenêtre étroite : les vignettes passent sur deux rangées
        N<Grid>("PageApercu").SizeChanged += delegate(object x, SizeChangedEventArgs e) { N<UniformGrid>("Essais").Columns = e.NewSize.Width < 500 ? 3 : 6; };
        N<UniformGrid>("Grille").SizeChanged += delegate(object x, SizeChangedEventArgs e) { N<UniformGrid>("Grille").Columns = Math.Max(2, Math.Min(5, (int)(e.NewSize.Width / 122))); };
        Familles(); Apparence(); Reglages("OngletPointeur"); Changer(); EtatChange();
        CompositionTarget.Rendering += Image;
        W.Closed += delegate { CompositionTarget.Rendering -= Image; s.Enregistrer(); foreach (var l in new[] { essais, grille, choix }) foreach (var a in l) a.Liberer(); scene.Liberer(); };
        if (Menagerie.Erreurs.Count > 0) W.Loaded += delegate { Dire("Un animal ajouté n'a pas pu être chargé. " + Menagerie.Erreurs[0]); };
    }

    /* ---------- Animation de la fenêtre ---------- */
    void Image(object o, EventArgs e)
    {
        double t = montre.Elapsed.TotalSeconds, dt = t - avant;
        if (dt < 0.015 || W.WindowState == WindowState.Minimized || !W.IsVisible) return;
        avant = t; dt = Math.Min(dt, 0.1); tour++;
        if (N<Grid>("PageApercu").Visibility == Visibility.Visible)
        {
            var p = Mouse.GetPosition(scene); double u = 210 / scene.Width;
            bool dedans = Math.Abs(p.X - scene.Width / 2) < 900 && Math.Abs(p.Y) < 900;
            scene.Souris = dedans ? new Point((p.X - scene.Width / 2) * u, (p.Y - scene.Height * 0.86) * u) : (Point?)null;
            scene.Avancer(dt); scene.Dessiner(s, true);
            foreach (var a in essais) if (((UIElement)a.Tag).IsMouseOver) { a.Boucle = ((string)((FrameworkElement)a.Tag).Tag); a.Avancer(dt); a.Dessiner(s, true); }
        }
        else for (int i = 0; i < grille.Count; i++) // les 16 vignettes se relaient : quatre par image
        {
            grille[i].Avancer(dt);
            if (i % 4 == tour % 4) grille[i].Dessiner(s, true);
        }
    }

    /* ---------- Choix de l'animal ---------- */
    void Familles()
    {
        var p = N<WrapPanel>("Familles");
        for (int i = -1; i < Animal.Familles.Length; i++)
        {
            string id = i < 0 ? "tous" : Animal.Familles[i];
            var r = new RadioButton { Content = i < 0 ? "Tous" : Animal.NomsFamilles[i], GroupName = "familles", IsChecked = i < 0, Style = (Style)W.FindResource("Choix"), FontSize = 13, Padding = new Thickness(9, 3, 9, 4) };
            r.Checked += delegate { famille = id; Animaux(); };
            p.Children.Add(r);
        }
    }
    Apercu Vignette(string id, double t, double cote)
    {
        var a = new Apercu(Actuel, cote, id == "accroche" || id == "etourdi" ? 190 : 165, id == "accroche" ? 0.92 : 0.86, dpi); a.Figer(id, t); a.Dessiner(s, true); return a;
    }
    ButtonBase Carton(Apercu a, string nom, Brush fond)
    {
        var pile = new StackPanel(); pile.Children.Add(a);
        pile.Children.Add(new TextBlock { Text = nom, FontSize = 12.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        var b = new Button { Content = pile, Style = (Style)W.FindResource("Vignette"), Background = fond, Margin = new Thickness(4), ToolTip = nom };
        AutomationProperties.SetName(b, nom); a.Tag = b; return b;
    }
    void Animaux()
    {
        var g = N<UniformGrid>("Animaux"); g.Children.Clear(); foreach (var v in choix) v.Liberer(); choix.Clear();
        foreach (var x in Menagerie.Tous)
        {
            if (famille != "tous" && x.Famille != famille) continue;
            var a = x; bool actuel = a.Id == s.Animal;
            var v = new Apercu(a, 56, 128, 0.9, dpi); v.Figer("assis", 0.1); v.Dessiner(s, actuel); choix.Add(v);
            var b = Carton(v, a.Nom, Creux); ((StackPanel)b.Content).Children.RemoveAt(1); b.Padding = new Thickness(0, 2, 0, 4); b.Margin = new Thickness(2); if (actuel) b.BorderBrush = Encre;
            b.Click += delegate { Choisir(a); };
            g.Children.Add(b);
        }
    }
    void Choisir(Animal a)
    {
        if (a.Id != s.Animal) { s.Animal = a.Id; s.PelageColor = ""; s.YeuxColor = ""; }
        Changer(); Apparence(); Appliquer(false);
    }
    // Tout redessiner pour l'animal choisi
    void Changer()
    {
        var a = Actuel;
        N<TextBlock>("Nom").Text = a.Nom; N<Button>("Retirer").Visibility = a.Ajoute ? Visibility.Visible : Visibility.Collapsed;
        var z = N<Grid>("Scene"); z.Children.Clear(); if (scene != null) scene.Liberer();
        scene = new Apercu(a, 440, 210, 0.86, dpi) { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 0) }; z.Children.Add(scene);
        var e = N<UniformGrid>("Essais"); e.Children.Clear(); foreach (var v in essais) v.Liberer(); essais.Clear();
        foreach (var x in SixEssais)
        {
            string id = x[0]; var v = Vignette(id, double.Parse(x[2], CultureInfo.InvariantCulture), 78); essais.Add(v);
            var b = Carton(v, x[1], Carte); b.Tag = id; b.Click += delegate { scene.Jouer(id); }; e.Children.Add(b);
        }
        Animaux(); if (N<DockPanel>("PageToutes").Visibility == Visibility.Visible) Grille();
    }
    void Grille()
    {
        var g = N<UniformGrid>("Grille"); g.Children.Clear(); foreach (var v in grille) v.Liberer(); grille.Clear();
        foreach (var x in Bib.Liste)
        {
            string id = x.Id; var v = new Apercu(Actuel, 104, id == "accroche" || id == "miaule" ? 195 : 175, id == "accroche" ? 0.92 : 0.86, dpi) { Boucle = id }; grille.Add(v); v.Dessiner(s, true);
            var b = Carton(v, x.Nom, Carte); ((StackPanel)b.Content).Children.Add(new TextBlock { Text = x.Geste, FontSize = 11.5, Foreground = (Brush)W.FindResource("Gris"), TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center });
            b.Click += delegate { Page(false); scene.Jouer(id); }; g.Children.Add(b);
        }
    }
    void Page(bool toutes)
    {
        N<DockPanel>("PageToutes").Visibility = toutes ? Visibility.Visible : Visibility.Collapsed; N<Grid>("PageApercu").Visibility = toutes ? Visibility.Collapsed : Visibility.Visible;
        if (toutes) Grille();
    }

    /* ---------- Dépôt d'un fichier ---------- */
    void Survol(object o, DragEventArgs e)
    {
        bool ok = e.Data.GetDataPresent(DataFormats.FileDrop);
        e.Effects = ok ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; if (ok) N<Border>("Depot").Visibility = Visibility.Visible;
    }
    public void Ajouter(string[] fichiers)
    {
        Animal dernier = null; string erreur = null;
        foreach (var f in fichiers)
            try { dernier = Menagerie.Ajouter(f); } catch (FichierInvalide x) { erreur = Path.GetFileName(f) + " : " + x.Message; }
        if (dernier != null) { famille = "tous"; ((RadioButton)N<WrapPanel>("Familles").Children[0]).IsChecked = true; Choisir(dernier); scene.Jouer("bond"); }
        Dire(erreur ?? dernier.Nom + " a rejoint vos animaux.");
    }
    public void Dire(string texte)
    {
        var b = N<Border>("Message"); N<TextBlock>("MessageTexte").Text = texte; b.Visibility = Visibility.Visible;
        if (message != null) message.Stop();
        message = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3 + texte.Length * 0.06) }; message.Tick += delegate { message.Stop(); b.Visibility = Visibility.Collapsed; }; message.Start();
    }

    /* ---------- Réglages ---------- */
    void Appliquer(bool repere)
    {
        Program.Animal.Appliquer(s, Actuel, repere);
        if (sauvegarde == null) { sauvegarde = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) }; sauvegarde.Tick += delegate { sauvegarde.Stop(); s.Enregistrer(); }; }
        sauvegarde.Stop(); sauvegarde.Start();
    }
    void Redessiner() { Appliquer(false); foreach (var a in essais) a.Dessiner(s, true); foreach (var a in choix) a.Dessiner(s, a.Acteur.Animal.Id == s.Animal); }
    public void EtatChange()
    {
        bool m = !Program.Animal.Pause; N<CheckBox>("Marche").IsChecked = m; N<TextBlock>("MarcheTexte").Text = m ? "En marche" : "À l'arrêt";
        string r = Raccourci.Nom(s.RaccourciModif, s.RaccourciTouche);
        N<TextBlock>("Etat").Text = !Program.Raccourci.Actif ? "Le raccourci " + r + " est pris par un autre logiciel." : m ? r + " pour l'arrêter" : r + " pour le relancer";
    }

    void Apparence()
    {
        var p = N<StackPanel>("Apparence"); p.Children.Clear();
        Couleurs(p, "Pelage", s.PelageColor, true, delegate(string c) { s.PelageColor = c; Redessiner(); }, "#2A2A33", "#8D97A8", "#F4EFE6", "#EE9A48", "#80522F", "#7A8FC4");
        Couleurs(p, "Yeux", s.YeuxColor, true, delegate(string c) { s.YeuxColor = c; Redessiner(); }, "#F2B632", "#8CC751", "#64B4E6", "#F08A5D", "#FFFFFF", "#17171B");
        Couleurs(p, "Contour et bord du repère", s.ContourColor, false, delegate(string c) { s.ContourColor = c; Redessiner(); Appliquer(true); }, "#FFFFFF", "#17171B", "#F2B632", "#F2A3AB", "#64B4E6", "#F2674A");
        Curseur(p, "Taille", s.Taille, 0.4, 2, delegate(double v) { return Math.Round(v * 100) + " %"; }, delegate(double v) { s.Taille = v; Appliquer(false); });
        Curseur(p, "Épaisseur du contour", s.Contour, 0, 6, delegate(double v) { return v == 0 ? "Aucun" : v.ToString("0.#"); }, delegate(double v) { s.Contour = v; Redessiner(); });
        var r = Bascule(p, "Relief", s.Relief, delegate(bool v) { s.Relief = v; Redessiner(); }); r.Margin = new Thickness(0, 16, 0, 4);
    }

    void Reglages(string onglet)
    {
        var p = N<StackPanel>("Reglages"); p.Children.Clear();
        if (onglet == "OngletPointeur")
        {
            Sous(p, "Repère de clic", 10);
            var g = new UniformGrid { Rows = 1, Margin = new Thickness(-3, 0, -3, 0) }; string[] n = { "Patte", "Point", "Normal" };
            for (int i = 0; i < 3; i++)
            {
                int id = i; var pile = new StackPanel(); FrameworkElement dessin;
                if (i < 2) dessin = new Image { Source = Repere(i), Width = 40, Height = 40 };
                else dessin = new System.Windows.Shapes.Path { Data = Geometry.Parse("M12,4 L12,30 L18,24.5 L22,33.5 L26,31.8 L22,23 L30,22.5 Z"), Fill = Brushes.White, Stroke = Encre, StrokeThickness = 1.6, Width = 40, Height = 40 };
                pile.Children.Add(dessin); pile.Children.Add(new TextBlock { Text = n[i], FontSize = 12.5, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) });
                var b = new Button { Content = pile, Style = (Style)W.FindResource("Vignette"), Margin = new Thickness(3), Padding = new Thickness(4, 10, 4, 8), BorderBrush = s.Repere == i ? Encre : Brushes.Transparent };
                AutomationProperties.SetName(b, "Repère : " + n[i]);
                b.Click += delegate { s.Repere = id; Appliquer(true); Reglages(onglet); }; g.Children.Add(b);
            }
            p.Children.Add(g);
            Note(p, "Le clic se fait exactement au centre du repère. Le curseur de texte reste celui de Windows.");
            if (s.Repere < 2)
            {
                Couleurs(p, "Couleur", s.RepereColor, false, delegate(string c) { s.RepereColor = c; Appliquer(true); Reglages(onglet); }, "#F2674A", "#17171B", "#F2B632", "#3F9C74", "#3E7CC9", "#FFFFFF");
                Curseur(p, "Taille", s.RepereTaille, 0.4, 2, delegate(double v) { return Math.Round(v * 100) + " %"; }, delegate(double v) { s.RepereTaille = v; Appliquer(true); });
            }
        }
        else if (onglet == "OngletActions")
        {
            Note(p, "Chaque réaction peut être désactivée.");
            Bascule(p, "Marcher et courir", s.Marche, delegate(bool v) { s.Marche = v; Appliquer(false); });
            Bascule(p, "Coup de patte au clic", s.Patte, delegate(bool v) { s.Patte = v; Appliquer(false); });
            Bascule(p, "S'agripper quand on fait glisser", s.Accroche, delegate(bool v) { s.Accroche = v; Appliquer(false); });
            Bascule(p, "Montrer que Windows charge", s.Attente, delegate(bool v) { s.Attente = v; Appliquer(true); });
            Bascule(p, "Rouler avec la molette", s.Boule, delegate(bool v) { s.Boule = v; Appliquer(false); });
            Bascule(p, "Étourdi si on secoue fort", s.Etourdi, delegate(bool v) { s.Etourdi = v; Appliquer(false); });
            Bascule(p, "Ronronner si on secoue doucement", s.Ronron, delegate(bool v) { s.Ronron = v; Appliquer(false); });
            Bascule(p, "Faire la sieste", s.Sommeil, delegate(bool v) { s.Sommeil = v; Appliquer(false); });
            Bascule(p, "S'étirer au réveil", s.Etirement, delegate(bool v) { s.Etirement = v; Appliquer(false); });
            Bascule(p, "Répondre aux touches de volume", s.Voix, delegate(bool v) { s.Voix = v; Appliquer(false); });
        }
        else
        {
            Sous(p, "Raccourci marche/arrêt", 10); BoutonRaccourci(p);
            Sous(p, "Windows", 20);
            bool auto = false; try { auto = Demarrage.Actif; } catch (UnauthorizedAccessException) { }
            CheckBox c = null;
            c = Bascule(p, "Lancer au démarrage de Windows", auto, delegate(bool v) { try { Demarrage.Actif = v; } catch (UnauthorizedAccessException) { c.IsChecked = !v; Dire("Windows refuse ce réglage sur cet ordinateur."); } });
            Bascule(p, "Montrer l'animal dans les captures d'écran", s.DansCaptures, delegate(bool v) { s.DansCaptures = v; Appliquer(false); });
            Note(p, "Fermer cette fenêtre laisse l'animal sur le bureau. Pour la rouvrir, utilisez l'icône près de l'horloge.");
            var q = new Button { Content = "Quitter Nébulou", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 14, 0, 0) }; q.Click += delegate { Application.Current.Shutdown(); }; p.Children.Add(q);
        }
    }

    void BoutonRaccourci(StackPanel p)
    {
        var b = new Button { Content = Raccourci.Nom(s.RaccourciModif, s.RaccourciTouche), HorizontalAlignment = HorizontalAlignment.Left, FontWeight = FontWeights.SemiBold };
        bool ecoute = false; var note = Note(p, "Cliquez, puis appuyez sur la nouvelle combinaison."); p.Children.Insert(p.Children.Count - 1, b); note.Margin = new Thickness(2, 8, 0, 0);
        Action arret = delegate { if (!ecoute) return; ecoute = false; Program.Raccourci.Poser(s.RaccourciModif, s.RaccourciTouche); b.Content = Raccourci.Nom(s.RaccourciModif, s.RaccourciTouche); EtatChange(); };
        b.Click += delegate { if (ecoute) return; ecoute = true; Program.Raccourci.Oter(); b.Content = "Appuyez sur les touches…"; b.Focus(); };
        b.LostKeyboardFocus += delegate { arret(); };
        b.PreviewKeyDown += delegate(object o, KeyEventArgs e)
        {
            if (!ecoute) return;
            e.Handled = true; var k = e.Key == Key.System ? e.SystemKey : e.Key;
            if (k == Key.Escape) { arret(); return; }
            if (k == Key.LeftCtrl || k == Key.RightCtrl || k == Key.LeftAlt || k == Key.RightAlt || k == Key.LeftShift || k == Key.RightShift || k == Key.LWin || k == Key.RWin) return;
            int m = (int)Keyboard.Modifiers, t = KeyInterop.VirtualKeyFromKey(k); // mêmes valeurs que Windows : Alt 1, Ctrl 2, Maj 4, Win 8
            if ((m & 11) == 0) { note.Text = "Ajoutez Ctrl, Alt ou Windows à cette touche."; return; }
            if (!Program.Raccourci.Poser(m, t)) { note.Text = Raccourci.Nom(m, t) + " est déjà pris par un autre logiciel. Essayez une autre combinaison."; return; }
            s.RaccourciModif = m; s.RaccourciTouche = t; ecoute = false; b.Content = Raccourci.Nom(m, t); note.Text = "Raccourci enregistré."; EtatChange(); Appliquer(false);
        };
    }

    BitmapSource Repere(int genre)
    {
        int n = Native.CoteRepere((int)(40 * dpi), 1);
        using (var i = Native.DessinerRepere(n, genre, s.RepereColor, "#FFFFFF")) using (var m = new MemoryStream())
        { i.Save(m, System.Drawing.Imaging.ImageFormat.Png); m.Position = 0; return BitmapFrame.Create(m, BitmapCreateOptions.None, BitmapCacheOption.OnLoad); }
    }

    /* ---------- Briques ---------- */
    void Sous(StackPanel p, string t, double haut) { p.Children.Add(new TextBlock { Text = t, Style = (Style)W.FindResource("Sous"), Margin = new Thickness(0, haut, 0, 8) }); }
    TextBlock Note(StackPanel p, string t) { var n = new TextBlock { Text = t, Style = (Style)W.FindResource("Note"), Margin = new Thickness(0, 10, 0, 4) }; p.Children.Add(n); return n; }
    CheckBox Bascule(StackPanel p, string t, bool v, Action<bool> regler)
    {
        var c = new CheckBox { Content = new TextBlock { Text = t, TextWrapping = TextWrapping.Wrap }, IsChecked = v }; AutomationProperties.SetName(c, t);
        c.Click += delegate { regler(c.IsChecked == true); }; p.Children.Add(c); return c;
    }
    void Curseur(StackPanel p, string t, double v, double min, double max, Func<double, string> ecrire, Action<double> regler)
    {
        var d = new DockPanel { Margin = new Thickness(0, 16, 0, 2) }; var val = new TextBlock { Text = ecrire(v), Foreground = (Brush)W.FindResource("Gris") };
        DockPanel.SetDock(val, Dock.Right); d.Children.Add(val); d.Children.Add(new TextBlock { Text = t, FontWeight = FontWeights.SemiBold }); p.Children.Add(d);
        var c = new Slider { Minimum = min, Maximum = max, Value = v, SmallChange = (max - min) / 40, LargeChange = (max - min) / 8 }; AutomationProperties.SetName(c, t);
        c.ValueChanged += delegate { double x = Math.Round(c.Value, 2); val.Text = ecrire(x); regler(x); }; p.Children.Add(c);
    }
    void Couleurs(StackPanel p, string t, string actuelle, bool naturel, Action<string> regler, params string[] palette)
    {
        Sous(p, t, 18); var w = new WrapPanel(); p.Children.Add(w); Action<string> remplir = null;
        remplir = delegate(string cur)
        {
            w.Children.Clear(); Action<string> prendre = delegate(string c) { remplir(c); regler(c); };
            if (naturel) { var n = new Button { Content = "Naturel", FontSize = 12.5, Height = 30, Padding = new Thickness(8, 0, 8, 1), Margin = new Thickness(0, 0, 6, 6), BorderBrush = cur == "" ? Encre : Brushes.Transparent }; n.Click += delegate { prendre(""); }; w.Children.Add(n); }
            var toutes = new List<string>(palette); if (cur != "" && !toutes.Contains(cur.ToUpperInvariant())) toutes.Add(cur.ToUpperInvariant());
            foreach (var x in toutes)
            {
                string c = x; bool on = string.Equals(cur, c, StringComparison.OrdinalIgnoreCase);
                var b = new Button { Width = 30, Height = 30, Padding = new Thickness(0), Margin = new Thickness(0, 0, 6, 6), Background = Brushes.Transparent, BorderBrush = on ? Encre : Brushes.Transparent,
                    Content = new System.Windows.Shapes.Ellipse { Width = 22, Height = 22, Fill = B(c), Stroke = B("#BBA8E2"), StrokeThickness = 1 } };
                AutomationProperties.SetName(b, t + " " + c); b.Click += delegate { prendre(c); }; w.Children.Add(b);
            }
            var plus = new Button { Content = "Autre…", FontSize = 12.5, Height = 30, Padding = new Thickness(8, 0, 8, 1), Margin = new Thickness(0, 0, 0, 6) };
            plus.Click += delegate
            {
                using (var d = new Forms.ColorDialog { FullOpen = true })
                {
                    if (cur != "") d.Color = System.Drawing.ColorTranslator.FromHtml(cur);
                    if (d.ShowDialog() == Forms.DialogResult.OK) prendre(string.Format("#{0:X2}{1:X2}{2:X2}", d.Color.R, d.Color.G, d.Color.B));
                }
            };
            w.Children.Add(plus);
        };
        remplir(actuelle);
    }
}
