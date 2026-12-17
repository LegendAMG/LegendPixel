using System.Data.OleDb;
using System.Diagnostics;
using System.Runtime.InteropServices;
namespace LegendPixel;

/// <summary>Le menu Démarrer LegendPixel : épingles, toutes les applis, recherche (applis, réglages, fichiers, calculs), alimentation.</summary>
public class StartWindow : Window
{
    static StartWindow one; static DateTime closed; public static bool IsOpen => one != null; public static IntPtr On; readonly ContentControl body = new() { Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch }; List<AppEntry> apps; bool all; string q = ""; int token; bool closing; TextBox box;
    static Settings S => Settings.Now;
    public static void Toggle(Native.Monitor m) { if (one != null) { Hide2(); return; } if ((DateTime.Now - closed).TotalMilliseconds < 400) return; if (!S.OwnStart) { Native.Key(0x5B); return; } one = new(m); On = m.H; if (App.Testing) { one.ShowActivated = false; one.Show(); return; } var o = one; o.Show(); ClickAway.Add(o, Hide2); o.Activate(); Native.SetForegroundWindow(Native.Handle(o)); if (one != o) return; o.box.Focus(); TaskbarHost.Foreground(); }
    public static StartWindow Now => one; public void Type(string t) => box.Text = t;
    public static void Hide2() { var o = one; if (o == null || o.closing) return; o.closing = true; ClickAway.Remove(o); one = null; closed = DateTime.Now; o.Close(); App.TrimSoon(); TaskbarHost.Foreground(); }
    StartWindow(Native.Monitor m)
    {
        Title = "LegendPixel Démarrer"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; Topmost = true; ResizeMode = ResizeMode.NoResize; Width = 640; Height = 640; var h = Native.Handle(this); Native.ExStyle(h, Native.WS_EX_TOOLWINDOW); int w = (int)(640 * m.Dpi), ht = (int)(640 * m.Dpi), off = (int)(((S.Taskbar ? 54 * TaskbarHost.K : 54) + 8) * m.Dpi); var e = S.Taskbar ? S.TaskbarEdge : "bas"; int x = e switch { "gauche" => m.Bounds.Left + off, "droite" => m.Bounds.Right - off - w, _ => m.Bounds.Left + (m.Bounds.Width - w) / 2 }, y = App.Testing ? -9000 : e == "bas" ? m.Bounds.Bottom - off - ht : m.Bounds.Top + (m.Bounds.Height - ht) / 2; Native.SetWindowPos(h, Native.TOPMOST, x, Math.Max(App.Testing ? -9000 : m.Bounds.Top + 8, y), w, Math.Min(ht, m.Bounds.Height - off - 10), 0); Loaded += (_, _) => Native.SetWindowPos(h, Native.TOPMOST, x, Math.Max(App.Testing ? -9000 : m.Bounds.Top + 8, y), w, Math.Min(ht, m.Bounds.Height - off - 10), 0);
        box = Ui.Input(T("Applications, réglages, fichiers, calculs"), "", _ => Enter(), v => { q = v.Trim(); Draw(); }); box.FontSize = 14; Button P(string g, string t, Action a) => Ui.IconBtn(g, () => { Hide2(); a(); }, t, 15, false, 36); void Ask(string t, string args) => App.Say(new Toast { Glyph = "", Title = t, Seconds = 15, Buttons = { (T("Oui"), () => Process.Start(new ProcessStartInfo("shutdown.exe", args) { CreateNoWindow = true, UseShellExecute = false })), (T("Non"), null) } });
        var foot = Ui.Cols("*,auto,auto,auto,auto,auto", 2, Ui.Text(Environment.UserName, 13, "Fg", true), P("", T("Réglages LegendPixel"), () => SettingsWindow.Open()), P("", T("Verrouiller"), () => LockWorkStation()), P("", T("Mettre en veille"), () => System.Windows.Forms.Application.SetSuspendState(System.Windows.Forms.PowerState.Suspend, false, false)), P("", T("Redémarrer"), () => Ask(T("Redémarrer le PC ?"), "/r /t 0")), P("", T("Éteindre"), () => Ask(T("Éteindre le PC ?"), "/s /t 0")));
        var card = new Border { CornerRadius = new(24), Padding = new(22), BorderThickness = new(1), Child = Ui.Rows("auto,*,auto", 14, box, body, foot) }; card.SetResourceReference(Border.BackgroundProperty, Theme.Now.glass ? "Menu" : "Bg"); card.SetResourceReference(Border.BorderBrushProperty, "Line"); var tt = new TranslateTransform(); card.RenderTransform = tt; var ax = e == "bas" ? TranslateTransform.YProperty : TranslateTransform.XProperty; tt.BeginAnimation(ax, new DoubleAnimation(e == "gauche" ? -40 : 40, 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); card.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140))); Content = card;
        Deactivated += (_, _) => { if (Ui.OpenMenus == 0) Dispatcher.BeginInvoke(() => { if (one == this && !IsActive) Hide2(); }); }; PreviewKeyDown += (_, k) => { if (k.Key == Key.Escape) Hide2(); }; AppList.Get(l => { apps = l; Draw(); }); Draw();
    }
    [DllImport("user32")] static extern bool LockWorkStation();
    void Go(string p, bool admin = false) { Hide2(); AppList.Run(p, admin); }
    void Enter() { if (q == "" || apps == null) return; if (AppList.Calc(q) is { } c) { Ui.CopyText(c.ToString(L.Culture)); Hide2(); return; } var a = AppList.Search(apps, q).FirstOrDefault(); if (a != null) { Go(a.Path); return; } var s = AppList.SearchSettings(q).FirstOrDefault(); if (s.uri != null) { Hide2(); AppList.OpenSetting(s.uri); } else Log.Try(() => { Process.Start(new ProcessStartInfo(q) { UseShellExecute = true }); Hide2(); }); }
    void Draw()
    {
        if (apps == null) { body.Content = Ui.Dim(T("Lecture des applications...")); return; } var p = new StackPanel(); var w = new WrapPanel(); int my = ++token; void Head(string t, FrameworkElement r = null) { var g = Ui.Cols("*,auto", 0, Ui.Text(t, 13, "Fg", true), r); g.Margin = new(4, p.Children.Count > 0 ? 14 : 0, 0, 8); p.Children.Add(g); }
        if (q != "")
        {
            if (AppList.Calc(q) is { } c) { var t = Ui.Tile(Ui.Text("= " + AppList.Num(c), 22, "Accent", true), 14); t.Margin = new(0, 0, 0, 8); p.Children.Add(t); } foreach (var a in AppList.Search(apps, q).Take(8)) p.Children.Add(Row(Ui.FileImage(a.Path, 28, true), a.Name, T("Application"), () => Go(a.Path), a)); foreach (var (n, u) in AppList.SearchSettings(q).Take(4)) p.Children.Add(Row(Ui.Icon("", 18), n, AppList.Kind(u), () => { Hide2(); AppList.OpenSetting(u); }));
            var files = new StackPanel(); p.Children.Add(files); var sq = q; if (q.Length > 2) Sta.Run(() => { Thread.Sleep(220); return my == token ? Files(sq) : new(); }, l => { if (my != token) return; if (l.Count == 0 && p.Children.Count == 1) files.Children.Add(Ui.Dim(T("Aucun résultat."))); foreach (var f in l) files.Children.Add(Row(Ui.FileImage(f, 28, true), Path.GetFileName(f), Path.GetDirectoryName(f), () => { Hide2(); Ui.Open(f); })); }); body.Content = Ui.Scroll(p); return;
        }
        if (all) { Head(T("Toutes les applications"), Ui.Btn(T("Retour"), () => { all = false; Draw(); })); foreach (var a in apps) w.Children.Add(Cell(a)); p.Children.Add(w); body.Content = Ui.Scroll(p); return; }
        var map = new Dictionary<string, AppEntry>(); foreach (var a in apps) map[a.Path] = a; AppEntry E(string x) => map.TryGetValue(x, out var a) ? a : new(Path.GetFileNameWithoutExtension(x), x, x); Head(T("Épinglées"), Ui.Btn(T("Toutes les applications"), () => { all = true; Draw(); })); foreach (var x in S.Pinned) w.Children.Add(Cell(E(x))); if (S.Pinned.Count == 0) w.Children.Add(Ui.Dim(T("Clic droit sur une appli pour l'épingler ici."))); p.Children.Add(w);
        if (S.Recent.Count > 0) { Head(T("Récentes")); var r = new WrapPanel(); foreach (var x in S.Recent.Take(6)) r.Children.Add(Cell(E(x))); p.Children.Add(r); } Log.Try(() => { var d = new DirectoryInfo(Environment.GetFolderPath(Environment.SpecialFolder.Recent)).GetFiles("*.lnk").Where(f => Path.GetFileNameWithoutExtension(f.Name).Contains('.') && !f.Name.StartsWith("http")).OrderByDescending(f => f.LastWriteTime).Take(6).ToList(); if (d.Count == 0) return; Head(T("Fichiers récents")); foreach (var f in d) p.Children.Add(Row(Ui.FileImage(f.FullName, 24, true), Path.GetFileNameWithoutExtension(f.Name), Ui.Ago(f.LastWriteTime), () => { Hide2(); Ui.Open(f.FullName); })); }); body.Content = Ui.Scroll(p);
    }
    /// <summary>Interroge l'index de recherche de Windows, déjà prêt : rien n'est parcouru sur le disque.</summary>
    static List<string> Files(string q)
    {
        var r = new List<string>(); try { var s = new string(q.Where(c => char.IsLetterOrDigit(c) || c is ' ' or '.' or '-').ToArray()); if (s.Trim() == "") return r; using var c = new OleDbConnection("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';"); c.Open(); using var k = new OleDbCommand($"SELECT TOP 8 System.ItemPathDisplay FROM SystemIndex WHERE scope='file:' AND System.FileName LIKE '%{s}%' AND System.ItemType <> '.lnk' ORDER BY System.DateModified DESC", c); using var d = k.ExecuteReader(); while (d.Read()) if (d[0] is string p) r.Add(p); } catch (Exception e) { Log.Write("Recherche de fichiers : " + e.Message); } return r;
    }
    Border Row(FrameworkElement ic, string n, string sub, Action go, AppEntry a = null) { var t = Ui.Tile(Ui.Cols("30,*", 12, ic, Ui.Stack(Orientation.Vertical, 0, Ui.Text(n, 13), Ui.Dim(sub, 11))), 7); t.Background = Brushes.Transparent; t.MouseEnter += (_, _) => t.SetResourceReference(Border.BackgroundProperty, "Hover"); t.MouseLeave += (_, _) => t.Background = Brushes.Transparent; Ui.Click(t, go); if (a != null) t.ContextMenu = Menu(a); return t; }
    ContextMenu Menu(AppEntry a) => Ui.Menu((T(S.Pinned.Contains(a.Path) ? "Désépingler" : "Épingler"), () => { if (!S.Pinned.Remove(a.Path)) S.Pinned.Add(a.Path); Settings.Touch(false); Draw(); }), (T("Mettre en premier"), () => { S.Pinned.Remove(a.Path); S.Pinned.Insert(0, a.Path); Settings.Touch(false); Draw(); }), (T("Désinstaller"), () => { Hide2(); Ui.Open("ms-settings:appsfeatures"); }));
    Border Cell(AppEntry a)
    {
        var im = Ui.FileImage(a.Path, 36, true); im.HorizontalAlignment = HorizontalAlignment.Center; var n = Ui.Text(a.Name, 11); n.TextAlignment = TextAlignment.Center; var t = Ui.Tile(Ui.Stack(Orientation.Vertical, 6, im, n), 8); t.Background = Brushes.Transparent; t.Width = 96; t.ToolTip = a.Name; t.MouseEnter += (_, _) => t.SetResourceReference(Border.BackgroundProperty, "Hover"); t.MouseLeave += (_, _) => t.Background = Brushes.Transparent; t.ContextMenu = Menu(a);
        Point s = default; bool down = false; t.PreviewMouseLeftButtonDown += (_, e) => { s = e.GetPosition(t); down = true; }; t.PreviewMouseMove += (_, e) => { if (!down || e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(t) - s).Length < 8 || !S.Pinned.Contains(a.Path)) return; down = false; DragDrop.DoDragDrop(t, new DataObject("lp-app", a.Path), DragDropEffects.Move); }; t.MouseLeftButtonUp += (_, _) => { if (down) Go(a.Path); down = false; }; t.AllowDrop = true; t.Drop += (_, e) => { if (e.Data.GetData("lp-app") is not string x || x == a.Path) return; int i = S.Pinned.IndexOf(a.Path); if (i < 0) return; S.Pinned.Remove(x); S.Pinned.Insert(Math.Min(i, S.Pinned.Count), x); Settings.Touch(false); Draw(); }; t.Cursor = Cursors.Hand; return t;
    }
}

/// <summary>Touche Windows, Win+1..9 et Alt+Tab personnalisé. Le crochet clavier n'existe que si une de ces options est active ; il ne retient aucune frappe.</summary>
public static class Keys2
{
    static IntPtr hook; static readonly Native.HookProc proc = Hook; static bool win, combo; static uint last; static volatile Dispatcher own; public static bool On => own != null;
    // Windows ouvre son menu quand la touche est relâchée seule : on retient ce relâchement et on le rejoue après une touche sans effet, marquée de ce numéro.
    static readonly UIntPtr Mine = 0x4C50;
    [StructLayout(LayoutKind.Sequential)] struct KB { public uint vk, scan, flags, time; public UIntPtr extra; }
    public static void Sync() { bool need = Settings.Now.OwnOsd || Settings.Now.OwnSnip || Settings.Now.AltTab != "non" || Settings.Now.Taskbar && (Settings.Now.WinKey && Settings.Now.OwnStart || true); if (need && own == null) Start(); else if (!need) Stop(); }
    /// <summary>Le crochet vit dans son propre fil : le clavier n'attend jamais l'affichage, et Windows ne le coupe pas quand l'appli est occupée.</summary>
    static void Start()
    {
        var ready = new ManualResetEventSlim(); var t = new Thread(() => { own = Dispatcher.CurrentDispatcher; hook = Native.SetWindowsHookEx(13, proc, Native.GetModuleHandle(null), 0); if (hook == IntPtr.Zero) Log.Write("Clavier : crochet refusé " + Marshal.GetLastWin32Error()); ready.Set(); Dispatcher.Run(); }, 256 * 1024) { IsBackground = true, Name = "Clavier", Priority = ThreadPriority.AboveNormal }; t.SetApartmentState(ApartmentState.STA); t.Start(); ready.Wait(2000);
    }
    public static void Stop() { var d = own; own = null; if (d == null) return; d.BeginInvoke(() => { Native.UnhookWindowsHookEx(hook); hook = IntPtr.Zero; d.InvokeShutdown(); }); }
    static void Ui2(Action a) => Application.Current.Dispatcher.BeginInvoke(() => Log.Try(a, "Clavier"));
    static bool Held(int vk) => Native.GetAsyncKeyState(vk) < 0;
    /// <summary>Son et capture d'écran : la touche ne va pas jusqu'à Windows, donc sa jauge et son outil ne s'ouvrent pas. Certains portables envoient ces touches par logiciel, elles comptent aussi.</summary>
    static bool Ours(uint vk, bool down, bool alt, Settings S)
    {
        if (S.OwnOsd && vk is >= 0xAD and <= 0xAF) { if (down) Ui2(() => Audio.Press((int)vk)); return true; }
        if (Snip.On && vk == 0x1B) { if (down) Ui2(Snip.Close); return true; }
        if (!S.OwnSnip || vk is not (0x2C or 0x53)) return false; bool w = Held(0x5B) || Held(0x5C);
        if (vk == 0x2C ? alt || w || Held(0x11) : !w || !Held(0x10)) return false; if (down) { combo = true; Ui2(() => Snip.Open()); if (w) Dispatcher.CurrentDispatcher.BeginInvoke(() => { Native.keybd_event(0xE8, 0, 0, Mine); Native.keybd_event(0xE8, 0, 2, Mine); }); } return true; // la touche sans effet évite que Windows prenne « Win » pour un appui seul
    }
    static IntPtr Hook(int code, IntPtr w, IntPtr l)
    {
        if (code < 0) return Native.CallNextHookEx(hook, code, w, l); var k = Marshal.PtrToStructure<KB>(l); bool down = (int)w is 0x100 or 0x104, fake = (k.flags & 0x10) != 0; var S = Settings.Now; if (App.Trace && k.vk is 0x5B or 0x5C) Log.Write($"touche vk={k.vk:X} w={w:X} flags={k.flags:X} extra={k.extra} barre={S.Taskbar} win={S.WinKey} start={S.OwnStart} combo={combo}"); if (k.extra == Mine) return Native.CallNextHookEx(hook, code, w, l); if (fake && !App.Trace) { if (Ours(k.vk, down, (k.flags & 0x20) != 0, S)) return 1; return Native.CallNextHookEx(hook, code, w, l); }
        if (Ours(k.vk, down, (k.flags & 0x20) != 0, S)) return 1;
        if (k.vk is 0x5B or 0x5C) { if (down) { if (!win || k.time - last > 1200) combo = false; last = k.time; win = true; } else { win = false; if (!combo && S.Taskbar && S.WinKey && S.OwnStart) { byte v = (byte)k.vk; Dispatcher.CurrentDispatcher.BeginInvoke(() => { Native.keybd_event(0xE8, 0, 0, Mine); Native.keybd_event(0xE8, 0, 2, Mine); Native.keybd_event(v, 0x5B, 3, Mine); Ui2(() => StartWindow.Toggle(CapturesModule.UnderCursor())); }); return 1; } } }
        else if (down && win) { combo = true; if (S.Taskbar && k.vk is >= 0x31 and <= 0x39 && Native.GetAsyncKeyState(0x10) >= 0 && Native.GetAsyncKeyState(0x11) >= 0) { int i = (int)k.vk - 0x31; Ui2(() => TaskbarHost.Number(i)); return 1; } }
        if (!down && k.vk is 0x14 or 0x90) App.LocksSoon();
        if (S.AltTab != "non") { if (down && k.vk == 9 && (k.flags & 0x20) != 0 && Native.GetAsyncKeyState(0x11) >= 0) { bool back = Native.GetAsyncKeyState(0x10) < 0; Ui2(() => AltTabWindow.Step(back ? -1 : 1)); return 1; } if (AltTabWindow.Open2) { if (!down && k.vk is 0xA4 or 0x12) Ui2(AltTabWindow.Commit); else if (down && k.vk == 27) { Ui2(AltTabWindow.Cancel); return 1; } else if (down && k.vk == 0x2E) { Ui2(AltTabWindow.Kill); return 1; } } }
        return Native.CallNextHookEx(hook, code, w, l);
    }
}

/// <summary>Alt+Tab en anneau, éventail ou Flip 3D.</summary>
public class AltTabWindow : Window
{
    static AltTabWindow one; public static volatile bool Open2; readonly List<(IntPtr h, Grid g)> cards = new(); int sel; readonly TextBlock title = Ui.Text("", 18, "Fg", true); readonly Canvas c = new(); double w, ht;
    static List<IntPtr> Wins() { var l = new List<IntPtr>(); Native.EnumWindows((h, _) => { if (!Native.IsWindowVisible(h) || Native.Cloaked(h) || Native.IsShell(h) || Native.Title(h) == "") return true; long ex = Native.GetWindowLongPtr(h, -20).ToInt64(); if ((ex & 0x80) != 0 || (ex & 0x08000000) != 0) return true; l.Add(h); return l.Count < 14; }, IntPtr.Zero); return l; }
    public static void Step(int d) { if (one == null) { var l = Wins(); if (l.Count == 0) return; Open2 = true; one = new(l); one.sel = l.Count > 1 ? (d > 0 ? 1 : l.Count - 1) : 0; one.Show(); one.Layout(true); if (Native.GetAsyncKeyState(0x12) >= 0) Commit(); } else { one.sel = (one.sel + d + one.cards.Count) % one.cards.Count; one.Layout(false); } }
    public static FrameworkElement Test(string style) { Settings.Now.AltTab = style; var t = new AltTabWindow(Wins()); t.Top = -9000; t.ShowActivated = false; t.Show(); t.Layout(true); t.c.Width = t.w; t.c.Height = t.ht; t.c.Background = Brushes.Transparent; return t.c; }
    public static void Commit() { var o = one; if (o == null) return; var h = o.cards[o.sel].h; End(); if (Native.IsIconic(h)) Native.ShowWindow(h, 9); Native.SetForegroundWindow(h); }
    public static void Cancel() => End(); static void End() { Open2 = false; one?.Close(); one = null; App.TrimSoon(); }
    public static void Kill() { if (one == null) return; var x = one.cards[one.sel]; Native.PostMessage(x.h, 0x10, IntPtr.Zero, IntPtr.Zero); one.c.Children.Remove(x.g); one.cards.RemoveAt(one.sel); if (one.cards.Count == 0) { End(); return; } one.sel %= one.cards.Count; one.Layout(false); }
    AltTabWindow(List<IntPtr> l)
    {
        var m = CapturesModule.UnderCursor(); Title = "LegendPixel Alt+Tab"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)); ShowInTaskbar = false; Topmost = true; ResizeMode = ResizeMode.NoResize; var h = Native.Handle(this); Native.ExStyle(h, Native.WS_EX_TOOLWINDOW); w = m.Bounds.Width / m.Dpi; ht = m.Bounds.Height / m.Dpi; void P() => Native.SetWindowPos(h, Native.TOPMOST, m.Bounds.Left, App.Testing ? -20000 : m.Bounds.Top, m.Bounds.Width, m.Bounds.Height, 0); P(); Loaded += (_, _) => { P(); if (!App.Testing) Native.SetForegroundWindow(h); };
        foreach (var x in l) { var g = new Grid { Width = 420, Height = 260, RenderTransformOrigin = new(.5, .5) }; var b = new Border { CornerRadius = new(14), BorderThickness = new(3) }; b.SetResourceReference(Border.BackgroundProperty, "Menu"); g.Children.Add(b); var hh = x; b.Child = Ui.FileImage("", 1); if (!App.Testing && !Native.IsIconic(x)) Sta.Run(() => { var s = Native.WindowShot(hh); if (s == null) return null; var t = new TransformedBitmap(s, new ScaleTransform(Math.Min(1, 460.0 / s.PixelWidth), Math.Min(1, 460.0 / s.PixelWidth))); var f = new WriteableBitmap(t); f.Freeze(); return (ImageSource)f; }, s => { if (s != null) b.Background = new ImageBrush(s) { Stretch = Stretch.UniformToFill }; }); else { var tx = Ui.Text(Native.Title(x), 15); tx.HorizontalAlignment = HorizontalAlignment.Center; tx.Margin = new(16, 0, 16, 0); b.Child = tx; } g.RenderTransform = new TransformGroup { Children = { new ScaleTransform(), new SkewTransform(), new RotateTransform(), new TranslateTransform() } }; Ui.Click(g, () => { sel = cards.FindIndex(k => k.h == hh); Commit(); }); cards.Add((x, g)); c.Children.Add(g); } title.Width = w; title.TextAlignment = TextAlignment.Center; title.Foreground = Brushes.White; Canvas.SetTop(title, ht * .86); c.Children.Add(title); Content = c;
    }
    void Layout(bool first)
    {
        int n = cards.Count; title.Text = Native.Title(cards[sel].h); for (int i = 0; i < n; i++)
        {
            int d = (i - sel + n) % n; var g = cards[i].g; double x, y, s, sk = 0, r = 0, o = 1; int z; switch (Settings.Now.AltTab)
            { case "eventail": int e = d > n / 2 ? d - n : d; x = e * 120; y = Math.Abs(e) * 34; s = e == 0 ? 1.1 : .8; r = e * 7; z = 100 - Math.Abs(e); break; case "flip3d": x = -d * 70 + 120; y = -d * 46 + 60; s = Math.Max(.3, 1.2 - d * .09); sk = -9; z = 100 - d; o = d > 7 ? 0 : 1; break; default: double a = d * 2 * Math.PI / n; x = Math.Sin(a) * w * .31; y = Math.Cos(a) * ht * .17 - ht * .04; double k = (Math.Cos(a) + 1) / 2; s = .42 + .62 * k; z = (int)(k * 100); o = .45 + .55 * k; break; }
            Panel.SetZIndex(g, z); ((Border)g.Children[0]).SetResourceReference(Border.BorderBrushProperty, i == sel ? "Accent" : "Line"); Canvas.SetLeft(g, w / 2 - 210); Canvas.SetTop(g, ht * .46 - 130); var t = ((TransformGroup)g.RenderTransform).Children; void A(Animatable q, DependencyProperty p, double v) => q.BeginAnimation(p, new DoubleAnimation(v, TimeSpan.FromMilliseconds(first ? 1 : 240)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); A(t[0], ScaleTransform.ScaleXProperty, s); A(t[0], ScaleTransform.ScaleYProperty, s); A(t[1], SkewTransform.AngleYProperty, sk); A(t[2], RotateTransform.AngleProperty, r); A(t[3], TranslateTransform.XProperty, x); A(t[3], TranslateTransform.YProperty, y); g.Opacity = o;
        }
    }
}
