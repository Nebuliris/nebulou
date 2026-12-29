using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;

// Tous les appels à Windows. Aucun n'enregistre la souris ni le clavier, aucun n'utilise le réseau.
static class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct MSG { public IntPtr h; public uint m; public IntPtr w, l; public uint t; public POINT p; }
    [StructLayout(LayoutKind.Sequential)] struct MSLL { public POINT pt; public uint data, flags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int taille; public RECT ecran, travail; public uint flags; }
    [StructLayout(LayoutKind.Sequential)] public struct CURSORINFO { public int taille, flags; public IntPtr cur; public POINT p; }
    [StructLayout(LayoutKind.Sequential)] public struct ICONINFO { [MarshalAs(UnmanagedType.Bool)] public bool fIcon; public int xHot, yHot; public IntPtr mask, color; }
    [StructLayout(LayoutKind.Sequential)] public struct BLEND { public byte op, flags, alpha, format; }
    [StructLayout(LayoutKind.Sequential)] struct BITMAPINFO { public int size, w, h; public short plans, bits; public int comp, taille, xp, yp, util, imp, col; }
    delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);

    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] public static extern bool GetCursorInfo(ref CURSORINFO c);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int k);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr apres, int x, int y, int cx, int cy, uint f);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint a, uint b, IntPtr c, uint d);
    [DllImport("user32.dll")] static extern bool SetSystemCursor(IntPtr cur, uint id);
    [DllImport("user32.dll")] public static extern IntPtr LoadCursor(IntPtr inst, IntPtr id);
    [DllImport("user32.dll")] public static extern bool GetIconInfo(IntPtr h, out ICONINFO i);
    [DllImport("user32.dll")] static extern IntPtr CreateIconIndirect(ref ICONINFO i);
    [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, HookProc p, IntPtr mod, uint thread);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b);
    [DllImport("user32.dll")] public static extern bool PeekMessage(out MSG m, IntPtr h, uint a, uint b, uint retirer);
    [DllImport("user32.dll")] public static extern IntPtr DispatchMessage(ref MSG m);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT p, uint f);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO i);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int type, out uint x, out uint y);
    [DllImport("dwmapi.dll")] public static extern int DwmFlush();
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attribut, ref int valeur, int taille); // couleurs en 0xBBVVRR
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr ecran, ref POINT pos, ref POINT taille, IntPtr src, ref POINT srcPos, int cle, ref BLEND b, uint f);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFO i, uint u, out IntPtr bits, IntPtr s, uint o);
    [DllImport("gdi32.dll")] static extern bool GdiFlush();

    /* ---------- Écrans ---------- */
    public static void Ecran(POINT p, out RECT r, out double echelle)
    {
        IntPtr m = MonitorFromPoint(p, 2); var i = new MONITORINFO { taille = Marshal.SizeOf(typeof(MONITORINFO)) };
        GetMonitorInfo(m, ref i); r = i.ecran;
        uint x, y; echelle = GetDpiForMonitor(m, 0, out x, out y) == 0 ? x / 96.0 : 1;
    }

    /* ---------- Clics et molette : seulement comptés, sur un thread dédié pour ne jamais ralentir la souris ---------- */
    static int gauche, droite, milieu, molette;
    static HookProc proc;
    public static bool PrendreGauche() { return Interlocked.Exchange(ref gauche, 0) > 0; }
    public static bool PrendreDroite() { return Interlocked.Exchange(ref droite, 0) > 0; }
    public static bool PrendreMilieu() { return Interlocked.Exchange(ref milieu, 0) > 0; }
    public static double PrendreMolette() { return Interlocked.Exchange(ref molette, 0) / 120.0; }
    public static bool ActiviteEnAttente { get { return gauche + droite + milieu != 0 || molette != 0; } }

    public static void EcouterSouris()
    {
        var t = new Thread(delegate()
        {
            proc = Hook;
            SetWindowsHookEx(14, proc, GetModuleHandle(null), 0);
            MSG m;
            while (GetMessage(out m, IntPtr.Zero, 0, 0) > 0) { }
        });
        t.IsBackground = true; t.Priority = ThreadPriority.Highest; t.Start();
    }
    static IntPtr Hook(int code, IntPtr w, IntPtr l)
    {
        if (code >= 0) switch ((int)w)
        {
            case 0x201: Interlocked.Increment(ref gauche); break;
            case 0x204: Interlocked.Increment(ref droite); break;
            case 0x207: Interlocked.Increment(ref milieu); break;
            case 0x20A: case 0x20E: Interlocked.Add(ref molette, (short)(((MSLL)Marshal.PtrToStructure(l, typeof(MSLL))).data >> 16)); break;
        }
        return CallNextHookEx(IntPtr.Zero, code, w, l);
    }

    /* ---------- Curseur d'attente ---------- */
    static readonly IntPtr attente = LoadCursor(IntPtr.Zero, (IntPtr)32514), demarrage = LoadCursor(IntPtr.Zero, (IntPtr)32650);
    public static bool WindowsCharge()
    {
        var c = new CURSORINFO { taille = Marshal.SizeOf(typeof(CURSORINFO)) };
        return GetCursorInfo(ref c) && c.cur != IntPtr.Zero && (c.cur == attente || c.cur == demarrage);
    }

    /* ---------- Repère de clic ---------- */
    // Recharge les pointeurs choisis par l'utilisateur dans Windows.
    public static void RendrePointeurs() { SystemParametersInfo(0x57, 0, IntPtr.Zero, 0); }

    // Remplace la flèche et la main. Le curseur de texte et ceux de redimensionnement restent utiles.
    public static void PoserRepere(Settings s)
    {
        RendrePointeurs();
        if (s.Repere == 2) return;
        // Le sablier laisse aussi la place au repère quand l'animal montre lui-même l'attente
        foreach (uint id in s.Attente ? new uint[] { 32512, 32649, 32514, 32650 } : new uint[] { 32512, 32649 })
        {
            IntPtr c = CreerCurseur(s);
            if (c != IntPtr.Zero) SetSystemCursor(c, id); // Windows devient propriétaire du curseur
        }
    }

    // Côté impair : le point de clic est le pixel central, sans demi-pixel de décalage.
    public static int CoteRepere(int curseur, double taille) { return Math.Max(13, (int)(curseur * taille)) | 1; }

    public static Bitmap DessinerRepere(int n, int genre, string couleur, string contour)
    {
        var b = new Bitmap(n, n, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(b))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.Half;
            g.ScaleTransform(n / 32f, n / 32f);
            // Chaque dessin est centré sur (16, 16), contour compris
            float[][] e = genre == 1
                ? new[] { new[] { 16f, 16f, 6.5f, 6.5f } }
                : new[] { new[] { 16f, 20.6f, 7f, 5.8f }, new[] { 7f, 15f, 2.9f, 3.8f }, new[] { 12.7f, 9.5f, 2.9f, 3.9f }, new[] { 19.3f, 9.5f, 2.9f, 3.9f }, new[] { 25f, 15f, 2.9f, 3.8f } };
            using (var o = new SolidBrush(ColorTranslator.FromHtml(contour))) using (var f = new SolidBrush(ColorTranslator.FromHtml(couleur)))
            {
                foreach (var r in e) g.FillEllipse(o, r[0] - r[2] - 2, r[1] - r[3] - 2, 2 * r[2] + 4, 2 * r[3] + 4);
                foreach (var r in e) g.FillEllipse(f, r[0] - r[2], r[1] - r[3], 2 * r[2], 2 * r[3]);
            }
        }
        return b;
    }
    public static IntPtr CreerCurseur(Settings s)
    {
        int n = CoteRepere(GetSystemMetrics(13), s.RepereTaille);
        using (var b = DessinerRepere(n, s.Repere, s.RepereColor, s.ContourColor))
        {
            IntPtr icone = b.GetHicon(); ICONINFO i;
            if (!GetIconInfo(icone, out i)) { DestroyIcon(icone); return IntPtr.Zero; }
            i.fIcon = false; i.xHot = n / 2; i.yHot = n / 2;
            IntPtr c = CreateIconIndirect(ref i);
            DeleteObject(i.mask); DeleteObject(i.color); DestroyIcon(icone);
            return c;
        }
    }

    /* ---------- Image transparente partagée entre GDI+ et la fenêtre de l'animal ---------- */
    public class Toile : IDisposable
    {
        public readonly int L, H; public readonly Bitmap Image; public readonly Graphics G;
        readonly IntPtr dc, dib, ancien;
        public Toile(int l, int h)
        {
            L = l; H = h; IntPtr ecran = GetDC(IntPtr.Zero); dc = CreateCompatibleDC(ecran); ReleaseDC(IntPtr.Zero, ecran);
            var i = new BITMAPINFO { size = 40, w = l, h = -h, plans = 1, bits = 32 }; IntPtr bits;
            dib = CreateDIBSection(dc, ref i, 0, out bits, IntPtr.Zero, 0); ancien = SelectObject(dc, dib);
            Image = new Bitmap(l, h, l * 4, System.Drawing.Imaging.PixelFormat.Format32bppPArgb, bits); G = Graphics.FromImage(Image);
        }
        public void Montrer(IntPtr fenetre, int x, int y)
        {
            G.Flush(FlushIntention.Sync); GdiFlush();
            var pos = new POINT { X = x, Y = y }; var taille = new POINT { X = L, Y = H }; var zero = new POINT(); var b = new BLEND { alpha = 255, format = 1 };
            UpdateLayeredWindow(fenetre, IntPtr.Zero, ref pos, ref taille, dc, ref zero, 0, ref b, 2);
        }
        public void Dispose() { G.Dispose(); Image.Dispose(); SelectObject(dc, ancien); DeleteObject(dib); DeleteDC(dc); }
    }

    /* ---------- Volume général de Windows, pour la taille de la bulle ---------- */
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator { int EnumAudioEndpoints(int f, int m, out IntPtr c); [PreserveSig] int GetDefaultAudioEndpoint(int flux, int role, out IMMDevice d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        int RegisterControlChangeNotify(IntPtr n); int UnregisterControlChangeNotify(IntPtr n); int GetChannelCount(out int n);
        int SetMasterVolumeLevel(float v, IntPtr c); int SetMasterVolumeLevelScalar(float v, IntPtr c); int GetMasterVolumeLevel(out float v);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float v);
        int SetChannelVolumeLevel(int n, float v, IntPtr c); int SetChannelVolumeLevelScalar(int n, float v, IntPtr c); int GetChannelVolumeLevel(int n, out float v); int GetChannelVolumeLevelScalar(int n, out float v);
        int SetMute(bool m, IntPtr c); [PreserveSig] int GetMute(out bool m);
    }
    public static double VolumeWindows()
    {
        try
        {
            IMMDevice d; object o; var iid = typeof(IAudioEndpointVolume).GUID;
            if (((IMMDeviceEnumerator)new MMDeviceEnumerator()).GetDefaultAudioEndpoint(0, 1, out d) != 0 || d.Activate(ref iid, 23, IntPtr.Zero, out o) != 0) return 0.5;
            float v; bool muet; var a = (IAudioEndpointVolume)o; a.GetMasterVolumeLevelScalar(out v); a.GetMute(out muet);
            return muet ? 0 : v;
        }
        catch (COMException) { return 0.5; }
        catch (InvalidCastException) { return 0.5; }
    }
}
