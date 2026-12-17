using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using ManagedShell;
using ManagedShell.WindowsTasks;
using ManagedShell.WindowsTray;
using Shape = System.Windows.Shapes.Path;
namespace LegendPixel;

/// <summary>Active ou retire la barre des tâches LegendPixel, et remet toujours celle de Windows.</summary>
public static class TaskbarHost
{
    public static ShellManager Shell; static readonly List<TaskbarWindow> bars = new(); static Process guard; static int before;
    [StructLayout(LayoutKind.Sequential)] struct APPBAR { public int cb; public IntPtr h; public uint msg, edge; public Native.RECT rc; public IntPtr l; }
    [DllImport("shell32")] static extern IntPtr SHAppBarMessage(uint m, ref APPBAR d);
    static int State() { var d = new APPBAR { cb = Marshal.SizeOf<APPBAR>() }; return (int)SHAppBarMessage(4, ref d); }
    /// <summary>Remet la barre de Windows comme avant. Appelé à la fermeture, et par le gardien si l'application plante.</summary>
    public static void RestoreWindows(int state)
    {
        var tray = Native.FindWindow("Shell_TrayWnd", null); if (Native.Pid(tray) == Environment.ProcessId) tray = Native.FindWindowEx(IntPtr.Zero, tray, "Shell_TrayWnd", null); var d = new APPBAR { cb = Marshal.SizeOf<APPBAR>(), h = tray, l = state }; SHAppBarMessage(10, ref d); Native.ShowWindow(tray, 5); for (var h = IntPtr.Zero; (h = Native.FindWindowEx(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero;) Native.ShowWindow(h, 5);
    }
    /// <summary>Processus minuscule qui attend la fin de LegendPixel puis rétablit la barre de Windows.</summary>
    public static void Guard(int pid, int state) { try { using var p = Process.GetProcessById(pid); p.WaitForExit(); } catch { } for (int i = 0; i < 3; i++) { Thread.Sleep(400); RestoreWindows(state); } Osd.Restore(); Banner.Restore(); }
    public static void Sync() { if (Settings.Now.Taskbar && Shell == null) Log.Try(Begin, "Barre des tâches"); else if (!Settings.Now.Taskbar && Shell != null) End(); else if (Shell != null) Rebuild(); }
    /// <summary>Pour les images de test : lit les fenêtres ouvertes sans toucher à la barre de Windows.</summary>
    public static TaskbarWindow Test() { Shell ??= new ShellManager(new ShellConfig { EnableTasksService = true, AutoStartTasksService = false, EnableTrayService = false, TaskIconSize = ManagedShell.Common.Enums.IconSize.Large, PinnedNotifyIcons = NotificationArea.DEFAULT_PINNED }); Shell.Tasks.Initialize(true); var b = new TaskbarWindow(Native.Monitors()[0]); bars.Add(b); b.Launch(); return b; }
    static void Begin()
    {
        before = State(); guard = Process.Start(new ProcessStartInfo(Environment.ProcessPath, $"--guard {Environment.ProcessId} {before}") { UseShellExecute = false, CreateNoWindow = true });
        Shell = new ShellManager(new ShellConfig { EnableTasksService = true, AutoStartTasksService = false, EnableTrayService = true, AutoStartTrayService = true, TaskIconSize = ManagedShell.Common.Enums.IconSize.Large, PinnedNotifyIcons = NotificationArea.DEFAULT_PINNED, EnableWin11DpiWorkaround = true }); Shell.Tasks.Initialize(true); Shell.ExplorerHelper.HideExplorerTaskbar = true; Rebuild();
    }
    static void Rebuild() { var old = bars.ToList(); bars.Clear(); foreach (var b in old) b.Close(); foreach (var m in Settings.Now.TaskbarEveryScreen ? Native.Monitors() : Native.Monitors().Take(1).ToList()) { var b = new TaskbarWindow(m); bars.Add(b); b.Launch(); } shownK = K; Reserve(); }
    /// <summary>Réserve la place de la barre par le mécanisme officiel de Windows (AppBar) : les fenêtres agrandies s'arrêtent avant.</summary>
    /// <summary>L'échelle de la barre choisie dans les réglages : 1 = taille normale.</summary>
    public static double K => double.IsFinite(Settings.Now.TaskbarSize) ? Math.Clamp(Settings.Now.TaskbarSize, 70, 160) / 100 : 1;
    static double shownK = 1; static DispatcherTimer settle;
    /// <summary>Change la taille en direct. La place réservée suit une fois le curseur posé, pour ne pas redimensionner les fenêtres agrandies sans arrêt.</summary>
    public static void Resize()
    {
        if (K == shownK) return; shownK = K; foreach (var b in bars.ToList()) b.Scale();
        if (settle == null) { settle = new() { Interval = TimeSpan.FromMilliseconds(450) }; settle.Tick += (_, _) => { settle.Stop(); foreach (var b in bars.ToList()) b.Refit(); if (!App.Testing) Reserve(); }; }
        settle.Stop(); settle.Start();
    }
    static DispatcherTimer again;
    /// <summary>L'épaisseur a changé (heure plus large, par exemple) : on réserve de nouveau, une seule fois, quand c'est stable.</summary>
    public static void ReserveSoon() { if (again == null) { again = new() { Interval = TimeSpan.FromMilliseconds(700) }; again.Tick += (_, _) => { again.Stop(); if (!App.Testing && bars.Any(b => b.Thick != b.taken)) Reserve(); }; } again.Stop(); again.Start(); }
    static void Reserve()
    {
        if (Settings.Now.TaskbarAutoHide) return; foreach (var b in bars)
        {
            uint edge = Settings.Now.TaskbarEdge switch { "gauche" => 0u, "droite" => 2u, _ => 3u }; var d = new APPBAR { cb = Marshal.SizeOf<APPBAR>(), h = b.Handle, msg = 0x8002, edge = edge }; SHAppBarMessage(0, ref d); var r = b.Mon.Bounds; b.UpdateLayout(); int s = b.Thick; if (edge == 0) r.Right = r.Left + s; else if (edge == 2) r.Left = r.Right - s; else r.Top = r.Bottom - s; d.rc = r; SHAppBarMessage(3, ref d); b.Reserved = true; b.taken = s;
        }
    }
    public static void Unreserve(IntPtr h) { var d = new APPBAR { cb = Marshal.SizeOf<APPBAR>(), h = h }; SHAppBarMessage(1, ref d); }
    public static void End(bool quit = false) { if (Shell == null) return; void Step(string n) { if (App.Trace) Log.Write("fin barre : " + n); } Step("debut"); var old = bars.ToList(); bars.Clear(); foreach (var b in old) b.Close(); StartWindow.Hide2(); Step("fenetres"); var s = Shell; Shell = null; Log.Try(() => s.ExplorerHelper.HideExplorerTaskbar = false); Step("explorer"); Log.Try(() => s.AppBarManager.SignalGracefulShutdown()); Step("appbar"); Log.Try(s.Dispose); Step("dispose"); RestoreWindows(before); Step("restore"); var g = guard; guard = null; if (!quit && g != null) Log.Try(() => g.Kill()); } // le gardien finit avec l'application
    public static void Foreground() { foreach (var b in bars.ToList()) b.Check(); }
    public static void Number(int i) { if (bars.Count > 0) bars[0].Press(i); }
    public static TaskbarWindow On(Native.Monitor m) => bars.FirstOrDefault(b => b.Mon.H == m.H) ?? bars.FirstOrDefault();
}

/// <summary>Une application de la barre : une épingle, ses fenêtres ouvertes, ou les deux.</summary>
public class TaskApp { public string Key, Name, Launch; public bool Pinned; public List<ApplicationWindow> Wins = new(); }

public class TaskbarWindow : Window
{
    public readonly Native.Monitor Mon; IntPtr h; public IntPtr Handle => h; public bool Reserved; bool gone; readonly Grid body = new(); readonly Shape back = new(); readonly StackPanel bar = new(), apps = new(), tray = new(), info = new(); readonly TextBlock clock = Ui.Text("", 12, "Fg", true), date = Ui.Dim("", 10.5); readonly DispatcherTimer tick = new(), soon = new() { Interval = TimeSpan.FromMilliseconds(60) }, hideT = new() { Interval = TimeSpan.FromMilliseconds(350) }, peekT = new() { Interval = TimeSpan.FromMilliseconds(420) }; bool hidden, full, maxed, hot; int near; readonly DispatcherTimer watch = new() { Interval = TimeSpan.FromMilliseconds(100) }; List<TaskApp> list = new(); readonly HashSet<ApplicationWindow> subs = new(); string sig; Peek peek; TaskApp peekFor; FrameworkElement peekAt; readonly ICollectionView wins;
    static Settings S => Settings.Now; string Edge => S.TaskbarEdge; bool V => Edge != "bas"; bool Notch => !S.TaskbarFloating;
    public TaskbarWindow(Native.Monitor m)
    {
        Mon = m; Title = "LegendPixel barre"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize; var o = V ? Orientation.Vertical : Orientation.Horizontal; foreach (var p in new[] { bar, apps, tray, info }) { p.Orientation = o; p.VerticalAlignment = VerticalAlignment.Center; p.HorizontalAlignment = HorizontalAlignment.Center; }
        back.SetResourceReference(Shape.FillProperty, Theme.Now.glass ? "Menu" : "Bg"); var host = new Canvas(); host.Children.Add(back); body.Children.Add(host); body.Children.Add(bar); Content = body; body.HorizontalAlignment = Edge switch { "gauche" => HorizontalAlignment.Left, "droite" => HorizontalAlignment.Right, _ => HorizontalAlignment.Center }; body.VerticalAlignment = V ? VerticalAlignment.Center : VerticalAlignment.Bottom; double gap = Notch ? 0 : 8; if (V) body.MinWidth = Slim; else body.MinHeight = Slim; body.Margin = Edge switch { "gauche" => new(gap, 0, 0, 0), "droite" => new(0, 0, gap, 0), _ => new(0, 0, 0, gap) };
        var start = Ui.IconBtn("", () => StartWindow.Toggle(Mon), T("Démarrer"), 18, false, 40); start.Content = new Image { Source = new BitmapImage(new(Path.Combine(AppContext.BaseDirectory, "Assets", "legend.png"))) { }, Width = 26, Height = 26 }; body.MouseRightButtonUp += (_, e) => { e.Handled = true; Pop(Ui.Menu((T("Gestionnaire des tâches"), () => Ui.Open("taskmgr")), (T("Explorateur de fichiers"), () => Ui.Open("explorer")), ("Terminal", () => Ui.Open("wt")), (T("Paramètres Windows"), () => Ui.Open("ms-settings:")), (T("Réglages LegendPixel"), () => SettingsWindow.Open("taskbar"))), start.IsMouseOver ? start : e.OriginalSource as FrameworkElement ?? start); }; bar.Children.Add(start); bar.Children.Add(apps); bar.Children.Add(info); bar.Children.Add(tray);
        Button Q(string g, Action a, string tip) { var b = Ui.IconBtn(g, a, tip, 14, false, 30); bar.Children.Add(b); return b; } var up = Q(V ? "" : "", null, T("Icônes cachées")); up.Click += (_, _) => Overflow(up); var lum = Q("\uEA80", () => (App.Islands.FirstOrDefault(i => i.Mon.H == Mon.H) ?? App.Main)?.Toggle("lights"), T("Synchronisation des lumières active")); lum.Content = new Halo { Width = 22, Height = 22, On = true }; void Lum() { var v = S.LightsBadge && Ambi.Syncing ? Visibility.Visible : Visibility.Collapsed; if (lum.Visibility != v) lum.Visibility = v; } Lum(); Ambi.Changed += Lum; Settings.Changed += Lum; Closed += (_, _) => { Ambi.Changed -= Lum; Settings.Changed -= Lum; }; var vol = Q("", null, T("Réglages rapides")); vol.Click += (_, _) => Quick(vol); vol.PreviewMouseWheel += (_, e) => { Audio.Step(e.Delta > 0 ? .02f : -.02f); e.Handled = true; }; if (Power.Percent != null) { var bt = Q(Power.Glyph, null, null); bt.Click += (_, _) => Quick(bt); tick.Tick += (_, _) => { bt.Content = Ui.Icon(Power.Glyph, 14); bt.ToolTip = Power.Percent + " %"; }; }
        clock.TextAlignment = date.TextAlignment = TextAlignment.Center; ck = Ui.Btn(Ui.Stack(Orientation.Vertical, 0, clock, date), null, T("Notifications et calendrier")); ck.Click += (_, _) => Date(ck); ck.Background = Brushes.Transparent; ck.Padding = new(8, 3, 8, 3); bar.Children.Add(ck); var desk = new Border { Background = Brushes.Transparent, Width = V ? 36 : 12, Height = V ? 12 : 40, ToolTip = T("Afficher le bureau"), AllowDrop = true, Child = new Border { Width = V ? 18 : 2, Height = V ? 2 : 18, Background = Theme.B("Line") } }; Ui.Click(desk, () => Native.Key(0x5B, 0x44)); Hold(desk, () => Native.Key(0x5B, 0x44)); bar.Children.Add(desk);
        tick.Tick += (_, _) => Tick(); soon.Tick += (_, _) => { soon.Stop(); Log.Try(Draw, "Barre"); }; hideT.Tick += (_, _) => { hideT.Stop(); if (!gone) Check(); }; peekT.Tick += (_, _) => { peekT.Stop(); if (peekAt?.IsMouseOver == true) ShowPeek(); }; body.SizeChanged += (_, _) => Shapes(); watch.Tick += (_, _) => Log.Try(Watch, "Bord de l'écran");
        wins = TaskbarHost.Shell.Tasks.CreateGroupedWindowsCollection(); ((INotifyCollectionChanged)wins).CollectionChanged += Soon; if (Icons is { } ic0) ((INotifyCollectionChanged)ic0).CollectionChanged += TraySoon; Media.Changed += Info; Activities.Changed += Info; Theme.Changed += Shapes; IslandWindow.ClockMoved += Clock;
        Closing += (_, _) => { gone = true; if (Reserved) TaskbarHost.Unreserve(h); Reserved = false; };
        Closed += (_, _) => { ((INotifyCollectionChanged)wins).CollectionChanged -= Soon; if (Icons is { } ic1) ((INotifyCollectionChanged)ic1).CollectionChanged -= TraySoon; Media.Changed -= Info; Activities.Changed -= Info; Theme.Changed -= Shapes; IslandWindow.ClockMoved -= Clock; foreach (var w in subs) w.PropertyChanged -= WinChanged; tick.Stop(); soon.Stop(); watch.Stop(); hideT.Stop(); peek?.Close(); };
    }
    Button ck;
    /// <summary>L'heure quitte la barre quand une île l'affiche déjà, et revient dès qu'elle montre autre chose.</summary>
    void Clock() { if (gone || over != null && overId == "date") return; var v = App.Islands.Any(i => (S.TaskbarSame || i.Mon.H == Mon.H) && i.ShowsClock) ? Visibility.Collapsed : Visibility.Visible; if (ck.Visibility != v) ck.Visibility = v; }
    public bool ClockShown => ck.Visibility == Visibility.Visible;
    void Soon(object s, EventArgs e) => Dispatcher.BeginInvoke(() => { soon.Stop(); soon.Start(); });
    void TraySoon(object s, EventArgs e) => Dispatcher.BeginInvoke(() => Log.Try(Tray, "Icônes"));
    void WinChanged(object s, PropertyChangedEventArgs e) { if (e.PropertyName is "State" or "OverlayIcon" or "ProgressState" or "ProgressValue" or "Icon" or "Title" or "ShowInTaskbar" or "HMonitor") { if (e.PropertyName == "Title") return; sig = null; Soon(s, null); } }
    public void Launch() { h = Native.Handle(this); Native.ExStyle(h, Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW); Scale(); Show(); Place(); Draw(); Tray(); Info(); Tick(); Check(); }
    void Place() { var b = Mon.Bounds; int t = (int)(84 * TaskbarHost.K * Mon.Dpi); var (x, y, w, ht) = Edge switch { "gauche" => (b.Left, b.Top, t, b.Height), "droite" => (b.Right - t, b.Top, t, b.Height), _ => (b.Left, b.Bottom - t, b.Width, t) }; if (App.Testing) y -= 20000; Native.SetWindowPos(h, Native.TOPMOST, x, y, w, ht, Native.SWP_NOACTIVATE | Native.KeepMenus); }
    /// <summary>Applique la taille choisie : tout grandit ensemble, dessiné net et non étiré.</summary>
    /// <summary>L'épaisseur réelle de la barre en pixels : les fenêtres agrandies viennent se coller juste contre elle.</summary>
    public int Thick { get { double t = V ? body.ActualWidth : body.ActualHeight; return (int)Math.Round((Math.Max(t, Slim) + (Notch ? 0 : 16 / TaskbarHost.K)) * TaskbarHost.K * Mon.Dpi); } }
    const double Slim = 44;
    public void Scale() { double k = TaskbarHost.K; body.LayoutTransform = k == 1 ? Transform.Identity : new ScaleTransform(k, k); Place(); }
    public void Refit() { if (gone) return; sig = null; Log.Try(Draw, "Barre"); }
    void Shapes() { double w = body.ActualWidth, t = body.ActualHeight; if (w < 2 || t < 2) return; back.Data = IslandWindow.Outline(w, t, Edge, Notch, 20); if (Reserved && Thick != taken) TaskbarHost.ReserveSoon(); }
    public int taken;
    void Tick() { Clock(); var n = DateTime.Now; clock.Text = V ? L.Hour(n).Replace(" ", "\n") : L.Hour(n); date.Text = n.ToString(V ? "d MMM" : "ddd d MMM", L.Culture); Info(); tick.Interval = TimeSpan.FromMilliseconds(Activities.Top != null ? 1000 : 60000 - n.Second * 1000 - n.Millisecond + 30); tick.Start(); }
    void Hold(UIElement e, Action a) { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) }; t.Tick += (_, _) => { t.Stop(); a(); }; e.AllowDrop = true; e.DragEnter += (_, _) => t.Start(); e.DragLeave += (_, _) => t.Stop(); e.Drop += (_, _) => t.Stop(); }

    // ---- la barre s'efface pour les fenêtres agrandies et les jeux
    public void Check()
    {
        if (App.Testing || gone) return; full = Native.IsFullscreen(Mon, out var fg); maxed = !full && S.TaskbarAutoHide && fg != IntPtr.Zero && Native.IsZoomed(fg) && Native.MonitorFromWindow(fg, 2) == Mon.H && Native.Pid(fg) != Environment.ProcessId;
        if (full || maxed) { if (!watch.IsEnabled) watch.Start(); } else { watch.Stop(); near = 0; hot = false; } Apply(); if (IsVisible && !ClickAway.Any && !Snip.On) Raise();
    }
    void Raise() { if (Ui.OpenMenus == 0) Native.SetWindowPos(h, Native.TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE); }
    bool Busy => hot || peek != null || ClickAway.Any || StartWindow.IsOpen && StartWindow.On == Mon.H;
    void Apply()
    {
        bool hide = (full || maxed) && !Busy; if (hide == hidden) return;
        if (hide) { Reveal(false); return; } if (!IsVisible) { Show(); Place(); } Raise(); Reveal(true);
    }
    /// <summary>Tant que la barre est cachée : la souris collée au bord de l'écran un court instant la fait revenir, même devant un jeu.</summary>
    void Watch()
    {
        if (!Native.GetCursorPos(out var p)) return; var b = Mon.Bounds; bool on = p.X >= b.Left && p.X < b.Right && p.Y >= b.Top && p.Y < b.Bottom; int d = !on ? 9999 : Edge switch { "gauche" => p.X - b.Left, "droite" => b.Right - 1 - p.X, _ => b.Bottom - 1 - p.Y };
        double len = (V ? body.ActualHeight : body.ActualWidth) * TaskbarHost.K * Mon.Dpi / 2 + 20, off = V ? Math.Abs(p.Y - (b.Top + b.Height / 2.0)) : Math.Abs(p.X - (b.Left + b.Width / 2.0)); bool edge = d <= 1 && Native.GetAsyncKeyState(1) >= 0 && Native.GetAsyncKeyState(2) >= 0, over = d <= 2 || d < (54 * TaskbarHost.K + 12) * Mon.Dpi && off < len;
        if (!hot) { near = edge ? near + 1 : 0; if (near >= 2) { hot = true; near = 0; } } else { near = over ? 0 : near + 1; if (near >= 4) { hot = false; near = 0; } } Apply();
    }
    void Reveal(bool on)
    {
        hidden = !on; if (body.RenderTransform is not TranslateTransform tt) body.RenderTransform = tt = new(); double far = 70 * TaskbarHost.K; var p = V ? TranslateTransform.XProperty : TranslateTransform.YProperty; var a = new DoubleAnimation(on ? 0 : Edge == "gauche" ? -far : far, TimeSpan.FromMilliseconds(230 / Math.Max(.3, S.AnimSpeed))) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }; if (!on) a.Completed += (_, _) => { if (!hidden || gone) return; Hide(); }; tt.BeginAnimation(p, a);
    }

    // ---- applications
    static List<(string key, string name, string launch)> pinCache;
    /// <summary>Les épingles : les tiennes, ou au départ celles de la barre de Windows.</summary>
    static List<(string key, string name, string launch)> Pins()
    {
        if (pinCache != null) return pinCache; var r = new List<(string, string, string)>(); IEnumerable<string> src = S.TaskbarPins; if (src == null) { var d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"); src = Directory.Exists(d) ? Directory.GetFiles(d, "*.lnk") : Array.Empty<string>(); }
        dynamic sh = null; foreach (var p in src) try { string key = p; if (p.StartsWith("shell:AppsFolder\\")) key = p[17..]; else if (p.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) { sh ??= Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); string t = sh.CreateShortcut(p).TargetPath; if (!string.IsNullOrEmpty(t)) key = t; } r.Add((key.ToLowerInvariant(), Path.GetFileNameWithoutExtension(p), p)); } catch { }
        return pinCache = r;
    }
    void SavePins(List<string> l) { S.TaskbarPins = l; pinCache = null; Settings.Touch(false); sig = null; Draw(); }
    void Pin(TaskApp a, bool on) { var l = Pins().Select(p => p.launch).ToList(); if (on) l.Add(a.Launch); else l.Remove(a.Launch); SavePins(l); }
    void Shift(TaskApp a, int d) { var l = Pins().Select(p => p.launch).ToList(); int i = l.IndexOf(a.Launch), j = i + d; if (i < 0 || j < 0 || j >= l.Count) return; (l[i], l[j]) = (l[j], l[i]); SavePins(l); }
    static string KeyOf(ApplicationWindow w) => ((w.IsUWP ? w.AppUserModelID : null) ?? w.WinFileName ?? w.Title ?? "").ToLowerInvariant();
    void Draw()
    {
        var all = wins.Cast<ApplicationWindow>().Where(w => w.ShowInTaskbar && (!S.TaskbarEveryScreen || S.TaskbarSame || w.HMonitor == Mon.H)).ToList(); foreach (var w in all) if (subs.Add(w)) w.PropertyChanged += WinChanged; foreach (var w in subs.Where(w => !all.Contains(w)).ToList()) if (S.TaskbarEveryScreen && wins.Cast<ApplicationWindow>().Contains(w)) { } else { w.PropertyChanged -= WinChanged; subs.Remove(w); }
        var r = Pins().Select(p => new TaskApp { Key = p.key, Name = p.name, Launch = p.launch, Pinned = true }).ToList(); foreach (var w in all) { var k = KeyOf(w); var a = r.FirstOrDefault(x => x.Key == k || x.Key.EndsWith(".exe") && Path.GetFileName(x.Key) == Path.GetFileName(k)); if (a == null) r.Add(a = new() { Key = k, Name = string.IsNullOrEmpty(w.WinFileDescription) ? w.Title : w.WinFileDescription, Launch = w.IsUWP ? "shell:AppsFolder\\" + w.AppUserModelID : w.WinFileName }); a.Wins.Add(w); }
        var ns = string.Join("|", r.Select(a => a.Key + string.Join(",", a.Wins.Select(w => w.Handle + ":" + w.State + w.ProgressValue)))); if (ns == sig) return; sig = ns; list = r; apps.Children.Clear(); double Room(Native.Monitor m) => (V ? m.Bounds.Height : m.Bounds.Width) / m.Dpi / TaskbarHost.K; double room = S.TaskbarSame && S.TaskbarEveryScreen ? Native.Monitors().Min(Room) : Room(Mon); int max = Math.Max(6, (int)((room - (V ? 250 + tray.Children.Count * 32 : 520)) / (V ? 46 : 44))); foreach (var a in r.Take(max)) apps.Children.Add(Button(a)); if (r.Count > max) { Button m = null; m = Ui.IconBtn("", () => Ui.ShowMenu(m, r.Skip(max).Select(a => (a.Name, (Action)(() => Click(a, m)))).ToArray()), T("Plus"), 15, false, 40); apps.Children.Add(m); }
    }
    static readonly HashSet<string> Hosts = new() { "java", "javaw", "python", "pythonw", "py", "node", "electron", "mmc", "rundll32", "wscript", "applicationframehost" };
    FrameworkElement Button(TaskApp a)
    {
        bool active = a.Wins.Any(w => w.State == ApplicationWindow.WindowState.Active), flash = a.Wins.Any(w => w.State == ApplicationWindow.WindowState.Flashing); var g = new Grid { Width = 44, Height = 46, Background = Brushes.Transparent, AllowDrop = true }; var hl = new Border { CornerRadius = new(11), Margin = new(2, 3, 2, 3), Opacity = active || flash ? 1 : 0 }; hl.SetResourceReference(Border.BackgroundProperty, flash ? "Accent" : "Tile"); g.Children.Add(hl); var own = a.Wins.FirstOrDefault()?.Icon; bool host = !a.Pinned && own != null && (string.IsNullOrEmpty(a.Launch) || Hosts.Contains(Path.GetFileNameWithoutExtension(a.Launch).ToLowerInvariant())); FrameworkElement ic;
        // le logo vient du fichier de l'application, en grand puis réduit : net à toutes les tailles. L'icône de la fenêtre (32 pixels) ne sert que s'il n'y en a pas, ou pour java et compagnie
        if (host) { ic = new Image { Source = own, Width = 27, Height = 27 }; RenderOptions.SetBitmapScalingMode(ic, BitmapScalingMode.HighQuality); } else ic = Ui.FileImage(a.Launch ?? "", 27, true, 0, 27 * TaskbarHost.K * Mon.Dpi * 1.22 <= 64 ? 128 : 256, b => { if (own != null) b.Background = new ImageBrush(own) { Stretch = Stretch.Uniform }; }); ic.HorizontalAlignment = HorizontalAlignment.Center; ic.VerticalAlignment = VerticalAlignment.Center; ic.RenderTransformOrigin = Edge switch { "gauche" => new(0, .5), "droite" => new(1, .5), _ => new(.5, 1) }; var sc = new ScaleTransform(1, 1); ic.RenderTransform = sc; g.Children.Add(ic);
        if (a.Wins.Count > 0) { var dot = new Border { Height = V ? Math.Min(3, a.Wins.Count) * 5 : 3, Width = V ? 3 : Math.Min(3, a.Wins.Count) * 5, CornerRadius = new(1.5), HorizontalAlignment = Edge switch { "gauche" => HorizontalAlignment.Left, "droite" => HorizontalAlignment.Right, _ => HorizontalAlignment.Center }, VerticalAlignment = V ? VerticalAlignment.Center : VerticalAlignment.Bottom, Margin = new(1) }; dot.SetResourceReference(Border.BackgroundProperty, active ? "Accent" : "Fg2"); g.Children.Add(dot); }
        if (a.Wins.FirstOrDefault(w => w.OverlayIcon != null)?.OverlayIcon is { } ov) g.Children.Add(new Image { Source = ov, Width = 15, Height = 15, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, 5, 4, 0) }); var pr = a.Wins.FirstOrDefault(w => w.ProgressValue > 0 && w.ProgressState.ToString() != "TBPF_NOPROGRESS"); if (pr != null) { var pb = new Border { Height = 3, Width = 36 * Math.Clamp(pr.ProgressValue / 65534.0, 0, 1), CornerRadius = new(1.5), VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left, Margin = new(4, 0, 0, 5), Background = Brushes.MediumSeaGreen }; g.Children.Add(pb); }
        g.MouseEnter += (_, _) => { if (!active) hl.Opacity = 1; if (S.TaskbarDock) Grow(sc, 1.22); if (a.Wins.Count > 0 && S.TaskbarPreviews) { peekFor = a; peekAt = g; if (peek != null) ShowPeek(); else { peekT.Stop(); peekT.Start(); } } else { peek?.Leave(); } }; g.MouseLeave += (_, _) => { if (!active && !flash) hl.Opacity = 0; Grow(sc, 1); peekT.Stop(); peek?.Leave(); };
        if (a.Wins.Count == 0 || !S.TaskbarPreviews) g.ToolTip = a.Name; Ui.Click(g, () => Click(a, g)); g.MouseDown += (_, e) => { if (e.ChangedButton == MouseButton.Middle) AppList.Run(a.Launch); }; Hold(g, () => a.Wins.FirstOrDefault()?.BringToFront()); g.MouseRightButtonUp += (_, e) => { e.Handled = true; peek?.Close(); peek = null; Menu(a, g); }; return g;
    }
    static void Grow(ScaleTransform s, double to) { var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(130)) { EasingFunction = new QuadraticEase() }; s.BeginAnimation(ScaleTransform.ScaleXProperty, a); s.BeginAnimation(ScaleTransform.ScaleYProperty, a); }
    void Click(TaskApp a, FrameworkElement at) { peekT.Stop(); if (a.Wins.Count == 0) { if (a.Launch != null) AppList.Run(a.Launch); return; } if (a.Wins.Count > 1 && S.TaskbarPreviews) { peekFor = a; peekAt = at; ShowPeek(); return; } peek?.Close(); peek = null; var w = a.Wins[0]; if (w.State == ApplicationWindow.WindowState.Active && !w.IsMinimized) w.Minimize(); else w.BringToFront(); }
    public void Press(int i) { if (i >= 0 && i < list.Count && apps.Children.Count > i) Click(list[i], (FrameworkElement)apps.Children[i]); }
    void Menu(TaskApp a, FrameworkElement at)
    {
        var l = new List<(string, Action)>(); foreach (var w in a.Wins.Take(8)) l.Add((w.Title.Length > 46 ? w.Title[..46] + "…" : w.Title, w.BringToFront)); if (l.Count > 0) l.Add(("-", null)); if (a.Launch != null) { l.Add((T("Nouvelle fenêtre"), () => AppList.Run(a.Launch))); if (File.Exists(a.Launch)) { l.Add((T("Exécuter en administrateur"), () => Ui.Open(a.Launch, null, true))); l.Add((T("Ouvrir l'emplacement"), () => Process.Start("explorer.exe", $"/select,\"{a.Launch}\""))); } l.Add((T(a.Pinned ? "Désépingler" : "Épingler"), () => Pin(a, !a.Pinned))); if (a.Pinned) { l.Add((T("Déplacer avant"), () => Shift(a, -1))); l.Add((T("Déplacer après"), () => Shift(a, 1))); } } if (a.Wins.Count > 0) l.Add((T(a.Wins.Count > 1 ? "Fermer toutes les fenêtres" : "Fermer"), () => { foreach (var w in a.Wins.ToList()) w.Close(); })); var m = Ui.Menu(l.ToArray()); Pop(m, at);
    }
    System.Windows.Controls.Primitives.PlacementMode Place2 => Edge switch { "gauche" => System.Windows.Controls.Primitives.PlacementMode.Right, "droite" => System.Windows.Controls.Primitives.PlacementMode.Left, _ => System.Windows.Controls.Primitives.PlacementMode.Top };
    /// <summary>Ouvre un menu entièrement à côté de la barre, jamais derrière.</summary>
    /// <summary>De combien écarter un menu pour qu'il soit entièrement à côté de la barre, jamais derrière.</summary>
    double Far(FrameworkElement at) { var c = at.TranslatePoint(new(0, 0), body); return Edge switch { "gauche" => body.ActualWidth - c.X - at.ActualWidth, "droite" => c.X, _ => c.Y } * TaskbarHost.K + 8; }
    void Pop(ContextMenu m, FrameworkElement at)
    {
        peek?.Close(); double far = Far(at); m.PlacementTarget = at; m.Placement = Place2; if (Edge == "bas") m.VerticalOffset = -far; else m.HorizontalOffset = Edge == "gauche" ? far : -far; m.Closed += (_, _) => { if (!gone) hideT.Start(); }; m.IsOpen = true;
    }
    void ShowPeek() { if (peekFor == null || peekAt == null || !peekAt.IsVisible) return; peek?.Close(); var p = peekAt.PointToScreen(new(peekAt.ActualWidth / 2, peekAt.ActualHeight / 2)); peek = new Peek(peekFor.Wins.Where(w => w.Handle != IntPtr.Zero).Take(6).ToList(), p, Mon, Edge, Thick); peek.Closed += (s, _) => { if (peek == s) { peek = null; hideT.Start(); } }; peek.Show(); }

    // ---- icônes de la zone de notification
    static System.Collections.ObjectModel.ObservableCollection<NotifyIcon> Icons => App.Testing ? null : TaskbarHost.Shell?.NotificationArea.TrayIcons;
    static bool Sys(NotifyIcon i) => i.GUID.ToString() is var g && new[] { NotificationArea.VOLUME_GUID, NotificationArea.POWER_GUID, NotificationArea.NETWORK_GUID, NotificationArea.HEALTH_GUID, NotificationArea.MEETNOW_GUID, NotificationArea.UPDATE_GUID }.Any(x => x.Trim('{', '}').Equals(g, StringComparison.OrdinalIgnoreCase));
    void Tray() { tray.Children.Clear(); if (Icons == null) return; foreach (var i in Icons.Where(i => !i.IsHidden && i.IsPinned && !Sys(i) && i.Icon != null)) tray.Children.Add(TrayIcon(i)); }
    FrameworkElement TrayIcon(NotifyIcon i)
    {
        var im = new Image { Width = 17, Height = 17 }; im.SetBinding(Image.SourceProperty, new System.Windows.Data.Binding("Icon") { Source = i }); RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); var b = new Border { Child = im, Width = 28, Height = 32, CornerRadius = new(8), Background = Brushes.Transparent, ToolTip = i.Title }; uint Pos() { Native.GetCursorPos(out var p); return (uint)((p.Y << 16) | (p.X & 0xFFFF)); } void Where() { if (!b.IsVisible) return; var a = b.PointToScreen(new(0, 0)); var z = b.PointToScreen(new(b.ActualWidth, b.ActualHeight)); i.Placement = new((int)a.X, (int)a.Y, (int)z.X, (int)z.Y); }
        b.MouseEnter += (_, _) => { b.SetResourceReference(Border.BackgroundProperty, "Hover"); b.ToolTip = string.IsNullOrEmpty(i.Title) ? null : i.Title; Where(); i.IconMouseEnter(Pos()); }; b.MouseLeave += (_, _) => { b.Background = Brushes.Transparent; i.IconMouseLeave(Pos()); }; b.MouseDown += (_, e) => { Where(); i.IconMouseDown(e.ChangedButton, Pos(), 500); e.Handled = true; }; b.MouseUp += (_, e) => { if (e.ChangedButton == MouseButton.Middle) { if (i.IsPinned) i.Unpin(); else i.Pin(); Tray(); return; } i.IconMouseUp(e.ChangedButton, Pos(), 500); e.Handled = true; }; return b;
    }
    DateTime overflowAt;
    Action over; string overId;
    void Overflow(FrameworkElement at)
    {
        if (Again("icones")) return; // un deuxième clic sur la flèche referme
        var w = new WrapPanel { MaxWidth = 170 }; foreach (var i in Icons.Where(i => !i.IsPinned && !Sys(i) && i.Icon != null)) w.Children.Add(TrayIcon(i)); if (w.Children.Count == 0) w.Children.Add(Ui.Dim(T("Aucune icône cachée"))); var c = new Border { Child = Ui.Stack(Orientation.Vertical, 6, w, Ui.Dim(T("Clic du milieu : épingler"), 10)), Padding = new(10), CornerRadius = new(12), BorderThickness = new(1) }; c.SetResourceReference(Border.BackgroundProperty, "Menu"); c.SetResourceReference(Border.BorderBrushProperty, "Line"); Bubble(c, at, "icones");
    }
    /// <summary>Une bulle au-dessus de la barre, fermée par un clic ailleurs ou un deuxième clic sur son icône. Elle ne prend pas le clavier au jeu.</summary>
    void Bubble(Border c, FrameworkElement at, string id)
    {
        var p = new System.Windows.Controls.Primitives.Popup { Child = c, PlacementTarget = at, Placement = Place2, StaysOpen = true, AllowsTransparency = true, VerticalOffset = V ? 0 : -Far(at), HorizontalOffset = Edge switch { "gauche" => Far(at), "droite" => -Far(at), _ => 0 } }; void Shut() { if (over == null || overId != id) return; over = null; overflowAt = DateTime.Now; ClickAway.Remove(c); p.IsOpen = false; if (!gone) hideT.Start(); } over = Shut; overId = id; ClickAway.Add(c, Shut); p.IsOpen = true;
    }
    bool Again(string id) { if (over != null) { bool same = overId == id; over(); if (same) return true; } return overId == id && (DateTime.Now - overflowAt).TotalMilliseconds < 400; }
    void Quick(FrameworkElement at) { if (!S.OwnQuick) { Native.Key(0x5B, 0x41); return; } if (Again("rapide")) return; Bubble(new QuickPanel(Mon, () => { if (overId == "rapide") over?.Invoke(); }), at, "rapide"); }
    void Date(FrameworkElement at) { if (!S.OwnQuick) { Native.Key(0x5B, 0x4E); return; } if (Again("date")) return; Bubble(new CalendarPanel(() => { if (overId == "date") over?.Invoke(); }), at, "date"); }
    public FrameworkElement Body => body; string infoKey; TextBlock infoText;
    void Info()
    {
        if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(Info); return; } var m = Media.Now; var a = Activities.Top; var k = $"{m?.CoverId}|{m?.Playing}|{a?.Id}{a?.Icon}"; if (k == infoKey) { if (infoText != null && a != null) infoText.Text = a.Text(); return; } infoKey = k; infoText = null; info.Children.Clear();
        if (m?.Playing == true && !V) { var t = Ui.Text(m.Title, 12, "Fg", true); t.MaxWidth = 120; var b = Ui.Stack(Orientation.Horizontal, 7, m.Cover != null ? Ui.Image(m.Cover, 28, 28, 7) : Ui.Icon("", 14), t); b.Margin = new(8, 0, 4, 0); b.Background = Brushes.Transparent; Ui.Click(b, () => { App.Main.Open("music"); App.Main.PinnedOpen = false; }); info.Children.Add(b); } if (a != null && !V) { infoText = Ui.Text(a.Text(), 12, "Fg", true); var b = Ui.Stack(Orientation.Horizontal, 6, Ui.Icon(a.Icon, 13, "Accent"), infoText); b.Margin = new(8, 0, 4, 0); b.Background = Brushes.Transparent; Ui.Click(b, () => App.Main.Open(a.Tab)); info.Children.Add(b); }
    }
}

/// <summary>Les aperçus en direct des fenêtres d'une application. Windows dessine les miniatures lui-même, sans coût pour nous.</summary>
public class Peek : Window
{
    readonly List<(Border slot, IntPtr t)> thumbs = new(); readonly DispatcherTimer leave = new() { Interval = TimeSpan.FromMilliseconds(280) };
    public Peek(List<ApplicationWindow> wins, Point at, Native.Monitor m, string edge, int thick)
    {
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true; SizeToContent = SizeToContent.WidthAndHeight; SetResourceReference(BackgroundProperty, "Menu"); var p = new StackPanel { Orientation = edge == "bas" ? Orientation.Horizontal : Orientation.Vertical, Margin = new(8) }; var slots = new List<(Border b, IntPtr h)>();
        foreach (var w in wins) { var s = new Border { Width = 200, Height = 116 }; slots.Add((s, w.Handle)); var t = Ui.Text(w.Title, 11.5); var c = Ui.Tile(Ui.Rows("auto,auto", 4, Ui.Cols("*,auto", 4, t, Ui.IconBtn("", () => { w.Close(); Close(); }, T("Fermer"), 9, false, 22)), s), 7); c.Width = 214; c.Margin = new(3); Ui.HoverTile(c); Ui.Click(c, () => { w.BringToFront(); Close(); }); p.Children.Add(c); } if (wins.Count == 0) p.Children.Add(Ui.Dim("–")); Content = p;
        var h = Native.Handle(this); Native.ExStyle(h, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE); Native.RoundCorners(h); leave.Tick += (_, _) => { if (!IsMouseOver) Close(); }; MouseEnter += (_, _) => leave.Stop(); MouseLeave += (_, _) => leave.Start(); Closed += (_, _) => { leave.Stop(); foreach (var (_, t) in thumbs) Native.DwmUnregisterThumbnail(t); };
        // d'abord sur le bon écran : il peut avoir une autre échelle, et la fenêtre change alors de taille
        Native.SetWindowPos(h, Native.TOPMOST, m.Bounds.Left + m.Bounds.Width / 2, m.Bounds.Top + m.Bounds.Height / 2, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        void Put()
        {
            UpdateLayout(); Native.GetWindowRect(h, out var r); int gap = (int)(8 * m.Dpi), edgeGap = (int)(6 * m.Dpi), off = thick + gap; var b = m.Bounds;
            int x = edge switch { "gauche" => b.Left + off, "droite" => b.Right - off - r.Width, _ => Math.Clamp((int)at.X - r.Width / 2, b.Left + edgeGap, Math.Max(b.Left + edgeGap, b.Right - r.Width - edgeGap)) };
            int y = edge == "bas" ? b.Bottom - off - r.Height : Math.Clamp((int)at.Y - r.Height / 2, b.Top + edgeGap, Math.Max(b.Top + edgeGap, b.Bottom - r.Height - edgeGap)); if (x != r.Left || y != r.Top) Native.SetWindowPos(h, Native.TOPMOST, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            double d = VisualTreeHelper.GetDpi(this).DpiScaleX; foreach (var (s, t) in thumbs) { var o = s.TranslatePoint(new(0, 0), this); var pr = new Native.THUMBPROPS { dwFlags = 0x1 | 0x8 | 0x4, opacity = 255, fVisible = 1, rcDestination = new() { Left = (int)(o.X * d), Top = (int)(o.Y * d), Right = (int)((o.X + s.ActualWidth) * d), Bottom = (int)((o.Y + s.ActualHeight) * d) } }; Native.DwmUpdateThumbnailProperties(t, ref pr); }
        }
        Loaded += (_, _) => { foreach (var (b, src) in slots) if (Native.DwmRegisterThumbnail(h, src, out var t) == 0) thumbs.Add((b, t)); Put(); }; SizeChanged += (_, _) => { if (IsLoaded) Put(); }; DpiChanged += (_, _) => Dispatcher.BeginInvoke(() => { if (IsLoaded) Put(); });
    }
    public void Leave() { leave.Stop(); leave.Start(); }
}
