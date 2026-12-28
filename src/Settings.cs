using System;
using System.Globalization;
using System.IO;
using System.Text;

public class Settings
{
    public string Animal = "Chat";
    public string BodyColor = "";            // vide = couleur naturelle de l'animal
    public string EyeColor = "#F2B632";
    public string OutlineColor = "#FFFFFF";
    public double OutlineWidth = 3;
    public double Size = 0.8;
    public bool Shading = true;
    public int Marker = 0;                   // 0 patte, 1 point, 2 pointeur normal
    public string MarkerColor = "#F2B632";
    public double MarkerSize = 0.8;
    public bool Sound = false;
    public double Volume = 0.4;
    public bool Swat = true, Roll = true, Hold = true, Dizzy = true, Sleep = true;
    public bool ShowInCapture = false;

    static string FilePath { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "reglages.txt"); } }
    public static bool Exists { get { return File.Exists(FilePath); } }

    public static Settings Load()
    {
        var s = new Settings();
        if (!Exists) return s;
        foreach (var line in File.ReadAllLines(FilePath))
        {
            int i = line.IndexOf('=');
            if (i < 0) continue;
            var f = typeof(Settings).GetField(line.Substring(0, i));
            if (f == null) continue;
            try
            {
                string v = line.Substring(i + 1);
                if (f.Name.EndsWith("Color") && v != "") System.Drawing.ColorTranslator.FromHtml(v);
                f.SetValue(s, Convert.ChangeType(v, f.FieldType, CultureInfo.InvariantCulture));
            }
            catch (Exception) { } // valeur illisible : on garde celle par défaut
        }
        s.Size = Math.Max(0.4, Math.Min(2, s.Size));
        s.MarkerSize = Math.Max(0.4, Math.Min(2, s.MarkerSize));
        s.OutlineWidth = Math.Max(0, Math.Min(6, s.OutlineWidth));
        s.Volume = Math.Max(0, Math.Min(1, s.Volume));
        return s;
    }

    public void Save()
    {
        var b = new StringBuilder();
        foreach (var f in typeof(Settings).GetFields())
            b.AppendLine(f.Name + "=" + Convert.ToString(f.GetValue(this), CultureInfo.InvariantCulture));
        try { File.WriteAllText(FilePath, b.ToString()); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
