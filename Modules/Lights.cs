using System.Windows.Shapes;
namespace LegendPixel;

/// <summary>Lumières : les barres Govee, l'ampoule Hue et la synchronisation avec l'écran, à travers Legend Ambilight.</summary>
public class LightsModule : Module
{
    public override string Id => "lights"; public override string Title => "Lumières"; public override string Icon => "\uEA80"; public override int Order => 45; public override Size Size => new(760, 384);
    public override string Small() => !Ambi.Online ? null : Ambi.Syncing ? T("Synchro") + " · " + Ambi.ProfileName(Ambi.Profile) : Ambi.Lights.Any(l => l.On == true) ? T("Lumières allumées") : null;
    string target = "all", note; bool bad; string sig; readonly HashSet<string> sending = new();
    public override void Start() { Ambi.Changed += () => { SmallSoon(); var s = Sig(); if (s != sig) { sig = s; Notify(); } }; Ambi.Start(); }
    public override void Stop() => Ambi.Stop();
    static string Sig() => $"{Ambi.Online}{Ambi.Starting}{Ambi.Syncing}{Ambi.Profile}{Ambi.AutoProfile}{Ambi.Routine}{string.Join(";", Ambi.Later.Select(l => l.Id))}{string.Join(";", Ambi.Profiles)}{string.Join(";", Ambi.Routines)}" + string.Join(";", Ambi.Lights.Select(l => $"{l.Id}{l.Link}{l.Synced}{l.Included}{l.On}{l.Brightness}{l.Color}{l.Kelvin}{l.Limit}{l.Zone}"));

    public override FrameworkElement Build() { note = null; sig = Sig(); Ambi.Refresh(); return Rebuild(View); }
    void Say(string err) { note = err; bad = err != null; Notify(); }
    void Do(Func<Task<string>> t) => Log.Run(async () => Say(await t()), "Lumières");
    void Put(string id, object cmd) { note = null; sending.Add(id); Notify(); Ambi.Light(id, cmd, e => { sending.Remove(id); Say(e); }); }
    static bool Dragging => Mouse.LeftButton == MouseButtonState.Pressed;

    UIElement held;
    UIElement View()
    {
        if (held != null && Dragging) { Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Background, async () => { while (Dragging) await Task.Delay(60); Notify(); }); return held; } // ne jamais reconstruire sous la souris
        if (!Ambi.Online) return Ambi.Starting ? Ui.Empty("\uEA80", T("Ouverture de Legend Ambilight…")) : !Ambi.CanLaunch ? Ui.Empty("\uEA80", T("Legend Ambilight n'est pas installé sur ce PC.")) : Ui.Empty("\uEA80", T("Legend Ambilight est fermé. Tes lampes restent commandées par Alexa et tes applications."), Ui.IconText("\uE768", T("Ouvrir en arrière-plan"), () => Ambi.Launch(false), true));
        if (target != "all" && Ambi.Light(target) == null) target = "all";
        var left = new StackPanel(); if (Ambi.Lights.Count > 1) left.Children.Add(Card(null)); foreach (var l in Ambi.Lights) left.Children.Add(Card(l)); if (Ambi.Light("hue") is { Limit: { } lim }) left.Children.Add(Limit(lim));
        return held = Ui.Rows("auto,*,auto", 8, Head(), Ui.Cols("*,252", 10, Ui.Scroll(left), Picker()), Foot());
    }

    // ---- synchronisation
    FrameworkElement Head()
    {
        bool on = Ambi.Syncing; var halo = new Halo { Width = 34, Height = 34, On = on }; string who = string.Join(T(" et "), Ambi.Lights.Where(l => l.Synced).Select(l => l.Id == "hue" ? T("ampoule") : T("barres")));
        string what = on ? T("Suivi en direct : ") + who : Ambi.Lights.Any(l => l.Included) ? T("À l'arrêt, les lampes sont libres") : T("Aucune lampe incluse");
        var tx = Ui.Stack(Orientation.Vertical, 1, Ui.Text(T("Synchronisation avec l'écran"), 13.5, "Fg", true), Ui.Dim(what)); tx.VerticalAlignment = VerticalAlignment.Center;
        var prof = Ui.Choice(Ambi.Profiles, Ambi.Profile, v => Do(() => Ambi.Set(new { profile = v }))); prof.ToolTip = Ambi.AutoProfile ? T("Profil choisi automatiquement selon l'application") : T("Profil de synchronisation");
        var go = Ui.IconText(on ? "\uE71A" : "\uE768", T(on ? "Arrêter" : "Démarrer"), () => Do(() => Ambi.Sync(!on)), !on); go.IsEnabled = on || Ambi.Lights.Any(l => l.Included);
        return Ui.Tile(Ui.Cols("auto,*,auto,auto,auto", 9, halo, tx, prof, go, Ui.IconBtn("\uE8A7", () => { App.Main.Close2(); Ambi.Launch(true); }, T("Ouvrir Legend Ambilight"), 13, false, 30)), 10);
    }

    // ---- lampes
    string State(AmbiLight l) => sending.Contains(l.Id) || sending.Contains("all") ? T("Envoi…") : l.Link switch
    {
        "connected" when l.Synced => T("Suit l'écran"), "searching" or "connecting" => T("Connexion…"), "reconnecting" => T("Reconnexion…"), "bluetoothOff" => T("Bluetooth du PC désactivé"), "notFound" => T(l.Id == "govee" ? "Occupées ou éteintes" : "Introuvable"), "radioStuck" => T("Bluetooth bloqué"), "paused" => T("En pause, éteinte ailleurs"), "notPaired" => T("Pas encore associée"),
        _ => l.On == null ? T("Disponible") : l.On == false ? T(l.Id == "govee" ? "Éteintes" : "Éteinte") : T(l.Id == "govee" ? "Allumées" : "Allumée") + (l.Brightness is { } b ? $" · {b:0} %" : "")
    };
    Border Card(AmbiLight l)
    {
        string id = l?.Id ?? "all"; bool sel = target == id, any = l == null ? Ambi.Lights.Any(x => x.On == true || x.Synced) : l.On == true || l.Synced; var c = l == null ? default(Color?) : Tint(l);
        var ic = Ui.Icon(l == null ? "\uE781" : id == "hue" ? "\uEA80" : "\uE7F4", 16, l?.Trouble == true ? "Fg2" : "Fg"); if (c is { } k && any) ic.Foreground = new SolidColorBrush(k);
        var st = Ui.Dim(l == null ? T("Un réglage s'applique aux deux") : State(l), 11); if (l?.Trouble == true) st.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
        var name = Ui.Stack(Orientation.Vertical, 0, Ui.Text(l == null ? T("Toutes les lumières") : T(l.Name), 12.5, "Fg", true), st); name.VerticalAlignment = VerticalAlignment.Center;
        Slider s = null; if (l == null || !l.Synced) { double v = l?.Brightness ?? Ambi.Lights.Select(x => x.Brightness).FirstOrDefault(x => x != null) ?? 100; s = Ui.Slide(v, 1, 100, x => { s.ToolTip = $"{x:0} %"; Put(id, new { brightness = Math.Round(x) }); }); s.ToolTip = $"{T("Luminosité")} {v:0} %"; s.VerticalAlignment = VerticalAlignment.Center; s.Width = 112; }
        Button sync = null; if (l != null) { sync = Ui.Btn(Ui.Stack(Orientation.Horizontal, 5, Ui.Icon(l.Included ? "\uE73E" : "\uE710", 10, l.Included ? "Accent" : "Fg2"), Ui.Text(T("Synchro"), 11.5, l.Included ? "Fg" : "Fg2")), () => Do(() => Ambi.Set(new { lights = new Dictionary<string, bool> { [id] = !l.Included } })), T(l.Included ? "Suit l'écran pendant la synchronisation. Cliquer pour l'exclure." : "Ne suit pas l'écran. Cliquer pour l'inclure.")); sync.Padding = new(9, 5, 10, 5); sync.VerticalAlignment = VerticalAlignment.Center; }
        var pow = Ui.IconBtn("\uE7E8", () => Put(id, new { on = !any }), T(any ? "Éteindre" : "Allumer"), 14, any, 30); if (l?.Busy == true) pow.Opacity = .6;
        var t = Ui.Tile(Ui.Cols("24,*,auto,auto,auto", 9, ic, name, s, sync, pow), 9); t.Margin = new(0, 0, 6, 6); t.BorderThickness = new(1); if (sel) t.SetResourceReference(Border.BorderBrushProperty, "Accent"); else t.BorderBrush = Brushes.Transparent; t.ToolTip = l == null ? null : T(l.Explain); Ui.Click(t, () => { target = id; Notify(); }); Ui.HoverTile(t); return t;
    }
    FrameworkElement Limit(double lim)
    {
        var v = Ui.Dim($"{lim:0} %", 11.5); v.Width = 36; v.TextAlignment = TextAlignment.Right; DispatcherTimer w = null;
        var s = Ui.Slide(lim, 5, 100, x => { v.Text = $"{x:0} %"; w?.Stop(); var tm = w = new() { Interval = TimeSpan.FromMilliseconds(150) }; tm.Tick += (_, _) => { tm.Stop(); Log.Run(() => Ambi.Set(new { hueLimit = Math.Round(x) })); }; tm.Start(); }); s.VerticalAlignment = VerticalAlignment.Center; s.Width = 112;
        var r = Ui.Cols("24,*,auto,auto", 9, Ui.Icon("\uE793", 14, "Fg2"), Ui.Dim(T("Limite de l'ampoule pendant la synchro"), 11.5), s, v); r.Margin = new(10, 4, 16, 0); r.ToolTip = T("Luminosité maximale de l'ampoule quand elle suit l'écran"); return r;
    }
    static Color? Tint(AmbiLight l) => l.Synced ? Theme.Accent : l.Color != null ? Theme.C(l.Color) : l.Kelvin is { } k ? ColorWheel.White(k) : null;

    // ---- couleur
    FrameworkElement Picker()
    {
        var l = target == "all" ? Ambi.Lights.FirstOrDefault(x => x.Color != null) : Ambi.Light(target); var id = target; var dot = new Border { Width = 22, Height = 22, CornerRadius = new(11), Background = new SolidColorBrush(l?.Color != null ? Theme.C(l.Color) : ColorWheel.White(l?.Kelvin ?? 2700)) };
        var wheel = new ColorWheel { Width = 140, Height = 140, Current = l?.Color != null ? Theme.C(l.Color) : null }; wheel.Pick += c => { dot.Background = new SolidColorBrush(c); Put(id, new { color = $"#{c.R:X2}{c.G:X2}{c.B:X2}" }); };
        var sw = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, VerticalAlignment = VerticalAlignment.Center }; foreach (var (h, n) in new[] { ("#FF0000", "Rouge"), ("#FF6A00", "Orange"), ("#FFC400", "Jaune"), ("#00FF00", "Vert"), ("#00E5FF", "Cyan"), ("#0000FF", "Bleu"), ("#8A2BFF", "Violet"), ("#FF2D95", "Rose") }) { var b = new Border { Width = 24, Height = 24, CornerRadius = new(12), Margin = new(4), Background = new SolidColorBrush(Theme.C(h)), ToolTip = T(n) }; Ui.Click(b, () => { dot.Background = b.Background; Put(id, new { color = h }); }); sw.Children.Add(b); }
        var kel = Ui.Slide(l?.Kelvin ?? 2700, 2200, 6500, v => { dot.Background = new SolidColorBrush(ColorWheel.White((int)v)); Put(id, new { kelvin = (int)Math.Round(v / 50) * 50 }); }); kel.ToolTip = T("Température du blanc"); kel.VerticalAlignment = VerticalAlignment.Center;
        var strip = new Border { Height = 4, CornerRadius = new(2), Margin = new(7, 0, 7, 0), Background = new LinearGradientBrush(ColorWheel.White(2200), ColorWheel.White(6500), 0) };
        var who = target == "all" ? T("Toutes") : target == "hue" ? T("Ampoule") : T("Barres"); var p = Ui.Stack(Orientation.Vertical, 8, Ui.Cols("auto,*", 9, dot, Ui.Text(who, 12.5, "Fg", true)), Ui.Cols("auto,*", 14, wheel, sw), Ui.Cols("auto,*,auto", 6, Ui.Dim(T("Chaud"), 10.5), Ui.Stack(Orientation.Vertical, 0, kel, strip), Ui.Dim(T("Froid"), 10.5)));
        var t = Ui.Tile(p, 11); if (Ambi.Syncing && (target == "all" ? Ambi.Lights.Any(x => x.Synced) : l?.Synced == true)) t.ToolTip = T("Choisir une couleur retire la lampe de la synchronisation."); return t;
    }

    // ---- routines et minuteries
    FrameworkElement Foot()
    {
        var w = new WrapPanel(); void Add(FrameworkElement e) { e.Margin = new(0, 0, 6, 0); w.Children.Add(e); } bool running = Ambi.Routine?.state == "running";
        foreach (var (id, name) in Ambi.Routines) { bool night = id == "goodnight"; var b = Ui.IconText(night ? "\uE708" : "\uE768", running && Ambi.Routine?.name == name ? T("En cours…") : name, () => Do(() => Ambi.Run(id))); b.ToolTip = T(night ? "Arrête la synchronisation et met les lampes en rouge à 1 %" : "Lancer la routine"); b.IsEnabled = !running; Add(b); }
        if (Ambi.Syncing) { Button d = null; d = Ui.IconText("\uE916", T("Arrêter dans…"), null); d.Click += (_, _) => Ui.ShowMenu(d, new[] { 10, 20, 30, 45, 60, 120 }.Select(m => ($"{m} min", (Action)(() => Do(() => Ambi.After(m, "stopSync"))))).ToArray()); Add(d); }
        foreach (var x in Ambi.Later) { var b = Ui.IconText("\uE711", $"{T(x.Label)} · {L.Hour(x.At)}", () => Do(() => Ambi.Cancel(x.Id))); b.ToolTip = T("Cliquer pour annuler"); Add(b); }
        var n = Ui.Text(note ?? "", 11.5, bad ? "Accent" : "Fg2"); n.MaxWidth = 330; n.ToolTip = note; return Ui.Cols("*,auto", 8, w, n);
    }
}

/// <summary>Le rond de couleurs : teinte autour, saturation vers le bord.</summary>
public class ColorWheel : FrameworkElement
{
    static BitmapSource wheel; public Color? Current; public event Action<Color> Pick; Point? at; DateTime sent;
    public ColorWheel() { Cursor = Cursors.Cross; ToolTip = T("Choisir une couleur"); }
    public static Color White(int k)
    {
        double t = k / 100.0, r = 255, g = Math.Clamp(99.47 * Math.Log(t) - 161.12, 0, 255), b = Math.Clamp(138.52 * Math.Log(t - 10) - 305.04, 0, 255); return Color.FromRgb((byte)r, (byte)g, (byte)b);
    }
    public static Color Hsv(double h, double s) { double F(double n) { double k = (n + h / 60) % 6; return 1 - s * Math.Max(0, Math.Min(Math.Min(k, 4 - k), 1)); } return Color.FromRgb((byte)(255 * F(5)), (byte)(255 * F(3)), (byte)(255 * F(1))); }
    static BitmapSource Make()
    {
        const int n = 256; var p = new byte[n * n * 4]; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { double dx = (x - n / 2.0 + .5) / (n / 2.0), dy = (y - n / 2.0 + .5) / (n / 2.0), r = Math.Sqrt(dx * dx + dy * dy), a = Math.Clamp((1 - r) * n / 2, 0, 1); var c = Hsv((Math.Atan2(dy, dx) * 180 / Math.PI + 360) % 360, Math.Min(1, r)); int i = (y * n + x) * 4; p[i] = (byte)(c.B * a); p[i + 1] = (byte)(c.G * a); p[i + 2] = (byte)(c.R * a); p[i + 3] = (byte)(255 * a); }
        var b = BitmapSource.Create(n, n, 96, 96, PixelFormats.Pbgra32, null, p, n * 4); b.Freeze(); return b;
    }
    public void Put(Color c) { at = null; Current = c; InvalidateVisual(); }
    Color At(Point q) { double r = ActualWidth / 2, dx = q.X - r, dy = q.Y - r; return Hsv((Math.Atan2(dy, dx) * 180 / Math.PI + 360) % 360, Math.Min(1, Math.Sqrt(dx * dx + dy * dy) / r)); }
    void Go(MouseEventArgs e, bool last) { at = e.GetPosition(this); Current = At(at.Value); InvalidateVisual(); if (!last && (DateTime.Now - sent).TotalMilliseconds < 120) return; sent = DateTime.Now; Pick?.Invoke(Current.Value); }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { CaptureMouse(); Go(e, false); e.Handled = true; }
    protected override void OnMouseMove(MouseEventArgs e) { if (IsMouseCaptured) Go(e, false); }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (!IsMouseCaptured) return; Go(e, true); ReleaseMouseCapture(); e.Handled = true; }
    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, r = w / 2; dc.DrawImage(wheel ??= Make(), new(0, 0, w, w)); if (Current is not { } c) return;
        double mx = Math.Max(c.R, Math.Max(c.G, c.B)) / 255.0, mn = Math.Min(c.R, Math.Min(c.G, c.B)) / 255.0, s = mx <= 0 ? 0 : (mx - mn) / mx, h = mx == mn ? 0 : c.R / 255.0 == mx ? 60 * ((c.G - c.B) / 255.0 / (mx - mn)) : c.G / 255.0 == mx ? 60 * (2 + (c.B - c.R) / 255.0 / (mx - mn)) : 60 * (4 + (c.R - c.G) / 255.0 / (mx - mn));
        double a = h * Math.PI / 180; var q = new Point(r + Math.Cos(a) * s * (r - 8), r + Math.Sin(a) * s * (r - 8)); dc.DrawEllipse(new SolidColorBrush(c), new Pen(Brushes.Black, 3.4), q, 8, 8); dc.DrawEllipse(null, new Pen(Brushes.White, 2), q, 8, 8);
    }
    protected override HitTestResult HitTestCore(PointHitTestParameters p) { double r = ActualWidth / 2; return (p.HitPoint - new Point(r, r)).Length <= r ? new PointHitTestResult(this, p.HitPoint) : null; }
}

/// <summary>Le témoin de synchronisation : un écran entouré d'un halo coloré, immobile à l'arrêt.</summary>
public class Halo : FrameworkElement
{
    public bool On; static readonly LinearGradientBrush glow = Make();
    static LinearGradientBrush Make() { var g = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, 1) }; foreach (var (c, o) in new[] { ("#FF8A3D", 0.0), ("#FF3D81", .35), ("#7A5CFF", .7), ("#2EC5FF", 1.0) }) g.GradientStops.Add(new(Theme.C(c), o)); g.Freeze(); return g; }
    public static Brush Glow => glow;
    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight; if (On) { for (int i = 0; i < 3; i++) { double p = i * w * .05; dc.PushOpacity(.22 + i * .2); dc.DrawRoundedRectangle(glow, null, new(p, p + h * .06, w - 2 * p, h * .88 - 2 * p), w * .24 - p / 2, w * .24 - p / 2); dc.Pop(); } } else dc.DrawRoundedRectangle(Theme.B("Hover"), null, new(w * .1, h * .16, w * .8, h * .68), w * .16, w * .16);
        dc.DrawRoundedRectangle(Brushes.Black, null, new(w * .2, h * .27, w * .6, h * .46), w * .07, w * .07);
    }
}
