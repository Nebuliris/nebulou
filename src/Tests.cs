using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class Tests
{
    // Image carrée de l'animal assis (icône, vignettes)
    public static BitmapSource Portrait(Settings s, int px)
    {
        var v = new DrawingVisual();
        using (var dc = v.RenderOpen())
        {
            double k = px / 132.0;
            dc.PushTransform(new MatrixTransform(k, 0, 0, k, px * 0.55, px * 0.95));
            new PetRenderer().Draw(dc, s, new Engine { Time = 1 });
        }
        var b = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32);
        b.Render(v); b.Freeze();
        return b;
    }

    // Planche de contrôle : tous les animaux dans toutes les poses
    public static void Sheet(string path)
    {
        const double cw = 190, ch = 165;
        var v = new DrawingVisual();
        int rows = Species.All.Length;
        using (var dc = v.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(120, 160, 170)), null, new Rect(0, 0, cw * 8, ch * rows));
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < 8; c++)
                {
                    var e = new Engine { Time = 1.2, Phase = 1, AimX = 55, AimY = -40, SleepFor = 5, RollAngle = 40, Swing = 15 };
                    e.Pose = new[] { Pose.Sit, Pose.Walk, Pose.Sit, Pose.Roll, Pose.Hold, Pose.Dizzy, Pose.Dizzy, Pose.Sleep }[c];
                    if (c == 2) e.SwatLeft = 0.15;
                    if (c == 5) e.DizzyLeft = Engine.DizzyTime - 0.5;
                    if (c == 6) e.DizzyLeft = 1;
                    dc.PushTransform(new TranslateTransform(cw * c + 85, ch * r + 140));
                    new PetRenderer().Draw(dc, new Settings { Animal = Species.All[r].Name }, e);
                    dc.Pop();
                }
        }
        var b = new RenderTargetBitmap((int)(cw * 8), (int)(ch * rows), 96, 96, PixelFormats.Pbgra32);
        b.Render(v);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(b));
        using (var f = File.Create(path)) enc.Save(f);
    }

    static StringBuilder log; static int failed;
    static void Check(string name, bool ok) { log.AppendLine((ok ? "OK     " : "ECHEC  ") + name); if (!ok) failed++; }

    static PetInput At(double x, double y) { return new PetInput { X = x, Y = y, Right = 1920, Bottom = 1080 }; }
    static void Wait(Engine e, Settings s, PetInput i, double sec) { for (double t = 0; t < sec; t += 0.016) e.Step(0.016, i, 1, s); }

    public static int Run(string path)
    {
        log = new StringBuilder(); failed = 0;
        var s = new Settings(); var e = new Engine();
        Wait(e, s, At(500, 500), 0.5); Check("assis au départ", e.Pose == Pose.Sit);
        Wait(e, s, At(1200, 700), 0.1); Check("marche vers la souris", e.Pose == Pose.Walk && e.Facing == 1);
        Wait(e, s, At(1200, 700), 3); Check("arrive à côté et s'assied", e.Pose == Pose.Sit && Math.Abs(e.X - 1145) < 5 && Math.Abs(e.Y - 740) < 5);
        var i = At(1200, 700); i.Clicks = 1; e.Step(0.016, i, 1, s); Check("coup de patte au clic", e.SwatLeft > 0);
        i = At(1200, 700); i.Wheel = -1; e.Step(0.016, i, 1, s); Check("roule à la molette", e.Pose == Pose.Roll);
        Wait(e, s, At(1200, 700), 1); Check("se relève après la molette", e.Pose == Pose.Sit);
        i = At(1200, 700); i.Down = true; e.Step(0.016, i, 1, s); i.X = 1260; e.Step(0.016, i, 1, s);
        Check("s'accroche au glisser", e.Pose == Pose.Hold && e.X == 1260);
        Wait(e, s, At(1260, 700), 2); Check("lâche prise", e.Pose == Pose.Sit);
        Wait(e, s, At(1260, 700), 9); Check("s'endort", e.Pose == Pose.Sleep);
        Wait(e, s, At(1262, 700), 0.02); Check("se réveille", e.Pose == Pose.Sit);
        for (int k = 0; k < 9; k++) Wait(e, s, At(1262 + (k % 2) * 200, 700), 0.08);
        Check("étourdi si on secoue", e.Pose == Pose.Dizzy);
        Wait(e, s, At(1262, 700), 5); Check("se remet", e.Pose == Pose.Sit);
        Wait(e, s, At(0, 0), 4); Check("reste visible en haut à gauche", e.X >= 35 && e.Y >= 100);
        Wait(e, s, At(1919, 1079), 4); Check("reste visible en bas à droite", e.X <= 1885 && e.Y <= 1080);
        s.Sleep = false; Wait(e, s, At(900, 500), 20); Check("sommeil désactivable", e.Pose == Pose.Sit);
        File.WriteAllText(path, log.ToString());
        return failed;
    }
}
