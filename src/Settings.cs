using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

// Réglages, gardés dans un petit fichier texte sur l'ordinateur et nulle part ailleurs.
public class Settings
{
    public string Animal = "chat-noir";
    public string PelageColor = "", YeuxColor = "";   // vide = couleur naturelle de l'animal
    public string ContourColor = "#FFFFFF";
    public double Contour = 0, Taille = 0.8;
    public bool Relief = true;
    public int Repere = 0;                            // 0 patte, 1 point, 2 pointeur normal
    public string RepereColor = "#F2674A";
    public double RepereTaille = 0.8;
    public bool Marche = true, Patte = true, Accroche = true, Attente = true, Boule = true, Etourdi = true, Ronron = true, Sommeil = true, Etirement = true, Voix = true;
    public int RaccourciModif = 3, RaccourciTouche = 0x43; // Ctrl + Alt + C
    public bool DansCaptures = false;

    public static string Dossier = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Nebulou");
    // Le projet s'appelait Chat Curseur : on reprend les réglages et les animaux ajoutés sous l'ancien nom
    public static void Reprendre(string ancien, string nouveau)
    {
        try { if (Directory.Exists(ancien) && !Directory.Exists(nouveau)) Directory.Move(ancien, nouveau); }
        catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
    static string Chemin { get { return Path.Combine(Dossier, "reglages.txt"); } }
    public static string DossierAnimaux { get { return Path.Combine(Dossier, "animaux"); } }
    public static bool Existe { get { return File.Exists(Chemin); } }
    public Settings Copie() { return (Settings)MemberwiseClone(); }
    public static int Couleur(string s) { return s == "" ? -1 : Teinte.Hex(s); }

    public static Settings Charger()
    {
        var s = new Settings();
        string[] lignes;
        try { if (!Existe) return s; lignes = File.ReadAllLines(Chemin); }
        catch (IOException) { return s; }
        catch (UnauthorizedAccessException) { return s; }
        foreach (var ligne in lignes)
        {
            int i = ligne.IndexOf('=');
            var f = i < 0 ? null : typeof(Settings).GetField(ligne.Substring(0, i));
            if (f == null || f.IsStatic) continue;
            string v = ligne.Substring(i + 1);
            if (f.Name.EndsWith("Color") && v != "" && !Regex.IsMatch(v, "^#[0-9A-Fa-f]{6}$")) continue;
            try { f.SetValue(s, Convert.ChangeType(v, f.FieldType, CultureInfo.InvariantCulture)); }
            catch (FormatException) { } catch (OverflowException) { } // valeur illisible : on garde celle par défaut
        }
        if (s.ContourColor == "") s.ContourColor = "#FFFFFF";
        if (s.RepereColor == "") s.RepereColor = "#F2674A";
        s.Taille = Borne(s.Taille, 0.4, 2); s.RepereTaille = Borne(s.RepereTaille, 0.4, 2); s.Contour = Borne(s.Contour, 0, 6);
        if (s.Repere < 0 || s.Repere > 2) s.Repere = 0;
        if (s.RaccourciModif < 1 || s.RaccourciModif > 15 || s.RaccourciTouche < 8 || s.RaccourciTouche > 254) { s.RaccourciModif = 3; s.RaccourciTouche = 0x43; }
        return s;
    }
    static double Borne(double v, double a, double b) { return double.IsNaN(v) ? a : Math.Max(a, Math.Min(b, v)); }

    public void Enregistrer()
    {
        var b = new StringBuilder();
        foreach (var f in typeof(Settings).GetFields())
            if (!f.IsStatic) b.AppendLine(f.Name + "=" + Convert.ToString(f.GetValue(this), CultureInfo.InvariantCulture));
        try { Directory.CreateDirectory(Dossier); File.WriteAllText(Chemin, b.ToString()); }
        catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
