using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

// Problème dans un fichier d'animal, avec un message destiné à l'utilisateur.
public class FichierInvalide : Exception { public FichierInvalide(string m) : base(m) { } }

public class Motif { public string Type; public bool Tete; public int Nombre, Couleur = -1; public double Angle, Epaisseur, U, Azimut, Elevation, Rayon; }
public class Oreille { public string Forme; public double Taille, Longueur, Azimut, Elevation, Ouverture; }
public class Museau { public double Taille, Saillie, Elevation, Largeur, Nez; public int Couleur = -1; }
public class Queue { public string Forme; public double Longueur, Epaisseur, Pointe; public int Bout; public bool Anneaux; }

// Un animal, lu depuis un fichier .animal (JSON). Le format est décrit dans docs/FORMAT.md.
// Le fichier ne contient que des nombres, des couleurs et du texte : rien n'y est jamais exécuté.
public class Animal
{
    public const int TailleMax = 256 * 1024;
    public static readonly string[] Familles = { "chats", "chiens", "araignees", "petits", "sauvages" };
    public static readonly string[] NomsFamilles = { "Chats", "Chiens", "Araignées", "Petits animaux", "Sauvages" };

    public string Id, Nom, Famille, Auteur, CriTexte, CriType, CriSon;
    public double CriHauteur;
    public bool Araignee, Moustaches, Ajoute; // Ajoute : déposé par l'utilisateur
    public string Chemin;
    public int Pelage, Clair, Interieur, CMotif, Nez, Yeux;
    public int Tete = -1, Pattes = -1, Membres = -1, COreilles = -1, CQueue = -1, CBout = -1;
    public double Longueur, Croupe, Poitrail, HautPattes, Epaisseur, Ecart, Envergure, Genou, Chaussette;
    public double TRayon, TLargeur, TAvant, THaut;
    public double YTaille, YEcart, YHauteur, YPupille, YFente; public bool YCercle, YSombre;
    public double[][] YAutres = new double[0][];
    public Oreille Oreilles; public Museau Museau; public Queue Queue;
    public double Ventre, Crochets;
    public Motif[] Motifs = new Motif[0];
    public Dictionary<string, Piste[]> Animations = new Dictionary<string, Piste[]>();

    public static Animal Lire(string chemin)
    {
        var info = new FileInfo(chemin);
        if (!info.Exists) throw new FichierInvalide("Le fichier est introuvable.");
        if (info.Length > TailleMax) throw new FichierInvalide("Le fichier est trop gros pour un fichier d'animal (256 Ko au maximum).");
        string texte;
        try { texte = File.ReadAllText(chemin, new UTF8Encoding(false, true)); }
        catch (DecoderFallbackException) { throw new FichierInvalide("Ce n'est pas un fichier d'animal : son contenu n'est pas du texte."); }
        catch (IOException) { throw new FichierInvalide("Le fichier est illisible : un autre logiciel l'utilise peut-être."); }
        catch (UnauthorizedAccessException) { throw new FichierInvalide("Windows refuse l'accès à ce fichier."); }
        return Analyser(texte);
    }

    public static Animal Analyser(string texte)
    {
        object racine;
        try { racine = new JavaScriptSerializer { MaxJsonLength = TailleMax * 2, RecursionLimit = 24 }.DeserializeObject(texte); }
        catch (ArgumentException) { throw new FichierInvalide("Le fichier est abîmé ou incomplet."); }
        catch (InvalidOperationException) { throw new FichierInvalide("Le fichier est abîmé ou incomplet."); }
        catch (FormatException) { throw new FichierInvalide("Le fichier est abîmé ou incomplet."); }
        catch (OverflowException) { throw new FichierInvalide("Le fichier est abîmé ou incomplet."); }
        var d = racine as Dictionary<string, object>;
        if (d == null) throw new FichierInvalide("Ce n'est pas un fichier d'animal.");
        var o = new Noeud(d, "");
        if (o.Texte("format", "") != "chat-curseur/animal") throw new FichierInvalide("Ce n'est pas un fichier d'animal Chat Curseur.");
        if (o.Nombre("version", 1, 1000) > 1) throw new FichierInvalide("Ce fichier vient d'une version plus récente de Chat Curseur.");

        var a = new Animal();
        a.Id = o.Texte("id");
        if (!Regex.IsMatch(a.Id, "^[a-z0-9][a-z0-9-]{0,39}$")) throw new FichierInvalide("« id » doit contenir de 1 à 40 lettres minuscules, chiffres ou tirets.");
        a.Nom = o.Texte("nom"); a.Famille = o.Choix("famille", Familles); a.Auteur = o.Texte("auteur", "");
        a.Araignee = o.Choix("espece", new[] { "quadrupede", "araignee" }) == "araignee";

        var c = o.Objet("couleurs");
        a.Pelage = c.Couleur("pelage"); a.Yeux = c.Couleur("yeux");
        a.Clair = c.Couleur("clair", 0xFFF3E6); a.Interieur = c.Couleur("interieur", 0xF2A3AB); a.CMotif = c.Couleur("motif", 0x3A2A22); a.Nez = c.Couleur("nez", 0x2A2226);
        a.Tete = c.Couleur("tete", -1); a.Pattes = c.Couleur("pattes", -1); a.Membres = c.Couleur("membres", -1);
        a.COreilles = c.Couleur("oreilles", -1); a.CQueue = c.Couleur("queue", -1); a.CBout = c.Couleur("bout", -1);

        var k = o.Objet("corps");
        a.Longueur = k.Nombre("longueur", 10, 70); a.Croupe = k.Nombre("croupe", 5, 30); a.Poitrail = k.Nombre("poitrail", 5, 30);
        a.HautPattes = k.Nombre("pattes", 2, 30); a.Epaisseur = k.Nombre("epaisseur", 1.5, 12); a.Ecart = k.Nombre("ecart", 2, 20);
        a.Chaussette = k.Nombre("chaussette", 0, 1, 0);
        if (a.Chaussette == 0) a.Chaussette = 0.45;
        if (a.Araignee) { a.Envergure = k.Nombre("envergure", 15, 70); a.Genou = k.Nombre("genou", 0, 40); }

        var t = o.Objet("tete");
        a.TRayon = t.Nombre("rayon", 8, 32); a.TLargeur = t.Nombre("largeur", 0.8, 1.4, 1.1); a.TAvant = t.Nombre("avant", 0, 30); a.THaut = t.Nombre("haut", 0, 40);

        var y = o.Objet("yeux");
        a.YTaille = y.Nombre("taille", 1, 14); a.YEcart = y.Nombre("ecart", 5, 70); a.YHauteur = y.Nombre("hauteur", -40, 50);
        a.YPupille = y.Nombre("pupille", 0.2, 1, 0.62); a.YFente = y.Nombre("fente", 0.2, 1, 1); a.YCercle = y.Oui("cercle", true); a.YSombre = y.Oui("fondSombre", false);
        var autres = y.Liste("autres", 6); a.YAutres = new double[autres.Count][];
        for (int i = 0; i < autres.Count; i++) a.YAutres[i] = Noeud.Nombres(autres[i], 3, "yeux.autres");

        var n = o.Objet("oreilles", true);
        if (n != null) a.Oreilles = new Oreille
        {
            Forme = n.Choix("forme", new[] { "pointues", "rondes", "longues", "tombantes" }), Taille = n.Nombre("taille", 2, 20), Longueur = n.Nombre("longueur", 1, 45),
            Azimut = n.Nombre("azimut", 30, 150, 90), Elevation = n.Nombre("elevation", 0, 85), Ouverture = n.Nombre("ouverture", 0, 2)
        };
        n = o.Objet("museau", true);
        if (n != null) a.Museau = new Museau
        {
            Taille = n.Nombre("taille", 2, 18), Saillie = n.Nombre("saillie", 0, 20), Elevation = n.Nombre("elevation", -45, 20), Largeur = n.Nombre("largeur", 0.6, 2, 1.2),
            Nez = n.Nombre("nez", 0, 8, 0), Couleur = n.Couleur("couleur", -1)
        };
        n = o.Objet("queue", true);
        if (n != null)
        {
            string f = n.Choix("forme", new[] { "fine", "touffue", "courte", "boucle", "aucune" });
            if (f != "aucune") a.Queue = new Queue
            {
                Forme = f, Longueur = n.Nombre("longueur", 1, 70), Epaisseur = n.Nombre("epaisseur", 1, 16), Pointe = n.Nombre("pointe", 0, 0.95, 0),
                Bout = (int)n.Nombre("bout", 0, 9, 0), Anneaux = n.Oui("anneaux", false)
            };
            if (a.Queue != null && a.Queue.Pointe == 0) a.Queue.Pointe = 0.3;
        }
        a.Ventre = o.Nombre("ventre", 0, 90, 0); a.Crochets = o.Nombre("crochets", 0, 12, 0); a.Moustaches = o.Oui("moustaches", false);

        var motifs = o.Liste("motifs", 12); a.Motifs = new Motif[motifs.Count];
        for (int i = 0; i < motifs.Count; i++)
        {
            var m = new Noeud(motifs[i] as Dictionary<string, object>, "motifs[" + i + "]");
            var r = new Motif { Tete = m.Choix("zone", new[] { "corps", "tete" }) == "tete", Type = m.Choix("type", new[] { "rayures", "tache" }), Couleur = m.Couleur("couleur", -1) };
            if (r.Type == "rayures")
            {
                r.Epaisseur = m.Nombre("epaisseur", 0.5, 10);
                if (!r.Tete) { r.Nombre = (int)m.Nombre("nombre", 1, 10); r.Angle = m.Nombre("angle", 5, 170); }
            }
            else
            {
                r.Rayon = m.Nombre("rayon", 2, 85); r.Azimut = m.Nombre("azimut", -180, 180, 0);
                if (r.Tete) r.Elevation = m.Nombre("elevation", -90, 90, 0); else r.U = m.Nombre("u", 0, 1);
            }
            a.Motifs[i] = r;
        }

        var cri = o.Objet("cri");
        a.CriTexte = cri.Texte("texte"); a.CriType = cri.Choix("type", new[] { "miaou", "ouaf", "couic", "grr", "tic" }); a.CriHauteur = cri.Nombre("hauteur", 0.3, 3, 1);
        a.CriSon = cri.Texte("son", "");
        if (a.CriSon != "" && !Sounds.Existe(a.CriSon)) throw new FichierInvalide("« cri.son » : le son « " + a.CriSon + " » n'existe pas.");
        if (a.CriTexte.Length > 14) throw new FichierInvalide("« cri.texte » doit faire 14 caractères au maximum.");

        n = o.Objet("animations", true);
        if (n != null) foreach (var e in n.D)
        {
            if (Bib.Trouver(e.Key) == null) throw new FichierInvalide("« animations » : l'animation « " + e.Key + " » n'existe pas.");
            a.Animations[e.Key] = Piste.Lire(e.Value as Dictionary<string, object>, "animations." + e.Key);
        }
        return a;
    }
}

// Lecture d'un objet JSON avec des messages d'erreur précis.
class Noeud
{
    public readonly Dictionary<string, object> D; readonly string nom;
    public Noeud(Dictionary<string, object> d, string n) { if (d == null) throw new FichierInvalide("« " + n + " » est mal formé."); D = d; nom = n; }
    string Cle(string c) { return "« " + (nom == "" ? c : nom + "." + c) + " »"; }
    object Val(string c) { object v; return D.TryGetValue(c, out v) ? v : null; }
    public static bool EstNombre(object v) { return v is int || v is long || v is decimal || v is double; }
    public static double D2(object v) { return Convert.ToDouble(v, CultureInfo.InvariantCulture); }

    public string Texte(string c, string defaut = null)
    {
        object v = Val(c);
        if (v == null && defaut != null) return defaut;
        var s = v as string;
        if (string.IsNullOrWhiteSpace(s) && defaut == null) throw new FichierInvalide("Il manque " + Cle(c) + ".");
        if (s == null || s.Length > 80) throw new FichierInvalide(Cle(c) + " doit être un texte de 80 caractères au maximum.");
        return s;
    }
    public string Choix(string c, string[] possibles)
    {
        string s = Texte(c);
        if (Array.IndexOf(possibles, s) < 0) throw new FichierInvalide(Cle(c) + " doit valoir : " + string.Join(", ", possibles) + ".");
        return s;
    }
    public double Nombre(string c, double min, double max, double defaut = double.NaN)
    {
        object v = Val(c);
        if (v == null) { if (!double.IsNaN(defaut)) return defaut; throw new FichierInvalide("Il manque " + Cle(c) + "."); }
        if (!EstNombre(v) || !(D2(v) >= min && D2(v) <= max)) throw new FichierInvalide(string.Format(CultureInfo.GetCultureInfo("fr-FR"), "{0} doit être un nombre entre {1} et {2}.", Cle(c), min, max));
        return D2(v);
    }
    public bool Oui(string c, bool defaut)
    {
        object v = Val(c);
        if (v == null) return defaut;
        if (!(v is bool)) throw new FichierInvalide(Cle(c) + " doit valoir true ou false.");
        return (bool)v;
    }
    public int Couleur(string c, int defaut = -2)
    {
        object v = Val(c);
        if (v == null) { if (defaut != -2) return defaut; throw new FichierInvalide("Il manque " + Cle(c) + "."); }
        var s = v as string;
        if (s == null || !Regex.IsMatch(s, "^#[0-9A-Fa-f]{6}$")) throw new FichierInvalide(Cle(c) + " doit être une couleur, par exemple #F2674A.");
        return Teinte.Hex(s);
    }
    public Noeud Objet(string c, bool facultatif = false)
    {
        object v = Val(c);
        if (v == null) { if (facultatif) return null; throw new FichierInvalide("Il manque " + Cle(c) + "."); }
        return new Noeud(v as Dictionary<string, object>, nom == "" ? c : nom + "." + c);
    }
    public IList Liste(string c, int max)
    {
        object v = Val(c);
        if (v == null) return new object[0];
        var l = v as object[];
        if (l == null || l.Length > max) throw new FichierInvalide(Cle(c) + " doit être une liste de " + max + " éléments au maximum.");
        return l;
    }
    public static double[] Nombres(object v, int n, string quoi)
    {
        var l = v as object[]; var r = new double[n];
        if (l == null || l.Length != n) throw new FichierInvalide("« " + quoi + " » doit contenir des listes de " + n + " nombres.");
        for (int i = 0; i < n; i++) { if (!EstNombre(l[i]) || Math.Abs(D2(l[i])) > 180) throw new FichierInvalide("« " + quoi + " » contient une valeur incorrecte."); r[i] = D2(l[i]); }
        return r;
    }
}
