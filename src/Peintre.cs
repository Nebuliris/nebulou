using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

// Peint la liste de formes d'un Rig avec GDI+. Origine du dessin = sol sous l'animal.
public class Peintre : IDisposable
{
    readonly SolidBrush brosse = new SolidBrush(Color.White);
    readonly Pen plume = new Pen(Color.White) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
    readonly GraphicsPath chemin = new GraphicsPath();
    readonly StringFormat centre = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip };
    readonly FontFamily police = new FontFamily("Segoe UI");

    static Color C(int c, double a) { return Color.FromArgb((int)(Math.Max(0, Math.Min(1, a)) * 255 + 0.5), c >> 16 & 255, c >> 8 & 255, c & 255); }

    public void Peindre(Graphics g, Rig rig, int contour, double epaisseur, bool relief)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.Half;
        if (rig.Ombre != null) Une(g, rig.Ombre, false);
        if (epaisseur > 0)
        {
            brosse.Color = C(contour, 1);
            foreach (var f in rig.Formes) if (f.Ext) { Tracer(f, epaisseur); g.FillPath(brosse, chemin); }
        }
        foreach (var f in rig.Formes) Une(g, f, relief);
        foreach (var f in rig.Effets) Une(g, f, false);
    }

    void Tracer(Forme f, double grossi)
    {
        chemin.Reset(); chemin.FillMode = FillMode.Winding;
        if (f.G == Genre.Ellipse)
        {
            float rx = (float)(f.R1 + grossi), ry = (float)(f.R2 + grossi);
            chemin.AddEllipse(-rx, -ry, 2 * rx, 2 * ry);
            using (var m = new Matrix()) { m.Translate((float)f.X1, (float)f.Y1); if (f.Angle != 0) m.Rotate((float)(f.Angle * 180 / Math.PI)); chemin.Transform(m); }
            return;
        }
        double r1 = f.R1 + grossi, r2 = f.R2 + grossi, dx = f.X2 - f.X1, dy = f.Y2 - f.Y1, d = Math.Sqrt(dx * dx + dy * dy);
        if (d <= Math.Abs(r1 - r2) + 0.01)
        {
            bool p = r1 > r2; double r = p ? r1 : r2;
            chemin.AddEllipse((float)((p ? f.X1 : f.X2) - r), (float)((p ? f.Y1 : f.Y2) - r), (float)(2 * r), (float)(2 * r));
            return;
        }
        double a = Math.Atan2(dy, dx) * 180 / Math.PI, b = Math.Acos((r1 - r2) / d) * 180 / Math.PI;
        chemin.AddArc((float)(f.X1 - r1), (float)(f.Y1 - r1), (float)(2 * r1), (float)(2 * r1), (float)(a + b), (float)(360 - 2 * b));
        chemin.AddArc((float)(f.X2 - r2), (float)(f.Y2 - r2), (float)(2 * r2), (float)(2 * r2), (float)(a - b), (float)(2 * b));
        chemin.CloseFigure();
    }

    static LinearGradientBrush Degrade(Forme f, double h1, double h2, Color c)
    {
        var b = new LinearGradientBrush(new PointF(0, (float)h1 - 1), new PointF(0, (float)h2 + 1), c, c);
        b.InterpolationColors = new ColorBlend { Colors = new[] { C(Teinte.Mel(f.C, 0xFFFFFF, 0.1), 1), c, c }, Positions = new[] { 0f, 0.55f, 1f } }; return b;
    }

    void Une(Graphics g, Forme f, bool relief)
    {
        if (f.Alpha < 0.004) return;
        Color c = C(f.C, f.Alpha);
        if (f.G == Genre.Trait || f.G == Genre.Poly)
        {
            var p = new PointF[f.Pts.Length / 2];
            for (int i = 0; i < p.Length; i++) p[i] = new PointF((float)f.Pts[i * 2], (float)f.Pts[i * 2 + 1]);
            if (f.G == Genre.Poly && relief && f.Relief) { using (var b = Degrade(f, f.Haut, f.Bas, c)) g.FillPolygon(b, p); return; }
            if (f.G == Genre.Poly) { brosse.Color = c; g.FillPolygon(brosse, p); return; }
            plume.Color = c; plume.Width = (float)f.Largeur;
            if (f.Ferme) g.DrawPolygon(plume, p); else g.DrawLines(plume, p);
            return;
        }
        if (f.G == Genre.Texte)
        {
            chemin.Reset(); // texte tracé comme une forme : net sur fond transparent
            chemin.AddString(f.S, police, (int)FontStyle.Bold, (float)f.R1, new PointF((float)f.X1, (float)f.Y1), centre);
            brosse.Color = c; g.FillPath(brosse, chemin); return;
        }
        Tracer(f, 0);
        if (relief && f.Relief)
        {
            double h1 = f.G == Genre.Ellipse ? f.Y1 - f.R2 : Math.Min(f.Y1 - f.R1, f.Y2 - f.R2), h2 = f.G == Genre.Ellipse ? f.Y1 + f.R2 : Math.Max(f.Y1 + f.R1, f.Y2 + f.R2);
            if (f.Haut < f.Bas) { h1 = f.Haut; h2 = f.Bas; }
            using (var b = Degrade(f, h1, h2, c)) g.FillPath(b, chemin);
            return;
        }
        brosse.Color = c; g.FillPath(brosse, chemin);
    }

    public void Dispose() { brosse.Dispose(); plume.Dispose(); chemin.Dispose(); centre.Dispose(); police.Dispose(); }
}
