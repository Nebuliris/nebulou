using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

public enum Ears { Pointed, Floppy, Long, Round }
public enum Tail { Thin, Bushy, Stub, Curl }

public class Species
{
    public string Name, Color, Accent; // Accent : museau, bout de queue, ventre
    public Ears Ears; public Tail Tail; public string Extra = "";
    Species(string n, string c, string a, Ears e, Tail t, string x) { Name = n; Color = c; Accent = a; Ears = e; Tail = t; Extra = x; }

    public static readonly Species[] All = {
        new Species("Chat",   "#2A2A33", "#3B3B47", Ears.Pointed, Tail.Thin,  "whiskers"),
        new Species("Tigre",  "#EE8E32", "#FFF1DC", Ears.Round,   Tail.Thin,  "whiskers stripes"),
        new Species("Chien",  "#B9793F", "#F6E3C8", Ears.Floppy,  Tail.Curl,  ""),
        new Species("Renard", "#E2642B", "#FFF3E6", Ears.Pointed, Tail.Bushy, ""),
        new Species("Lapin",  "#CDBFB4", "#FFFFFF", Ears.Long,    Tail.Stub,  "whiskers"),
        new Species("Souris", "#9AA3AE", "#E3E6EA", Ears.Round,   Tail.Thin,  "whiskers bigears"),
        new Species("Ours",   "#80522F", "#D9B48B", Ears.Round,   Tail.Stub,  ""),
        new Species("Panda",  "#F7F7F4", "#26262B", Ears.Round,   Tail.Stub,  "panda"),
    };
    public static Species Find(string n) { foreach (var s in All) if (s.Name == n) return s; return All[0]; }
}

// Dessine l'animal en vectoriel. Origine = sol sous l'animal, environ 100 unités de haut.
public class PetRenderer
{
    class Part { public Geometry G; public Color C; public double Stroke; public bool Detail; public Matrix M; }
    readonly List<Part> parts = new List<Part>();
    Matrix m;
    Species sp; Color body, head, far, limb, accent, eye;
    double time, lookX, lookY;

    static Color Hex(string s) { return (Color)ColorConverter.ConvertFromString(s); }
    static Color Mix(Color a, Color b, double t)
    {
        return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
    }

    void Add(Geometry g, Color c, double stroke, bool detail) { parts.Add(new Part { G = g, C = c, Stroke = stroke, Detail = detail, M = m }); }
    void Oval(double x, double y, double rx, double ry, Color c, bool detail) { Add(new EllipseGeometry(new Point(x, y), rx, ry), c, 0, detail); }
    void Line(double x1, double y1, double x2, double y2, double w, Color c, bool detail) { Add(new LineGeometry(new Point(x1, y1), new Point(x2, y2)), c, w, detail); }
    void Curve(double w, Color c, bool detail, params double[] p)
    {
        var g = new StreamGeometry();
        using (var k = g.Open())
        {
            k.BeginFigure(new Point(p[0], p[1]), false, false);
            k.BezierTo(new Point(p[2], p[3]), new Point(p[4], p[5]), new Point(p[6], p[7]), true, true);
        }
        Add(g, c, w, detail);
    }
    void Triangle(Color c, bool detail, double x1, double y1, double x2, double y2, double x3, double y3)
    {
        var g = new StreamGeometry();
        using (var k = g.Open())
        {
            k.BeginFigure(new Point(x1, y1), true, true);
            k.LineTo(new Point(x2, y2), true, true); k.LineTo(new Point(x3, y3), true, true);
        }
        Add(g, c, 0, detail);
    }

    public void Draw(DrawingContext dc, Settings s, Engine e)
    {
        parts.Clear();
        m = Matrix.Identity;
        time = e.Time;
        sp = Species.Find(s.Animal);
        body = Hex(s.BodyColor == "" ? sp.Color : s.BodyColor);
        accent = Hex(sp.Accent); eye = Hex(s.EyeColor);
        bool dark = body.R + body.G + body.B < 200;
        head = s.Shading ? Mix(body, Colors.White, dark ? 0.09 : 0.14) : body;
        limb = sp.Extra == "panda" ? accent : body;
        far = s.Shading ? Mix(limb, Colors.Black, 0.22) : limb;

        double al = Math.Max(1, Math.Sqrt(e.AimX * e.AimX + (e.AimY + 65) * (e.AimY + 65)));
        lookX = e.AimX / al * 2.2; lookY = (e.AimY + 65) / al * 2;

        switch (e.Pose)
        {
            case Pose.Walk: Walk(e); break;
            case Pose.Roll: Curl(e); break;
            case Pose.Hold: Hang(e); break;
            case Pose.Dizzy: Dizzy(e); break;
            case Pose.Sleep: Sleep(e); break;
            default: Sit(e); break;
        }

        dc.PushTransform(new ScaleTransform(e.Facing, 1));
        if (s.OutlineWidth > 0)
        {
            Color oc = Hex(s.OutlineColor);
            foreach (var p in parts) if (!p.Detail) Paint(dc, p, oc, s.OutlineWidth * 2);
        }
        foreach (var p in parts) Paint(dc, p, p.C, 0);
        dc.Pop();
        Effects(dc, e);
    }

    static void Paint(DrawingContext dc, Part p, Color c, double grow)
    {
        var b = new SolidColorBrush(c);
        Pen pen = null;
        if (p.Stroke + grow > 0)
            pen = new Pen(b, p.Stroke + grow) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        dc.PushTransform(new MatrixTransform(p.M));
        dc.DrawGeometry(p.Stroke > 0 ? null : b, pen, p.G);
        dc.Pop();
    }

    void Head(double x, double y, double tilt, string eyes)
    {
        Matrix keep = m;
        var h = Matrix.Identity;
        h.Rotate(tilt); h.Translate(x, y); h.Append(keep);
        m = h;
        Color inner = Mix(Hex("#F29CA5"), head, 0.25);
        Color earC = sp.Extra == "panda" ? accent : head;
        double tw = Math.Sin(time * 1.3) > 0.985 ? 3 : 0; // petit tressaillement d'oreille
        switch (sp.Ears)
        {
            case Ears.Pointed:
                Triangle(earC, false, -24, -8, -20 - tw, -40, 0, -19); Triangle(earC, false, 24, -8, 22, -40, 3, -19);
                Triangle(inner, true, -19, -15, -17 - tw, -32, -7, -19); Triangle(inner, true, 20, -15, 19, -32, 9, -19);
                break;
            case Ears.Round:
                double r = sp.Extra.Contains("bigears") ? 14 : 9;
                Oval(-18 - r / 4, -17 - r / 4, r, r, earC, false); Oval(19 + r / 4, -17 - r / 4, r, r, earC, false);
                if (sp.Extra != "panda") { Oval(-18 - r / 4, -17 - r / 4, r * .55, r * .55, inner, true); Oval(19 + r / 4, -17 - r / 4, r * .55, r * .55, inner, true); }
                break;
            case Ears.Long:
                Curve(12, earC, false, -10, -16, -12, -30, -14, -42, -20 - tw, -48); Curve(12, earC, false, 10, -16, 12, -30, 13, -42, 14, -50);
                Curve(5, inner, true, -10, -18, -12, -30, -14, -40, -19 - tw, -46); Curve(5, inner, true, 10, -18, 12, -30, 13, -40, 14, -47);
                break;
        }
        Oval(0, 0, 27, 22, head, false);
        if (sp.Ears == Ears.Floppy)
        {
            Color ear = Mix(body, Colors.Black, 0.3);
            Curve(13, ear, false, -19, -15, -28, -12, -30, 0, -28 - tw, 9); Curve(13, ear, false, 21, -15, 29, -12, 31, 0, 29, 9);
        }
        if (sp.Extra.Contains("stripes"))
        {
            Color k = Hex("#3A2A22");
            Line(5, -20, 5, -13, 3.5, k, true); Line(-4, -19, -3, -13, 3, k, true); Line(14, -17, 12, -12, 3, k, true);
            Line(-25, 1, -18, 2, 3, k, true); Line(-23, 8, -17, 7, 3, k, true);
        }
        if (sp.Extra == "panda") { Oval(-6, -1, 9, 9.5, accent, true); Oval(17, -1, 7.5, 9.5, accent, true); }
        else Oval(7, 10, 13, 9, accent, true);

        Eye(-6, -2, eyes); Eye(16, -2, eyes);
        Oval(7, 6, 3.4, 2.4, sp.Name == "Chat" || sp.Name == "Lapin" || sp.Name == "Souris" ? Hex("#F08A96") : Hex("#2A2226"), true);
        Color mouth = sp.Name == "Chat" ? Hex("#8C8C9A") : Hex("#4A3A38");
        Curve(1.4, mouth, true, 7, 9, 7, 13, 2, 14, 1, 11); Curve(1.4, mouth, true, 7, 9, 7, 13, 12, 14, 13, 11);
        if (sp.Extra.Contains("whiskers"))
        {
            Color w = sp.Name == "Chat" ? Hex("#A9A9B8") : Hex("#6B5D58");
            Line(-13, 7, -29, 4, 1, w, true); Line(-13, 10, -28, 12, 1, w, true);
            Line(21, 7, 34, 4, 1, w, true); Line(21, 10, 33, 12, 1, w, true);
        }
        m = keep;
    }

    void Eye(double x, double y, string mode)
    {
        Color ink = Hex("#17171B");
        bool blink = mode == "open" && time % 4.1 < 0.13;
        Color lid = sp.Extra == "panda" || head.R + head.G + head.B < 260 ? eye : ink; // trait lisible sur le pelage
        if (mode == "closed" || blink) { Curve(2.4, lid, true, x - 5, y, x - 3, y + 4, x + 3, y + 4, x + 5, y); return; }
        if (mode == "dizzy") { Line(x - 4, y - 4, x + 4, y + 4, 2.6, lid, true); Line(x + 4, y - 4, x - 4, y + 4, 2.6, lid, true); return; }
        Oval(x, y, 6, 6.8, eye, true);
        Oval(x + lookX, y + lookY, 3, 4.4, ink, true);
        Oval(x + lookX + 1.1, y + lookY - 1.6, 1.1, 1.3, Colors.White, true);
    }

    // Queue de (x,y) vers (tx,ty) en passant près de (cx,cy)
    void DrawTail(double x, double y, double cx, double cy, double tx, double ty)
    {
        switch (sp.Tail)
        {
            case Tail.Stub: Oval(x - 1, y, 8, 8, sp.Extra == "panda" ? body : head, false); break;
            case Tail.Bushy:
                Curve(17, body, false, x, y, cx, cy, cx, cy, tx, ty); Oval(tx, ty, 7.5, 7.5, accent, true); break;
            case Tail.Curl:
                Curve(9, body, false, x, y, cx, cy, cx, cy, (x + tx) / 2, (y + ty) / 2); break;
            default:
                bool mouse = sp.Name == "Souris";
                Curve(mouse ? 4 : 8, mouse ? Hex("#E8A5A8") : body, false, x, y, cx, cy, cx, cy, tx, ty);
                if (sp.Extra.Contains("stripes")) Oval(tx, ty, 4, 4, Hex("#3A2A22"), true);
                break;
        }
    }

    void Stripes(double x, double y)
    {
        if (!sp.Extra.Contains("stripes")) return;
        for (int i = -1; i < 2; i++) Line(x + i * 11, y - 14 + Math.Abs(i) * 2, x + i * 11 - 2, y - 4, 3.6, Hex("#3A2A22"), true);
    }

    void Paw(Engine e, double x, double y)
    {
        double k = Math.Sin(Math.PI * (1 - e.SwatLeft / 0.3));
        double dx = e.AimX - x, dy = e.AimY - y, d = Math.Max(1, Math.Sqrt(dx * dx + dy * dy)), r = Math.Min(d, 58) * k;
        Line(x, y, x + dx / d * r, y + dy / d * r, 11, sp.Extra == "panda" ? accent : head, false);
    }

    void Walk(Engine e)
    {
        double a = Math.Sin(e.Phase), b = Math.Cos(e.Phase), bob = Math.Abs(a) * 2.5;
        Leg(-17, -a, -b, far); Leg(21, a, b, far);
        DrawTail(-27, -36 - bob, -52, -40, -48 + a * 4, -72);
        Oval(0, -33 - bob, 33, 17, body, false);
        Stripes(-6, -33 - bob);
        Leg(-23, a, b, limb);
        if (e.SwatLeft <= 0) Leg(16, -a, -b, limb); 
        Head(29, -56 - bob, a * 2, "open");
        if (e.SwatLeft > 0) Paw(e, 18, -34);
    }

    void Leg(double x, double swing, double lift, Color c) { Line(x, -26, x + swing * 11, -5 - Math.Max(0, lift) * 6, 10, c, false); }

    void Sit(Engine e)
    {
        double sway = Math.Sin(time * 2.2), br = Math.Sin(time * 2) * 0.6;
        DrawTail(-22, -9, -44, -2, -56, -14 - sway * 7);
        Line(20, -30, 21, -5, 10, far, false);
        Oval(-5, -20, 25, 20, body, false);
        Oval(5, -35, 18 + br, 25, body, false);
        if (sp.Extra != "panda") Oval(11, -33, 9, 14, sp.Name == "Chat" ? body : accent, true);
        Stripes(-12, -20);
        Line(-8, -5, 4, -5, 10, limb, false);
        if (e.SwatLeft <= 0) Line(11, -30, 12, -5, 10, limb, false);
        Head(9, -66 + br, 0, "open");
        if (e.SwatLeft > 0) Paw(e, 12, -34);
    }

    void Sleep(Engine e)
    {
        double br = Math.Sin(time * 1.6) * 1.5;
        Oval(-4, -19 - br / 2, 35, 19 + br / 2, body, false);
        Stripes(-12, -21);
        Line(8, -5, 22, -5, 10, limb, false);
        Head(22, -22 - br / 2, 10, "closed");
        DrawTail(-34, -12, -30, 0, 2, -5);
    }

    void Curl(Engine e)
    {
        Matrix keep = m;
        m.RotateAt(e.RollAngle * e.Facing, 0, -31);
        Oval(0, -31, 31, 31, body, false);
        Stripes(-10, -44);
        Line(-14, -9, -4, -12, 11, limb, false);
        Line(18, -10, 8, -14, 11, limb, false);
        Head(3, -30, 25, "closed");
        m = keep;
    }

    void Hang(Engine e)
    {
        Matrix keep = m;
        m.RotateAt(e.Swing * e.Facing, 0, -Engine.Grip);
        double k = Math.Sin(time * 6) * 3;
        DrawTail(-6, -18, -22, -8, -26 + k, 14);
        Line(-8, -20, -10 + k, 2, 10, far, false);
        Line(8, -20, 10 + k, 2, 10, limb, false);
        Oval(0, -38, 17, 27, body, false);
        if (sp.Extra != "panda" && sp.Name != "Chat") Oval(2, -36, 9, 16, accent, true);
        Line(-14, -54, -5, -Engine.Grip, 10, far, false);
        Line(16, -54, 6, -Engine.Grip, 10, limb, false);
        Head(0, -72, -4, "open");
        m = keep;
    }

    void Dizzy(Engine e)
    {
        double t = Engine.DizzyTime - e.DizzyLeft;
        Matrix keep = m;
        if (t < 0.9) m.RotateAt(Math.Sin(t * 14) * 11, 0, 0);
        if (t < 0.9)
        {
            DrawTail(-22, -9, -44, -2, -56, -14);
            Line(20, -30, 21, -5, 10, far, false);
            Oval(-5, -20, 25, 20, body, false); Oval(5, -35, 18, 25, body, false);
            Line(11, -30, 12, -5, 10, limb, false);
            Head(9, -66, Math.Sin(t * 14) * 9, "dizzy");
        }
        else // sur le dos, pattes en l'air
        {
            double k = Math.Sin(time * 9) * 2;
            DrawTail(-32, -10, -48, -4, -60, -8);
            Line(-18, -22, -24 + k, -46, 10, far, false); Line(12, -22, 8 - k, -47, 10, far, false);
            Oval(-5, -19, 33, 18, body, false);
            Line(-12, -22, -12 - k, -47, 10, limb, false); Line(18, -22, 19 + k, -46, 10, limb, false);
            Head(33, -23, 62, "dizzy");
        }
        m = keep;
    }

    static readonly Typeface Face = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    void Effects(DrawingContext dc, Engine e)
    {
        var edge = new Pen(Brushes.White, 3) { LineJoin = PenLineJoin.Round };
        if (e.Pose == Pose.Sleep)
            for (int i = 0; i < 3; i++)
            {
                double t = (e.SleepFor / 2.7 + i / 3.0) % 1;
                if (e.SleepFor < i * 0.9) continue;
                
#pragma warning disable 618
                var z = new FormattedText("z", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, 12 + t * 12, Brushes.Black)
                    .BuildGeometry(new Point(e.Facing * (30 + t * 22 + Math.Sin(t * 7) * 4) - 5, -62 - t * 48));
#pragma warning restore 618
                dc.PushOpacity(Math.Sin(t * Math.PI));
                dc.DrawGeometry(null, edge, z); dc.DrawGeometry(new SolidColorBrush(Hex("#3F6C8F")), null, z);
                dc.Pop();
            }
        if (e.Pose == Pose.Dizzy)
        {
            bool down = Engine.DizzyTime - e.DizzyLeft >= 0.9;
            double cx = e.Facing * (down ? 36 : 9), cy = down ? -62 : -108;
            for (int i = 0; i < 4; i++)
            {
                double a = time * 4 + i * Math.PI / 2;
                var g = new StreamGeometry();
                using (var k = g.Open())
                    for (int j = 0; j < 10; j++)
                    {
                        double r = j % 2 == 0 ? 7 : 3, b = -Math.PI / 2 + j * Math.PI / 5;
                        var p = new Point(cx + Math.Cos(a) * 26 + Math.Cos(b) * r, cy + Math.Sin(a) * 7 + Math.Sin(b) * r);
                        if (j == 0) k.BeginFigure(p, true, true); else k.LineTo(p, true, true);
                    }
                dc.DrawGeometry(null, edge, g); dc.DrawGeometry(new SolidColorBrush(Hex("#F2B632")), null, g);
            }
        }
    }
}

public class PetElement : FrameworkElement
{
    // Zone de dessin en unités, avec le sol à (150, 190)
    public const double W = 300, H = 230, GX = 150, GY = 190;
    public Settings Settings; public Engine Engine = new Engine(); public double Zoom = 1;
    readonly PetRenderer r = new PetRenderer();
    protected override void OnRender(DrawingContext dc)
    {
        dc.PushTransform(new MatrixTransform(Zoom, 0, 0, Zoom, GX * Zoom, GY * Zoom));
        r.Draw(dc, Settings, Engine);
        dc.Pop();
    }
}
