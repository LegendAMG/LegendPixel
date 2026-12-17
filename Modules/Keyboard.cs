namespace LegendPixel;

/// <summary>Le clavier lumineux du portable : intensité, couleur et effet.</summary>
public class KeyboardModule : Module
{
    public override string Id => "keyboard"; public override string Title => "Clavier"; public override string Icon => "\uE790"; public override int Order => 46; public override Size Size => new(620, 262);
    public override bool HasSmall => false;
    static readonly (int id, string name)[] effects = { (0, "Fixe"), (1, "Respiration"), (2, "Défilé"), (10, "Flash") };
    int? level; bool color, seen, win; static (int mode, Color c, int speed, bool keep)? next; static bool busy; DispatcherTimer settle;
    static Settings S => Settings.Now;
    public override FrameworkElement Build() { seen = false; Sta.Run(() => (Asus.Light(), Asus.HasColor(), WinLight.Drives), r => { (level, color, win) = r; seen = true; Notify(); }); return Rebuild(View); }
    /// <summary>Envoie au clavier hors du fil de l'interface et ne garde que la dernière couleur demandée : le glissement reste fluide.</summary>
    void Paint(bool keep)
    {
        next = (S.KbMode, Theme.C(S.KbColor), S.KbSpeed, keep); if (!busy) { busy = true; Go(); } if (keep) return;
        if (settle == null) { settle = new() { Interval = TimeSpan.FromMilliseconds(450) }; settle.Tick += (_, _) => { settle.Stop(); Paint(true); Settings.Touch(false); }; } settle.Stop(); settle.Start();
    }
    void Go() { if (next is not { } n) { busy = false; return; } next = null; bool w = win; Sta.Run(() => { bool ok = Asus.Paint(n.mode, n.c, n.speed, n.keep); if (w && n.keep) WinLight.Paint(n.mode, n.c, n.speed); if (!ok) Log.Write("Clavier : couleur refusée"); return 0; }, _ => Go()); }
    UIElement View()
    {
        if (!seen) return new Grid(); if (level == null && !color) return Ui.Empty("\uE92E", T("Pas de clavier lumineux réglable trouvé sur ce PC."));
        var dot = new Border { Width = 26, Height = 26, CornerRadius = new(13), Background = new SolidColorBrush(Theme.C(S.KbColor)) }; void Pick(Color c) { S.KbColor = $"#{c.R:X2}{c.G:X2}{c.B:X2}"; dot.Background = new SolidColorBrush(c); if (S.KbMode == 2) { S.KbMode = 0; Notify(); } Paint(false); }
        var wheel = new ColorWheel { Width = 168, Height = 168, Current = Theme.C(S.KbColor) }; wheel.Pick += Pick; wheel.VerticalAlignment = VerticalAlignment.Center;
        var sw = new WrapPanel { MaxWidth = 330, HorizontalAlignment = HorizontalAlignment.Left }; foreach (var (h, n) in new[] { ("#FFFFFF", "Blanc"), ("#FF0000", "Rouge"), ("#FF6A00", "Orange"), ("#FFC400", "Jaune"), ("#00FF00", "Vert"), ("#00E5FF", "Cyan"), ("#0000FF", "Bleu"), ("#8A2BFF", "Violet"), ("#FF2D95", "Rose") }) { var b = new Border { Width = 26, Height = 26, CornerRadius = new(13), Margin = new(0, 0, 8, 0), Background = new SolidColorBrush(Theme.C(h)), ToolTip = T(n) }; Ui.Click(b, () => { wheel.Put(Theme.C(h)); Pick(Theme.C(h)); }); sw.Children.Add(b); }
        var lv = Ui.Text("", 12); void Show(double v) => lv.Text = v < .5 ? T("Éteint") : $"{v:0} / 3"; Show(level ?? 0); lv.Width = 46; lv.TextAlignment = TextAlignment.Right; int sent = level ?? 0;
        var s = Ui.Slide(level ?? 0, 0, 3, v => { int n = (int)Math.Round(v); Show(n); if (n == sent) return; sent = n; level = n; Sta.Run(() => Asus.Light(n), ok => { if (!ok) Log.Write("Clavier : intensité refusée"); }); }); s.VerticalAlignment = VerticalAlignment.Center;
        var fx = new WrapPanel(); foreach (var (id, n) in effects) { var b = Ui.Chip(T(n), S.KbMode == id, () => { S.KbMode = id; Paint(false); Notify(); }); b.Margin = new(0, 0, 7, 0); fx.Children.Add(b); }
        var sp = S.KbMode == 0 ? null : Ui.Cols("auto,*", 10, Ui.Dim(T("Vitesse"), 12), Ui.Slide(S.KbSpeed, 0, 2, v => { int n = (int)Math.Round(v); if (n == S.KbSpeed) return; S.KbSpeed = n; Paint(false); }));
        var col = Ui.Stack(Orientation.Vertical, 13, Ui.Cols("auto,*", 10, dot, Ui.Text(T("Clavier lumineux"), 15, "Fg", true)), level == null ? null : Ui.Cols("20,*,auto", 8, Ui.Icon("\uE706", 14, "Fg2"), s, lv), color ? sw : null, color ? fx : null, color ? sp : null); col.VerticalAlignment = VerticalAlignment.Center;
        return color ? Ui.Cols("auto,*", 24, wheel, col) : col;
    }
}
