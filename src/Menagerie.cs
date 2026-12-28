using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

// Les 16 animaux intégrés, plus ceux que l'utilisateur a déposés sur la fenêtre.
public static class Menagerie
{
    static readonly string[] Ordre = { "chat-noir", "chat-roux", "chat-gris", "chat-siamois", "chien-brun", "carlin", "teckel", "araignee-noire", "araignee-sauteuse",
        "lapin", "souris", "hamster", "renard", "tigre", "ours", "panda" };
    public static readonly List<Animal> Tous = new List<Animal>();
    public static readonly List<string> Erreurs = new List<string>();

    public static void Charger()
    {
        Tous.Clear(); Erreurs.Clear();
        foreach (var id in Ordre) Tous.Add(Animal.Analyser(Bib.Ressource(id + ".animal")));
        if (!Directory.Exists(Settings.DossierAnimaux)) return;
        foreach (var f in Directory.GetFiles(Settings.DossierAnimaux, "*.animal"))
            try { Placer(Animal.Lire(f), f); }
            catch (FichierInvalide e) { Erreurs.Add(Path.GetFileName(f) + " : " + e.Message); }
    }
    static void Placer(Animal a, string chemin)
    {
        a.Ajoute = true; a.Chemin = chemin;
        int i = Tous.FindIndex(delegate(Animal x) { return x.Id == a.Id; });
        if (i < 0) Tous.Add(a); else if (Tous[i].Ajoute) Tous[i] = a;
    }
    public static bool EstIntegre(string id) { return Array.IndexOf(Ordre, id) >= 0; }
    public static Animal Trouver(string id) { foreach (var a in Tous) if (a.Id == id) return a; return Tous[0]; }

    // Vérifie un fichier déposé puis le copie dans les données de l'application.
    public static Animal Ajouter(string chemin)
    {
        if (Directory.Exists(chemin)) throw new FichierInvalide("Déposez un fichier .animal, pas un dossier.");
        var a = Animal.Lire(chemin);
        if (EstIntegre(a.Id)) throw new FichierInvalide("« " + Trouver(a.Id).Nom + " » est déjà inclus. Pour en faire une variante, changez son « id » dans le fichier.");
        string cible = Path.Combine(Settings.DossierAnimaux, a.Id + ".animal"); // l'id validé ne contient que lettres, chiffres et tirets
        try
        {
            Directory.CreateDirectory(Settings.DossierAnimaux);
            if (!string.Equals(Path.GetFullPath(chemin), Path.GetFullPath(cible), StringComparison.OrdinalIgnoreCase)) File.Copy(chemin, cible, true);
        }
        catch (IOException) { throw new FichierInvalide("L'animal est valide, mais Windows n'a pas pu l'enregistrer."); }
        catch (UnauthorizedAccessException) { throw new FichierInvalide("L'animal est valide, mais Windows n'a pas pu l'enregistrer."); }
        Placer(a, cible);
        return a;
    }
    public static void Retirer(Animal a)
    {
        if (!a.Ajoute) return;
        try { File.Delete(a.Chemin); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        Tous.Remove(a);
    }
}
