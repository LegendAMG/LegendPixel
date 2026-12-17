using System.Diagnostics;
using System.Windows.Controls.Primitives;
namespace LegendPixel;

/// <summary>La boîte à outils pour construire l'interface en une ligne : Ui.Text, Ui.Btn, Ui.Tile...</summary>
public static class Ui
{
    /// <summary>Mesure un élément sans limite de place, même s'il est déjà affiché dans un cadre plus petit.</summary>
    public static void Fit(FrameworkElement e) { void Dirty(DependencyObject d) { if (d is UIElement u) u.InvalidateMeasure(); for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) Dirty(VisualTreeHelper.GetChild(d, i)); } Dirty(e); e.Measure(new(double.PositiveInfinity, double.PositiveInfinity)); }
    // ---- textes et icônes (codes : https://learn.microsoft.com/windows/apps/design/style/segoe-fluent-icons-font)
    public static TextBlock Text(string s, double size = 13, string brush = "Fg", bool bold = false, bool wrap = false)
    {
        var t = new TextBlock { Text = s ?? "", FontSize = size, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap };
        t.SetResourceReference(TextBlock.ForegroundProperty, brush); t.SetResourceReference(TextBlock.FontFamilyProperty, "UiFont"); return t;
    }
    public static TextBlock Dim(string s, double size = 11.5, bool wrap = false) => Text(s, size, "Fg2", false, wrap);
    public static TextBlock Icon(string glyph, double size = 15, string brush = "Fg")
    {
        var t = new TextBlock { Text = glyph, FontSize = size, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, FontFamily = (FontFamily)Application.Current.Resources["Icons"] };
        t.SetResourceReference(TextBlock.ForegroundProperty, brush); return t;
    }
    // ---- mise en page
    public static StackPanel Row(params UIElement[] c) => Stack(Orientation.Horizontal, 8, c);
    public static StackPanel Col(params UIElement[] c) => Stack(Orientation.Vertical, 6, c);
    public static StackPanel Stack(Orientation o, double gap, params UIElement[] c)
    {
        var p = new StackPanel { Orientation = o }; bool first = true;
        foreach (var e in c.Where(x => x != null)) { if (!first && e is FrameworkElement f && f.Margin == default) f.Margin = o == Orientation.Horizontal ? new(gap, 0, 0, 0) : new(0, gap, 0, 0); first = false; p.Children.Add(e); }
        return p;
    }
    /// <summary>Colonnes : "*" prend la place libre, "auto" s'adapte, un nombre fixe la largeur.</summary>
    public static Grid Cols(string widths, double gap, params UIElement[] c)
    {
        var g = new Grid(); var w = widths.Split(',');
        for (int i = 0; i < w.Length; i++) { g.ColumnDefinitions.Add(new() { Width = Len(w[i]) }); if (i < c.Length && c[i] != null) { Grid.SetColumn(c[i], i); if (i > 0 && c[i] is FrameworkElement f && f.Margin == default) f.Margin = new(gap, 0, 0, 0); g.Children.Add(c[i]); } }
        return g;
    }
    public static Grid Rows(string heights, double gap, params UIElement[] c)
    {
        var g = new Grid(); var w = heights.Split(',');
        for (int i = 0; i < w.Length; i++) { g.RowDefinitions.Add(new() { Height = Len(w[i]) }); if (i < c.Length && c[i] != null) { Grid.SetRow(c[i], i); if (i > 0 && c[i] is FrameworkElement f && f.Margin == default) f.Margin = new(0, gap, 0, 0); g.Children.Add(c[i]); } }
        return g;
    }
    static GridLength Len(string s) => s == "auto" ? GridLength.Auto : s.EndsWith('*') ? new(s == "*" ? 1 : double.Parse(s[..^1], System.Globalization.CultureInfo.InvariantCulture), GridUnitType.Star) : new(double.Parse(s, System.Globalization.CultureInfo.InvariantCulture));
    public static WrapPanel Wrap(params UIElement[] c) { var p = new WrapPanel(); foreach (var e in c.Where(x => x != null)) { if (e is FrameworkElement f && f.Margin == default) f.Margin = new(0, 0, 6, 6); p.Children.Add(e); } return p; }
    public static ScrollViewer Scroll(UIElement c) => new() { Content = c, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false, PanningMode = PanningMode.VerticalOnly };
    public static Border Tile(UIElement child, double pad = 12, string brush = "Tile")
    {
        var b = new Border { Child = child, Padding = new(pad), CornerRadius = new(14) }; b.SetResourceReference(Border.BackgroundProperty, brush); return b;
    }
    public static Border Line() { var b = new Border { Height = 1, Margin = new(0, 8, 0, 8) }; b.SetResourceReference(Border.BackgroundProperty, "Line"); return b; }
    /// <summary>Écran vide avec une icône, une phrase et éventuellement un bouton.</summary>
    public static FrameworkElement Empty(string glyph, string text, UIElement action = null)
    {
        var t = Dim(text, 12.5, true); t.TextAlignment = TextAlignment.Center; t.MaxWidth = 380;
        if (action is FrameworkElement f) { f.HorizontalAlignment = HorizontalAlignment.Center; f.Margin = new(0, 12, 0, 0); }
        var s = Stack(Orientation.Vertical, 8, Icon(glyph, 26, "Fg2"), t, action); s.VerticalAlignment = VerticalAlignment.Center; s.HorizontalAlignment = HorizontalAlignment.Center; return s;
    }
    // ---- boutons et champs
    public static Button Btn(object content, Action click, string tip = null, bool accent = false)
    {
        var b = new Button { Content = content is string s ? s : content, ToolTip = tip }; b.Click += (_, _) => { if (click != null) Log.Try(click, "bouton"); };
        if (accent) { b.SetResourceReference(Control.BackgroundProperty, "Accent"); b.SetResourceReference(Control.ForegroundProperty, "OnAccent"); }
        return b;
    }
    public static Button IconBtn(string glyph, Action click, string tip = null, double size = 15, bool accent = false, double box = 32)
    {
        var b = Btn(Icon(glyph, size, accent ? "OnAccent" : "Fg"), click, tip, accent); b.Padding = new(0); b.Width = b.Height = box; if (!accent) b.Background = Brushes.Transparent; return b;
    }
    public static Button IconText(string glyph, string text, Action click, bool accent = false)
    {
        var t = Text(text, 12.5, accent ? "OnAccent" : "Fg"); return Btn(Stack(Orientation.Horizontal, 7, Icon(glyph, 13, accent ? "OnAccent" : "Fg"), t), click, null, accent);
    }
    public static Button Chip(string text, bool on, Action click) { var b = Btn(text, click, null, on); b.Padding = new(10, 4, 10, 4); b.FontSize = 12; return b; }
    public static CheckBox Toggle(string text, bool on, Action<bool> set) { var c = new CheckBox { Content = text, IsChecked = on }; c.Click += (_, _) => Log.Try(() => set(c.IsChecked == true), "interrupteur"); return c; }
    /// <summary>Un curseur qu'on glisse depuis n'importe où sur la barre. « set » n'est appelé que pour un geste de l'utilisateur, jamais quand le programme change la valeur.</summary>
    public static Slider Slide(double v, double min, double max, Action<double> set)
    {
        var s = new Slider { Minimum = min, Maximum = max, Value = v, IsMoveToPointEnabled = false, Cursor = Cursors.Hand }; // « MoveToPoint » avale l'appui avant nous
        void Go(double n) { n = Math.Clamp(n, min, max); s.BeginAnimation(System.Windows.Controls.Primitives.RangeBase.ValueProperty, null); if (n == s.Value) return; s.Value = n; Log.Try(() => set(n), "curseur"); }
        void Follow(MouseEventArgs e) { double w = s.ActualWidth - 14; if (w > 0) Go(min + Math.Clamp((e.GetPosition(s).X - 7) / w, 0, 1) * (max - min)); }
        s.PreviewMouseLeftButtonDown += (_, e) => { e.Handled = true; if (s.CaptureMouse()) Follow(e); }; s.PreviewMouseMove += (_, e) => { if (!s.IsMouseCaptured) return; if (e.LeftButton == MouseButtonState.Pressed) Follow(e); else s.ReleaseMouseCapture(); };
        s.PreviewMouseLeftButtonUp += (_, e) => { if (!s.IsMouseCaptured) return; e.Handled = true; s.ReleaseMouseCapture(); };
        s.PreviewMouseWheel += (_, e) => { Go(s.Value + Math.Sign(e.Delta) * (max - min) / 50); e.Handled = true; }; return s;
    }
    /// <summary>Amène un curseur à sa nouvelle valeur en douceur, sauf si on est en train de le glisser.</summary>
    public static void Glide(Slider s, double to)
    {
        if (s.IsMouseCaptured) return; double from = s.Value; if (Math.Abs(from - to) < .0005 * (s.Maximum - s.Minimum)) return; s.Value = to; var a = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(110)) { EasingFunction = new QuadraticEase(), FillBehavior = FillBehavior.Stop }; s.BeginAnimation(System.Windows.Controls.Primitives.RangeBase.ValueProperty, a);
    }
    /// <summary>Permet de glisser un fichier vers une autre application. Toujours une copie : l'original ne bouge pas.</summary>
    public static void DragFile(FrameworkElement e, string file, Action click = null)
    {
        Point start = default; bool down = false; if (click != null) e.Cursor = Cursors.Hand; e.MouseLeftButtonDown += (_, x) => { start = x.GetPosition(e); down = true; };
        e.MouseMove += (_, x) => { if (!down || x.LeftButton != MouseButtonState.Pressed || (x.GetPosition(e) - start).Length < 6) return; down = false; if (!File.Exists(file)) return; ShelfModule.Dragging = true; try { DragDrop.DoDragDrop(e, new DataObject(DataFormats.FileDrop, new[] { file }), DragDropEffects.Copy); } finally { ShelfModule.Dragging = false; } };
        e.MouseLeftButtonUp += (_, x) => { if (!down) return; down = false; if (click == null) return; x.Handled = true; Log.Try(click, "clic"); };
    }
    public static TextBox Input(string placeholder, string value = "", Action<string> enter = null, Action<string> changed = null)
    {
        var t = new TextBox { Tag = placeholder, Text = value ?? "" };
        if (enter != null) t.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Log.Try(() => enter(t.Text), "champ"); } };
        if (changed != null) t.TextChanged += (_, _) => Log.Try(() => changed(t.Text), "champ");
        return t;
    }
    public static ContextMenu Menu(params (string text, Action click)[] items) => Menu(items.Select(i => (i.text, i.click, false)).ToArray());
    public static ContextMenu Menu((string text, Action click, bool on)[] items)
    {
        var m = new ContextMenu(); MenuOpen(m);
        foreach (var (text, click, on) in items) { if (text == "-") { m.Items.Add(new Separator { Opacity = .2 }); continue; } var i = new MenuItem { Header = text, IsChecked = on }; i.Click += (_, _) => Log.Try(click, "menu"); m.Items.Add(i); }
        return m;
    }
    /// <summary>Nombre de menus ouverts : l'île ne se referme pas pendant ce temps.</summary>
    public static int OpenMenus;
    static void MenuOpen(ContextMenu m) { m.Opened += (_, _) => { OpenMenus++; ClickAway.Add(m, () => m.IsOpen = false); }; m.Closed += (_, _) => { OpenMenus = Math.Max(0, OpenMenus - 1); ClickAway.Remove(m); }; }
    public static void ShowMenu(FrameworkElement at, params (string, Action)[] items) { var m = Menu(items); m.PlacementTarget = at; m.Placement = PlacementMode.Bottom; m.IsOpen = true; }
    /// <summary>Liste déroulante sous forme de bouton.</summary>
    public static Button Choice(IEnumerable<(string value, string label)> options, string current, Action<string> set)
    {
        var list = options.ToList(); var lab = Text(list.FirstOrDefault(o => o.value == current).label ?? current, 12.5); lab.MaxWidth = 260;
        Button b = null; b = Btn(Stack(Orientation.Horizontal, 9, lab, Icon("", 9, "Fg2")), () =>
        {
            var m = Menu(list.Select(o => (o.label, (Action)(() => { current = o.value; lab.Text = o.label; set(o.value); }), o.value == current)).ToArray());
            m.PlacementTarget = b; m.Placement = PlacementMode.Bottom; m.IsOpen = true;
        }); return b;
    }
    // ---- images
    public static Border Image(ImageSource src, double w, double h, double radius = 8, Stretch stretch = Stretch.UniformToFill)
    {
        var b = new Border { Width = w, Height = h, CornerRadius = new(radius), SnapsToDevicePixels = true };
        if (src != null) b.Background = new ImageBrush(src) { Stretch = stretch }; else b.SetResourceReference(Border.BackgroundProperty, "Hover");
        RenderOptions.SetBitmapScalingMode(b, BitmapScalingMode.HighQuality); return b;
    }
    /// <summary>Charge l'icône d'un fichier sans bloquer l'interface.</summary>
    public static Border FileImage(string path, double size, bool iconOnly = false, double radius = 6, int px = 0, Action<Border> missing = null)
    {
        var b = new Border { Width = size, Height = size, CornerRadius = new(radius) }; RenderOptions.SetBitmapScalingMode(b, BitmapScalingMode.HighQuality);
        Sta.Run(() => Native.ShellImage(path, px > 0 ? px : Math.Max(32, (int)(size * 2)), iconOnly), img => { if (img == null) { missing?.Invoke(b); return; } var br = new ImageBrush(img) { Stretch = iconOnly ? Stretch.Uniform : Stretch.UniformToFill }; RenderOptions.SetBitmapScalingMode(br, BitmapScalingMode.HighQuality); b.Background = br; });
        return b;
    }
    // ---- vie des éléments
    /// <summary>Exécute « a » tout de suite puis toutes les « ms » millisecondes, tant que l'élément est affiché.</summary>
    public static T Live<T>(T el, int ms, Action a) where T : FrameworkElement
    {
        var t = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += (_, _) => Log.Try(a, "Live");
        el.Loaded += (_, _) => { Log.Try(a, "Live"); t.Start(); }; el.Unloaded += (_, _) => t.Stop(); return el;
    }
    /// <summary>Reconstruit l'élément à chaque fois que « sub » signale un changement.</summary>
    public static ContentControl Rebuild(Func<UIElement> build, Action<Action> sub, Action<Action> unsub)
    {
        var c = new ContentControl { Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        bool on = true, wait = false; void R() { if (wait) return; wait = true; c.Dispatcher.BeginInvoke(() => { wait = false; if (on) Log.Try(() => c.Content = build(), "Rebuild"); }); }
        sub(R); c.Content = build();
        c.Loaded += (_, _) => { if (!on) { on = true; sub(R); } }; c.Unloaded += (_, _) => { if (on) { on = false; unsub(R); } }; return c;
    }
    public static void Click(FrameworkElement e, Action a) { e.Cursor = Cursors.Hand; if (e is Border b && b.Background == null) b.Background = Brushes.Transparent; e.MouseLeftButtonUp += (_, ev) => { ev.Handled = true; Log.Try(a, "clic"); }; }
    public static void HoverTile(Border b, string normal = "Tile") { b.MouseEnter += (_, _) => b.SetResourceReference(Border.BackgroundProperty, "Hover"); b.MouseLeave += (_, _) => b.SetResourceReference(Border.BackgroundProperty, normal); }
    public static void Open(string target, string args = null, bool admin = false) => Log.Try(() => { var p = new ProcessStartInfo(target) { UseShellExecute = true }; if (args != null) p.Arguments = args; if (admin) p.Verb = "runas"; Process.Start(p)?.Dispose(); }, "Ouverture");
    /// <summary>N'ouvre que de vraies adresses web (jamais un fichier ou une commande).</summary>
    public static void OpenUrl(string url) { if (Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.Scheme == "https" || u.Scheme == "http")) Open(u.AbsoluteUri); }
    public static void CopyText(string s) => Log.Try(() => Clipboard.SetDataObject(s ?? "", true), "Copie");
    public static string Size(double b) { string[] u = Settings.Now.Lang == "fr" ? new[] { "o", "Ko", "Mo", "Go", "To" } : new[] { "B", "KB", "MB", "GB", "TB" }; int i = 0; while (b >= 1000 && i < 4) { b /= 1024; i++; } return b.ToString(b < 10 && i > 0 ? "0.0" : "0") + " " + u[i]; }
    public static string Ago(DateTime d) { var s = DateTime.Now - d; return s.TotalMinutes < 1 ? T("à l'instant") : s.TotalHours < 1 ? $"{(int)s.TotalMinutes} min" : s.TotalDays < 1 ? $"{(int)s.TotalHours} h" : d.ToString("d MMM", L.Culture); }
    public static string Dur(TimeSpan t) => t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{(int)t.TotalMinutes}:{t.Seconds:00}";
}

/// <summary>Un fil d'arrière-plan pour les opérations lentes du Shell (icônes, miniatures, liste des applis).</summary>
public static class Sta
{
    static readonly System.Collections.Concurrent.BlockingCollection<Action> q = new();
    static Sta()
    {
        for (int i = 0; i < 2; i++) { var t = new Thread(() => { foreach (var a in q.GetConsumingEnumerable()) Log.Try(a, "Sta"); }) { IsBackground = true, Name = "Sta" }; t.SetApartmentState(ApartmentState.STA); t.Start(); }
    }
    public static void Run<T>(Func<T> work, Action<T> then) => q.Add(() => { var r = work(); Application.Current?.Dispatcher.BeginInvoke(() => Log.Try(() => then(r), "Sta")); });
}

/// <summary>Accès Internet. N'est utilisé que par les fonctions que tu actives (météo, paroles, devises...).</summary>
public static class Web
{
    public static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(12) };
    static Web() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("LegendPixel/1.0");
    static readonly Dictionary<string, (DateTime at, string body)> cache = new();
    public static async Task<string> Get(string url, int cacheMinutes = 0)
    {
        if (cacheMinutes > 0 && cache.TryGetValue(url, out var c) && (DateTime.Now - c.at).TotalMinutes < cacheMinutes) return c.body;
        var s = await Http.GetStringAsync(url); if (cacheMinutes > 0) cache[url] = (DateTime.Now, s); return s;
    }
    public static async Task<System.Text.Json.JsonElement> Json(string url, int cacheMinutes = 0) => System.Text.Json.JsonDocument.Parse(await Get(url, cacheMinutes)).RootElement;
}
