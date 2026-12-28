using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;

static class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr h; public uint m; public IntPtr w, l; public uint t; public POINT p; }
    [StructLayout(LayoutKind.Sequential)] struct MSLL { public POINT pt; public uint data, flags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)]
    struct ICONINFO { [MarshalAs(UnmanagedType.Bool)] public bool fIcon; public int xHot, yHot; public IntPtr mask, color; }
    delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);

    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int k);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint f);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint a, uint b, IntPtr c, uint d);
    [DllImport("user32.dll")] static extern bool SetSystemCursor(IntPtr cur, uint id);
    [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr h, out ICONINFO i);
    [DllImport("user32.dll")] static extern IntPtr CreateIconIndirect(ref ICONINFO i);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, HookProc p, IntPtr mod, uint thread);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);

    // Clics et molette, lus sur un thread dédié pour ne jamais ralentir la souris.
    static int clicks, wheel;
    static HookProc proc;
    public static int TakeClicks() { return Interlocked.Exchange(ref clicks, 0); }
    public static double TakeWheel() { return Interlocked.Exchange(ref wheel, 0) / 120.0; }

    public static void StartMouseHook()
    {
        var t = new Thread(delegate()
        {
            proc = Hook;
            SetWindowsHookEx(14, proc, GetModuleHandle(null), 0);
            MSG m;
            while (GetMessage(out m, IntPtr.Zero, 0, 0) > 0) { }
        });
        t.IsBackground = true;
        t.Priority = ThreadPriority.Highest;
        t.Start();
    }

    static IntPtr Hook(int code, IntPtr w, IntPtr l)
    {
        if (code >= 0)
        {
            int m = (int)w;
            if (m == 0x201 || m == 0x204 || m == 0x207) Interlocked.Increment(ref clicks);
            else if (m == 0x20A || m == 0x20E)
            {
                var d = (MSLL)Marshal.PtrToStructure(l, typeof(MSLL));
                Interlocked.Add(ref wheel, (short)(d.data >> 16));
            }
        }
        return CallNextHookEx(IntPtr.Zero, code, w, l);
    }

    // Recharge les pointeurs choisis par l'utilisateur dans Windows.
    public static void RestoreCursors() { SystemParametersInfo(0x57, 0, IntPtr.Zero, 0); }

    // Remplace la flèche et la main. Le curseur de texte et ceux de redimensionnement restent utiles.
    public static void SetMarker(Settings s)
    {
        RestoreCursors();
        if (s.Marker == 2) return;
        foreach (uint id in new uint[] { 32512, 32649 })
        {
            IntPtr c = MakeCursor(s);
            if (c != IntPtr.Zero) SetSystemCursor(c, id); // Windows devient propriétaire du curseur
        }
    }

    static IntPtr MakeCursor(Settings s)
    {
        int n = Math.Max(12, (int)(GetSystemMetrics(13) * s.MarkerSize));
        using (var b = new Bitmap(n, n))
        {
            using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(n / 32f, n / 32f);
                float[][] e = s.Marker == 1
                    ? new[] { new[] { 16f, 16f, 6f, 6f } }
                    : new[] { new[] { 16f, 19f, 6.5f, 5.5f }, new[] { 7.5f, 14f, 2.8f, 3.6f }, new[] { 13f, 8.5f, 2.8f, 3.8f },
                              new[] { 19f, 8.5f, 2.8f, 3.8f }, new[] { 24.5f, 14f, 2.8f, 3.6f } };
                using (var o = new SolidBrush(ColorTranslator.FromHtml(s.OutlineColor)))
                using (var f = new SolidBrush(ColorTranslator.FromHtml(s.MarkerColor)))
                {
                    foreach (var r in e) g.FillEllipse(o, r[0] - r[2] - 2, r[1] - r[3] - 2, 2 * r[2] + 4, 2 * r[3] + 4);
                    foreach (var r in e) g.FillEllipse(f, r[0] - r[2], r[1] - r[3], 2 * r[2], 2 * r[3]);
                }
            }
            IntPtr icon = b.GetHicon();
            ICONINFO ii;
            if (!GetIconInfo(icon, out ii)) { DestroyIcon(icon); return IntPtr.Zero; }
            ii.fIcon = false; ii.xHot = n / 2; ii.yHot = n / 2;
            IntPtr cur = CreateIconIndirect(ref ii);
            DeleteObject(ii.mask); DeleteObject(ii.color); DestroyIcon(icon);
            return cur;
        }
    }
}
