using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;

// Les canaux d'une pose. L'ordre est libre : animations.json les désigne par leur nom.
public static class Canal
{
    public static readonly string[] Noms = {
        "assis", "couche", "boule", "pendu", "haut", "avant", "croupeZ", "poitrailZ", "ecrase", "souffle",
        "flip", "cote", "tour", "balance", "teteF", "teteZ", "tangage", "lacet", "tilt", "yeux", "etourdi", "bouche", "oreilles",
        "queueHaut", "queueCourbe", "queueBat", "avgF", "avgH", "avdF", "avdH", "argF", "argH", "ardF", "ardH", "coupG", "coupD",
        "etoiles", "zzz", "indicateur", "bulle", "coeurs", "poussiere",
        "etire", "hanche", "epaule", "queueBout", "impact", "dos", "oreilleBout" };
    public const int Assis = 0, Couche = 1, Boule = 2, Pendu = 3, Haut = 4, Avant = 5, CroupeZ = 6, PoitrailZ = 7, Ecrase = 8, Souffle = 9,
        Flip = 10, Cote = 11, Tour = 12, Balance = 13, TeteF = 14, TeteZ = 15, Tangage = 16, Lacet = 17, Tilt = 18, Yeux = 19, Etourdi = 20, Bouche = 21, Oreilles = 22,
        QueueHaut = 23, QueueCourbe = 24, QueueBat = 25, AvgF = 26, CoupG = 34, CoupD = 35,
        Etoiles = 36, Zzz = 37, Indicateur = 38, Bulle = 39, Coeurs = 40, Poussiere = 41,
        Etire = 42, Hanche = 43, Epaule = 44, QueueBout = 45, Impact = 46, Dos = 47, OreilleBout = 48;
    public static readonly int N = Noms.Length;
}

// Évolution d'un canal : une valeur fixe, une onde ou des images clés.
public class Piste
{
    public int Canal; int genre; double m, a, n, p; bool positif;
    double[] t, v; bool[] lineaire;

    public static Piste[] Lire(Dictionary<string, object> d, string ou)
    {
        if (d == null) throw new FichierInvalide("« " + ou + " » est mal formé.");
        var r = new List<Piste>();
        foreach (var e in d)
        {
            int c = Array.IndexOf(global::Canal.Noms, e.Key); string nom = ou + "." + e.Key;
            if (c < 0) throw new FichierInvalide("« " + nom + " » : ce canal n'existe pas.");
            var x = new Piste { Canal = c };
            var onde = e.Value as Dictionary<string, object>; var cles = e.Value as object[];
            if (Noeud.EstNombre(e.Value)) x.m = Borne(e.Value, nom);
            else if (onde != null)
            {
                x.genre = 1; var o = new Noeud(onde, nom);
                x.m = o.Nombre("m", -1000, 1000, 0); x.a = o.Nombre("a", -1000, 1000, 0); x.n = o.Nombre("n", 0, 20, 1); x.p = o.Nombre("p", -1, 1, 0); x.positif = o.Oui("positif", false);
                if (x.n == 0) x.n = 1;
            }
            else if (cles != null && cles.Length > 0 && cles.Length <= 40)
            {
                x.genre = 2; x.t = new double[cles.Length]; x.v = new double[cles.Length]; x.lineaire = new bool[cles.Length];
                for (int i = 0; i < cles.Length; i++)
                {
                    var k = cles[i] as object[];
                    if (k == null || k.Length < 2 || !Noeud.EstNombre(k[0]) || !Noeud.EstNombre(k[1])) throw new FichierInvalide("« " + nom + " » contient une image clé mal formée.");
                    x.t[i] = Borne(k[0], nom); x.v[i] = Borne(k[1], nom); x.lineaire[i] = k.Length > 2 && (k[2] as string) == "lineaire";
                    if (i > 0 && x.t[i] < x.t[i - 1]) throw new FichierInvalide("« " + nom + " » : les images clés doivent être dans l'ordre.");
                }
            }
            else throw new FichierInvalide("« " + nom + " » est mal formé.");
            r.Add(x);
        }
        return r.ToArray();
    }
    static double Borne(object v, string nom) { double d = Noeud.D2(v); if (!(Math.Abs(d) <= 1000)) throw new FichierInvalide("« " + nom + " » contient une valeur trop grande."); return d; }

    public double Valeur(double u)
    {
        if (genre == 0) return m;
        if (genre == 1)
        {
            double s = Math.Sin(2 * Math.PI * (n * u + p));
            if (positif) s = Math.Max(0, s);
            return m + a * s;
        }
        if (u <= t[0]) return v[0];
        for (int i = 1; i < t.Length; i++) if (u <= t[i])
        {
            double k = (u - t[i - 1]) / Math.Max(1e-6, t[i] - t[i - 1]);
            return v[i - 1] + (v[i] - v[i - 1]) * (lineaire[i] ? k : k * k * (3 - 2 * k));
        }
        return v[v.Length - 1];
    }
}

public class Anim { public string Id, Nom, Geste; public Anim Base; public double Duree, Fondu; public bool Boucle; public Piste[] Pistes; }

// Les 16 animations, lues dans animations.json (intégré à l'application, partagé avec le site).
public static class Bib
{
    public static readonly double[] Defauts = new double[Canal.N];
    public static readonly List<Anim> Liste = new List<Anim>();

    static Bib()
    {
        var d = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(Ressource("animations.json"));
        foreach (var e in (Dictionary<string, object>)d["defauts"]) Defauts[Array.IndexOf(Canal.Noms, e.Key)] = Noeud.D2(e.Value);
        foreach (Dictionary<string, object> a in (object[])d["animations"])
            Liste.Add(new Anim { Id = (string)a["id"], Nom = (string)a["nom"], Geste = (string)a["geste"], Duree = Noeud.D2(a["duree"]), Fondu = Noeud.D2(a["fondu"]),
                Boucle = (bool)a["boucle"], Base = a.ContainsKey("base") ? Trouver((string)a["base"]) : null, Pistes = Piste.Lire((Dictionary<string, object>)a["canaux"], (string)a["id"]) });
    }
    public static string Ressource(string nom)
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(nom)) using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
    }
    public static Anim Trouver(string id) { foreach (var a in Liste) if (a.Id == id) return a; return null; }

    // seuls = ne touche qu'aux canaux définis par l'animation ; touches note lesquels
    public static void Echantillonner(Anim a, double t, Animal animal, double[] p, bool seuls, bool[] touches = null)
    {
        if (!seuls) { if (a.Base != null) Echantillonner(a.Base, t, animal, p, false); else Array.Copy(Defauts, p, p.Length); }
        Appliquer(a.Pistes, t, p, touches);
        Piste[] plus;
        if (animal != null && animal.Animations.TryGetValue(a.Id, out plus)) Appliquer(plus, t, p, touches);
    }
    static void Appliquer(Piste[] l, double t, double[] p, bool[] touches) { foreach (var x in l) { p[x.Canal] = x.Valeur(t); if (touches != null) touches[x.Canal] = true; } }
}

// Joue une animation à la fois, plus une réaction par-dessus. Chaque changement part de la pose
// affichée : il n'y a jamais de saut. Même logique que la classe Acteur de site/js/moteur.js.
public class Acteur
{
    static readonly int[] Tournants = { Canal.Flip, Canal.Tour, Canal.Balance, Canal.Cote };
    public Animal Animal; public Anim Anim, Dessus;
    public double T, Temps, Cap = 45, CapCible = 45, Rouleau, Balance, Vitesse = 1, Volume = 0.5;
    public bool Pilote;
    public readonly double[] Pose = new double[Canal.N];
    readonly double[] depart = new double[Canal.N], q = new double[Canal.N], ecarts = new double[4]; readonly bool[] touches = new bool[Canal.N];
    bool enFondu, dessusFin; double elan, pointe, fondu, fonduDuree = 0.2, dessusT, dessusPoids;

    public Acteur(Animal a) { Animal = a; Anim = Bib.Trouver("assis"); Bib.Echantillonner(Anim, 0, a, Pose, false); }
    public string Id { get { return Anim.Id; } }
    public string DessusId { get { return Dessus == null ? "" : Dessus.Id; } }
    public bool Finie { get { return !Anim.Boucle && T >= Anim.Duree; } }

    public void Jouer(string id, bool recommencer = false)
    {
        if (id == Anim.Id && !recommencer) return;
        Array.Copy(Pose, depart, Pose.Length); Array.Clear(ecarts, 0, 4); enFondu = true;
        bool tournait = Anim.Id == "boule" || Anim.Id == "etourdi" || Anim.Id == "ronron";
        Anim = Bib.Trouver(id); T = 0; fondu = 0; fonduDuree = Math.Max(Anim.Fondu, tournait ? 0.34 : 0); Rouleau = 0;
    }
    public void SansFondu() { enFondu = false; }
    public void Reagir(string id)
    {
        // Deux réactions coup sur coup : la seconde part de la pose affichée
        if (Dessus != null) { Array.Copy(Pose, depart, Pose.Length); Array.Clear(ecarts, 0, 4); enFondu = true; fondu = 0; fonduDuree = 0.1; }
        Dessus = Bib.Trouver(id); dessusT = 0; dessusFin = false;
    }
    public void Cesser() { dessusFin = true; }

    public void Avancer(double dt)
    {
        Temps += dt; T += dt * Vitesse;
        double u = Anim.Boucle ? T / Anim.Duree % 1 : Math.Min(1, T / Anim.Duree);
        double[] p = Pose;
        Bib.Echantillonner(Anim, u, Animal, p, false);
        if (Pilote && Anim.Id == "boule") p[Canal.Flip] = Rouleau;
        if (Pilote && Anim.Id == "accroche") p[Canal.Balance] = Balance;
        if (Dessus != null)
        {
            dessusT += dt;
            if (!Dessus.Boucle && dessusT >= Dessus.Duree) dessusFin = true;
            dessusPoids = Math.Max(0, Math.Min(1, dessusPoids + (dessusFin ? -dt : dt) / Dessus.Fondu));
            double v = Dessus.Boucle ? dessusT / Dessus.Duree % 1 : Math.Min(1, dessusT / Dessus.Duree);
            Array.Clear(touches, 0, touches.Length);
            Bib.Echantillonner(Dessus, v, Animal, q, true, touches);
            for (int c = 0; c < p.Length; c++) if (touches[c]) p[c] += (q[c] - p[c]) * dessusPoids;
            if (dessusFin && dessusPoids <= 0) Dessus = null;
        }
        // Dans un virage, la tête part en premier et la queue traîne derrière
        p[Canal.QueueBat] -= elan; p[Canal.QueueBout] -= elan * 1.3; p[Canal.Lacet] += elan * 0.3;
        // La pointe des oreilles suit la tête avec un léger retard
        double penchee = p[Canal.Oreilles] + p[Canal.Tangage];
        pointe += (penchee - pointe) * (1 - Math.Exp(-11 * dt)); p[Canal.OreilleBout] += Math.Max(-28, Math.Min(28, (pointe - penchee) * 0.9));
        if (enFondu)
        {
            fondu += dt;
            double k = fondu / fonduDuree;
            if (k >= 1) enFondu = false;
            else
            {
                double e = k * k * (3 - 2 * k);
                for (int c = 0; c < p.Length; c++)
                {
                    double d = depart[c] - p[c];
                    int i = Array.IndexOf(Tournants, c);
                    if (i >= 0) { d -= 360 * Math.Floor((d - ecarts[i]) / 360 + 0.5); ecarts[i] = d; }
                    p[c] += d * (1 - e);
                }
            }
        }
        if (Temps % 4.1 < 0.14) p[Canal.Yeux] *= Math.Abs(Temps % 4.1 / 0.07 - 1);
        double virage = Ecart(CapCible, Cap) * (1 - Math.Exp(-13 * dt));
        Cap = ((Cap + virage) % 360 + 360) % 360;
        elan += (Math.Max(-45, Math.Min(45, virage / Math.Max(dt, 1e-4) * 0.06)) - elan) * (1 - Math.Exp(-9 * dt));
    }
    public static double Ecart(double a, double b) { return ((a - b) % 360 + 540) % 360 - 180; }
}
