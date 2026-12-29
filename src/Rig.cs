using System;
using System.Collections.Generic;

// Couleurs manipulées comme des entiers 0xRRGGBB
public static class Teinte
{
    public static int Hex(string s) { return Convert.ToInt32(s.Substring(1), 16); }
    public static string Texte(int c) { return "#" + c.ToString("X6"); }
    public static int Mel(int a, int b, double t) { return Can(a, b, 16, t) << 16 | Can(a, b, 8, t) << 8 | Can(a, b, 0, t); }
    static int Can(int a, int b, int d, double t) { int x = a >> d & 255, y = b >> d & 255; return (int)Math.Floor(x + (y - x) * t + 0.5); }
    public static double Lum(int c) { return (c >> 16 & 255) * 0.3 + (c >> 8 & 255) * 0.59 + (c & 255) * 0.11; }
}

public enum Genre { Capsule, Ellipse, Trait, Poly, Texte }

// Une forme à peindre. Capsule : cercles (X1,Y1,R1) et (X2,Y2,R2). Ellipse : centre (X1,Y1), rayons R1 et R2.
public class Forme
{
    public Genre G; public double X1, Y1, R1, X2, Y2, R2, Angle, Largeur, Alpha = 1, Haut, Bas; public int C;
    public bool Ext, Relief, Ferme; public double[] Pts; public string S;
    public Forme Copie() { return (Forme)MemberwiseClone(); }
}

public struct V3 { public double X, Y, D; public V3(double x, double y, double d) { X = x; Y = y; D = d; } }

public class OptionsRig
{
    public double Temps, ViseeX, ViseeY, RegardLacet, Volume = 0.5; public bool Visee, Relief = true;
    public int Pelage = -1, Yeux = -1, Accent = 0xF2674A;
}

// Squelette simplifié en 3D : place les parties du corps, les projette et rend la liste des formes, du fond vers l'avant.
// f = vers l'avant de l'animal, l = vers sa gauche, z = vers le haut. Même calcul que construire() dans site/js/moteur.js.
public class Rig
{
    const double RAD = Math.PI / 180;
    static readonly double CP = Math.Cos(18 * RAD), SP = Math.Sin(18 * RAD);
    class Morceau { public Forme F; public int[] O; public double U; } // O : les groupes traversés ; U : le rang dans le premier
    class Groupe { public readonly List<Morceau> T = new List<Morceau>(); // le groupe et ce qui dépasse déjà devant lui
        public double Prof, X, Y; public int N, Bloc; // Bloc : 1 cou, 2 torse, 3 tête, 0 patte, -1 queue ; X, Y : du corps vers le bout
        public List<Forme> F = new List<Forme>(24); }

    public readonly List<Forme> Formes = new List<Forme>(120), Effets = new List<Forme>(24);
    public Forme Ombre; public double Prise;

    readonly List<Groupe> groupes = new List<Groupe>();
    Animal A; double[] P; OptionsRig o; double cap;
    double cf, sf, cc, sc, cy, sy, cb, sb, eX, eY, cF, cZ, bX, bY, c0p; // corps
    double cl, sl, ct, st, ci, si, cInc, sInc, larg, hx, hy, tr;         // tête
    double as_, co, bo, pe, de, viseX, viseY, ha, epl;
    readonly List<V3> frappes = new List<V3>(2); // bout de la patte qui frappe ; D = direction du coup

    static double Lerp(double a, double b, double t) { return a + (b - a) * t; }
    static double Borne(double v, double a, double b) { return Math.Max(a, Math.Min(b, v)); }
    double Mix(double d, double a, double c, double b, double p) { return d * de + a * as_ + c * co + b * bo + p * pe; }

    // Direction locale -> écran (x, y vers le bas) et profondeur (positive = vers nous)
    V3 Dir(double f, double l, double z)
    {
        double f1 = f * cf - z * sf, z1 = f * sf + z * cf;
        double l2 = l * cc - z1 * sc, z2 = l * sc + z1 * cc;
        double x = f1 * cy + l2 * sy, d = f1 * sy - l2 * cy, y = -z2 * CP + d * SP;
        return new V3(x * cb - y * sb, x * sb + y * cb, d * CP + z2 * SP);
    }
    V3 Pt(double f, double l, double z) { V3 d = Dir(f - cF, l, z - cZ); return new V3((bX + d.X) * eX, (bY + d.Y) * eY, c0p + d.D); }
    V3 Td(double f, double l, double z)
    {
        double l0 = l * ci - z * si, z0 = l * si + z * ci, f1 = f * ct - z0 * st, z1 = f * st + z0 * ct;
        return Dir(f1 * cl - l0 * sl, f1 * sl + l0 * cl, z1);
    }
    V3 Sph(double az, double el) { return Td(Math.Cos(el * RAD) * Math.Cos(az * RAD), Math.Cos(el * RAD) * Math.Sin(az * RAD), Math.Sin(el * RAD)); }
    V3 Etire(V3 d) { double u = (d.X * cInc + d.Y * sInc) * (larg - 1); return new V3(d.X + u * cInc, d.Y + u * sInc, d.D); }
    V3 Sur(V3 d, double r) { V3 e = Etire(d); return new V3(hx + e.X * r, hy + e.Y * r, d.D); }
    V3 Loc(double x0, double y0, double x, double y) { return new V3(x0 + x * cInc - y * sInc, y0 + x * sInc + y * cInc, 0); }

    List<Forme> NouveauGroupe(double prof, int bloc, double x, double y) { var g = new Groupe { Prof = prof, N = groupes.Count, Bloc = bloc, X = x, Y = y }; groupes.Add(g); return g.F; }
    static void Capsule(List<Forme> g, V3 a, double ra, V3 b, double rb, int c, bool ext, bool relief)
    { g.Add(new Forme { G = Genre.Capsule, X1 = a.X, Y1 = a.Y, R1 = ra, X2 = b.X, Y2 = b.Y, R2 = rb, C = c, Ext = ext, Relief = relief }); }
    static void Ellipse(List<Forme> g, double x, double y, double rx, double ry, double ang, int c, bool ext = false, bool relief = false, double alpha = 1)
    { g.Add(new Forme { G = Genre.Ellipse, X1 = x, Y1 = y, R1 = rx, R2 = ry, Angle = ang, C = c, Ext = ext, Relief = relief, Alpha = alpha }); }
    static void Trait(List<Forme> g, double[] pts, double w, int c, double alpha = 1, bool ferme = false)
    { g.Add(new Forme { G = Genre.Trait, Pts = pts, Largeur = w, C = c, Alpha = alpha, Ferme = ferme }); }
    static void Pastille(List<Forme> g, double x, double y, double r, V3 d, double angle, int c)
    {
        if (d.D < 0) return;
        double ca = Math.Cos(angle), sa = Math.Sin(angle);
        Ellipse(g, x + r * ca * d.X, y + r * ca * d.Y, Math.Max(0.01, r * sa * d.D), r * sa, Math.Atan2(d.Y, d.X), c);
    }
    /* ---------- Passages progressifs devant / derrière ----------
       Une partie qui passe devant une autre se découvre peu à peu, de son bout vers son attache : rien ne saute. */
    static void Etendue(Forme f, double nx, double ny, ref double a, ref double b) // place occupée le long d'une direction
    {
        if (f.G == Genre.Ellipse)
        {
            double c = nx * Math.Cos(f.Angle) + ny * Math.Sin(f.Angle), q = ny * Math.Cos(f.Angle) - nx * Math.Sin(f.Angle), m = f.X1 * nx + f.Y1 * ny, e = Math.Sqrt(f.R1 * f.R1 * c * c + f.R2 * f.R2 * q * q);
            a = Math.Min(a, m - e); b = Math.Max(b, m + e);
        }
        else if (f.G == Genre.Capsule)
        {
            double u = f.X1 * nx + f.Y1 * ny, v = f.X2 * nx + f.Y2 * ny;
            a = Math.Min(a, Math.Min(u - f.R1, v - f.R2)); b = Math.Max(b, Math.Max(u + f.R1, v + f.R2));
        }
        else for (int i = 0; i < f.Pts.Length; i += 2) { double u = f.Pts[i] * nx + f.Pts[i + 1] * ny; a = Math.Min(a, u); b = Math.Max(b, u); }
    }
    static void Point(List<double> p, double x, double y) { p.Add(x); p.Add(y); }
    static double[] Polygone(Forme f)
    {
        var p = new List<double>(84);
        if (f.G == Genre.Ellipse)
        {
            double c = Math.Cos(f.Angle), s = Math.Sin(f.Angle);
            for (int i = 0; i < 40; i++) { double t = i * Math.PI / 20, x = f.R1 * Math.Cos(t), y = f.R2 * Math.Sin(t); Point(p, f.X1 + x * c - y * s, f.Y1 + x * s + y * c); }
            return p.ToArray();
        }
        double dx = f.X2 - f.X1, dy = f.Y2 - f.Y1, d = Math.Sqrt(dx * dx + dy * dy);
        if (d <= Math.Abs(f.R1 - f.R2) + 0.01)
        {
            bool g = f.R1 > f.R2; double x = g ? f.X1 : f.X2, y = g ? f.Y1 : f.Y2, q = g ? f.R1 : f.R2;
            for (int i = 0; i < 40; i++) Point(p, x + q * Math.Cos(i * Math.PI / 20), y + q * Math.Sin(i * Math.PI / 20));
            return p.ToArray();
        }
        double a = Math.Atan2(dy, dx), b = Math.Acos((f.R1 - f.R2) / d);
        for (int i = 0; i <= 20; i++) { double t = a + b + (2 * Math.PI - 2 * b) * i / 20; Point(p, f.X1 + f.R1 * Math.Cos(t), f.Y1 + f.R1 * Math.Sin(t)); }
        for (int i = 0; i <= 20; i++) { double t = a - b + 2 * b * i / 20; Point(p, f.X2 + f.R2 * Math.Cos(t), f.Y2 + f.R2 * Math.Sin(t)); }
        return p.ToArray();
    }
    static void Couper(List<Forme> sortie, Forme f, double nx, double ny, double c) // garde le côté où x * nx + y * ny > c
    {
        double e0 = 1e9, e1 = -1e9; Etendue(f, nx, ny, ref e0, ref e1); c += 1e-6; // un point pile sur la coupe est du côté caché, quel que soit l'arrondi
        if (e1 <= c) return;
        if (e0 >= c - 2e-6) { Forme n = f.Copie(); n.Ext = false; sortie.Add(n); return; }
        bool ligne = f.G == Genre.Trait; double[] p = ligne || f.G == Genre.Poly ? f.Pts : Polygone(f); int m = p.Length / 2; var q = new List<double>(p.Length + 4);
        for (int i = 0; i < m; i++)
        {
            double ax = p[i * 2], ay = p[i * 2 + 1], u = ax * nx + ay * ny - c;
            if (u > 0) Point(q, ax, ay);
            if (ligne && i == m - 1) break;
            int j = (i + 1) % m; double bx = p[j * 2], by = p[j * 2 + 1], v = bx * nx + by * ny - c;
            if (u > 0 != v > 0)
            {
                double t = u / (u - v); Point(q, ax + (bx - ax) * t, ay + (by - ay) * t);
                if (ligne && u > 0) { if (q.Count > 2) Trait(sortie, q.ToArray(), f.Largeur, f.C, f.Alpha); q.Clear(); }
            }
        }
        if (ligne) { if (q.Count > 2) Trait(sortie, q.ToArray(), f.Largeur, f.C, f.Alpha); return; }
        var v2 = new List<double>(q.Count); // deux points presque confondus feraient déraper le tracé
        for (int i = 0; i < q.Count; i += 2) if (v2.Count == 0 || Loin(q[i], q[i + 1], v2[v2.Count - 2], v2[v2.Count - 1])) Point(v2, q[i], q[i + 1]);
        while (v2.Count > 2 && !Loin(v2[0], v2[1], v2[v2.Count - 2], v2[v2.Count - 1])) v2.RemoveRange(v2.Count - 2, 2);
        q = v2;
        if (q.Count <= 4) return;
        double h1 = f.Haut, h2 = f.Bas;
        if (!(h1 < h2)) { bool l = f.G == Genre.Ellipse; h1 = l ? f.Y1 - f.R2 : Math.Min(f.Y1 - f.R1, f.Y2 - f.R2); h2 = l ? f.Y1 + f.R2 : Math.Max(f.Y1 + f.R1, f.Y2 + f.R2); }
        sortie.Add(new Forme { G = Genre.Poly, Pts = q.ToArray(), C = f.C, Alpha = f.Alpha, Relief = f.Relief, Haut = h1, Bas = h2 });
    }
    static bool Loin(double ax, double ay, double bx, double by) { return Math.Abs(ax - bx) + Math.Abs(ay - by) > 0.2; }
    // Droite qui découvre une partie devant un obstacle. k : 0 cachée, 1 entièrement devant
    class Droite { public double Nx, Ny, C, B, P0, P1; }
    static Droite Tracer(List<Forme> formes, double x, double y, double k, List<Forme> obstacle)
    {
        double n = Math.Sqrt(x * x + y * y); if (k <= 0 || n < 1e-6) return null;
        double nx = x / n, ny = y / n, a0 = 1e9, a1 = -1e9, b0 = 1e9, b1 = -1e9, p0 = 1e9, p1 = -1e9;
        foreach (var f in formes) Etendue(f, nx, ny, ref a0, ref a1);
        foreach (var f in obstacle) if (f.Ext) { Etendue(f, nx, ny, ref b0, ref b1); Etendue(f, -ny, nx, ref p0, ref p1); }
        double h = Math.Min(a1, b1);
        return h > b0 ? new Droite { Nx = nx, Ny = ny, C = Lerp(h + 4, b0, k), B = b1, P0 = p0, P1 = p1 } : null;
    }
    static List<Forme> Tour(List<Forme> l, double x, double y, double c) { var b = new List<Forme>(l.Count); foreach (var f in l) Couper(b, f, x, y, c); return b; }
    static List<Forme> Trancher(List<Forme> formes, Droite d, double u) // u : rang de la forme, de 0 (dessous) à 2 (dessus). Chacune dépasse un peu celle qu'elle recouvre : pas de fine ligne à la coupe
    {
        double e = u * 2; var a = Tour(formes, d.Nx, d.Ny, d.C - e); // puis seulement à hauteur de l'obstacle
        return Tour(Tour(Tour(a, -d.Nx, -d.Ny, -d.B - e), -d.Ny, d.Nx, d.P0 - e), d.Ny, -d.Nx, -d.P1 - e);
    }
    static void Decouvrir(List<Forme> sortie, List<Forme> formes, double x, double y, double k, List<Forme> obstacle)
    {
        Droite d = Tracer(formes, x, y, k, obstacle); if (d == null) return;
        for (int i = 0; i < formes.Count; i++) sortie.AddRange(Trancher(new List<Forme>(1) { formes[i] }, d, (i + 1.0) / formes.Count));
    }
    // Bande peinte sur une surface ronde, entre deux bords : elle s'affine avec la perspective et s'arrête là où la surface tourne
    struct Bord { public double X1, Y1, X2, Y2, V; public Bord(double a, double b, double c, double d, double v) { X1 = a; Y1 = b; X2 = c; Y2 = d; V = v; } }
    static void FinRuban(List<Forme> g, List<double> a, List<double> b, int c)
    {
        if (a.Count > 2) { for (int i = b.Count - 2; i >= 0; i -= 2) Point(a, b[i], b[i + 1]); g.Add(new Forme { G = Genre.Poly, Pts = a.ToArray(), C = c, Alpha = 1 }); }
        a.Clear(); b.Clear();
    }
    static void Ruban(List<Forme> g, Bord[] bords, int c) // V : visible si > 0
    {
        List<double> a = new List<double>(108), b = new List<double>(54);
        for (int i = 0; i < bords.Length; i++)
        {
            Bord p = bords[i]; double u = p.V;
            if (i > 0)
            {
                Bord q = bords[i - 1]; double v = q.V;
                if (u > 0 != v > 0) { double t = v / (v - u); Point(a, Lerp(q.X1, p.X1, t), Lerp(q.Y1, p.Y1, t)); Point(b, Lerp(q.X2, p.X2, t), Lerp(q.Y2, p.Y2, t)); if (v > 0) FinRuban(g, a, b, c); }
            }
            if (u > 0) { Point(a, p.X1, p.Y1); Point(b, p.X2, p.Y2); }
        }
        FinRuban(g, a, b, c);
    }

    V3 Frappe(int cote, V3 e, V3 pied, double coup, double portee)
    {
        if (coup <= 0.001) return pied;
        V3 v = Dir(0, cote, 0);
        double dx = viseX + v.X * 14 - e.X, dy = viseY + v.Y * 14 - cote * 5 - e.Y, d = Math.Max(1, Math.Sqrt(dx * dx + dy * dy)), r = Math.Min(d, portee);
        if (coup > 0.5) frappes.Add(new V3(e.X + dx / d * r, e.Y + dy / d * r, Math.Atan2(dy, dx)));
        return new V3(Lerp(pied.X, e.X + dx / d * r, coup), Lerp(pied.Y, e.Y + dy / d * r, coup), pied.D);
    }

    public void Construire(Animal animal, double[] pose, double capDeg, OptionsRig options)
    {
        A = animal; P = pose; cap = capDeg; o = options;
        groupes.Clear(); frappes.Clear(); Formes.Clear(); Effets.Clear();
        bool ar = A.Araignee;
        int kPelage = o.Pelage >= 0 ? o.Pelage : A.Pelage;
        int kTete = o.Pelage >= 0 || A.Tete < 0 ? kPelage : A.Tete;
        if (A.Tete < 0 || o.Pelage >= 0) kTete = Teinte.Mel(kTete, 0xFFFFFF, Teinte.Lum(kTete) < 70 ? 0.1 : 0.08);
        int kPattes = A.Pattes >= 0 ? A.Pattes : kPelage, kMembres = A.Membres >= 0 ? A.Membres : kPelage, kOreilles = A.COreilles >= 0 ? A.COreilles : kTete;
        int kQueue = A.CQueue >= 0 ? A.CQueue : kPelage, kBout = A.CBout >= 0 ? A.CBout : kQueue, kYeux = o.Yeux >= 0 ? o.Yeux : A.Yeux;
        int kTrait = Teinte.Lum(kTete) < 80 ? 0xD9D9E2 : 0x3B2F2E;

        double R = A.Croupe, Q = A.Poitrail, L = A.Longueur, H = A.HautPattes, ep = A.Epaisseur, ec = A.Ecart;
        as_ = P[Canal.Assis]; co = P[Canal.Couche]; bo = P[Canal.Boule]; pe = P[Canal.Pendu]; de = Math.Max(0, 1 - as_ - co - bo - pe);
        double Rb = (R + Q) * 0.5 * (ar ? 1.25 : 1.4);

        // Torse : deux sphères, croupe et poitrail
        double La = Math.Min(L, 38); // assis, un animal long se tasse
        double ruF, ruZ, chF, chZ;
        if (ar)
        {
            ruF = Mix(-L * 0.5, -L * 0.5, -L * 0.5, -3, -3); chF = Mix(L * 0.25, L * 0.25, L * 0.25, 3, 2);
            ruZ = Mix(H + R * 0.7, H * 0.62 + R * 0.7, R * 0.92, Rb, H + R * 0.8); chZ = Mix(H + Q, H * 0.62 + Q, Q + 1, Rb, H + R + L * 0.75);
        }
        else
        {
            ruF = Mix(-L / 2, -La * 0.3, -L * 0.45, -3, -3); chF = Mix(L / 2, La * 0.12, L * 0.45, 3, 2);
            ruZ = Mix(H + R * 0.92, R * 0.95, R * 0.92, Rb, H + R + 2); chZ = Mix(H + Q * 0.98, R * 0.95 + La * 0.54, Q * 0.92, Rb, H + R + L * 0.95);
        }
        double haut = P[Canal.Haut], av = P[Canal.Avant];
        // Le dos s'étire ou se ramasse, en gardant à peu près son volume ; hanches et épaules se balancent
        double et = P[Canal.Etire] * L * 0.5, vol = 1 - P[Canal.Etire] * 0.22; ha = P[Canal.Hanche]; epl = P[Canal.Epaule];
        ruF -= et; chF += et;
        ruF += av; chF += av; ruZ += haut + P[Canal.CroupeZ] * H; chZ += haut + P[Canal.PoitrailZ] * H;
        double gonfle = 1 + P[Canal.Souffle] * 0.018, rR = Lerp(R * (ar ? 1 : 1 + 0.12 * as_), Rb, bo) * gonfle * vol, rQ = Lerp(Q, Rb, bo) * gonfle * vol;

        tr = A.TRayon;
        double hF = Mix(chF - av + A.TAvant, chF - av + A.TAvant * 0.55, chF - av + A.TAvant * 0.9, Rb * 0.42, chF - av + A.TAvant * 0.4) + av + P[Canal.TeteF];
        double hZ = Mix(chZ - haut + A.THaut, chZ - haut + A.THaut * 1.08, Math.Max(tr * 0.95, chZ - haut + A.THaut * 0.5), Rb * 1.02, chZ - haut + A.THaut * 0.75) + haut + P[Canal.TeteZ];
        double griffeZ = Lerp(chZ + A.THaut * 0.75, H + R + L * 0.95 + A.THaut * 0.75, pe) + tr + 15;

        // Rotation commune du corps. Il tombe toujours les pattes vers nous, qu'il regarde à gauche ou à droite.
        double flip = P[Canal.Flip] * RAD, cote = P[Canal.Cote] * RAD * (Math.Cos(cap * RAD) < -1e-6 ? -1 : 1), yaw = (cap + P[Canal.Tour]) * RAD, bal = P[Canal.Balance] * RAD;
        cF = (ruF + chF) / 2; cZ = (ruZ + chZ) / 2;
        double rm = Math.Max(R, Q), penche = Math.Min(1, 1 - Math.Cos(cote)), pZ = cZ + (haut + rm * 0.95 - cZ) * penche;
        cf = Math.Cos(flip); sf = Math.Sin(flip); cc = Math.Cos(cote); sc = Math.Sin(cote); cy = Math.Cos(yaw); sy = Math.Sin(yaw);
        cb = Math.Cos(bal); sb = Math.Sin(bal); eX = 1 + P[Canal.Ecrase] * 0.5; eY = 1 - P[Canal.Ecrase];
        double pvY = -griffeZ * CP, c0x = cF * cy, c0d = cF * sy, c0y = -pZ * CP + c0d * SP;
        c0p = c0d * CP + pZ * SP;
        bX = c0x * cb - (c0y - pvY) * sb; bY = pvY + c0x * sb + (c0y - pvY) * cb;
        viseX = o.Visee ? o.ViseeX : Math.Cos(cap * RAD) * 60 + 6; viseY = o.Visee ? o.ViseeY : -46;

        V3 ru = Pt(ruF, ha, ruZ), ch = Pt(chF, epl, chZ), hd = Pt(hF, epl * 0.6, hZ);
        var torse = NouveauGroupe((ru.D + ch.D) / 2, 2, 0, 0);
        double aF = chF - ruF, aZ = chZ - ruZ, an0 = Math.Max(1e-6, Math.Sqrt(aF * aF + aZ * aZ)); aF /= an0; aZ /= an0;
        // Cou : une articulation entre les épaules et la tête. Dessiné derrière elles, il comble seulement le creux.
        if (!ar)
        {
            double rn = Math.Min(Q, tr) * 0.76; V3 bas = Pt(chF - Q * 0.1, epl, chZ + Q * 0.2), mi = Pt(Lerp(chF, hF, 0.42) - 1.5, epl * 0.8, Lerp(chZ, hZ, 0.5));
            var cou = NouveauGroupe(Math.Min(ru.D + ch.D, 2 * hd.D) / 2 - 1, 1, 0, 0);
            Capsule(cou, bas, rQ * 0.86, mi, rn, kPelage, true, false); Capsule(cou, mi, rn, hd, rn, kPelage, true, false);
        }
        // Colonne en plusieurs vertèbres : dos > 0 l'arrondit, dos < 0 la creuse
        double dos = ar ? 0 : P[Canal.Dos] * Math.Min(1.2, L / 34), h0 = 1e9, h1 = -1e9; int nv = ar ? 1 : 6; var ve = new V3[nv + 1]; ve[0] = ru; ve[nv] = ch;
        for (int i = 1; i < nv; i++) { double u = (double)i / nv, b = 4 * u * (1 - u) * dos; ve[i] = Pt(Lerp(ruF, chF, u) - aZ * b, Lerp(ha, epl, u), Lerp(ruZ, chZ, u) + aF * b); }
        for (int i = 0; i <= nv; i++) { double r = Lerp(rR, rQ, (double)i / nv); h0 = Math.Min(h0, ve[i].Y - r); h1 = Math.Max(h1, ve[i].Y + r); }
        for (int i = 0; i < nv; i++)
        {
            Capsule(torse, ve[i], Lerp(rR, rQ, (double)i / nv), ve[i + 1], Lerp(rR, rQ, (i + 1.0) / nv), kPelage, true, true);
            Forme f = torse[torse.Count - 1]; f.Haut = h0; f.Bas = h1; // un seul dégradé pour tout le dos
        }
        if (A.Ventre != 0)
        {
            V3 d = Dir(aZ * 0.9 + aF * 0.45, 0, -aF * (0.9 - 0.6 * as_) + aZ * 0.05); double n2 = Math.Sqrt(d.X * d.X + d.Y * d.Y + d.D * d.D);
            Pastille(torse, ch.X, ch.Y, rQ, new V3(d.X / n2, d.Y / n2, d.D / n2), A.Ventre * RAD, A.Clair);
        }
        foreach (var m in A.Motifs)
        {
            if (m.Tete) continue;
            int coul = m.Couleur >= 0 ? m.Couleur : A.CMotif;
            if (m.Type == "rayures")
            {
                for (int i = 0; i < m.Nombre; i++)
                {
                    double u = m.Nombre > 1 ? 0.02 + 0.96 * i / (m.Nombre - 1) : 0.5, r = Lerp(rR, rQ, u) - 0.3, plie = 4 * u * (1 - u) * dos;
                    double F = Lerp(ruF, chF, u) - aZ * plie, Y = Lerp(ha, epl, u), Z = Lerp(ruZ, chZ, u) + aF * plie; var bords = new Bord[25];
                    double pn = 4 * (1 - 2 * u) * dos / an0, pm = Math.Sqrt(1 + pn * pn), tF = (aF - aZ * pn) / pm, tZ = (aZ + aF * pn) / pm; // la rayure suit la courbe du dos
                    for (int j = 0; j <= 24; j++)
                    {
                        double t = j / 12.0 - 1, an = t * m.Angle * RAD, s = Math.Sin(an), k = Math.Cos(an), nf = -tZ * k, nz = tF * k, w = m.Epaisseur * 0.5 * Math.Sqrt(1 - t * t * t * t);
                        V3 p = Pt(F + nf * r - tF * w, Y + s * r, Z + nz * r - tZ * w), q = Pt(F + nf * r + tF * w, Y + s * r, Z + nz * r + tZ * w);
                        double qx = (p.X + q.X) / 2, qy = (p.Y + q.Y) / 2, qd = (p.D + q.D) / 2, cache = 1e9; // distance à la vertèbre qui cache le plus ce point
                        for (int l = 0; l <= nv; l++) { double x = qx - ve[l].X, y = qy - ve[l].Y, d = Math.Max(0, qd - ve[l].D); cache = Math.Min(cache, Math.Sqrt(x * x + y * y + d * d) - Lerp(rR, rQ, l / (double)nv)); }
                        bords[j] = new Bord(p.X, p.Y, q.X, q.Y, Math.Min((Dir(nf, s, nz).D - 0.05) * r, cache + 1.5));
                    }
                    Ruban(torse, bords, coul);
                }
            }
            else
            {
                double an = m.Azimut * RAD, k = Math.Cos(an), plie = 4 * m.U * (1 - m.U) * dos; V3 q = Pt(Lerp(ruF, chF, m.U) - aZ * plie, Lerp(ha, epl, m.U), Lerp(ruZ, chZ, m.U) + aF * plie);
                Pastille(torse, q.X, q.Y, Lerp(rR, rQ, m.U), Dir(-aZ * k, Math.Sin(an), aF * k), m.Rayon * RAD, coul);
            }
        }

        if (ar) PattesAraignee(chF, chZ, ruF, ruZ, Rb, griffeZ, haut, hd, kMembres, kPattes);
        else PattesQuadrupede(chF, chZ, ruF, ruZ, Rb, griffeZ, haut, av, kMembres, kPattes);
        if (A.Queue != null) DessinerQueue(ruF, ruZ, haut, penche, kQueue, kBout);
        Visage(hd, (ru.X + ch.X) / 2, (ru.Y + ch.Y) / 2, penche, kTete, kOreilles, kYeux, kTrait);

        groupes.Sort(delegate(Groupe a, Groupe b) { int c = a.Prof.CompareTo(b.Prof); return c != 0 ? c : a.N - b.N; });
        var masse = new List<Forme>(); // la tête et le torse comptent comme un seul obstacle
        foreach (var g in groupes) if (g.Bloc > 1) masse.AddRange(g.F);
        for (int i = 0; i < groupes.Count; i++)
        {
            Groupe g = groupes[i];
            for (int r = 0; r < g.F.Count; r++) g.T.Add(new Morceau { F = g.F[r], O = new[] { i }, U = (r + 1.0) / g.F.Count });
            for (int j = 0; j < i; j++) // ce qui est à peine derrière dépasse déjà un peu devant
            {
                Groupe m = groupes[j]; bool passe = m.Bloc <= 0 ? g.Bloc > 0 || m.Bloc < g.Bloc || (m.Bloc == g.Bloc && m.N < g.N) : m.Bloc == 3 && g.Bloc == 2;
                double k = passe ? 1 - (g.Prof - m.Prof) / 8 : 0; if (k <= 0) continue;
                var D = new Droite[i]; var vu = new bool[i];
                foreach (var e in m.T)
                {
                    var l = new List<Forme>(1) { e.F };
                    for (int n = 0; n < e.O.Length && l.Count > 0; n++)
                    {
                        int q = e.O[n];
                        if (!vu[q]) { Groupe a = groupes[q]; vu[q] = true; D[q] = Tracer(a.F, a.X, a.Y, k, g.Bloc > 0 && a.Bloc <= 0 ? masse : g.F); }
                        if (D[q] == null) l.Clear(); else l = Trancher(l, D[q], n > 0 ? 1 + e.U : e.U);
                    }
                    if (l.Count == 0) continue;
                    var suite = new int[e.O.Length + 1]; e.O.CopyTo(suite, 0); suite[e.O.Length] = i;
                    foreach (var f in l) g.T.Add(new Morceau { F = f, O = suite, U = e.U });
                }
            }
            foreach (var e in g.T) Formes.Add(e.F);
        }

        double rO = (ar ? A.Envergure * 0.72 : L * 0.42 + R * 0.75) * Lerp(1, 0.8, Math.Max(as_, bo)), alt = Math.Max(0, haut) / 60;
        double aO = 0.13 * (1 - pe) * Math.Max(0, 1 - alt);
        Ombre = aO > 0.005 ? new Forme { G = Genre.Ellipse, X1 = cF * Math.Cos(yaw) * 0.6, Y1 = (ar ? 2 : 1) + cF * Math.Sin(yaw) * SP * 0.6,
            R1 = rO * (0.8 + 0.2 * Math.Abs(Math.Cos(yaw))) * (1 - alt * 0.5), R2 = rO * 0.3 * (1 - alt * 0.5), Alpha = aO } : null;
        Prise = griffeZ * CP;
        V3 hautT = Td(0, 0, 1);
        DessinerEffets(hx + hautT.X * tr, hy - tr * Math.Max(0.95, -hautT.Y), Sph(0, 50), cap + P[Canal.Tour]);
    }

    // Hauteur, en unités, du point par lequel l'animal s'accroche
    public static double PriseDe(Animal a) { return (a.HautPattes + a.Croupe + a.Longueur * 0.95 + a.THaut * 0.75 + a.TRayon + 15) * CP; }

    static readonly double[] AnglesPattes = { 44, 76, 112, 148 };
    void PattesAraignee(double chF, double chZ, double ruF, double ruZ, double Rb, double griffeZ, double haut, V3 hd, int kMembres, int kPattes)
    {
        double D = A.Envergure, ep = A.Epaisseur, H = A.HautPattes, R = A.Croupe, Q = A.Poitrail, G = A.Genou;
        for (int i = 0; i < 4; i++) for (int s = 1; s >= -1; s -= 2)
        {
            int j = Canal.AvgF + ((i % 2 == 0) == (s > 0) ? 0 : 2); // deux groupes de quatre pattes alternent
            double F = P[j], Z = Math.Max(0, P[j + 1]), an = AnglesPattes[i] * RAD, ca = Math.Cos(an), sa = Math.Sin(an), bas = chF * 0.4 + ruF * 0.1;
            double D2 = D * (1 + as_ * 0.04 + co * 0.12) * (i == 1 || i == 2 ? 0.92 : 1);
            double pF = bas + ca * D2 + F * D * 0.3, pL = s * sa * D2, pZ = ep * 0.6 + Z * 16;
            pF = Lerp(pF, ca * Rb * 0.7, bo); pL = Lerp(pL, s * sa * Rb * 0.75, bo); pZ = Lerp(pZ, Rb * 0.7, bo);
            pF = Lerp(pF, i == 0 ? 2 : ca * D * 0.55 + F * 8, pe); pL = Lerp(pL, i == 0 ? s * 9 : s * D * 0.62, pe); pZ = Lerp(pZ, i == 0 ? griffeZ : H + R * 1.2 - i * 6, pe);
            pZ += haut * (1 - pe);
            double eF = Lerp(chF, ruF, 0.1 + i * 0.14), eL = s * Q * 0.6, eZ = Lerp(chZ, ruZ, 0.25);
            double kZ = Math.Max(eZ, pZ) + Mix(G, G * 1.05, G * 0.95, 0, i == 0 ? -G * 0.6 : G * 0.5);
            V3 e = Pt(eF, eL + Lerp(epl, ha, 0.1 + i * 0.14), eZ), k = Pt(Lerp(eF, pF, 0.52), Lerp(eL, pL, 0.55), kZ), p = Pt(pF, pL, pZ);
            double coup = i == 0 ? P[s > 0 ? Canal.CoupG : Canal.CoupD] : 0;
            // Les pattes avant passent derrière la tête : le visage reste visible
            var g = NouveauGroupe(i < 2 ? Math.Min(k.D - 2, hd.D - 1) : k.D - 2, 0, p.X - e.X, p.Y - e.Y);
            if (coup > 0) { p = Frappe(s, e, p, coup, 50); k = new V3(Lerp(k.X, (e.X + p.X) / 2, coup), Lerp(k.Y, (e.Y + p.Y) / 2 - 8, coup), k.D); }
            int cm = Teinte.Mel(kMembres, 0, o.Relief ? Borne((c0p - k.D) / (D * 1.6), 0, 0.28) : 0);
            Capsule(g, e, ep * 1.05, k, ep * 0.9, cm, true, false);
            Capsule(g, k, ep * 0.9, p, ep * 0.55, cm, true, false);
            if (A.Pattes >= 0)
                Capsule(g, new V3(Lerp(k.X, p.X, 0.42), Lerp(k.Y, p.Y, 0.42), 0), ep * 0.76, new V3(Lerp(k.X, p.X, 0.66), Lerp(k.Y, p.Y, 0.66), 0), ep * 0.68, kPattes, false, false);
        }
    }

    static readonly double[] OuAvant = { 0, 0.5, 1 }, OuArriere = { 0, 0.4, 0.74, 1 }, SensAvant = { 0, 1, 0 }, SensArriere = { 0, -1, 0.75, 0 };
    void PattesQuadrupede(double chF, double chZ, double ruF, double ruZ, double Rb, double griffeZ, double haut, double av, int kMembres, int kPattes)
    {
        double ep = A.Epaisseur, ec = A.Ecart, R = A.Croupe, Q = A.Poitrail, L = A.Longueur, portee = A.HautPattes + ep, dosV = Borne((sy + 0.9) / 0.5, 0, 1); // dosV : 0 quand on voit l'animal de dos, ses pattes restent derrière lui
        for (int i = 0; i < 4; i++)
        {
            bool avant = i < 2; int s = i % 2 == 0 ? 1 : -1;
            double F = P[Canal.AvgF + i * 2], Z = Math.Max(0, P[Canal.AvgF + i * 2 + 1]), pF, pL, pZ;
            if (avant)
            {
                pF = Mix(L / 2, chF - av + Q * 0.35, chF - av + Q + 5, Rb * 0.72, 3) + av;
                pL = s * Mix(ec, ec * 0.72, ec * 0.85, 7, 9);
                pZ = Mix(ep, ep, ep * 0.9, Rb * 0.62, griffeZ);
            }
            else
            {
                pF = Mix(-L / 2, ruF - av + R * 1.05, ruF - av + R * 0.95, Rb * 0.5, ruF - av + 3) + av;
                pL = s * Mix(ec, ec + R * 0.32, R * 0.82, 9, ec * 0.75);
                pZ = Mix(ep, ep, ep * 0.9, Rb * 0.28, ep);
            }
            pF += F * portee; pZ += Z * portee + haut * (1 - pe);
            double eF = avant ? chF : ruF, eL = s * ec * (avant ? 0.9 : 1) + (avant ? epl : ha), eZ = avant ? chZ - Q * 0.3 : ruZ - R * 0.2;
            V3 e = Pt(eF, eL, eZ), p = Pt(pF, pL, pZ);
            double coup = i == 0 ? P[Canal.CoupG] : i == 1 ? P[Canal.CoupD] : 0;
            var g = NouveauGroupe(e.D + (avant ? as_ * 9 + co * 6 : as_ * 5) * dosV - as_ * (avant ? 8 : 16) * (1 - dosV) + bo * 4 + (avant ? pe * -30 : 0), 0, p.X - e.X, p.Y - e.Y + 6);
            p = Frappe(s, e, p, coup, 50);
            double ombre = o.Relief ? Borne((c0p - e.D + 1) / (ec * 2.4), 0, 1) * 0.24 * (1 - bo) : 0;
            int cm = Teinte.Mel(kMembres, 0, ombre), cp = Teinte.Mel(kPattes, 0, ombre);
            double r1 = avant ? ep * 1.15 : Lerp(ep * 1.5, R * 0.7, Math.Max(as_, co));
            // Articulations : coude à l'avant, genou puis talon à l'arrière. Plus le pied est près du corps, plus la patte plie.
            double repos = A.HautPattes + (avant ? Q * 0.68 : R * 0.72) - ep, gF = pF - eF, gZ = pZ - eZ, gd = Math.Max(1e-6, Math.Sqrt(gF * gF + gZ * gZ));
            double pli = Borne((1.15 - gd / repos) * repos * 0.75, 0, ep * 1.5) * Math.Min(1, gd / ep) * (1 - bo), nF = gZ / gd * pli, nZ = -gF / gd * pli, sol = (ep * 0.9 + haut) * (1 - pe);
            double[] ou = avant ? OuAvant : OuArriere, sens = avant ? SensAvant : SensArriere; int n = ou.Length - 1; var os = new V3[n + 1]; os[0] = e; os[n] = p;
            for (int j = 1; j < n; j++)
            {
                double u = ou[j]; V3 q = Pt(eF + gF * u + nF * sens[j], Lerp(eL, pL, u), Math.Max(sol, eZ + gZ * u + nZ * sens[j]));
                os[j] = new V3(Lerp(q.X, Lerp(e.X, p.X, u), coup), Lerp(q.Y, Lerp(e.Y, p.Y, u) + 3, coup), q.D);
            }
            for (int j = 1; j <= n; j++) Capsule(g, os[j - 1], Lerp(r1, ep, ou[j - 1]), os[j], Lerp(r1, ep, ou[j]), cm, true, false);
            // La patte levée retombe au poignet
            double flex = Math.Min(1, Z * 1.2) * (1 - pe) * (avant ? 0.95 : 0.75); V3 v = Dir(Math.Cos(flex), 0, -Math.Sin(flex)); double a2 = (1 - coup) * (1 - pe) * ep * 0.5;
            if (A.Pattes >= 0)
            {
                double h = A.Chaussette;
                for (int j = n; j > 0 && 1 - h < ou[j]; j--) // la chaussette suit les articulations
                {
                    double u = Math.Max(0, (1 - h - ou[j - 1]) / (ou[j] - ou[j - 1]));
                    Capsule(g, new V3(Lerp(os[j - 1].X, os[j].X, u), Lerp(os[j - 1].Y, os[j].Y, u), 0), Lerp(r1, ep, Math.Max(1 - h, ou[j - 1])), os[j], Lerp(r1, ep, ou[j]), cp, false, false);
                }
            }
            Capsule(g, p, ep * 1.06, new V3(p.X + v.X * a2, p.Y + v.Y * a2 * 0.8, 0), ep * 1.02, cp, true, false);
        }
    }

    void DessinerQueue(double ruF, double ruZ, double haut, double penche, int kQueue, int kBout)
    {
        const int n = 9;
        var q = A.Queue; double R = A.Croupe, pas = q.Longueur / n, relax = 1 - bo * 0.35, plancher = Math.Max(1, q.Epaisseur);
        double f = ruF - R * 0.8 * Lerp(1, 0.55, Math.Max(as_, pe)), l = ha, z = ruZ + R * Lerp(0.35, -0.45, Math.Max(as_, co));
        var pts = new V3[n + 1]; var rs = new double[n + 1];
        for (int i = 0; i <= n; i++)
        {
            double u = (double)i / n, r = q.Epaisseur;
            if (q.Forme == "touffue") r *= 0.55 + 0.75 * Math.Sin(Math.PI * Math.Min(1, u * 0.78 + 0.1));
            else if (q.Forme == "courte") r *= 1 - u * 0.15;
            else r *= 1 - u * q.Pointe;
            pts[i] = Pt(f, l, z); rs[i] = r;
            double inc = (P[Canal.QueueHaut] + P[Canal.QueueCourbe] * u + (q.Forme == "boucle" ? 1 : 0) * (60 + 190 * u) * (1 - Math.Max(co, bo))) * RAD, lac = (P[Canal.QueueBat] * (u + 0.12) + P[Canal.QueueBout] * u * u) * RAD;
            f -= Math.Cos(inc) * Math.Cos(lac) * pas * relax; l += Math.Cos(inc) * Math.Sin(lac) * pas * relax; z += Math.Sin(inc) * pas * relax;
            z = Lerp(z, Math.Max(z, plancher + haut), (1 - pe) * (1 - bo) * (1 - penche)); // la queue ne passe pas sous le sol
        }
        var g = NouveauGroupe(pts[3].D + (co * 5 - 3) - bo * 40, -1, pts[n].X - pts[0].X, pts[n].Y - pts[0].Y);
        double ombre = o.Relief ? Borne((c0p - pts[3].D) / 90, 0, 0.09) : 0;
        for (int i = 0; i < n; i++)
            Capsule(g, pts[i], rs[i], pts[i + 1], rs[i + 1], Teinte.Mel(i >= n - q.Bout ? kBout : q.Anneaux && i % 3 == 2 ? A.CMotif : kQueue, 0, ombre), true, false);
    }

    void Lignes(List<Forme> g, double az, double e1, double e2, double w, int c, double az2)
    {
        const int n = 12; var d = new V3[n + 1]; var bords = new Bord[n + 1];
        for (int i = 0; i <= n; i++) d[i] = Sph(Lerp(az, az2, i / (double)n), Lerp(e1, e2, i / (double)n));
        for (int i = 0; i <= n; i++)
        {
            V3 p = d[i], a = d[Math.Max(0, i - 1)], b = d[Math.Min(n, i + 1)]; double x = b.X - a.X, y = b.Y - a.Y, z = b.D - a.D, t = i / (double)n * 2 - 1;
            double cx = p.Y * z - p.D * y, cy2 = p.D * x - p.X * z, cz = p.X * y - p.Y * x, k = w * 0.5 * Math.Sqrt(1 - t * t * t * t) / (tr * Math.Max(1e-9, Math.Sqrt(cx * cx + cy2 * cy2 + cz * cz)));
            V3 u = Sur(new V3(p.X - cx * k, p.Y - cy2 * k, 0), tr * 0.985), v = Sur(new V3(p.X + cx * k, p.Y + cy2 * k, 0), tr * 0.985);
            bords[i] = new Bord(u.X, u.Y, v.X, v.Y, p.D - 0.05);
        }
        Ruban(g, bords, c);
    }

    void Visage(V3 hd, double tx, double ty, double penche, int kTete, int kOreilles, int kYeux, int kTrait)
    {
        // De profil, la tête se tourne un peu vers nous pour qu'on voie toujours le visage
        double capV = cap + P[Canal.Tour], face = Math.Sin(capV * RAD);
        double triche = 40 * Math.Cos(capV * RAD) * (face < 0 ? Math.Max(0, 1 + face * 0.9) : 1) * (1 - bo) * (1 - penche);
        double lac = -(P[Canal.Lacet] + triche + o.RegardLacet * (1 - bo)) * RAD, tan = (P[Canal.Tangage] + (A.Araignee ? 2 : 6)) * RAD, til = P[Canal.Tilt] * RAD;
        cl = Math.Cos(lac); sl = Math.Sin(lac); ct = Math.Cos(tan); st = Math.Sin(tan); ci = Math.Cos(til); si = Math.Sin(til);
        larg = A.TLargeur; hx = hd.X; hy = hd.Y;
        V3 hautT = Td(0, 0, 1);
        double incl = Math.Atan2(hautT.X, -hautT.Y) * (1 - bo) * Borne((Math.Abs(hautT.Y) + Math.Abs(hautT.X) - 0.15) / 0.3, 0, 1);
        cInc = Math.Cos(incl); sInc = Math.Sin(incl);
        var g = NouveauGroupe(hd.D + tr * 0.5 + bo * 20, 3, hd.X - tx, hd.Y - ty - 6);
        List<Forme> devant = new List<Forme>(), crane = new List<Forme>(3);
        for (int s = 1; s >= -1; s -= 2) // les joues élargissent le bas du visage
        {
            V3 q = Sur(Sph(s * 42, -24), tr * 0.42);
            Ellipse(crane, q.X, q.Y, tr * 0.68, tr * 0.62, incl, kTete, true);
        }
        Ellipse(crane, hx, hy, tr * larg, tr, incl, kTete, true, true);

        if (A.Oreilles != null) for (int s = 1; s >= -1; s -= 2) Oreille(s, g, devant, crane, incl, kOreilles);

        // Museau en relief, caché par la tête quand l'animal est de dos
        var M = A.Museau; V3 av0 = Td(1, 0, 0), dm = new V3(); double mx = hx, my = hy, mr = tr, me = 0, vuM = 0;
        int kMuseau = M != null && M.Couleur >= 0 ? M.Couleur : A.Clair;
        if (M != null)
        {
            me = M.Elevation; dm = Sph(0, me); mr = M.Taille; double k = tr - M.Taille + M.Saillie;
            mx = hx + dm.X * k * 0.99; my = hy + dm.Y * k * 0.99;
            vuM = Borne((dm.D + 0.12) / 0.3, 0, 1);
            if (vuM < 1) DessinerMuseau(g, mx, my, dm.D, incl, kMuseau);
        }
        g.AddRange(crane);

        foreach (var m in A.Motifs)
        {
            if (!m.Tete) continue;
            int c = m.Couleur >= 0 ? m.Couleur : A.CMotif;
            if (m.Type == "rayures")
            {
                for (int a = -20; a <= 20; a += 20) Lignes(g, a, a == 0 ? 38 : 45, 78, m.Epaisseur, c, a);
                for (int s = -1; s <= 1; s += 2) { Lignes(g, s * 62, 2, 6, m.Epaisseur * 0.9, c, s * 100); Lignes(g, s * 60, -16, -14, m.Epaisseur * 0.9, c, s * 98); }
            }
            else for (int s = m.Azimut != 0 ? -1 : 1; s <= 1; s += 2)
            {
                V3 d = Sph(s * m.Azimut, m.Elevation), e = Etire(d); double ray = m.Rayon * RAD * (m.Azimut != 0 ? Borne((d.D - 0.1) / 0.25, 0, 1) : 1), k = tr * Math.Cos(ray); // la tache rétrécit avant le bord de la tête
                if (ray <= 0) continue;
                Pastille(g, hx + (e.X - d.X) * k, hy + (e.Y - d.Y) * k, tr, d, ray, c);
            }
        }
        for (int s = -1; s <= 1; s += 2) // joues roses
        {
            V3 d = Sph(s * (A.YEcart + 17), A.YHauteur - 21); if (d.D <= 0.1) continue;
            V3 q = Sur(d, tr * 0.97); Ellipse(g, q.X, q.Y, tr * 0.19 * Math.Min(1, (d.D - 0.1) * 1.5), tr * 0.115, incl, 0xF47C86, false, false, Teinte.Lum(kTete) < 80 ? 0.3 : 0.42);
        }
        if (vuM >= 1) DessinerMuseau(g, mx, my, dm.D, incl, kMuseau);
        else if (vuM > 0) { var l = new List<Forme>(2); DessinerMuseau(l, mx, my, dm.D, incl, kMuseau); Decouvrir(g, l, dm.X, dm.Y, vuM, crane); }

        Yeux(g, av0, incl, kYeux, A.YSombre ? 0xF2F2F5 : kTrait);

        // Nez, bouche, moustaches
        V3 nd = Sph(0, me + (M != null ? 24 : -26)), bd = Sph(0, me + (M != null ? -20 : -34)); double bou = P[Canal.Bouche];
        if (nd.D > 0.02)
        {
            double vu = Math.Min(1, (nd.D - 0.02) / 0.22), nx = mx + nd.X * mr, ny = my + nd.Y * mr, kx = Math.Max(0.35, Math.Sqrt(Math.Max(0, 1 - nd.X * nd.X))) * vu;
            double bx = mx + bd.X * mr * 0.96, by = my + bd.Y * mr * 0.96, w = (M != null ? mr * 0.42 : 4) * Math.Max(0.3, Math.Sqrt(Math.Max(0, 1 - bd.X * bd.X))) * vu;
            int ligne = M != null && Teinte.Lum(kMuseau) < 90 ? 0x958B92 : 0x4A3A38;
            if (bou > 0.05)
            {
                double h = mr * 0.62 * bou * (M != null ? 1 : 0.5) * vu; V3 q = Loc(bx, by, 0, h * 0.35), l = Loc(bx, by, 0, h * 0.75);
                Ellipse(g, q.X, q.Y, w * 0.8, h, incl, 0x5A2430); Ellipse(g, l.X, l.Y, w * 0.52, h * 0.45, incl, 0xF08A96);
            }
            else
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    var l = new double[12];
                    for (int i = 0; i <= 5; i++) { double u = i / 5.0; V3 q = Loc(bx, by, s * u * w, Math.Sin(Math.PI * u) * 1.9 - u * 0.6); l[i * 2] = q.X; l[i * 2 + 1] = q.Y; }
                    Trait(g, l, 1.3 * vu, ligne);
                }
                if (M != null && M.Nez > 0) Trait(g, new[] { nx, ny, bx, by }, 1.3 * vu, ligne);
            }
            if (M != null && M.Nez > 0) // petit triangle arrondi
            {
                double n = M.Nez * vu;
                Capsule(g, Loc(nx, ny, -M.Nez * 0.62 * kx, -n * 0.2), n * 0.52, Loc(nx, ny, M.Nez * 0.62 * kx, -n * 0.2), n * 0.52, A.Nez, false, false);
                Capsule(g, Loc(nx, ny, 0, -n * 0.1), n * 0.7, Loc(nx, ny, 0, n * 0.45), n * 0.36, A.Nez, false, false);
            }
        }
        if (A.Crochets > 0) for (int s = -1; s <= 1; s += 2)
        {
            V3 d = Sph(s * 13, -48); if (d.D < 0.05) continue;
            V3 q = Sur(d, tr * 0.96); double v = Math.Min(1, (d.D - 0.05) * 5); Capsule(g, q, 2.6 * v, Loc(q.X, q.Y, 0, A.Crochets * v), v, A.Clair, false, false);
        }
        if (A.Moustaches) for (int s = -1; s <= 1; s += 2)
        {
            V3 d = Sph(s * 38, (me != 0 ? me : -12) + 2); if (d.D < 0.02) continue;
            V3 q = Sur(d, tr * 0.95), c = Td(0.25, s, 0);
            for (int i = 0; i <= 1; i++)
            {
                V3 v = Td(0.1, s, 0.12 - i * 0.26); double y0 = q.Y + i * 3.4 - 1;
                Trait(g, new[] { q.X, y0, q.X + v.X * 7 + c.X, y0 + v.Y * 7 - 0.4, q.X + v.X * 13 + c.X * 2, y0 + v.Y * 13 + 0.6 }, 0.8, Teinte.Lum(kTete) < 80 ? 0xA9A9B8 : 0x6B5D58, 0.55 * Math.Min(1, (d.D - 0.02) * 5));
            }
        }
        g.AddRange(devant);
    }

    // Deux petites bosses côte à côte
    void DessinerMuseau(List<Forme> g, double x, double y, double prof, double incl, int c)
    {
        double r = A.Museau.Taille, rx = r * (1 + (A.Museau.Largeur - 1) * Math.Max(0, prof)), e = rx * 0.4 * Math.Max(0, prof);
        for (int s = -1; s <= 1; s += 2) Ellipse(g, x + s * e * cInc, y + s * e * sInc, rx - e, r * 0.86, incl, c, true);
    }

    void Oreille(int s, List<Forme> derriere, List<Forme> devant, List<Forme> crane, double incl, int kOreilles)
    {
        var O = A.Oreilles; double tress = Math.Sin(o.Temps * 1.3 + s) > 0.985 && bo < 0.5 ? 6 : 0, ar = P[Canal.Oreilles] + tress;
        V3 b = Sph(s * O.Azimut, O.Elevation), f = Td(1, 0, 0), bas = Sur(b, tr * 0.8);
        var liste = new List<Forme>(4);
        V3 dU = Td(-Math.Sin(ar * RAD), s * O.Ouverture, Math.Cos(ar * RAD)); double nU = Math.Sqrt(1 + O.Ouverture * O.Ouverture);
        double dx = dU.X / nU, dy = dU.Y / nU, l = O.Longueur, r = O.Taille, ouv = f.D;
        if (O.Forme == "pointues")
        {
            // Deux os : la pointe plie
            double ap = (ar + P[Canal.OreilleBout]) * RAD; V3 eU = Td(-Math.Sin(ap), s * O.Ouverture, Math.Cos(ap)); double ex = eU.X / nU, ey = eU.Y / nU;
            var mi = new V3(bas.X + dx * l * 0.5, bas.Y + dy * l * 0.5, 0);
            Capsule(liste, bas, r, mi, r * 0.635, kOreilles, true, false); Capsule(liste, mi, r * 0.635, new V3(mi.X + ex * l * 0.5, mi.Y + ey * l * 0.5, 0), r * 0.27, kOreilles, true, false);
            if (ouv > 0.06)
            {
                double w = Math.Min(1, (ouv - 0.06) * 1.6); var i1 = new V3(mi.X + f.X * r * 0.28, mi.Y + f.Y * r * 0.28, 0);
                Capsule(liste, new V3(bas.X + dx * l * 0.12 + f.X * r * 0.4, bas.Y + dy * l * 0.12 + f.Y * r * 0.4, 0), r * 0.56 * w, i1, r * 0.32 * w, A.Interieur, false, false);
                Capsule(liste, i1, r * 0.32 * w, new V3(mi.X + ex * l * 0.24 + f.X * r * 0.2, mi.Y + ey * l * 0.24 + f.Y * r * 0.2, 0), r * 0.16 * w, A.Interieur, false, false);
            }
        }
        else if (O.Forme == "rondes")
        {
            var c = new V3(bas.X + dx * l, bas.Y + dy * l, 0);
            Capsule(liste, bas, r * 0.7, c, r, kOreilles, true, false);
            if (ouv > 0.05) Ellipse(liste, c.X + f.X * r * 0.35, c.Y + f.Y * r * 0.35, r * 0.62 * Math.Min(1, (ouv - 0.05) * 1.5), r * 0.62, incl, A.Interieur);
        }
        else if (O.Forme == "longues")
        {
            double pa = (ar * 2.2 + 8 + P[Canal.OreilleBout]) * RAD; V3 m1 = new V3(bas.X + dx * l * 0.55, bas.Y + dy * l * 0.55, 0), pli = Td(-Math.Sin(pa), s * (O.Ouverture + 0.18), Math.Cos(pa));
            V3 m2 = new V3(m1.X + pli.X * l * 0.45, m1.Y + pli.Y * l * 0.45, 0);
            Capsule(liste, bas, r * 0.85, m1, r, kOreilles, true, false); Capsule(liste, m1, r, m2, r * 0.7, kOreilles, true, false);
            if (ouv > 0.06)
            {
                double k = 0.52 * Math.Min(1, (ouv - 0.06) * 1.5), x = f.X * r * 0.3, y = f.Y * r * 0.3;
                V3 n1 = new V3(m1.X + x, m1.Y + y, 0);
                Capsule(liste, new V3(bas.X + x, bas.Y + y, 0), r * k, n1, r * k, A.Interieur, false, false);
                Capsule(liste, n1, r * k, new V3(m2.X + x, m2.Y + y, 0), r * k * 0.6, A.Interieur, false, false);
            }
        }
        else // tombantes
        {
            V3 g = Td(-Math.Sin(ar * RAD) * 0.6, s * O.Ouverture, -Math.Cos(ar * RAD)), v = Td(0, s, 0);
            var m1 = new V3(bas.X + v.X * r * 0.25, bas.Y + v.Y * r * 0.25, 0);
            double ap = (ar - P[Canal.OreilleBout]) * RAD; V3 g2 = Td(-Math.Sin(ap) * 0.6, s * O.Ouverture, -Math.Cos(ap)), mi = new V3(m1.X + g.X * l * 0.5, m1.Y + g.Y * l * 0.5, 0);
            Capsule(liste, m1, r * 0.7, mi, r * 0.85, kOreilles, true, false); Capsule(liste, mi, r * 0.85, new V3(mi.X + g2.X * l * 0.5, mi.Y + g2.Y * l * 0.5, 0), r, kOreilles, true, false);
        }
        double vu = Borne(b.D / 0.26, 0, 1);
        if (vu < 1) { derriere.AddRange(liste); Decouvrir(devant, liste, b.X, b.Y, vu, crane); } else devant.AddRange(liste);
    }

    void Yeux(List<Forme> g, V3 av0, double incl, int kYeux, int trace)
    {
        double vx = o.Visee ? o.ViseeX - hx : av0.X * 30, vy = o.Visee ? o.ViseeY - hy : av0.Y * 30 + 6, nv = Math.Max(18, Math.Sqrt(vx * vx + vy * vy));
        double gx = vx / nv, gy = vy / nv, ouvert = Borne(P[Canal.Yeux], 0, 1);
        for (int s = 1; s >= -1; s -= 2)
        {
            V3 d = Sph(s * A.YEcart, A.YHauteur);
            if (d.D <= 0.1) continue;
            V3 q = Sur(d, tr * 0.95); double r = A.YTaille, ky = Math.Min(1, (d.D - 0.1) / 0.26), kx = Math.Sqrt(Math.Max(0, 1 - d.X * d.X)) * ky;
            if (P[Canal.Etourdi] > 0.5)
            {
                double w = r * 0.75 * kx * s, h = r * 0.62 * ky; // yeux plissés : > <
                V3 a = Loc(q.X, q.Y, w, -h), b = Loc(q.X, q.Y, -w * 0.8, 0), c = Loc(q.X, q.Y, w, h);
                Trait(g, new[] { a.X, a.Y, b.X, b.Y, c.X, c.Y }, 2.4 * ky, trace);
            }
            else if (ouvert < 0.22)
            {
                double w = r * 0.95 * kx; var l = new double[14];
                for (int i = 0; i <= 6; i++) { double u = i / 3.0 - 1; V3 p = Loc(q.X, q.Y, u * w, (1 - u * u) * r * 0.6); l[i * 2] = p.X; l[i * 2 + 1] = p.Y; }
                Trait(g, l, 2.3 * ky, trace);
            }
            else
            {
                double rx = r * kx, ry = r * 1.12 * ky * ouvert, pr = A.YCercle ? A.YPupille : 1;
                if (A.YCercle) { Ellipse(g, q.X, q.Y, rx, ry, incl, 0x1D1A20); Ellipse(g, q.X, q.Y, rx * 0.86, ry * 0.88, incl, kYeux); }
                double px = q.X + gx * rx * (1 - pr) * 0.8, py = q.Y + gy * ry * (1 - pr) * 0.8;
                Ellipse(g, px, py, rx * pr * A.YFente, ry * Math.Min(1, pr * 1.12), incl, 0x17171B);
                Ellipse(g, px - rx * 0.26, py - ry * 0.36, rx * 0.31, ry * 0.3, 0, 0xFFFFFF);
                Ellipse(g, px + rx * 0.3, py + ry * 0.36, rx * 0.15, ry * 0.15, 0, 0xFFFFFF);
            }
        }
        foreach (var x in A.YAutres) for (int s = -1; s <= 1; s += 2)
        {
            V3 d = Sph(s * x[0], x[1]); if (d.D <= 0.05) continue;
            V3 q = Sur(d, tr * 0.96); double r = x[2], k = Math.Min(1, (d.D - 0.05) * 1.8);
            Ellipse(g, q.X, q.Y, r * k, r, incl, A.YCercle ? kYeux : 0x17171B);
            Ellipse(g, q.X, q.Y, r * 0.62 * k, r * 0.62, incl, 0x17171B);
            if (r > 2) Ellipse(g, q.X - r * 0.25, q.Y - r * 0.3, r * 0.25 * k, r * 0.25 * k, 0, 0xFFFFFF);
        }
    }

    /* ---------- Effets autour de l'animal ---------- */
    void Contoure(double[] pts, int c, double a) { Trait(Effets, pts, 3.4, 0xFFFFFF, a, true); Effets.Add(new Forme { G = Genre.Poly, Pts = pts, C = c, Alpha = a }); }

    void DessinerEffets(double sx, double sy2, V3 front, double capV)
    {
        double t = o.Temps, w = P[Canal.Etoiles];
        if (w > 0.01) for (int i = 0; i < 4; i++)
        {
            double a = t * 4 + i * Math.PI / 2, x = sx + Math.Cos(a) * 25, y = sy2 - 6 + Math.Sin(a) * 7, r = 6 * w * (1 + 0.16 * Math.Sin(a)); var p = new double[20];
            for (int j = 0; j < 10; j++) { double q = j % 2 == 1 ? r * 0.45 : r, b = a * 0.4 + j * Math.PI / 5; p[j * 2] = x + q * Math.Sin(b); p[j * 2 + 1] = y - q * Math.Cos(b); }
            Contoure(p, 0xF5B83D, Math.Min(1, w));
        }
        w = P[Canal.Zzz];
        if (w > 0.01) for (int i = 0; i < 3; i++)
        {
            double u = (t * 0.33 + i / 3.0) % 1, s = 2.6 + u * 4.4, x = hx + tr * 0.8 + u * 24 + Math.Sin(u * 7) * 2, y = hy - tr * 0.8 - u * 46, a = w * Math.Sin(Math.PI * u);
            var z = new[] { x - s, y - s, x + s, y - s, x - s, y + s, x + s, y + s };
            Trait(Effets, z, 5, 0xFFFFFF, a); Trait(Effets, z, 2.2, 0x4A6B9C, a);
        }
        w = P[Canal.Coeurs];
        if (w > 0.01) for (int i = 0; i < 3; i++)
        {
            double u = (t * 0.6 + i / 3.0) % 1, x = hx + (i - 1) * 21 + Math.Sin(u * 6 + i) * 4, y = hy - tr * 0.9 - u * 28, r = (3.5 + u * 3.5) * w; var p = new double[40];
            for (int j = 0; j < 20; j++) { double a = j / 20.0 * 2 * Math.PI, s = Math.Sin(a); p[j * 2] = x + r * s * s * s; p[j * 2 + 1] = y - r * (13 * Math.Cos(a) - 5 * Math.Cos(2 * a) - 2 * Math.Cos(3 * a) - Math.Cos(4 * a)) / 16; }
            Contoure(p, 0xEE6A86, w * Math.Sin(Math.PI * u));
        }
        w = P[Canal.Indicateur];
        if (w > 0.01)
        {
            double x = hx + front.X * tr * 0.9, y = hy + front.Y * tr * 0.9, a0 = t * 6; var c = new double[42]; var l = new double[22];
            Ellipse(Effets, x, y, 9 * w, 9 * w, 0, 0xFFFFFF, false, false, w);
            for (int i = 0; i <= 20; i++) { c[i * 2] = x + 5.6 * w * Math.Cos(i / 10.0 * Math.PI); c[i * 2 + 1] = y + 5.6 * w * Math.Sin(i / 10.0 * Math.PI); }
            Trait(Effets, c, 2.4, 0xE4E2DE, w);
            for (int i = 0; i <= 10; i++) { l[i * 2] = x + 5.6 * w * Math.Cos(a0 + i * 0.17); l[i * 2 + 1] = y + 5.6 * w * Math.Sin(a0 + i * 0.17); }
            Trait(Effets, l, 2.6, o.Accent, w);
        }
        w = P[Canal.Poussiere];
        if (w > 0.01) for (int i = 0; i < 3; i++)
        {
            double u = (t * 2.2 + i / 3.0) % 1, k = capV * RAD, r = (2 + u * 4) * w;
            Ellipse(Effets, -Math.Cos(k) * (26 + u * 24) + (i - 1) * 3, -Math.Sin(k) * SP * 60 - 3 - u * 6, r, r * 0.8, 0, 0xFFFFFF, false, false, 0.75 * (1 - u) * Math.Min(1, w));
        }
        w = P[Canal.Impact];
        if (w > 0.01) foreach (var f in frappes) for (int i = -1; i <= 1; i++)
        {
            double a = f.D + i * 0.62, r = A.Epaisseur + 4 + (1 - w) * 6, l = r + 2 + 5 * w;
            var p = new[] { f.X + r * Math.Cos(a), f.Y + r * Math.Sin(a), f.X + l * Math.Cos(a), f.Y + l * Math.Sin(a) };
            if ((p[0] - hx) * (p[0] - hx) + (p[1] - hy) * (p[1] - hy) < tr * tr * 1.35) continue; // jamais sur le visage
            Trait(Effets, p, 4.6, 0xFFFFFF, w); Trait(Effets, p, 2.2, 0x3B2F2E, w);
        }
        w = P[Canal.Bulle];
        if (w > 0.01)
        {
            double k = w * (0.62 + o.Volume * 0.75), l = (9 + A.CriTexte.Length * 4.3) * k, ht = 10.5 * k; int s = Math.Cos(capV * RAD) < -0.3 ? -1 : 1;
            double x = hx + s * (tr * 0.7 + l), y = hy - tr - 12 * k;
            var q = new[] { x - s * l * 0.75, y + ht * 0.4, x - s * l * 0.25, y + ht * 0.8, hx + s * tr * 0.72, hy - tr * 0.45 };
            Trait(Effets, q, 3.6, 0x2A2A33, 1, true);
            Capsule(Effets, new V3(x - l + ht, y, 0), ht + 1.8, new V3(x + l - ht, y, 0), ht + 1.8, 0x2A2A33, false, false);
            Effets.Add(new Forme { G = Genre.Poly, Pts = q, C = 0xFFFFFF });
            Capsule(Effets, new V3(x - l + ht, y, 0), ht, new V3(x + l - ht, y, 0), ht, 0xFFFFFF, false, false);
            Effets.Add(new Forme { G = Genre.Poly, Pts = q, C = 0xFFFFFF });
            Effets.Add(new Forme { G = Genre.Texte, X1 = x, Y1 = y, R1 = 12.5 * k, S = A.CriTexte, C = 0x2A2A33 });
        }
    }
}
