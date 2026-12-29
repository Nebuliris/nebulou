using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("Nébulou")]
[assembly: AssemblyProduct("Nébulou")]
[assembly: AssemblyDescription("Un animal animé qui accompagne le pointeur")]
[assembly: AssemblyVersion("2.3.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.7.2")]

// Le raccourci marche/arrêt, reçu depuis n'importe quel logiciel
class Raccourci
{
    readonly HwndSource source = new HwndSource(new HwndSourceParameters("Nebulou (raccourci)") { ParentWindow = new IntPtr(-3) });
    public Action Presse; public bool Actif;
    public Raccourci() { source.AddHook(delegate(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool pris) { if (msg == 0x312 && Presse != null) { pris = true; Presse(); } return IntPtr.Zero; }); }
    public bool Poser(int modif, int touche)
    {
        Native.UnregisterHotKey(source.Handle, 1);
        return Actif = Native.RegisterHotKey(source.Handle, 1, (uint)modif | 0x4000, (uint)touche); // 0x4000 : pas de répétition
    }
    public void Oter() { Native.UnregisterHotKey(source.Handle, 1); Actif = false; }
    public static string Nom(int modif, int touche)
    {
        string t = ((Forms.Keys)touche).ToString();
        if (t.Length == 2 && t[0] == 'D') t = t.Substring(1);
        return ((modif & 2) != 0 ? "Ctrl + " : "") + ((modif & 1) != 0 ? "Alt + " : "") + ((modif & 4) != 0 ? "Maj + " : "") + ((modif & 8) != 0 ? "Win + " : "") + t;
    }
}

static class Demarrage
{
    const string Cle = @"Software\Microsoft\Windows\CurrentVersion\Run", Nom = "Nebulou", AncienNom = "ChatCurseur";
    static string Commande { get { return "\"" + Assembly.GetExecutingAssembly().Location + "\" --discret"; } }
    public static bool Actif
    {
        get { using (var k = Registry.CurrentUser.OpenSubKey(Cle)) return k != null && k.GetValue(Nom) != null; }
        set { using (var k = Registry.CurrentUser.CreateSubKey(Cle)) if (value) k.SetValue(Nom, Commande); else k.DeleteValue(Nom, false); }
    }
    // Suit l'application si on l'a déplacée, et reprend le réglage fait sous l'ancien nom
    public static void Actualiser()
    {
        bool ancien; using (var k = Registry.CurrentUser.OpenSubKey(Cle)) ancien = k != null && k.GetValue(AncienNom) != null;
        if (Actif || ancien) Actif = true;
        if (ancien) using (var k = Registry.CurrentUser.CreateSubKey(Cle)) k.DeleteValue(AncienNom, false);
    }
}

static class Program
{
    public static Settings S; public static Familier Animal; public static Raccourci Raccourci;

    [STAThread]
    static int Main(string[] args)
    {
        int d = Array.IndexOf(args, "--donnees"); // dossier de réglages à part, pour les essais
        if (d >= 0 && d + 1 < args.Length) Settings.Dossier = Path.GetFullPath(args[d + 1]);
        if (args.Length == 2 && args[0] == "--garde") { Lancer("--veille " + int.Parse(args[1])); return 0; }
        if (args.Length == 2 && args[0] == "--veille")
        {
            // Gardien : rend le pointeur normal même si l'application est arrêtée de force
            try { Process.GetProcessById(int.Parse(args[1])).WaitForExit(); } catch (ArgumentException) { }
            Native.RendrePointeurs();
            return 0;
        }
        if (args.Length >= 2 && args[0] == "--test") return Tests.Lancer(args[1]);
        if (args.Length >= 2 && args[0] == "--parite") { Tests.Parite(args[1]); return 0; }
        if (args.Length >= 2 && args[0] == "--mesure") { Tests.Mesurer(args[1]); return 0; }
        if (args.Length >= 2 && args[0] == "--icone") { Tests.Icone(args[1]); return 0; }
        if (args.Length >= 2 && args[0] == "--planche") { Tests.Planche(args[1]); return 0; }

        bool premier;
        using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset, "Nebulou.Ouvrir", out premier))
        {
            if (!premier) { signal.Set(); return 0; } // déjà lancé : on ouvre sa fenêtre
            EventWaitHandle vieux;
            if (EventWaitHandle.TryOpenExisting("ChatCurseur.Ouvrir", out vieux))
            {
                vieux.Dispose();
                MessageBox.Show("Chat Curseur s'appelle maintenant Nébulou. Quittez d'abord l'ancienne application avec son icône près de l'horloge, puis relancez Nébulou.", "Nébulou");
                return 0;
            }
            if (d < 0) Settings.Reprendre(Path.Combine(Path.GetDirectoryName(Settings.Dossier), "ChatCurseur"), Settings.Dossier);
            Demarrer(signal, Array.IndexOf(args, "--discret") >= 0, d >= 0);
        }
        return 0;
    }
    static Process Lancer(string a) { return Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, a) { UseShellExecute = false }); }

    static void Demarrer(EventWaitHandle signal, bool discret, bool essai)
    {
        // Le gardien est lancé par un intermédiaire : il survit donc à l'arrêt de l'application et de ses enfants
        Lancer("--garde " + Process.GetCurrentProcess().Id);
        Menagerie.Charger();
        S = Settings.Charger(); S.Animal = Menagerie.Trouver(S.Animal).Id;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        if (!essai) try { Demarrage.Actualiser(); } catch (UnauthorizedAccessException) { }
        Raccourci = new Raccourci(); Raccourci.Poser(S.RaccourciModif, S.RaccourciTouche);
        Animal = new Familier(S, Menagerie.Trouver(S.Animal));
        Raccourci.Presse = delegate { Animal.Pause = !Animal.Pause; };

        Fenetre f = null;
        Action ouvrir = delegate
        {
            if (f == null) { f = new Fenetre(); f.W.Closed += delegate { f = null; }; f.W.Show(); }
            if (f.W.WindowState == WindowState.Minimized) f.W.WindowState = WindowState.Normal;
            f.W.Activate();
        };
        var icone = new Forms.NotifyIcon { Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location), Text = "Nébulou", Visible = true };
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Ouvrir Nébulou", null, delegate { ouvrir(); });
        var pause = menu.Items.Add("Mettre en pause", null, delegate { Animal.Pause = !Animal.Pause; });
        menu.Items.Add("Quitter", null, delegate { app.Shutdown(); });
        icone.ContextMenuStrip = menu; icone.DoubleClick += delegate { ouvrir(); };
        Animal.PauseChangee += delegate { app.Dispatcher.BeginInvoke(new Action(delegate { pause.Text = Animal.Pause ? "Reprendre" : "Mettre en pause"; if (f != null) f.EtatChange(); })); };
        ThreadPool.RegisterWaitForSingleObject(signal, delegate { app.Dispatcher.BeginInvoke(ouvrir); }, null, -1, false);
        SystemEvents.DisplaySettingsChanged += delegate { Animal.Appliquer(S, Menagerie.Trouver(S.Animal), true); };

        if (!discret) ouvrir();
        try { app.Run(); }
        finally { S.Enregistrer(); icone.Dispose(); Animal.Arreter(); Raccourci.Oter(); Native.RendrePointeurs(); }
    }
}
