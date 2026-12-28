using System;
using System.Collections.Generic;

public struct Entree
{
    public double X, Y, Molette;
    public bool Bas, ClicG, ClicD, ClicM, Attente, Volume;
    public double Gauche, Haut, Droite, BasEcran; // écran où se trouve la souris
}

// Comportement de l'animal, sans aucun appel à Windows. X, Y = point au sol, en pixels.
// Même logique que la classe Comportement de site/js/moteur.js.
public class Comportement
{
    const double RAD = Math.PI / 180;
    public readonly Acteur Acteur;
    public double X, Y, Regard, ViseeX = 40, ViseeY = -30, Balancement;
    public Action<string> Son;

    bool pret, bas, tient, marche, court; int cote = -1, dir = 1;
    double lx, ly, px, py, temps, repos, trajet, balV, rouleV, rouleT;
    readonly List<double[]> tours = new List<double[]>();

    public Comportement(Animal a) { Acteur = new Acteur(a) { Pilote = true }; }
    public bool EnMarche { get { return marche; } }
    public double Repos { get { return repos; } }
    void Sonner(string s) { if (Son != null) Son(s); }
    static double Borne(double v, double a, double b) { return Math.Max(a, Math.Min(b, v)); }

    public void Pas(double dt, Entree e, double s, Settings o)
    {
        var A = Acteur;
        if (!pret) { pret = true; lx = e.X; ly = e.Y; X = e.X - 55 * s; Y = e.Y + 40 * s; }
        temps += dt;
        double dx = e.X - lx, dy = e.Y - ly; lx = e.X; ly = e.Y;
        bool clic = e.ClicG || e.ClicD || e.ClicM, actif = dx != 0 || dy != 0 || e.Bas || clic || e.Molette != 0;
        bool dormait = A.Id == "dort" || (A.Id == "couche" && repos > 8);
        repos = actif ? 0 : repos + dt;

        // Demi-tours horizontaux : nombreux et amples = secousse, plus lents = caresse
        if (dx != 0)
        {
            if (Math.Sign(dx) != Math.Sign(trajet))
            {
                if (Math.Abs(trajet) > 12 * s) tours.Add(new[] { temps, Math.Abs(trajet) / s });
                trajet = 0;
            }
            trajet += dx;
        }
        while (tours.Count > 0 && temps - tours[0][0] > 2.4) tours.RemoveAt(0);
        int forts = 0, n = tours.Count;
        foreach (var t in tours) if (temps - t[0] <= 1 && t[1] > 50) forts++;
        if (o.Etourdi && !e.Bas && forts >= 6 && A.Id != "etourdi") { A.Jouer("etourdi"); tours.Clear(); Sonner("etourdi"); }
        else if (o.Ronron && !e.Bas && n >= 5 && tours[n - 1][0] - tours[n - 5][0] >= 0.95 && A.Id != "ronron" && A.Id != "etourdi") { A.Jouer("ronron"); tours.Clear(); Sonner("ronron"); }

        if (e.Bas && !bas) { px = e.X; py = e.Y; }
        bas = e.Bas;
        bool peut = o.Accroche && e.Bas && A.Id != "etourdi";
        if (peut && !tient && Math.Abs(e.X - px) + Math.Abs(e.Y - py) > 12) { tient = true; A.Jouer("accroche"); balV = 0; Balancement = 0; }
        if (tient && !peut) { tient = false; if (A.Id == "accroche") A.Jouer("bond"); marche = false; }

        if (clic && o.Patte && !tient && A.Id != "etourdi" && A.Id != "boule")
        {
            A.Reagir(e.ClicM || (e.ClicG && e.ClicD) ? "deux-pattes" : e.ClicG ? "patte-gauche" : "patte-droite"); Sonner("patte");
        }
        if (e.Volume && o.Voix) { A.Reagir("miaule"); Sonner("cri"); }
        bool attend = o.Attente && e.Attente;
        if (attend && A.Dessus == null) A.Reagir("attente");
        if (!attend && A.DessusId == "attente") A.Cesser();

        if (e.Molette != 0 && o.Boule && !tient && A.Id != "etourdi")
        {
            A.Jouer("boule"); rouleT = 0.6; rouleV = Borne(rouleV - e.Molette * 260, -900, 900);
        }
        if (A.Id == "boule")
        {
            rouleT -= dt; rouleV *= Math.Exp(-2.5 * dt); A.Rouleau -= rouleV * dt;
            if (rouleT <= 0) { rouleV = 0; A.Jouer("assis"); }
        }
        balV += (-Balancement * 90 - balV * 5) * dt + Borne(dx / s, -60, 60) * 3;
        Balancement = Borne(Balancement + balV * dt, -62, 62); A.Balance = Balancement;

        string id = A.Id; bool joue = (id == "etourdi" || id == "ronron" || id == "bond" || id == "reveil") && !A.Finie;
        if (tient) { X = e.X; Y = e.Y + Rig.PriseDe(A.Animal) * s; A.CapCible = dir > 0 ? 45 : 135; }
        else if (id == "boule" || joue) { } // il finit son geste sur place
        else if (dormait && actif && o.Etirement) { A.Jouer("reveil"); Sonner("reveil"); }
        else Suivre(dt, e, s, o);
        A.Avancer(dt);
        ViseeX = (e.X - X) / s; ViseeY = (e.Y - Y) / s;
        double vise = Math.Atan2(ViseeY + 60, ViseeX) / RAD, ec = Acteur.Ecart(vise, A.Cap);
        double but = A.Id == "assis" || A.Id == "couche" ? Borne(ec * 0.25, -22, 22) : 0;
        Regard += (but - Regard) * (1 - Math.Exp(-8 * dt));
    }

    void Suivre(double dt, Entree e, double s, Settings o)
    {
        var A = Acteur;
        if (Math.Abs(X - e.X) > 15 * s) cote = X < e.X ? -1 : 1;
        double tx = e.X + cote * 55 * s;
        if (tx < e.Gauche + 35 * s) { cote = 1; tx = e.X + 55 * s; }
        if (tx > e.Droite - 35 * s) { cote = -1; tx = e.X - 55 * s; }
        double ty = Math.Max(e.Haut + 105 * s, Math.Min(e.BasEcran - 6 * s, e.Y + 40 * s));
        double dx = tx - X, dy = ty - Y, d = Math.Sqrt(dx * dx + dy * dy);
        if (d > 30 * s) marche = true;
        if (d < 3 * s) { marche = false; court = false; }
        if (marche)
        {
            double pas = Math.Min(d, Math.Max(90 * s, d * 7) * dt), v = pas / dt / s;
            X += dx / d * pas; Y += dy / d * pas;
            if (!o.Marche) { A.Jouer("assis"); return; }
            if (v > 520) court = true; else if (v < 260) court = false;
            A.Jouer(court ? "course" : "marche");
            A.Vitesse = Borne(v / (court ? 520 : 170), 0.7, court ? 1.5 : 2);
            if (d > 6 * s)
            {
                double an = Math.Atan2(dy, dx) / RAD;
                if (Math.Abs(Acteur.Ecart(an, A.CapCible)) > 28) A.CapCible = (Math.Floor(an / 45 + 0.5) * 45 + 360) % 360; // 8 directions
                if (Math.Abs(dx) > 6 * s) dir = dx > 0 ? 1 : -1;
            }
            return;
        }
        A.Vitesse = 1; dir = -cote; A.CapCible = cote < 0 ? 45 : 135;
        if (o.Sommeil && repos > 8) { if (A.Id != "dort") { A.Jouer("dort"); Sonner("ronron"); } }
        else if (o.Sommeil && repos > 4.5) A.Jouer("couche");
        else A.Jouer("assis");
    }
}
