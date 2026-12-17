using System.Windows.Controls.Primitives;
using System.Windows.Ink;
using Shape = System.Windows.Shapes.Path;
namespace LegendPixel;

/// <summary>L'outil de capture : zone, fenêtre, écran entier, forme libre, texte et pipette. L'écran est figé dès l'appui sur la touche.</summary>
public static class Snip
{
    static volatile bool on; static readonly List<SnipWindow> all = new(); public static bool On => on; public static string Kind = "zone"; public static List<Native.RECT> Wins = new();
    public static readonly (string id, string icon, string name)[] Kinds = { ("zone", "", "Zone"), ("fenetre", "", "Fenêtre"), ("ecran", "", "Écran entier"), ("libre", "", "Forme libre"), ("texte", "", "Copier du texte"), ("couleur", "", "Pipette") };
    public static void Open(string kind = null)
    {
        if (on) return; on = true; Kind = kind ?? Settings.Now.SnipKind; var l = Native.Monitors(); var here = CapturesModule.UnderCursor(); Wins = Windows(); var shots = l.Select(m => Native.GrabBitmap(m.Bounds)).ToList();
        for (int i = 0; i < l.Count; i++) all.Add(new SnipWindow(l[i], shots[i], l[i].H == here.H)); foreach (var w in all.ToList()) w.Launch();
    }
    public static void Close() { if (!on) return; on = false; var l = all.ToList(); all.Clear(); foreach (var w in l) w.Close(); App.TrimSoon(); }
    public static void Pick(string kind, SnipWindow from) { if (kind == "ecran") { from.TakeAll(); return; } Kind = kind; if (kind is "zone" or "fenetre" or "libre") { Settings.Now.SnipKind = kind; Settings.Touch(false); } foreach (var w in all) w.Reset(); }
    public static void Done(BitmapSource b) { var kind = Kind; Close(); if (kind == "texte") CapturesModule.ReadText(b); else CapturesModule.Save(b); }
    /// <summary>Les fenêtres visibles, de la plus haute à la plus basse, avec leur vrai contour (sans l'ombre).</summary>
    static List<Native.RECT> Windows()
    {
        var l = new List<Native.RECT>(); Native.EnumWindows((h, _) =>
        {
            if (!Native.IsWindowVisible(h) || Native.IsIconic(h) || Native.Cloaked(h) || Native.Title(h) is "" or "LegendPixel" or "LegendPixel barre" || (Native.GetWindowLongPtr(h, -20).ToInt64() & 0x20) != 0) return true;
            if (Native.DwmGetWindowAttribute(h, 9, out Native.RECT r, 16) != 0 && !Native.GetWindowRect(h, out r)) return true; if (r.Width > 30 && r.Height > 30) l.Add(r); return true;
        }, IntPtr.Zero); return l;
    }
}

/// <summary>Un écran figé et assombri. La partie choisie est éclairée par-dessus : seul ce qui change est redessiné.</summary>
public class SnipWindow : Window
{
    readonly Native.Monitor mon; readonly BitmapSource img; readonly Grid g = new(); readonly Image lit; readonly Shape edge = new() { Stroke = Brushes.White, StrokeThickness = 1.4, IsHitTestVisible = false }; readonly Border tip = new() { CornerRadius = new(8), Padding = new(9, 5, 9, 5), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false, Visibility = Visibility.Collapsed }, sw = new() { Width = 16, Height = 16, CornerRadius = new(4) }, bar; readonly TextBlock tx = Ui.Text("", 12.5);
    readonly List<(string id, Button b)> btns = new(); readonly List<Point> pts = new(); Point a; bool down; string hex = "#000000"; Rect win = Rect.Empty;
    /// <summary>Pixels de l'image par unité de la fenêtre. Toujours recalculé : sur un écran à 125 %, Windows change l'échelle de la fenêtre juste après son ouverture.</summary>
    double kx => g.ActualWidth > 0 ? img.PixelWidth / g.ActualWidth : 1; double ky => g.ActualHeight > 0 ? img.PixelHeight / g.ActualHeight : 1; public double Kx => kx; public double Ky => ky;
    public FrameworkElement Root => g; public Native.Monitor Mon => mon;
    public SnipWindow(Native.Monitor m, BitmapSource shot, bool tools)
    {
        mon = m; img = shot; Title = "LegendPixel capture"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true; Cursor = Cursors.Cross; Background = Brushes.Black; UseLayoutRounding = true;
        lit = new Image { Source = img, Stretch = Stretch.Fill, IsHitTestVisible = false }; g.Background = Brushes.Black; g.Children.Add(new Image { Source = Dim(img), Stretch = Stretch.Fill }); g.Children.Add(lit); g.Children.Add(edge); tip.SetResourceReference(Border.BackgroundProperty, "Menu"); tip.Child = Ui.Stack(Orientation.Horizontal, 8, sw, tx); g.Children.Add(tip); Content = g;
        if (tools)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var (id, ic, n) in Snip.Kinds) { var b = Ui.IconBtn(ic, () => Snip.Pick(id, this), T(n), 16, false, 38); b.Margin = new(0, 0, 3, 0); btns.Add((id, b)); p.Children.Add(b); }
            var line = new Border { Width = 1, Height = 22, Margin = new(5, 0, 6, 0) }; line.SetResourceReference(Border.BackgroundProperty, "Line"); p.Children.Add(line); p.Children.Add(Ui.IconBtn("", () => { Snip.Close(); CapturesModule.ToggleRecord(); }, T("Filmer"), 16, false, 38)); p.Children.Add(Ui.IconBtn("", Snip.Close, T("Fermer") + " (" + T("Échap") + ")", 13, false, 38));
            bar = new Border { Child = p, CornerRadius = new(14), Padding = new(7), Margin = new(0, 26, 0, 0), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Cursor = Cursors.Arrow, BorderThickness = new(1) }; bar.SetResourceReference(Border.BackgroundProperty, "Menu"); bar.SetResourceReference(Border.BorderBrushProperty, "Line"); bar.MouseLeftButtonDown += (_, e) => e.Handled = true; bar.MouseLeftButtonUp += (_, e) => e.Handled = true; g.Children.Add(bar);
        }
        Loaded += (_, _) => { if (App.Testing) Log.Write($"capture {mon.Dpi} : échelle à l'ouverture {kx:0.000}"); Reset(); }; g.SizeChanged += (_, _) => { if (!down) Reset(); }; DpiChanged += (_, _) => Dispatcher.BeginInvoke(Fill); KeyDown += (_, e) => { if (e.Key == Key.Escape) Snip.Close(); }; MouseRightButtonUp += (_, _) => Snip.Close();
        MouseMove += (_, e) => Move(e.GetPosition(g), bar?.IsMouseOver == true); MouseLeave += (_, _) => { if (down) return; tip.Visibility = Visibility.Collapsed; if (Snip.Kind == "fenetre") Light(null); };
        MouseLeftButtonDown += (_, e) => Press(e.GetPosition(g)); MouseLeftButtonUp += (_, e) => Release(e.GetPosition(g)); Closed += (_, _) => Content = null;
    }
    public void Launch()
    {
        var h = Native.Handle(this); bool keys = Keys2.On || App.Testing; Native.ExStyle(h, keys ? Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE : Native.WS_EX_TOOLWINDOW); Fill(); Show(); Fill(); if (!keys) { Native.SetForegroundWindow(h); Focus(); }
    }
    void Fill() { if (Content != null) Native.SetWindowPos(Native.Handle(this), Native.TOPMOST, mon.Bounds.Left, mon.Bounds.Top - (App.Testing ? App.Away : 0), mon.Bounds.Width, mon.Bounds.Height, Native.SWP_NOACTIVATE); }
    static BitmapSource Dim(BitmapSource s) { int w = s.PixelWidth, h = s.PixelHeight; var p = new int[w * h]; s.CopyPixels(p, w * 4, 0); for (int i = 0; i < p.Length; i++) { uint c = (uint)p[i]; p[i] = unchecked((int)(0xFF000000 | ((c & 0xFF00FF) * 140 >> 8 & 0xFF00FF) | ((c & 0xFF00) * 140 >> 8 & 0xFF00))); } var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, p, w * 4); b.Freeze(); return b; }
    public void Reset() { down = false; pts.Clear(); win = Rect.Empty; bool color = Snip.Kind == "couleur"; Light(color ? new RectangleGeometry(new(0, 0, g.ActualWidth, g.ActualHeight)) : null); if (color) edge.Data = null; sw.Visibility = color ? Visibility.Visible : Visibility.Collapsed; tip.Visibility = Visibility.Collapsed; foreach (var (id, b) in btns) { bool me = id == Snip.Kind; if (me) b.SetResourceReference(BackgroundProperty, "Accent"); else b.Background = Brushes.Transparent; ((TextBlock)b.Content).SetResourceReference(TextBlock.ForegroundProperty, me ? "OnAccent" : "Fg"); } }
    void Light(Geometry q) { lit.Clip = q ?? Geometry.Empty; edge.Data = q; }
    void Say(Point p, string s) { tx.Text = s; tip.Margin = new(Math.Min(p.X + 18, g.ActualWidth - 190), Math.Min(p.Y + 20, g.ActualHeight - 44), 0, 0); tip.Visibility = Visibility.Visible; }
    public void Press(Point p) { if (Snip.Kind == "couleur") { var c = hex; Snip.Close(); Ui.CopyText(c); App.Say(new Toast { Glyph = "", Title = c + " " + T("copié"), Small = true, Seconds = 2 }); return; } a = p; down = true; pts.Clear(); pts.Add(p); if (!App.Testing) CaptureMouse(); if (bar != null) bar.Visibility = Visibility.Hidden; }
    public void Move(Point p, bool overBar = false)
    {
        if (overBar && !down) { tip.Visibility = Visibility.Collapsed; return; } p = new(Math.Clamp(p.X, 0, g.ActualWidth), Math.Clamp(p.Y, 0, g.ActualHeight));
        switch (Snip.Kind)
        {
            case "couleur": var px = new int[1]; img.CopyPixels(new((int)Math.Clamp(p.X * kx, 0, img.PixelWidth - 1), (int)Math.Clamp(p.Y * ky, 0, img.PixelHeight - 1), 1, 1), px, 4, 0); var c = Color.FromRgb((byte)(px[0] >> 16), (byte)(px[0] >> 8), (byte)px[0]); hex = $"#{c.R:X2}{c.G:X2}{c.B:X2}"; sw.Background = new SolidColorBrush(c); Say(p, $"{hex}   rgb({c.R}, {c.G}, {c.B})"); break;
            case "fenetre":
                int X = mon.Bounds.Left + (int)(p.X * kx), Y = mon.Bounds.Top + (int)(p.Y * ky); var w = Snip.Wins.FirstOrDefault(r => r.Contains(new() { X = X, Y = Y })); var q = w.Width == 0 ? Rect.Empty : Rect.Intersect(new((w.Left - mon.Bounds.Left) / kx, (w.Top - mon.Bounds.Top) / ky, w.Width / kx, w.Height / ky), new(0, 0, g.ActualWidth, g.ActualHeight));
                if (q != win) { win = q; Light(q.IsEmpty ? null : new RectangleGeometry(q)); } break;
            case "libre": if (!down || (p - pts[^1]).Length < 2) return; pts.Add(p); Light(Loop(1, 1)); break;
            default: if (!down) return; var s = new Rect(a, p); Light(new RectangleGeometry(s)); Say(p, $"{s.Width * kx:0} × {s.Height * ky:0}"); break;
        }
    }
    Geometry Loop(double x, double y, double ox = 0, double oy = 0) { var q = new StreamGeometry(); using (var c = q.Open()) { c.BeginFigure(new(pts[0].X * x - ox, pts[0].Y * y - oy), true, true); c.PolyLineTo(pts.Skip(1).Select(t => new Point(t.X * x - ox, t.Y * y - oy)).ToList(), true, true); } q.Freeze(); return q; }
    public void Release(Point p)
    {
        if (!down) return; down = false; ReleaseMouseCapture(); p = new(Math.Clamp(p.X, 0, g.ActualWidth), Math.Clamp(p.Y, 0, g.ActualHeight)); void Again() { Reset(); if (bar != null) bar.Visibility = Visibility.Visible; }
        if (Snip.Kind == "fenetre") { if (win.IsEmpty) Again(); else Snip.Done(Cut(win)); return; }
        if (Snip.Kind == "libre")
        {
            if (pts.Count < 4) { Again(); return; } var b = Loop(1, 1).Bounds; if (b.Width * kx < 5 || b.Height * ky < 5) { Again(); return; } var cut = Cut(b); var v = new DrawingVisual(); using (var d = v.RenderOpen()) { d.PushClip(Loop(kx, ky, Math.Floor(b.X * kx), Math.Floor(b.Y * ky))); d.DrawImage(cut, new(0, 0, cut.PixelWidth, cut.PixelHeight)); }
            var r = new RenderTargetBitmap(cut.PixelWidth, cut.PixelHeight, 96, 96, PixelFormats.Pbgra32); r.Render(v); r.Freeze(); Snip.Done(r); return;
        }
        var z = new Rect(a, p); if (z.Width * kx < 5 || z.Height * ky < 5) { Again(); return; } Snip.Done(Cut(z));
    }
    BitmapSource Cut(Rect r) { int x = (int)Math.Floor(r.X * kx), y = (int)Math.Floor(r.Y * ky), w = Math.Max(1, Math.Min((int)Math.Round(r.Width * kx), img.PixelWidth - x)), h = Math.Max(1, Math.Min((int)Math.Round(r.Height * ky), img.PixelHeight - y)); var px = new int[w * h]; img.CopyPixels(new Int32Rect(x, y, w, h), px, w * 4, 0); var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, px, w * 4); b.Freeze(); return b; }
    public void TakeAll() { Snip.Kind = "ecran"; Snip.Done(img); }
}

/// <summary>L'éditeur d'une capture : stylo, surligneur, flèche, cadre, flou, rognage.</summary>
public class CaptureEditor : Window
{
    readonly string file; BitmapSource img; readonly Image view = new() { Stretch = Stretch.Fill }; readonly InkCanvas ink = new() { Background = Brushes.Transparent, Focusable = false }; readonly Canvas top = new() { Background = Brushes.Transparent, Visibility = Visibility.Collapsed }; readonly System.Windows.Shapes.Rectangle box = new() { StrokeThickness = 2, Stroke = Brushes.White, StrokeDashArray = new() { 4, 3 }, Fill = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)), Visibility = Visibility.Collapsed }; readonly Grid sheet = new(); readonly StackPanel tools = new() { Orientation = Orientation.Horizontal }; readonly TextBlock note = Ui.Dim("", 12);
    readonly Stack<(BitmapSource i, StrokeCollection s)> undo = new(), redo = new(); (BitmapSource i, StrokeCollection s) now; bool quiet, down, dirty; Point a; string tool = "stylo"; Color color = Color.FromRgb(255, 59, 48); double size = 5; Stroke draft;
    static readonly (string id, string icon, string name)[] all = { ("stylo", "", "Stylo"), ("surligneur", "", "Surligneur"), ("fleche", "", "Flèche"), ("cadre", "", "Cadre"), ("flou", "", "Cacher une partie"), ("gomme", "", "Gomme"), ("rogner", "", "Rogner") };
    public CaptureEditor(string f)
    {
        file = f; var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreImageCache; b.UriSource = new(f); b.EndInit(); b.Freeze(); img = b;
        Title = "LegendPixel · " + Path.GetFileName(f); Width = Math.Clamp(img.PixelWidth + 80, 760, 1280); Height = Math.Clamp(img.PixelHeight + 170, 480, 820); MinWidth = 640; MinHeight = 400; WindowStartupLocation = WindowStartupLocation.CenterScreen; SetResourceReference(BackgroundProperty, "Menu"); Icon = new BitmapImage(new(Path.Combine(AppContext.BaseDirectory, "Assets", "legend.png"))); UseLayoutRounding = true;
        top.Children.Add(box); sheet.Children.Add(view); sheet.Children.Add(ink); sheet.Children.Add(top); sheet.ClipToBounds = true; RenderOptions.SetBitmapScalingMode(view, BitmapScalingMode.HighQuality);
        var dots = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; foreach (var h in new[] { "#FF3B30", "#FF9500", "#FFCC00", "#34C759", "#0A84FF", "#BF5AF2", "#FFFFFF", "#000000" }) { var c = Theme.C(h); var d = new Border { Width = 20, Height = 20, CornerRadius = new(10), Margin = new(0, 0, 6, 0), Background = new SolidColorBrush(c), BorderThickness = new(1) }; d.SetResourceReference(Border.BorderBrushProperty, "Line"); Ui.Click(d, () => { color = c; if (tool is "gomme" or "flou" or "rogner") Use("stylo"); else Use(tool); }); dots.Children.Add(d); }
        var w = Ui.Slide(size, 2, 30, v => { size = v; Use(tool); }); w.Width = 100; w.VerticalAlignment = VerticalAlignment.Center; w.ToolTip = T("Épaisseur");
        var left = Ui.Stack(Orientation.Horizontal, 12, tools, dots, w, Ui.Stack(Orientation.Horizontal, 2, Ui.IconBtn("", Undo, T("Annuler") + " (Ctrl+Z)", 14), Ui.IconBtn("", Redo, T("Rétablir") + " (Ctrl+Y)", 14)));
        var right = Ui.Stack(Orientation.Horizontal, 7, Ui.IconText("", T("Copier"), Copy), Ui.IconText("", T("Enregistrer"), Save, true)); var hint = Ui.Cols("*,auto,auto", 10, note, Ui.IconText("", T("Copier le texte"), () => CapturesModule.ReadText(Flat())), Ui.IconText("", T("Enregistrer sous"), SaveAs));
        var body = Ui.Rows("auto,*,auto", 12, new WrapPanel { Children = { left } }, new Viewbox { Child = sheet, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly }, Ui.Cols("*,auto", 10, hint, right)); body.Margin = new(16); Content = body;
        ink.Strokes.StrokesChanged += Changed; Show2(); now = (img, ink.Strokes.Clone()); Use("stylo");
        top.MouseLeftButtonDown += (_, e) => Press(e.GetPosition(top)); top.MouseMove += (_, e) => { if (down) Drag(e.GetPosition(top)); }; top.MouseLeftButtonUp += (_, e) => Drop2(e.GetPosition(top));
        PreviewKeyDown += (_, e) => { bool c = Keyboard.Modifiers == ModifierKeys.Control; if (e.Key == Key.Escape) Close(); else if (c && e.Key == Key.Z) Undo(); else if (c && e.Key == Key.Y) Redo(); else if (c && e.Key == Key.C) Copy(); else if (c && e.Key == Key.S) Save(); else return; e.Handled = true; };
        SourceInitialized += (_, _) => Native.DarkTitle(Native.Handle(this), true); Closed += (_, _) => { Content = null; view.Source = null; undo.Clear(); redo.Clear(); App.TrimSoon(); };
    }
    public static void Open(string f) => Log.Try(() => { if (f.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase)) { Ui.Open(f); return; } var w = new CaptureEditor(f); w.Show(); w.Activate(); }, "Éditeur");
    void Show2() { view.Source = img; sheet.Width = img.PixelWidth; sheet.Height = img.PixelHeight; }
    void Changed(object s, StrokeCollectionChangedEventArgs e) { if (!quiet) Mark(); }
    void Mark() { undo.Push(now); redo.Clear(); now = (img, ink.Strokes.Clone()); dirty = true; note.Text = ""; }
    void Put((BitmapSource i, StrokeCollection s) x) { quiet = true; img = x.i; Show2(); ink.Strokes.StrokesChanged -= Changed; ink.Strokes = x.s.Clone(); ink.Strokes.StrokesChanged += Changed; quiet = false; now = x; dirty = true; }
    public void Undo() { if (undo.Count == 0) return; redo.Push(now); Put(undo.Pop()); } void Redo() { if (redo.Count == 0) return; undo.Push(now); Put(redo.Pop()); }
    // l'épaisseur suit la taille de l'image : sur une grande capture réduite à l'écran, le trait garde la même allure
    double Thick => size * Math.Max(1, img.PixelWidth / 1300.0);
    DrawingAttributes Pen() => tool == "surligneur" ? new() { Color = color, Width = Thick * 1.2, Height = Thick * 4, StylusTip = StylusTip.Rectangle, IsHighlighter = true } : new() { Color = color, Width = Thick, Height = Thick, FitToCurve = tool == "stylo" };
    public void Use(string t)
    {
        tool = t; tools.Children.Clear(); foreach (var (id, ic, n) in all) { bool me = id == t; var b = Ui.IconBtn(ic, () => Use(id), T(n), 15, me, 34); b.Margin = new(0, 0, 3, 0); tools.Children.Add(b); }
        bool own = t is "fleche" or "cadre" or "flou" or "rogner"; top.Visibility = own ? Visibility.Visible : Visibility.Collapsed; top.Cursor = Cursors.Cross; ink.EditingMode = t == "gomme" ? InkCanvasEditingMode.EraseByStroke : InkCanvasEditingMode.Ink; if (t is "stylo" or "surligneur") ink.DefaultDrawingAttributes = Pen(); box.StrokeThickness = 2 * Math.Max(1, img.PixelWidth / 1300.0);
    }
    public void Press(Point p) { a = p; down = true; if (!App.Testing) top.CaptureMouse(); }
    public void Drag(Point p)
    {
        if (tool is "flou" or "rogner") { var r = new Rect(a, p); Canvas.SetLeft(box, r.X); Canvas.SetTop(box, r.Y); box.Width = r.Width; box.Height = r.Height; box.Visibility = Visibility.Visible; return; }
        quiet = true; if (draft != null) ink.Strokes.Remove(draft); draft = Shape2(a, p); ink.Strokes.Add(draft); quiet = false;
    }
    Stroke Shape2(Point s, Point e)
    {
        var l = new StylusPointCollection(); void Add(double x, double y) => l.Add(new StylusPoint(x, y)); if (tool == "cadre") { Add(s.X, s.Y); Add(e.X, s.Y); Add(e.X, e.Y); Add(s.X, e.Y); Add(s.X, s.Y); }
        else { var v = e - s; double n = Math.Max(1, v.Length), k = Math.Min(n * .4, Thick * 4.5), t = Math.Atan2(v.Y, v.X); Add(s.X, s.Y); Add(e.X, e.Y); Add(e.X - k * Math.Cos(t - .5), e.Y - k * Math.Sin(t - .5)); Add(e.X, e.Y); Add(e.X - k * Math.Cos(t + .5), e.Y - k * Math.Sin(t + .5)); }
        return new Stroke(l, Pen());
    }
    public void Drop2(Point p)
    {
        if (!down) return; down = false; top.ReleaseMouseCapture(); box.Visibility = Visibility.Collapsed; if (tool is "fleche" or "cadre") { if (draft != null) { draft = null; Mark(); } return; }
        var r = Rect.Intersect(new Rect(a, p), new(0, 0, img.PixelWidth, img.PixelHeight)); if (r.IsEmpty || r.Width < 4 || r.Height < 4) return; var f = Flat(); var z = new Int32Rect((int)r.X, (int)r.Y, Math.Max(1, (int)r.Width), Math.Max(1, (int)r.Height));
        if (tool == "rogner") { var px = new int[z.Width * z.Height]; f.CopyPixels(z, px, z.Width * 4, 0); Bake(BitmapSource.Create(z.Width, z.Height, 96, 96, PixelFormats.Pbgra32, null, px, z.Width * 4)); } else Bake(Mosaic(f, z));
    }
    /// <summary>Fond image et dessins en une seule image, qui devient le nouveau fond.</summary>
    void Bake(BitmapSource b) { if (b.CanFreeze) b.Freeze(); quiet = true; img = b; ink.Strokes.Clear(); quiet = false; Show2(); Mark(); }
    static BitmapSource Mosaic(BitmapSource f, Int32Rect z)
    {
        int w = f.PixelWidth, h = f.PixelHeight, n = Math.Max(10, Math.Min(z.Width, z.Height) / 7); var p = new int[w * h]; f.CopyPixels(p, w * 4, 0);
        for (int y = z.Y; y < z.Y + z.Height; y += n) for (int x = z.X; x < z.X + z.Width; x += n) { int x2 = Math.Min(x + n, z.X + z.Width), y2 = Math.Min(y + n, z.Y + z.Height), A = 0, R = 0, G = 0, B = 0, c = (x2 - x) * (y2 - y); for (int j = y; j < y2; j++) for (int i = x; i < x2; i++) { int v = p[j * w + i]; A += v >> 24 & 255; R += v >> 16 & 255; G += v >> 8 & 255; B += v & 255; } int m = A / c << 24 | R / c << 16 | G / c << 8 | B / c; for (int j = y; j < y2; j++) for (int i = x; i < x2; i++) p[j * w + i] = m; }
        return BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, p, w * 4);
    }
    public BitmapSource Flat() { var v = new DrawingVisual(); using (var d = v.RenderOpen()) { d.DrawImage(img, new(0, 0, img.PixelWidth, img.PixelHeight)); ink.Strokes.Draw(d); } var r = new RenderTargetBitmap(img.PixelWidth, img.PixelHeight, 96, 96, PixelFormats.Pbgra32); r.Render(v); r.Freeze(); return r; }
    void Copy() { Log.Try(() => Clipboard.SetImage(Flat()), "Copie"); note.Text = T("Copié"); }
    public void Save() { Write(file); dirty = false; note.Text = T("Enregistré"); Native.DropImages(); Module.Get<CapturesModule>().Notify(); }
    void Write(string f) { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(Flat())); using var s = File.Create(f); e.Save(s); }
    void SaveAs() { var d = new Microsoft.Win32.SaveFileDialog { Filter = "PNG|*.png", FileName = Path.GetFileName(file) }; if (d.ShowDialog(this) == true) { Write(d.FileName); note.Text = T("Enregistré"); } }
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e) { if (dirty && !App.Testing) { var r = MessageBox.Show(this, T("Enregistrer les modifications ?"), "LegendPixel", MessageBoxButton.YesNoCancel); if (r == MessageBoxResult.Cancel) e.Cancel = true; else if (r == MessageBoxResult.Yes) Save(); } base.OnClosing(e); }
}
