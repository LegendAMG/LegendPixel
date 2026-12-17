using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
namespace LegendPixel;

/// <summary>Réglages communs des pages web intégrées (tiroir, miroir, fond vidéo).</summary>
public static class WebHost
{
    static Task<CoreWebView2Environment> env;
    public static Task<CoreWebView2Environment> Env() => env ??= CoreWebView2Environment.CreateAsync(null, Path.Combine(Settings.Dir, "web"), new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required") { AreBrowserExtensionsEnabled = !string.IsNullOrEmpty(Settings.Now.ExtensionFolder) });
}

/// <summary>Le tiroir web sous l'île. Il est détruit à la fermeture (sauf s'il joue du son), donc il ne coûte rien quand il est fermé.</summary>
public class Drawer : Window
{
    static Drawer one; WebView2 web; readonly TextBlock title = Ui.Dim("", 12); bool mirror;
    const string Local = "https://legendpixel.example/";
    public static void Show(string url, double w = 0, double h = 0) => Make(url, w > 0 ? w : Settings.Now.DrawerWidth, h > 0 ? h : Settings.Now.DrawerHeight, false);
    public static void Mirror() => Make(Local + "mirror.html", 520, 340, true);
    static void Make(string url, double w, double h, bool mirror)
    {
        if (one != null && one.mirror == mirror && one.web?.CoreWebView2 != null) { one.web.CoreWebView2.Navigate(url); one.Visibility = Visibility.Visible; one.Activate(); return; } one?.End(); one = new Drawer(url, w, h, mirror); one.Show(); one.Activate();
    }
    public static void CloseAll() => one?.End();
    Drawer(string url, double w, double h, bool mirror)
    {
        this.mirror = mirror; Title = "LegendPixel"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.CanResize; ShowInTaskbar = false; Topmost = true; Width = w; Height = h; MinWidth = 300; MinHeight = 220; SetResourceReference(BackgroundProperty, "Menu"); System.Windows.Shell.WindowChrome.SetWindowChrome(this, new() { CaptionHeight = 0, ResizeBorderThickness = new(6), GlassFrameThickness = new(0, 0, 0, 1), CornerRadius = new(12) });
        web = new WebView2 { DefaultBackgroundColor = System.Drawing.Color.FromArgb(23, 23, 27) }; FrameworkElement B(string g, Action a, string tip) => Ui.IconBtn(g, a, tip, 12, false, 28); var bar = Ui.Cols("auto,auto,auto,*,auto,auto", 2, mirror ? null : B("", () => { if (web.CanGoBack) web.GoBack(); }, T("Retour")), mirror ? null : B("", () => web.Reload(), T("Recharger")), null, title, mirror ? null : B("", () => { Ui.OpenUrl(web.Source?.AbsoluteUri); End(); }, T("Ouvrir dans le navigateur")), B("", Hide2, T("Fermer"))); bar.Background = Brushes.Transparent; bar.Margin = new(8, 5, 8, 5); title.TextAlignment = TextAlignment.Center;
        bar.MouseLeftButtonDown += (_, _) => { try { DragMove(); } catch { } }; Content = Ui.Rows("auto,*", 0, bar, web); ((FrameworkElement)web).Margin = new(0); PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Hide2(); }; SizeChanged += (_, _) => { if (!mirror && IsLoaded && w == Settings.Now.DrawerWidth) { } };
        var h0 = Native.Handle(this); Native.ExStyle(h0, Native.WS_EX_TOOLWINDOW); Native.RoundCorners(h0); Native.DarkTitle(h0, true); Loaded += (_, _) => { var m = App.Main.Mon; Native.GetWindowRect(h0, out var r); int x = m.Bounds.Left + (m.Bounds.Width - r.Width) / 2, y = m.Bounds.Top + (int)(46 * m.Dpi); Native.SetWindowPos(h0, Native.TOPMOST, x, y, 0, 0, Native.SWP_NOSIZE); BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160))); };
        Log.Run(async () =>
        {
            await web.EnsureCoreWebView2Async(await WebHost.Env()); var c = web.CoreWebView2; c.Settings.IsStatusBarEnabled = false; c.Settings.AreDevToolsEnabled = false; c.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal;
            if (mirror) { c.SetVirtualHostNameToFolderMapping("legendpixel.example", Path.Combine(AppContext.BaseDirectory, "Assets"), CoreWebView2HostResourceAccessKind.Deny); c.PermissionRequested += (_, e) => { if (e.PermissionKind == CoreWebView2PermissionKind.Camera && e.Uri.StartsWith(Local)) { e.State = CoreWebView2PermissionState.Allow; e.Handled = true; } }; c.NavigationStarting += (_, e) => { if (!e.Uri.StartsWith(Local)) e.Cancel = true; }; }
            var ext = Settings.Now.ExtensionFolder; if (!mirror && Directory.Exists(ext)) foreach (var d in File.Exists(Path.Combine(ext, "manifest.json")) ? new[] { ext } : Directory.GetDirectories(ext).Where(x => File.Exists(Path.Combine(x, "manifest.json")))) try { await c.Profile.AddBrowserExtensionAsync(d); } catch (Exception e) { Log.Write("Extension : " + e.Message); }
            c.DocumentTitleChanged += (_, _) => title.Text = mirror ? T("Miroir") : c.DocumentTitle; c.NewWindowRequested += (_, e) => { e.Handled = true; if (e.Uri.StartsWith("http")) c.Navigate(e.Uri); };
            c.FaviconChanged += (_, _) => Log.Run(async () => { if (mirror || string.IsNullOrEmpty(c.FaviconUri)) return; var f = WebModule.IconFile(new Uri(c.Source).Host); if (File.Exists(f)) return; using var s = await c.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png); if (s == null) return; Directory.CreateDirectory(Path.GetDirectoryName(f)); using var o = File.Create(f); await s.CopyToAsync(o); }); c.Navigate(url);
        }, "Tiroir web");
    }
    void Hide2()
    {
        if (!mirror && Width > 400) { Settings.Now.DrawerWidth = Width; Settings.Now.DrawerHeight = Height; Settings.Touch(false); }
        if (!mirror && web?.CoreWebView2?.IsDocumentPlayingAudio == true) { Visibility = Visibility.Hidden; web.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low; return; } End(); // la musique continue si elle joue
    }
    void End() { if (one == this) one = null; Log.Try(() => web?.Dispose()); web = null; Close(); App.TrimSoon(); }
}
