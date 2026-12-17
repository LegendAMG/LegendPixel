using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
namespace LegendPixel;

/// <summary>L'onglet Widgets : une grille, et un bouton pour poser chaque widget sur le bureau.</summary>
public class WidgetsModule : Module
{
    public override string Id => "widgets"; public override string Title => "Widgets"; public override string Icon => ""; public override int Order => 55; public override Size Size => new(700, 320); bool edit;
    public override FrameworkElement Build() { edit = false; return Rebuild(View); }
    UIElement View()
    {
        var S = Settings.Now; var b = Ui.IconText(edit ? "" : "", T(edit ? "Terminé" : "Modifier"), () => { edit = !edit; Notify(); }); b.HorizontalAlignment = HorizontalAlignment.Right; var w = new WrapPanel();
        if (edit)
        {
            foreach (var x in Widget.All) { var xx = x; bool on = S.IslandWidgets.Contains(x.Id), desk = S.Desk.Any(d => d.Id == x.Id); var t = Ui.Tile(Ui.Cols("*,auto,auto", 2, Ui.Text(T(x.Title), 12.5), Ui.IconBtn(on ? "" : "", () => { if (!S.IslandWidgets.Remove(xx.Id)) S.IslandWidgets.Add(xx.Id); Settings.Touch(false); Notify(); }, T("Dans l'île"), 14, false, 28), Ui.IconBtn("", () => { DeskWindow.Toggle(xx.Id); Notify(); }, T("Sur le bureau"), 14, false, 28)), 8); ((TextBlock)((Button)((Grid)t.Child).Children[2]).Content).SetResourceReference(TextBlock.ForegroundProperty, desk ? "Accent" : "Fg2"); t.Width = 212; t.Margin = new(0, 0, 8, 8); w.Children.Add(t); }
            return Ui.Rows("*,auto", 6, Ui.Scroll(w), b);
        }
        foreach (var id in S.IslandWidgets) { var x = Widget.Find(id); if (x == null) continue; FrameworkElement v; try { v = x.Build(); } catch (Exception e) { Log.Write(id + " : " + e.Message); continue; } var t = Ui.Tile(v, 13); t.Width = x.W > 240 ? 214 : 214; t.Height = 118; t.ClipToBounds = true; t.Margin = new(0, 0, 8, 8); var m = Ui.Menu((T("Poser sur le bureau"), () => DeskWindow.Toggle(id)), (T("Retirer de l'île"), () => { S.IslandWidgets.Remove(id); Settings.Touch(false); Notify(); })); t.ContextMenu = m; Point p0 = default; bool dn = false; t.PreviewMouseLeftButtonDown += (_, e) => { p0 = e.GetPosition(t); dn = e.OriginalSource is not TextBox; }; t.PreviewMouseMove += (_, e) => { if (dn && e.LeftButton == MouseButtonState.Pressed && (e.GetPosition(App.Main.Body).Y > App.Main.Body.ActualHeight + 20)) { dn = false; if (S.Desk.All(d => d.Id != id)) DeskWindow.Toggle(id); } }; t.PreviewMouseLeftButtonUp += (_, _) => dn = false; w.Children.Add(t); }
        if (w.Children.Count == 0) return Ui.Rows("*,auto", 6, Ui.Empty("", T("Choisis tes widgets avec le bouton Modifier.")), b); return Ui.Rows("*,auto", 6, Ui.Scroll(w), b);
    }
}

/// <summary>Un widget posé sur le bureau : on le déplace à la souris, la molette le redimensionne, clic droit pour le menu.</summary>
public class DeskWindow : Window
{
    static readonly List<DeskWindow> all = new(); readonly DeskWidget d; readonly Widget w; readonly Border box; readonly ScaleTransform sc;
    public static void Sync() { var l = Settings.Now.Desk; foreach (var x in all.Where(x => !l.Contains(x.d)).ToList()) { all.Remove(x); x.Close(); } foreach (var x in l.Where(x => all.All(a => a.d != x)).ToList()) if (Widget.Find(x.Id) is { } w) Log.Try(() => { var n = new DeskWindow(x, w); all.Add(n); n.Show(); }, "Widget " + x.Id); }
    public static void Toggle(string id) { var l = Settings.Now.Desk; var x = l.FirstOrDefault(a => a.Id == id); if (x != null) l.Remove(x); else { var m = Native.Monitors()[0]; l.Add(new() { Id = id, X = m.Work.Left + 60 + l.Count % 5 * 60, Y = m.Work.Top + 100 + l.Count % 6 * 70 }); } Settings.Touch(false); Sync(); }
    public static void Redraw() { foreach (var x in all) x.Fill(); }
    public static void Sink() { foreach (var x in all) Native.SetWindowPos(Native.Handle(x), Native.BOTTOM, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE); }
    public static void CloseAll() { foreach (var x in all) x.Close(); all.Clear(); }
    DeskWindow(DeskWidget d, Widget w)
    {
        this.d = d; this.w = w; Title = "LegendPixel widget"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight; sc = new(d.Scale, d.Scale); box = new Border { LayoutTransform = sc, Width = w.W, CornerRadius = new(18), Padding = new(w.Bare ? 4 : 15) }; if (w.Bare) { box.Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)); box.MinHeight = 60; } else { box.SetResourceReference(Border.BackgroundProperty, Theme.Now.glass ? "Bg" : "Bg"); box.Opacity = .94; box.MinHeight = w.H; } Content = box; Fill();
        var h = Native.Handle(this); Native.ExStyle(h, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE); Loaded += (_, _) => Put(h); Deactivated += (_, _) => { Native.ExStyle(h, Native.WS_EX_NOACTIVATE); Put(h, true); };
        MouseLeftButtonDown += (_, e) => { if (Settings.Now.DeskLocked) return; try { DragMove(); } catch { } Native.GetWindowRect(h, out var r); d.X = r.Left; d.Y = r.Top; Settings.Touch(false); Put(h, true); }; PreviewMouseLeftButtonDown += (_, e) => { var o = e.OriginalSource as DependencyObject; while (o != null && o is not TextBox) o = o is Visual ? VisualTreeHelper.GetParent(o) : null; if (o is TextBox t) { Native.ExStyle(h, 0, Native.WS_EX_NOACTIVATE); Activate(); t.Focus(); } };
        MouseWheel += (_, e) => { if (Settings.Now.DeskLocked) return; d.Scale = Math.Clamp(d.Scale * (e.Delta > 0 ? 1.06 : 1 / 1.06), .5, 4); sc.ScaleX = sc.ScaleY = d.Scale; Settings.Touch(false); }; MouseRightButtonUp += (_, e) => { e.Handled = true; var S = Settings.Now; var m = Ui.Menu(new[] { (T("Verrouiller les widgets"), (Action)(() => { S.DeskLocked = !S.DeskLocked; Settings.Touch(false); }), S.DeskLocked), (T("Taille normale"), () => { d.Scale = 1; sc.ScaleX = sc.ScaleY = 1; Settings.Touch(false); }, false), (T("Réglages des widgets"), () => SettingsWindow.Open("widgets"), false), (T("Retirer du bureau"), () => Toggle(d.Id), false) }); m.PlacementTarget = box; m.IsOpen = true; };
    }
    void Fill() { try { box.Child = w.Build(); } catch (Exception e) { Log.Write(w.Id + " : " + e.Message); } }
    void Put(IntPtr h, bool keep = false)
    {
        // revient toujours dans un écran existant, même si un moniteur a été débranché
        var ms = Native.Monitors(); if (!ms.Any(m => m.Bounds.Contains(new() { X = (int)d.X + 20, Y = (int)d.Y + 20 }))) { d.X = ms[0].Work.Left + 60; d.Y = ms[0].Work.Top + 100; } Native.SetWindowPos(h, Native.BOTTOM, (int)d.X, (int)d.Y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }
}

/// <summary>Une vidéo à toi derrière les icônes du bureau. Elle se met en pause dès qu'une fenêtre la cache.</summary>
public class Wallpaper : Window
{
    static Wallpaper one; WebView2 web; bool playing = true; static readonly DispatcherTimer t = new() { Interval = TimeSpan.FromSeconds(1.5) }; static string file;
    static Wallpaper() => t.Tick += (_, _) => one?.Check();
    public static void Sync() { var f = Settings.Now.Wallpaper; if (f != "" && !File.Exists(f)) f = ""; if (f == "" || f != file) { one?.Kill(); one = null; t.Stop(); file = null; } if (f != "" && one == null) { file = f; Log.Try(() => { one = new(f); t.Start(); }, "Fond vidéo"); } else one?.Filter(); }
    public static void Stop() { t.Stop(); one?.Kill(); one = null; file = null; }
    static (IntPtr parent, bool raised) Layer()
    {
        var pm = Native.FindWindow("Progman", null); Native.SendMessageTimeout(pm, 0x052C, (IntPtr)0xD, (IntPtr)1, 0, 1000, out _); bool raised = (Native.GetWindowLongPtr(pm, Native.GWL_EXSTYLE).ToInt64() & 0x00200000) != 0; if (raised) return (pm, true); // Windows 11 24H2 et après
        IntPtr ww = IntPtr.Zero; Native.EnumWindows((h, _) => { if (Native.FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) ww = Native.FindWindowEx(IntPtr.Zero, h, "WorkerW", null); return true; }, IntPtr.Zero); return (ww != IntPtr.Zero ? ww : pm, false);
    }
    Wallpaper(string f)
    {
        Title = "LegendPixel fond"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Background = Brushes.Black; web = new WebView2 { DefaultBackgroundColor = System.Drawing.Color.Black, IsHitTestVisible = false }; Content = web; var h = Native.Handle(this); Native.ExStyle(h, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE); var (p, raised) = Layer(); var m = Native.Monitors()[0]; Native.GetWindowRect(p, out var pr);
        long st = Native.GetWindowLongPtr(h, -16).ToInt64(); Native.SetWindowLongPtr(h, -16, (IntPtr)((st & ~0x80000000L) | 0x40000000L)); Native.SetParent(h, p); Show(); var after = raised ? Native.FindWindowEx(p, IntPtr.Zero, "SHELLDLL_DefView", null) : IntPtr.Zero; void Place() => Native.SetWindowPos(h, after, m.Bounds.Left - pr.Left, m.Bounds.Top - pr.Top, m.Bounds.Width, m.Bounds.Height, Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW); Place(); Dispatcher.BeginInvoke(DispatcherPriority.Background, Place);
        Log.Run(async () => { await web.EnsureCoreWebView2Async(await WebHost.Env()); var c = web.CoreWebView2; c.Settings.AreDefaultContextMenusEnabled = false; c.Settings.AreDevToolsEnabled = false; c.SetVirtualHostNameToFolderMapping("wallpaper.example", Path.GetDirectoryName(f), CoreWebView2HostResourceAccessKind.Allow); c.NavigationCompleted += (_, _) => Filter(); c.NavigateToString($"<style>html,body{{margin:0;height:100%;background:#000;overflow:hidden}}video{{width:100vw;height:100vh;object-fit:cover}}</style><video id=v src=\"https://wallpaper.example/{Uri.EscapeDataString(Path.GetFileName(f))}\" autoplay loop muted playsinline></video>"); }, "Fond vidéo");
    }
    void Js(string s) { if (web?.CoreWebView2 != null) Log.Run(() => web.CoreWebView2.ExecuteScriptAsync(s)); }
    void Filter() { var S = Settings.Now; string N(double d) => d.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture); Js($"v.style.filter='{(S.WpHue == 0 && S.WpSat == 1 && S.WpBright == 1 && S.WpContrast == 1 ? "none" : $"hue-rotate({N(S.WpHue)}deg) saturate({N(S.WpSat)}) brightness({N(S.WpBright)}) contrast({N(S.WpContrast)})")}'"); }
    void Check()
    {
        var h = Native.GetForegroundWindow(); var m = Native.Monitors()[0]; bool hid = Native.IsFullscreen(m, out _) || h != IntPtr.Zero && Native.IsZoomed(h) && Native.MonitorFromWindow(h, 2) == m.H && !Native.IsShell(h) || !Settings.Now.WpBattery && !Power.Plugged && Power.Percent != null; if (hid == !playing) return; playing = !hid; Js(playing ? "v.play()" : "v.pause()"); if (web?.CoreWebView2 != null) web.CoreWebView2.MemoryUsageTargetLevel = playing ? CoreWebView2MemoryUsageTargetLevel.Normal : CoreWebView2MemoryUsageTargetLevel.Low;
    }
    void Kill() { Log.Try(() => web?.Dispose()); web = null; Log.Try(Close); Log.Try(() => SystemParametersInfo(20, 0, null, 0)); }
    [System.Runtime.InteropServices.DllImport("user32", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern bool SystemParametersInfo(int a, int b, string c, int f);
}
