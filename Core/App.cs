using System.Runtime.InteropServices;
using System.Windows.Interop;
namespace LegendPixel;

public static class Program
{
    [STAThread]
    public static void Main(string[] a)
    {
        if (a.Length == 3 && a[0] == "--fps") { FpsHelper.Run(a[1], int.Parse(a[2])); return; }
        if (a.Length == 3 && a[0] == "--guard") { TaskbarHost.Guard(int.Parse(a[1]), int.Parse(a[2])); return; }
        int s = Array.IndexOf(a, "--shots"); string shots = s >= 0 ? a[s + 1] : null;
        using var mutex = new Mutex(false, "LegendPixel-" + Environment.UserName + (shots != null ? "-test" : "")); bool mine; try { mine = mutex.WaitOne(a.Contains("--restart") ? 6000 : 0); } catch (AbandonedMutexException) { mine = true; }
        if (!mine) return; // déjà lancé
        new App(shots).Run(); mutex.ReleaseMutex();
    }
}

/// <summary>Le chef d'orchestre : lance les modules, écoute Windows, crée les îles.</summary>
public class App : Application
{
    public static List<IslandWindow> Islands = new(); public static IslandWindow Main => Islands.FirstOrDefault(); public static App Me; public static bool Testing; /// <summary>Essais : les fenêtres sont placées hors de l'écran, de ce nombre de pixels.</summary>
    public static int Away = 20000; public static readonly bool Trace = Environment.GetEnvironmentVariable("LEGENDPIXEL_TRACE") != null; readonly string shots; HwndSource msg; static string layout, lastTheme; static readonly HashSet<int> failed = new(); static readonly List<string> keyIds = new(); static bool quitting;
    public App(string shots) { this.shots = shots; Testing = shots != null; Me = this; ShutdownMode = ShutdownMode.OnExplicitShutdown; }
    public static void Say(Toast t) { if (Islands.Count == 0) return; foreach (var i in Islands.Take(t.Buttons.Count > 0 ? 1 : 9)) i.ShowToast(t); }
    public static void EndToast(string id) { foreach (var i in Islands) i.EndToast(id); }
    public static void Refresh(string tab) { var i = Islands.FirstOrDefault(x => x.Tab == tab && x.State == IslandWindow.Mode.Open); if (i == null) return; bool pin = i.PinnedOpen; i.Reopen(tab); i.PinnedOpen = pin; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e); DispatcherUnhandledException += (_, x) => { Log.Write("Erreur : " + x.Exception); x.Handled = true; }; AppDomain.CurrentDomain.UnhandledException += (_, x) => Log.Write("Erreur grave : " + x.ExceptionObject); TaskScheduler.UnobservedTaskException += (_, x) => x.SetObserved();
        Settings.Load(); L.Load(Settings.Now.Lang); if (!Settings.Now.Gpu) RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly; // évite de charger le pilote graphique : beaucoup de RAM en moins
        Timeline.DesiredFrameRateProperty.OverrideMetadata(typeof(Timeline), new FrameworkPropertyMetadata { DefaultValue = null }); Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new("pack://application:,,,/LegendPixel;component/Core/Styles.xaml") }); Theme.LoadAll(); Theme.Apply(); lastTheme = Settings.Now.Theme;
        Log.Try(Audio.Start, "Audio"); Media.Start(); Games.Load(); Widget.LoadAll(); Module.LoadAll(); MakeIslands(); Settings.Changed += OnSettings; Listen(); if (shots == null) { Tray(true); Hotkeys(); DeskWindow.Sync(); Wallpaper.Sync(); TaskbarHost.Sync(); Keys2.Sync(); Raw(!Keys2.On); Osd.Start(msg.Handle); }
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Background, () => { layout = null; OnSettings(); TaskbarHost.Sync(); if (Night.On) Night.Set(true); }); Microsoft.Win32.SystemEvents.PowerModeChanged += (_, x) => { if (x.Mode == Microsoft.Win32.PowerModes.StatusChange) Dispatcher.BeginInvoke(PowerToast); }; plugged = Power.Plugged; TrimSoon(); Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => Log.Try(() => Ui.Fit(Module.Get<MusicModule>().Build()), "Préparation")); // prépare le code de l'onglet : la première ouverture ne saccade pas
 if (shots != null) Shots.Run(shots);
        if (Settings.First && !Testing) { Settings.Touch(false); var hello = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) }; hello.Tick += (_, _) => { hello.Stop(); Say(Hello()); }; hello.Start(); }
    }
    public static Toast Hello() => new() { Id = "hello", Glyph = "\uE76E", Title = T("LegendPixel est prêt"), Text = T("Passe la souris ici pour l'ouvrir. Le « + » ajoute des onglets."), Seconds = 14, Buttons = { (T("Ouvrir"), () => { Main.Open("music"); }), (T("Réglages"), () => SettingsWindow.Open()) } };
    static void MakeIslands()
    {
        var m = Native.Monitors(); var want = Settings.Now.EveryDisplay ? m : new() { m[Math.Clamp(Settings.Now.Monitor, 0, m.Count - 1)] }; var key = string.Join("|", want.Select(x => x.Name + x.Bounds.Left + "," + x.Bounds.Top + "," + x.Bounds.Width + "x" + x.Bounds.Height + "@" + x.Dpi)); if (key == layout) return; layout = key; var old = Islands.ToList(); Islands.Clear(); foreach (var i in old) i.Close(); foreach (var x in want) { var i = new IslandWindow(x); Islands.Add(i); i.Launch(); }
    }
    string hk, tb;
    void OnSettings()
    {
        MakeIslands(); if (shots != null) return; var S = Settings.Now; var h = string.Join(",", S.Hotkeys.Select(k => k.Key + k.Value)); if (h != hk) { hk = h; Hotkeys(); } var t = $"{S.Taskbar}{S.TaskbarEdge}{S.TaskbarFloating}{S.TaskbarEveryScreen}{S.TaskbarSame}{S.TaskbarAutoHide}{S.TaskbarDock}{S.TaskbarPreviews}{S.TaskbarPins == null}{S.Theme}"; if (t != tb) { bool first = tb == null && !S.Taskbar; tb = t; if (!first) Dispatcher.BeginInvoke(TaskbarHost.Sync); } TaskbarHost.Resize(); Keys2.Sync(); Raw(!Keys2.On); Osd.Sync(); Wallpaper.Sync(); DeskWindow.Sync();
    }

    // ------------------------------------------------------------------ messages de Windows
    [DllImport("user32")] static extern IntPtr SetWinEventHook(uint a, uint b, IntPtr m, WinEvent p, uint pid, uint tid, uint f); [DllImport("user32")] static extern bool UnhookWinEvent(IntPtr h); delegate void WinEvent(IntPtr h, uint e, IntPtr w, int o, int c, uint t, uint ms); static WinEvent ev; IntPtr evh;
    [StructLayout(LayoutKind.Sequential)] struct RID { public ushort page, usage; public uint flags; public IntPtr h; } [DllImport("user32")] static extern bool RegisterRawInputDevices(RID[] d, uint n, uint cb); [DllImport("user32")] static extern unsafe uint GetRawInputData(IntPtr h, uint c, byte* d, ref uint s, uint hs);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct NID { public int cb; public IntPtr h; public int id, flags, cbm; public IntPtr icon; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string tip; public int st, mask; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string info; public int ver; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string title; public int iflags; public Guid g; public IntPtr bi; }
    [DllImport("shell32", CharSet = CharSet.Unicode)] static extern bool Shell_NotifyIcon(int m, ref NID d); [DllImport("user32", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string s); [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr LoadImage(IntPtr h, string n, int t, int w, int ht, int f); uint tbCreated;
    bool raw;
    /// <summary>Lecture brute du clavier pour Verr. Maj., seulement quand le crochet de la barre ne tourne pas. Les deux ensemble se gênent : devant une fenêtre LegendPixel, Windows n'appelle plus le crochet, et son menu Démarrer s'ouvrait.</summary>
    void Raw(bool on) { if (on == raw || msg == null) return; raw = on; RegisterRawInputDevices(new[] { new RID { page = 1, usage = 6, flags = on ? 0x100u : 1u, h = on ? msg.Handle : IntPtr.Zero } }, 1, (uint)Marshal.SizeOf<RID>()); }
    void Listen()
    {
        msg = new HwndSource(new HwndSourceParameters("LegendPixel messages") { WindowStyle = 0, Width = 0, Height = 0 }); msg.AddHook(Hook); Native.AddClipboardFormatListener(msg.Handle); tbCreated = RegisterWindowMessage("TaskbarCreated"); caps = Native.GetKeyState(0x14) & 1; num = Native.GetKeyState(0x90) & 1;
        ev = (h, e, w, o, c, t, ms) => { if (quitting || e is not (3 or 0xB or 0x16 or 0x17)) return; Log.Try(() => { if (e == 3) Games.Mark(); foreach (var i in Islands.ToList()) i.CheckForeground(); TaskbarHost.Foreground(); }, "Fenêtres"); }; evh = SetWinEventHook(3, 0x17, IntPtr.Zero, ev, 0, 0, 0);
    }
    int caps, num;
    unsafe IntPtr Hook(IntPtr h, int m, IntPtr w, IntPtr l, ref bool done)
    {
        switch (m)
        {
            case 0x10: done = true; if (Trace) Log.Write("fermeture demandée"); Quit(); break; // fermeture demandée par Windows ou construire.cmd
            case 0x218: if ((int)w == 0x8013) Osd.Power(l); break;
            case 0x31D: Module.Get<ClipboardModule>().OnCopy(); break;
            case 0x312: Log.Try(() => Do(keyIds[(int)w]), "Raccourci"); break;
            case 0xFF: if (Settings.Now.LockPopup) { uint n = 64; var b = stackalloc byte[64]; if (GetRawInputData(l, 0x10000003, b, ref n, 24) is > 0 and < 65 && *(ushort*)(b + 30) is 0x14 or 0x90) Dispatcher.BeginInvoke(DispatcherPriority.Background, Locks); } break;
            case 0x8001: if ((int)l == 0x202) Main?.Toggle(); else if ((int)l == 0x205) TrayMenu(); break;
            default: if (m == tbCreated && m != 0) { Tray(true); Dispatcher.BeginInvoke(DispatcherPriority.Background, Osd.Sync); } break;
        }
        return IntPtr.Zero;
    }
    public static void LocksSoon() { if (Settings.Now.LockPopup) Me.Dispatcher.BeginInvoke(DispatcherPriority.Background, Me.Locks); }
    void Locks() { int c = Native.GetKeyState(0x14) & 1, n = Native.GetKeyState(0x90) & 1; if (c != caps) Say(new Toast { Id = "lock", Glyph = "", Title = T(c == 1 ? "Majuscules activées" : "Majuscules désactivées"), Small = true, Seconds = 1.4 }); else if (n != num) Say(new Toast { Id = "lock", Glyph = "", Title = T(n == 1 ? "Pavé numérique activé" : "Pavé numérique désactivé"), Small = true, Seconds = 1.4 }); caps = c; num = n; }
    bool plugged; void PowerToast() { if (Power.Plugged == plugged) return; plugged = Power.Plugged; if (Power.Percent is { } p) Say(new Toast { Id = "power", Glyph = Power.Glyph, Title = (plugged ? T("En charge") : T("Sur batterie")) + $" · {p} %", Small = true, Seconds = 2.4 }); foreach (var i in Islands) i.RefreshRest(); }
    void Tray(bool on) { var d = new NID { cb = Marshal.SizeOf<NID>(), h = msg.Handle, id = 1, flags = 7, cbm = 0x8001, tip = "LegendPixel" }; if (on) { d.icon = LoadImage(IntPtr.Zero, Path.Combine(AppContext.BaseDirectory, "Assets", "legend.ico"), 1, 32, 32, 0x10); Shell_NotifyIcon(0, ref d); } else Shell_NotifyIcon(2, ref d); }
    void TrayMenu() { Native.SetForegroundWindow(msg.Handle); var m = Ui.Menu((T("Ouvrir l'île"), () => Main?.Toggle()), (T("Réglages"), () => SettingsWindow.Open()), ("-", null), (T("Relancer"), Restart), (T("Quitter"), Quit)); m.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint; m.IsOpen = true; }
    void Hotkeys()
    {
        for (int i = 0; i < keyIds.Count; i++) Native.UnregisterHotKey(msg.Handle, i); keyIds.Clear(); failed.Clear(); foreach (var (id, s) in Settings.Now.Hotkeys) { if (string.IsNullOrEmpty(s)) continue; uint mod = 0x4000, vk = 0; foreach (var x in s.Split('+')) switch (x) { case "Ctrl": mod |= 2; break; case "Alt": mod |= 1; break; case "Shift": mod |= 4; break; case "Win": mod |= 8; break; default: if (Enum.TryParse<Key>(x, out var k)) vk = (uint)KeyInterop.VirtualKeyFromKey(k); break; } if (vk == 0) continue; int n = keyIds.Count; keyIds.Add(id); if (!Native.RegisterHotKey(msg.Handle, n, mod, vk)) failed.Add(n); }
    }
    public static bool HotkeyFailed(string id) => failed.Contains(keyIds.IndexOf(id));
    static void Do(string id)
    {
        switch (id) { case "mic": Audio.ToggleMic(); break; case "open": Main.Toggle(); break; case "clipboard": Main.Toggle("clipboard"); break; case "launcher": Main.Toggle("launcher"); Main.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => { if (Find<TextBox>(Main.Body) is { } b) Main.FocusInput(b); }); break; case "snip": CapturesModule.Open(); break; case "record": CapturesModule.ToggleRecord(); break; case "click": AutoKeyboardModule.Toggle(); break; default: if (id.StartsWith("app") && int.TryParse(id[3..], out var i) && i < Settings.Now.Pinned.Count) AppList.Run(Settings.Now.Pinned[i]); break; }
    }
    static T Find<T>(DependencyObject d) where T : DependencyObject { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) { var c = VisualTreeHelper.GetChild(d, i); if (c is T t) return t; if (Find<T>(c) is { } r) return r; } return null; }

    // ------------------------------------------------------------------ mémoire et fermeture
    static DispatcherTimer trim;
    /// <summary>Quelques secondes après une fermeture, rend la mémoire qui ne sert plus.</summary>
    public static void TrimSoon() { if (trim == null) { trim = new(DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromSeconds(4) }; trim.Tick += (_, _) => { trim.Stop(); if (Islands.Any(i => i.State == IslandWindow.Mode.Open)) return; Native.DropImages(); GC.Collect(2, GCCollectionMode.Aggressive, true, true); }; } trim.Stop(); trim.Start(); }
    public static void Restart() { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath, "--restart") { UseShellExecute = true })?.Dispose(); Quit(); }
    public static void Quit() { if (quitting) return; quitting = true; Me.Shutdown(); }
    protected override void OnExit(ExitEventArgs e) { Clean(); base.OnExit(e); }
    protected override void OnSessionEnding(SessionEndingCancelEventArgs e) { Clean(); base.OnSessionEnding(e); }
    bool cleaned;
    void Clean() { if (cleaned) return; cleaned = true; Log.Try(() => TaskbarHost.End(true), "fin"); Keys2.Stop(); Osd.Stop(); Banner.Restore(); foreach (var m in Module.All) Log.Try(m.Stop, "fin"); Games.StopFps(); if (Night.On) Night.Set(false); if (shots == null) { Tray(false); Games.Save(); Log.Try(DeskWindow.CloseAll); Log.Try(Wallpaper.Stop); } Log.Try(Drawer.CloseAll); if (evh != IntPtr.Zero) UnhookWinEvent(evh); Settings.Flush(); }
}

