using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("Chat Curseur")]
[assembly: AssemblyVersion("1.0.0.0")]

class PetWindow : Window
{
    const uint NoActivate = 0x10, NoSize = 1, NoMove = 2;
    static readonly IntPtr TopMost = new IntPtr(-1);
    public readonly Settings S;
    public bool HotkeyOk, CaptureHidden;
    public event Action PausedChanged;
    public bool Paused { get; private set; }

    readonly PetElement pet = new PetElement();
    readonly Stopwatch clock = Stopwatch.StartNew();
    IntPtr hwnd; double dpi = 1, last, lastTop; bool fast;

    public PetWindow(Settings s)
    {
        S = s; pet.Settings = s; Content = pet;
        Title = "Chat Curseur"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = null;
        ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true; IsHitTestVisible = false;
        Left = Top = -5000;
        pet.Engine.Sound = delegate(string n) { if (S.Sound) Sounds.Play(n, S.Volume); };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        hwnd = new WindowInteropHelper(this).Handle;
        // Traversée par les clics, jamais active, absente d'Alt+Tab
        Native.SetWindowLong(hwnd, -20, Native.GetWindowLong(hwnd, -20) | 0x20 | 0x80 | 0x08000000);
        var src = HwndSource.FromHwnd(hwnd);
        dpi = src.CompositionTarget.TransformToDevice.M11;
        src.AddHook(WndProc);
        HotkeyOk = Native.RegisterHotKey(hwnd, 1, 0x4003, 0x43); // Ctrl+Alt+C
        Native.StartMouseHook();
        Apply();
        // Au repos, un minuteur lent suffit ; en mouvement, on suit la fréquence de l'écran.
        var idle = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Render);
        idle.Interval = TimeSpan.FromMilliseconds(50);
        idle.Tick += delegate { if (!fast) Frame(null, null); };
        idle.Start();
    }

    public void Apply()
    {
        pet.Zoom = S.Size; Width = PetElement.W * S.Size; Height = PetElement.H * S.Size;
        CaptureHidden = Native.SetWindowDisplayAffinity(hwnd, S.ShowInCapture ? 0u : 0x11u) && !S.ShowInCapture;
        if (!Paused) Native.SetMarker(S);
        pet.InvalidateVisual();
    }

    public void TogglePause()
    {
        Paused = !Paused;
        if (Paused) { Hide(); Native.RestoreCursors(); }
        else { Native.TakeClicks(); Native.TakeWheel(); last = clock.Elapsed.TotalSeconds; Show(); Native.SetMarker(S); }
        if (PausedChanged != null) PausedChanged();
    }

    IntPtr WndProc(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == 0x312) { TogglePause(); handled = true; }
        return IntPtr.Zero;
    }

    void Frame(object o, EventArgs a)
    {
        if (Paused) return;
        double now = clock.Elapsed.TotalSeconds, dt = Math.Min(0.05, now - last);
        if (dt < 0.013) return; // environ 60 images/s, même sur un écran 144 Hz
        Native.POINT p;
        if (!Native.GetCursorPos(out p)) return; // écran verrouillé
        last = now;
        var b = Forms.Screen.FromPoint(new System.Drawing.Point(p.X, p.Y)).Bounds;
        double scale = S.Size * dpi;
        var e = pet.Engine;
        e.Step(dt, new PetInput
        {
            X = p.X, Y = p.Y, Clicks = Native.TakeClicks(), Wheel = Native.TakeWheel(),
            Down = Native.GetAsyncKeyState(1) < 0, Left = b.Left, Top = b.Top, Right = b.Right, Bottom = b.Bottom
        }, scale, S);

        uint flags = NoActivate | NoSize;
        if (now - lastTop > 1) lastTop = now; else flags |= 4; // repasse au premier plan chaque seconde
        Native.SetWindowPos(hwnd, TopMost, (int)Math.Round(e.X - PetElement.GX * scale), (int)Math.Round(e.Y - PetElement.GY * scale), 0, 0, flags);

        bool calm = (e.Pose == Pose.Sit || e.Pose == Pose.Sleep) && e.SwatLeft <= 0;
        pet.InvalidateVisual();
        if (calm == fast)
        {
            fast = !calm;
            if (fast) CompositionTarget.Rendering += Frame; else CompositionTarget.Rendering -= Frame;
        }
    }
}

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--watch")
        {
            // Gardien : rend le pointeur normal même si l'application est tuée
            try { Process.GetProcessById(int.Parse(args[1])).WaitForExit(); } catch (ArgumentException) { }
            Native.RestoreCursors();
            return 0;
        }
        if (args.Length == 2 && args[0] == "--planche") { Tests.Sheet(args[1]); return 0; }
        if (args.Length == 2 && args[0] == "--test") return Tests.Run(args[1]);

        bool first;
        using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset, "ChatCurseur.OuvrirReglages", out first))
        {
            if (!first) { signal.Set(); return 0; } // déjà lancé : on ouvre ses réglages
            Run(signal);
        }
        return 0;
    }

    static void Run(EventWaitHandle signal)
    {
        bool isNew = !Settings.Exists;
        var s = Settings.Load();
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var self = Process.GetCurrentProcess();
        Process.Start(new ProcessStartInfo(self.MainModule.FileName, "--watch " + self.Id) { UseShellExecute = false });

        var pet = new PetWindow(s);
        pet.Show();
        SettingsWindow win = null;
        Action open = delegate
        {
            if (win == null) { win = new SettingsWindow(pet); win.Closed += delegate { win = null; }; win.Show(); }
            if (win.WindowState == WindowState.Minimized) win.WindowState = WindowState.Normal;
            win.Activate();
        };

        var tray = new Forms.NotifyIcon { Icon = MakeIcon(), Text = "Chat Curseur", Visible = true };
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Réglages", null, delegate { open(); });
        var pause = menu.Items.Add("Mettre en pause", null, delegate { pet.TogglePause(); });
        menu.Items.Add("Quitter", null, delegate { app.Shutdown(); });
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += delegate { open(); };
        pet.PausedChanged += delegate { pause.Text = pet.Paused ? "Reprendre" : "Mettre en pause"; };

        ThreadPool.RegisterWaitForSingleObject(signal, delegate { app.Dispatcher.BeginInvoke(open); }, null, -1, false);
        if (isNew) { s.Save(); open(); }
        try { app.Run(); }
        finally { tray.Dispose(); Native.RestoreCursors(); }
    }

    static System.Drawing.Icon MakeIcon()
    {
        using (var ms = new MemoryStream())
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(Tests.Portrait(new Settings { OutlineWidth = 4 }, 32)));
            enc.Save(ms);
            using (var b = new System.Drawing.Bitmap(ms)) return System.Drawing.Icon.FromHandle(b.GetHicon());
        }
    }
}
