using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Forms = System.Windows.Forms;

class SettingsWindow : Window
{
    readonly PetWindow pet; readonly Settings s;
    readonly StackPanel root = new StackPanel { Margin = new Thickness(24, 18, 24, 24) };
    readonly UniformGrid animals = new UniformGrid { Columns = 4 };
    static readonly Brush Ink = Solid("#23302F"), Accent = Solid("#1F6F6B"), Soft = Solid("#FFFFFF"), Rule = Solid("#C9D5D2");

    static Brush Solid(string c) { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); }

    public SettingsWindow(PetWindow p)
    {
        pet = p; s = p.S;
        Title = "Réglages de Chat Curseur"; Width = 500; Height = Math.Min(780, SystemParameters.WorkArea.Height - 40);
        MinWidth = 420; MinHeight = 400;
        WindowStartupLocation = WindowStartupLocation.CenterScreen; Background = Solid("#E8EFED"); Foreground = Ink; FontSize = 14;
        Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Build();
        Closing += delegate { s.Save(); };
    }

    void Changed() { pet.Apply(); s.Save(); }

    void Build()
    {
        Title_("Animal");
        root.Children.Add(animals); Animals();

        Title_("Apparence");
        Colours("Pelage", s.BodyColor, true, delegate(string c) { s.BodyColor = c; Animals(); }, "#2A2A33", "#8A8F99", "#F4EFE6", "#EE8E32", "#80522F", "#7A8FC4");
        Colours("Yeux", s.EyeColor, false, delegate(string c) { s.EyeColor = c; Animals(); }, "#F2B632", "#7CC04B", "#58B6E0", "#F08A5D", "#FFFFFF");
        Colours("Contour", s.OutlineColor, false, delegate(string c) { s.OutlineColor = c; }, "#FFFFFF", "#17171B", "#F2B632", "#F29CA5", "#58B6E0");
        Range("Taille", s.Size, 0.4, 2, delegate(double v) { s.Size = v; });
        Range("Épaisseur du contour", s.OutlineWidth, 0, 6, delegate(double v) { s.OutlineWidth = v; });
        Check("Ombres sur le pelage", s.Shading, delegate(bool v) { s.Shading = v; });

        Title_("Pointeur");
        var row = new WrapPanel { Margin = new Thickness(0, 2, 0, 8) };
        string[] names = { "Patte", "Point", "Pointeur normal" };
        for (int i = 0; i < 3; i++)
        {
            int id = i;
            var r = new RadioButton { Content = names[i], IsChecked = s.Marker == i, Margin = new Thickness(0, 0, 22, 0), GroupName = "marker", Foreground = Ink };
            r.Checked += delegate { s.Marker = id; Changed(); };
            row.Children.Add(r);
        }
        root.Children.Add(row);
        Colours("Couleur", s.MarkerColor, false, delegate(string c) { s.MarkerColor = c; }, "#F2B632", "#17171B", "#E5484D", "#1F6F6B", "#58B6E0");
        Range("Taille du repère", s.MarkerSize, 0.4, 2, delegate(double v) { s.MarkerSize = v; });

        Title_("Mouvements");
        Check("Coup de patte au clic", s.Swat, delegate(bool v) { s.Swat = v; });
        Check("Roulade avec la molette", s.Roll, delegate(bool v) { s.Roll = v; });
        Check("S'accroche quand on fait glisser", s.Hold, delegate(bool v) { s.Hold = v; });
        Check("Étourdi quand on secoue la souris", s.Dizzy, delegate(bool v) { s.Dizzy = v; });
        Check("Sieste quand la souris ne bouge plus", s.Sleep, delegate(bool v) { s.Sleep = v; });

        Title_("Son et captures");
        Check("Activer les sons", s.Sound, delegate(bool v) { s.Sound = v; if (v) Sounds.Play("meow", s.Volume); });
        Range("Volume", s.Volume, 0, 1, delegate(double v) { s.Volume = v; });
        Check("Montrer l'animal dans les captures d'écran", s.ShowInCapture, delegate(bool v) { s.ShowInCapture = v; });

        root.Children.Add(new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 22, 0, 10),
            Text = pet.HotkeyOk ? "Ctrl + Alt + C met en pause ou relance l'animal."
                                : "Le raccourci Ctrl + Alt + C est déjà pris par un autre logiciel. Utilisez l'icône près de l'horloge pour la pause."
        });
        var quit = new Button { Content = "Quitter Chat Curseur", Padding = new Thickness(14, 7, 14, 7), HorizontalAlignment = HorizontalAlignment.Left, Background = Soft, BorderBrush = Rule, Foreground = Ink };
        quit.Click += delegate { s.Save(); Application.Current.Shutdown(); };
        root.Children.Add(quit);
    }

    void Title_(string t)
    {
        root.Children.Add(new TextBlock { Text = t, FontSize = 19, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, root.Children.Count == 0 ? 0 : 22, 0, 8) });
    }

    void Animals()
    {
        animals.Children.Clear();
        foreach (var sp in Species.All)
        {
            string name = sp.Name; bool on = s.Animal == name;
            var box = new StackPanel();
            box.Children.Add(new Image { Source = Tests.Portrait(new Settings { Animal = name, BodyColor = on ? s.BodyColor : "", EyeColor = s.EyeColor }, 144), Width = 72, Height = 72 });
            box.Children.Add(new TextBlock { Text = name, HorizontalAlignment = HorizontalAlignment.Center, FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal });
            var b = new Button { Content = box, Margin = new Thickness(3), Padding = new Thickness(4), Background = on ? Solid("#CFE3DF") : Soft, BorderBrush = on ? Accent : Rule, BorderThickness = new Thickness(on ? 2 : 1), Foreground = Ink };
            b.Click += delegate { s.Animal = name; Animals(); Changed(); };
            animals.Children.Add(b);
        }
    }

    Grid Row(string label, UIElement control)
    {
        var g = new Grid { Margin = new Thickness(0, 5, 0, 5) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(control, 1); g.Children.Add(control);
        root.Children.Add(g);
        return g;
    }

    void Colours(string label, string current, bool natural, Action<string> set, params string[] presets)
    {
        var w = new WrapPanel();
        Action<string> fill = null;
        fill = delegate(string cur)
        {
            w.Children.Clear();
            Action<string> pick = delegate(string c) { set(c); fill(c); Changed(); };
            if (natural)
            {
                var n = new Button { Content = "Naturel", Height = 28, Padding = new Thickness(8, 0, 8, 0), Margin = new Thickness(0, 0, 6, 0), Background = Soft, Foreground = Ink, BorderBrush = cur == "" ? Accent : Rule, BorderThickness = new Thickness(cur == "" ? 2 : 1) };
                n.Click += delegate { pick(""); };
                w.Children.Add(n);
            }
            foreach (var c in presets)
            {
                string col = c; bool on = string.Equals(cur, c, StringComparison.OrdinalIgnoreCase);
                var b = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 0, 6, 0), Background = Solid(c), BorderBrush = on ? Accent : Rule, BorderThickness = new Thickness(on ? 3 : 1), Cursor = Cursors.Hand };
                b.MouseLeftButtonUp += delegate { pick(col); };
                w.Children.Add(b);
            }
            var more = new Button { Content = "Autre…", Height = 28, Padding = new Thickness(8, 0, 8, 0), Background = Soft, BorderBrush = Rule, Foreground = Ink };
            more.Click += delegate
            {
                using (var d = new Forms.ColorDialog { FullOpen = true })
                {
                    if (cur != "") d.Color = System.Drawing.ColorTranslator.FromHtml(cur);
                    if (d.ShowDialog() == Forms.DialogResult.OK) pick(string.Format("#{0:X2}{1:X2}{2:X2}", d.Color.R, d.Color.G, d.Color.B));
                }
            };
            w.Children.Add(more);
        };
        fill(current);
        Row(label, w);
    }

    void Range(string label, double v, double min, double max, Action<double> set)
    {
        var sl = new Slider { Minimum = min, Maximum = max, Value = v, LargeChange = (max - min) / 8, SmallChange = (max - min) / 40, IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center };
        sl.ValueChanged += delegate { set(Math.Round(sl.Value, 2)); Changed(); };
        Row(label, sl);
    }

    void Check(string label, bool v, Action<bool> set)
    {
        var c = new CheckBox { Content = label, IsChecked = v, Margin = new Thickness(0, 4, 0, 4), Foreground = Ink };
        c.Click += delegate { set(c.IsChecked == true); Changed(); };
        root.Children.Add(c);
    }
}
