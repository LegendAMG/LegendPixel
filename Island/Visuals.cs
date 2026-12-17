using System.Windows.Shapes;
namespace LegendPixel;

/// <summary>Le verre liquide : lit l'écran derrière l'île, le réduit, le floute et le courbe sur les bords.</summary>
public sealed class GlassBackdrop : IDisposable
{
    readonly IslandWindow w; readonly Action<Brush> set; readonly Thread th; readonly AutoResetEvent wake = new(false); volatile bool stop; volatile bool pending; WriteableBitmap bmp; int still; int lastHash;
    public GlassBackdrop(IslandWindow w, Action<Brush> set) { this.w = w; this.set = set; th = new Thread(Loop) { IsBackground = true, Name = "Verre", Priority = ThreadPriority.BelowNormal }; th.Start(); }
    public void Wake() { still = 0; wake.Set(); }
    public void Dispose() { stop = true; wake.Set(); }
    void Loop()
    {
        while (!stop)
        {
            // 30 images/s quand l'image bouge, puis ralentit jusqu'à 2/s quand plus rien ne change
            wake.WaitOne(still < 10 ? 33 : still < 40 ? 120 : 500); if (stop || pending) continue;
            try
            {
                Native.RECT r = default; bool ok = w.Dispatcher.Invoke(() => { r = w.BodyRect(); return w.IsVisible; }, DispatcherPriority.Render); if (!ok || r.Width < 8 || r.Height < 4) { still++; continue; }
                int ear = (int)(12 * w.Mon.Dpi); r.Left -= ear; r.Right += ear; int bw = Math.Max(8, r.Width / 3), bh = Math.Max(4, r.Height / 3);
                var px = Native.Grab(r.Left, r.Top, r.Width, r.Height, bw, bh); int hash = 17; for (int i = 0; i < px.Length; i += 7) hash = hash * 31 + px[i];
                if (hash == lastHash) { still++; continue; } lastHash = hash; still = 0;
                int rad = (int)Math.Max(0, Settings.Now.GlassBlur); if (rad > 0) { Blur(px, bw, bh, rad); Blur(px, bw, bh, Math.Max(1, rad / 2)); }
                if (Theme.Now.refraction > 0) px = Bend(px, bw, bh, Theme.Now.refraction); pending = true;
                w.Dispatcher.BeginInvoke(DispatcherPriority.Render, () => { pending = false; if (stop) return; if (bmp == null || bmp.PixelWidth != bw || bmp.PixelHeight != bh) { bmp = new(bw, bh, 96, 96, PixelFormats.Bgr32, null); set(new ImageBrush(bmp) { Stretch = Stretch.Fill }); } bmp.WritePixels(new(0, 0, bw, bh), px, bw * 4, 0); });
            }
            catch (Exception e) { if (!stop) Log.Write("Verre : " + e.Message); still = 99; }
        }
    }
    static void Blur(int[] p, int w, int h, int r)
    {
        var line = new int[Math.Max(w, h)];
        void Pass(int count, int len, int step, int jump)
        {
            for (int j = 0; j < count; j++)
            {
                int o = j * jump, R = 0, G = 0, B = 0, n = 2 * r + 1; for (int i = -r; i <= r; i++) { int c = p[o + Math.Clamp(i, 0, len - 1) * step]; R += c >> 16 & 255; G += c >> 8 & 255; B += c & 255; }
                for (int i = 0; i < len; i++) { line[i] = (R / n << 16) | (G / n << 8) | B / n; int a = p[o + Math.Min(len - 1, i + r + 1) * step], b = p[o + Math.Max(0, i - r) * step]; R += (a >> 16 & 255) - (b >> 16 & 255); G += (a >> 8 & 255) - (b >> 8 & 255); B += (a & 255) - (b & 255); }
                for (int i = 0; i < len; i++) p[o + i * step] = line[i];
            }
        }
        Pass(h, w, 1, w); Pass(w, h, w, 1);
    }
    static int[] Bend(int[] p, int w, int h, double k)
    {
        // près du bord, l'image est tirée vers l'intérieur comme à travers une lentille, avec un liseré plus clair
        var o = new int[p.Length]; double e = Math.Min(14, Math.Min(w, h) / 3.0);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                double dx = Math.Min(x, w - 1 - x), dy = h - 1 - y, d = Math.Min(dx, dy); if (d >= e) { o[y * w + x] = p[y * w + x]; continue; }
                double t = 1 - d / e, s = t * t * e * 1.1 * k; int sx = x, sy = y; if (dx < dy) sx += (int)(x < w / 2 ? s : -s); else sy -= (int)s;
                int c = p[Math.Clamp(sy, 0, h - 1) * w + Math.Clamp(sx, 0, w - 1)], add = (int)(t * t * 26); o[y * w + x] = Math.Min(255, (c >> 16 & 255) + add) << 16 | Math.Min(255, (c >> 8 & 255) + add) << 8 | Math.Min(255, (c & 255) + add);
            }
        return o;
    }
}

/// <summary>Cœurs, pétales, étincelles, neige. Ne tourne que lorsque l'île est ouverte.</summary>
public class EffectLayer : Canvas
{
    string kind = ""; readonly DispatcherTimer t = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(40) }; readonly List<(FrameworkElement e, double x, double y, double v, double p)> dots = new(); readonly Random rnd = new(); double time;
    public EffectLayer() { IsHitTestVisible = false; t.Tick += (_, _) => Step(); }
    public void Set(string k) { kind = k ?? ""; Run(t.IsEnabled); }
    public void Run(bool on)
    {
        Children.Clear(); dots.Clear(); t.Stop(); if (!on || kind is "" or "chrome") return;
        for (int i = 0; i < 16; i++)
        {
            FrameworkElement e = kind switch { "coeurs" => Glyph("♥", "#FFFFA8C5", 9 + rnd.Next(8)), "petales" => new Ellipse { Width = 9, Height = 6, Fill = new SolidColorBrush(Theme.C("#FFF59AB8")), RenderTransform = new RotateTransform(rnd.Next(180)) }, "neige" => new Ellipse { Width = 2 + rnd.Next(4), Height = 2 + rnd.Next(4), Fill = Brushes.White }, _ => Glyph("✦", "#FFFFFFFF", 6 + rnd.Next(7)) };
            e.Opacity = .15 + rnd.NextDouble() * .35; dots.Add((e, rnd.NextDouble(), rnd.NextDouble(), .0012 + rnd.NextDouble() * .003, rnd.NextDouble() * 6)); Children.Add(e);
        }
        Step(); t.Start();
    }
    static TextBlock Glyph(string s, string c, double z) => new() { Text = s, FontSize = z, Foreground = new SolidColorBrush(Theme.C(c)), FontFamily = new("Segoe UI Symbol") };
    void Step()
    {
        time += .04; double w = double.IsNaN(Width) ? 600 : Width, h = double.IsNaN(Height) ? 300 : Height;
        for (int i = 0; i < dots.Count; i++)
        {
            var (e, x, y, v, p) = dots[i]; if (kind == "etincelles") e.Opacity = .1 + .4 * Math.Abs(Math.Sin(time * .9 + p)); else { y += kind == "coeurs" ? -v : v; if (y > 1.05) { y = -.05; x = rnd.NextDouble(); } if (y < -.08) { y = 1.05; x = rnd.NextDouble(); } }
            dots[i] = (e, x, y, v, p); SetLeft(e, x * w + (kind == "etincelles" ? 0 : Math.Sin(time + p) * 10)); SetTop(e, y * h);
        }
    }
}

/// <summary>Barres qui suivent la musique : elles montent d'un coup et retombent avec leur poids. Dessinées d'un seul trait, sans éléments WPF par barre.</summary>
public class Visualizer : FrameworkElement
{
    public Brush Tint; readonly string kind; readonly int bars; readonly float[] now, aim, drop; readonly DispatcherTimer t = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
    public Visualizer(string kind, int bars = 5) { this.kind = kind; this.bars = bars; now = new float[bars]; aim = new float[bars]; drop = new float[bars]; VerticalAlignment = VerticalAlignment.Center; t.Tick += (_, _) => Tick(); Loaded += (_, _) => { AudioLevels.Use(); t.Start(); }; Unloaded += (_, _) => { AudioLevels.Release(); t.Stop(); }; }
    void Tick() { AudioLevels.Bands(aim); Feed(aim); }
    public void Feed(float[] v)
    {
        bool ch = false; for (int i = 0; i < bars; i++) { float o = now[i], n; if (v[i] >= o) { n = o + (v[i] - o) * .72f; drop[i] = 0; } else { drop[i] += .011f; n = Math.Max(v[i], o - drop[i] - o * .05f); } if (Math.Abs(n - o) > .008f) ch = true; now[i] = n; } if (ch) InvalidateVisual();
    }
    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth / bars, h = ActualHeight; var b = Tint ?? Theme.B("Accent");
        if (kind == "onde")
        {
            var g = new StreamGeometry(); using (var c = g.Open()) { Point P(int i, int s) => new((i + .5) * w, h / 2 - s * Math.Max(.06, now[i]) * h / 2); c.BeginFigure(new(0, h / 2), true, true); void Side(int s, bool back) { var l = new List<Point>(); for (int k = 0; k <= bars; k++) { int i = back ? bars - k : k - 1, j = back ? bars - 1 - k : k; var p = i < 0 ? new(0, h / 2) : i >= bars ? new(ActualWidth, h / 2) : P(i, s); var q = j < 0 ? new(0, h / 2) : j >= bars ? new(ActualWidth, h / 2) : P(j, s); double mx = (p.X + q.X) / 2; l.Add(new(mx, p.Y)); l.Add(new(mx, q.Y)); l.Add(q); } c.PolyBezierTo(l, true, true); } Side(1, false); Side(-1, true); }
            g.Freeze(); dc.DrawGeometry(b, null, g); return;
        }
        for (int i = 0; i < bars; i++)
        {
            double v = Math.Clamp(now[i], .1, 1);
            if (kind == "pixels") { int n = h > 20 ? 6 : 4; double s = h / n, full = Math.Max(1, v * n); for (int k = 0; k < full; k++) { double part = Math.Min(1, full - k); if (part < .08) break; if (part < 1) dc.PushOpacity(part); dc.DrawRectangle(b, null, new(i * w + .7, h - (k + 1) * s + .6, Math.Max(1, w - 1.4), Math.Max(1, s - 1.2))); if (part < 1) dc.Pop(); } }
            else dc.DrawRoundedRectangle(b, null, new(i * w + w * .18, (h - h * v) / 2, w * .64, h * v), w * .32, w * .32);
        }
    }
}

/// <summary>Barre de progression de la musique, cinq styles, cliquable et glissable.</summary>
public class ProgressBar2 : FrameworkElement
{
    public Brush Tint; public int Seed; Geometry signal; double signalW; public double Value; public Action<double> Seek; bool drag; double dv;
    public ProgressBar2() { Height = 20; Cursor = Cursors.Hand; MouseLeftButtonDown += (_, e) => { if (Seek == null) return; drag = true; CaptureMouse(); dv = At(e); InvalidateVisual(); }; MouseMove += (_, e) => { if (drag) { dv = At(e); InvalidateVisual(); } }; MouseLeftButtonUp += (_, e) => { if (!drag) return; drag = false; ReleaseMouseCapture(); Value = dv; Seek(dv); }; }
    /// <summary>Une onde dessinée d'après le titre : toujours la même pour un morceau. Les applis de musique ne donnent pas la vraie.</summary>
    Geometry Signal(double w, double h)
    {
        var r = new Random(Seed); double p1 = r.NextDouble() * 6, p2 = r.NextDouble() * 6, p3 = r.NextDouble() * 6; var g = new GeometryGroup { FillRule = FillRule.Nonzero }; int n = (int)(w / 5);
        for (int i = 0; i < n; i++) { double u = (double)i / n, env = .45 + .22 * Math.Sin(u * 9 + p1) + .16 * Math.Sin(u * 23 + p2) + .1 * Math.Sin(u * 57 + p3), v = Math.Clamp(env * (.55 + r.NextDouble() * .7), .12, 1) * Math.Min(1, .3 + Math.Min(u, 1 - u) * 16), bh = Math.Max(3, Math.Round(v * h)); g.Children.Add(new RectangleGeometry(new(i * 5, (h - bh) / 2, 3, bh), 1.5, 1.5)); } g.Freeze(); return g;
    }
    double At(MouseEventArgs e) => Math.Clamp(e.GetPosition(this).X / Math.Max(1, ActualWidth), 0, 1);
    public void Set(double v) { if (drag || Math.Abs(v - Value) * ActualWidth < .4) return; Value = v; InvalidateVisual(); }
    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight, m = h / 2, x = (drag ? dv : Value) * w; dc.DrawRectangle(Brushes.Transparent, null, new(0, 0, w, h)); Brush a = Tint ?? Theme.B("Accent"), bg = Theme.B("Hover"); var st = string.IsNullOrEmpty(Theme.Now.progress) ? Settings.Now.Progress : Theme.Now.progress;
        if (st == "signal")
        {
            if (signal == null || signalW != w) { signalW = w; signal = Signal(w, h); } dc.PushOpacity(.3); dc.DrawGeometry(a, null, signal); dc.Pop(); dc.PushClip(new RectangleGeometry(new(0, 0, Math.Max(0, x), h))); dc.DrawGeometry(a, null, signal); dc.Pop(); return;
        }
        if (st == "pixels") { for (double i = 0; i < w - 5; i += 7) dc.DrawRectangle(i < x ? a : bg, null, new(i, m - 2.5, 5, 5)); return; }
        double t = st == "epaisse" ? 10 : 4; dc.DrawRoundedRectangle(bg, null, new(0, m - t / 2, w, t), t / 2, t / 2);
        if (st == "vague") { var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(new(0, m), false, false); for (double i = 0; i <= x; i += 2) c.LineTo(new(i, m + Math.Sin(i / 5) * 3), true, true); } dc.DrawGeometry(null, new Pen(a, 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, g); }
        else if (x > 1) dc.DrawRoundedRectangle(a, null, new(0, m - t / 2, x, t), t / 2, t / 2);
        if (st == "coeurs") dc.DrawText(new("♥", L.Culture, FlowDirection.LeftToRight, new Typeface("Segoe UI Symbol"), 15, a, 1), new(x - 6, m - 11)); else if (st != "epaisse") dc.DrawEllipse(Theme.B("Fg"), null, new(Math.Clamp(x, 5, Math.Max(5, w - 5)), m), 5, 5);
    }
}

/// <summary>Le petit familier en pixels qui cligne des yeux dans l'île au repos.</summary>
public class PixelPet : FrameworkElement
{
    static readonly string[] A = { ".#......#.", "###....###", "##########", "#o##..##o#", "##########", "###.##.###", ".########.", "..##..##.." }; bool blink; readonly DispatcherTimer t = new() { Interval = TimeSpan.FromSeconds(3) };
    public PixelPet() { Width = 22; Height = 18; t.Tick += (_, _) => { blink = !blink; t.Interval = TimeSpan.FromSeconds(blink ? .18 : 3.5); InvalidateVisual(); }; Loaded += (_, _) => t.Start(); Unloaded += (_, _) => t.Stop(); }
    protected override void OnRender(DrawingContext dc) { for (int y = 0; y < 8; y++) for (int x = 0; x < 10; x++) { var c = A[y][x]; if (c == '.' || c == 'o' && !blink) continue; dc.DrawRectangle(Theme.B("Accent"), null, new(x * 2.2, y * 2.2, 2.3, 2.3)); } }
}

/// <summary>Petit graphique en courbe (CPU, temps d'image...).</summary>
public class Spark : FrameworkElement
{
    readonly float[] v; int n; public float Max = 100; public string Color = "Accent";
    public Spark(int points = 50) { v = new float[points]; Height = 30; }
    public void Add(float x) { Array.Copy(v, 1, v, 0, v.Length - 1); v[^1] = x; n = Math.Min(n + 1, v.Length); InvalidateVisual(); }
    protected override void OnRender(DrawingContext dc)
    {
        if (n < 2) return; var b = (SolidColorBrush)Theme.B(Color); double w = ActualWidth, h = ActualHeight; var g = new StreamGeometry(); using (var c = g.Open()) { int s = v.Length - n; Point P(int i) => new(w * (i) / (v.Length - 1), h - 1 - Math.Clamp(v[i] / Max, 0, 1) * (h - 2)); c.BeginFigure(P(s), false, false); for (int i = s + 1; i < v.Length; i++) c.LineTo(P(i), true, true); }
        g.Freeze(); dc.DrawGeometry(null, new Pen(b, 1.6) { LineJoin = PenLineJoin.Round }, g);
    }
}

/// <summary>La pochette transformée en décor : très floue, assombrie juste ce qu'il faut pour que le texte reste lisible.</summary>
public static class CoverArt
{
    static bool Dark => Theme.B("Bg") is not SolidColorBrush { Color: var c } || c.R + c.G + c.B < 380;
    /// <summary>La couleur de la pochette, éclaircie (ou foncée sur un thème clair) pour les boutons et l'onde.</summary>
    public static Color Tint(Color c)
    {
        double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, hi = Math.Max(r, Math.Max(g, b)), lo = Math.Min(r, Math.Min(g, b)), l = Dark ? .8 : .32, mid = (hi + lo) / 2, s = hi == lo ? 0 : (hi - lo) / (1 - Math.Abs(2 * mid - 1)), k = (1 - Math.Abs(2 * l - 1)) * Math.Min(s * 1.3, .75);
        byte F(double v) => (byte)Math.Clamp(((hi == lo ? .5 : (v - lo) / (hi - lo)) * k + l - k / 2) * 255, 0, 255); return Color.FromRgb(F(r), F(g), F(b));
    }
    public static ImageSource Scene(BitmapSource cover, double w, double h, double dpi)
    {
        // réduite à 72 points de large, floutée, puis agrandie : quelques millisecondes, une seule fois par morceau
        double ch = Math.Min(cover.PixelHeight, cover.PixelWidth * h / w); int W = 72, H = Math.Max(8, (int)(72 * h / w)); var cut = new CroppedBitmap(cover, new Int32Rect(0, (int)((cover.PixelHeight - ch) / 2), cover.PixelWidth, Math.Max(1, (int)ch)));
        var src = new FormatConvertedBitmap(new TransformedBitmap(cut, new ScaleTransform((double)W / cut.PixelWidth, (double)H / cut.PixelHeight)), PixelFormats.Bgr32, null, 0); W = src.PixelWidth; H = src.PixelHeight; var p = new int[W * H]; src.CopyPixels(p, W * 4, 0); for (int i = 0; i < 3; i++) p = Blur(p, W, H, 4);
        double lum = p.Average(c => .3 * (c >> 16 & 255) + .59 * (c >> 8 & 255) + .11 * (c & 255)); bool dark = Dark; double veil = dark ? Math.Clamp(1 - 72 / Math.Max(1, lum), .22, .8) : Math.Clamp(1 - 45 / Math.Max(1, 255 - lum), .3, .85);
        var small = BitmapSource.Create(W, H, 96, 96, PixelFormats.Bgr32, null, p, W * 4); var bg = dark ? Colors.Black : Colors.White; Color V(double a) => Color.FromArgb((byte)(Math.Clamp(a, 0, .92) * 255), bg.R, bg.G, bg.B);
        var v = new DrawingVisual(); using (var d = v.RenderOpen()) { var all = new Rect(0, 0, w, h); d.DrawImage(small, all); d.DrawRectangle(new LinearGradientBrush(V(veil), V(veil + .14), 90), null, all); }
        var o = new RenderTargetBitmap((int)Math.Round(w * dpi), (int)Math.Round(h * dpi), 96 * dpi, 96 * dpi, PixelFormats.Pbgra32); o.Render(v); o.Freeze(); return o;
    }
    static int[] Blur(int[] s, int w, int h, int r)
    {
        int[] Pass(int[] a, int n, int m, int dn, int dm) { var o = new int[a.Length]; for (int j = 0; j < m; j++) for (int i = 0; i < n; i++) { int R = 0, G = 0, B = 0; for (int k = -r; k <= r; k++) { int c = a[j * dm + Math.Clamp(i + k, 0, n - 1) * dn]; R += c >> 16 & 255; G += c >> 8 & 255; B += c & 255; } int q = 2 * r + 1; o[j * dm + i * dn] = R / q << 16 | G / q << 8 | B / q; } return o; }
        return Pass(Pass(s, w, h, 1, w), h, w, w, 1);
    }
}

/// <summary>Un texte sur une ligne qui défile doucement quand il est trop long.</summary>
public class Marquee : Canvas
{
    public Marquee(TextBlock t)
    {
        ClipToBounds = true; t.TextTrimming = TextTrimming.None; t.Measure(new(double.PositiveInfinity, double.PositiveInfinity)); Height = t.DesiredSize.Height; Children.Add(t); double full = t.DesiredSize.Width;
        SizeChanged += (_, _) =>
        {
            var m = new TranslateTransform(); t.RenderTransform = m; double over = full - ActualWidth; if (over <= 1) return; double s = over / 28; var a = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever }; void K(double v, double at) => a.KeyFrames.Add(new LinearDoubleKeyFrame(v, TimeSpan.FromSeconds(at)));
            K(0, 0); K(0, 2); K(-over, 2 + s); K(-over, 4 + s); K(0, 4 + 2 * s); Timeline.SetDesiredFrameRate(a, 30); m.BeginAnimation(TranslateTransform.XProperty, a);
        };
    }
}
