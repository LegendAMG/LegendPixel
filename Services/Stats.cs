using System.Diagnostics;
using System.IO.Pipes;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
namespace LegendPixel;

/// <summary>CPU, GPU, RAM, réseau, températures. Ne mesure que si quelque chose à l'écran l'affiche (Use / Release).</summary>
public static unsafe class Stats
{
    public static float Cpu, Gpu, Ram, CpuTemp, GpuTemp; public static double RamUsed, RamTotal, Down, Up;
    public static event Action Changed;
    static int users; static Timer timer; static IntPtr query, cCpu, cGpu, cTemp; static long lastRx, lastTx; static DateTime lastNet; static readonly object l = new(); static int restUntil;
    public static void Use(int ms = 1000) { if (++users == 1) { timer = new Timer(_ => Sample(), null, 50, ms); } }
    public static void Release() { if (--users > 0) return; users = 0; timer?.Dispose(); timer = null; lock (l) { if (query != IntPtr.Zero) PdhCloseQuery(query); query = IntPtr.Zero; } }
    static int tick;
    static void Sample()
    {
        if (!Monitor.TryEnter(l)) return; try
        {
            if (timer == null) return;
            if (query == IntPtr.Zero) { PdhOpenQuery(null, IntPtr.Zero, out query); PdhAddEnglishCounter(query, @"\Processor Information(_Total)\% Processor Utility", IntPtr.Zero, out cCpu); PdhAddEnglishCounter(query, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out cGpu); PdhAddEnglishCounter(query, @"\Thermal Zone Information(*)\Temperature", IntPtr.Zero, out cTemp); PdhCollectQueryData(query); tick = 0; return; }
            PdhCollectQueryData(query); if (PdhGetFormattedCounterValue(cCpu, 0x200, out _, out var v) == 0) Cpu = (float)Math.Clamp(v.d, 0, 100);
            var engines = new Dictionary<string, double>(); Array(cGpu, (n, d) => { int i = n.IndexOf("_luid_"); if (i >= 0) { var k = n[i..]; engines[k] = engines.GetValueOrDefault(k) + d; } }); Gpu = (float)Math.Clamp(engines.Count > 0 ? engines.Values.Max() : 0, 0, 100);
            double t = 0; Array(cTemp, (n, d) => t = Math.Max(t, d - 273.15)); CpuTemp = t is > 15 and < 125 ? (float)t : 0;
            var m = new Native.MEMSTATUS { len = 64 }; Native.GlobalMemoryStatusEx(ref m); Ram = m.load; RamTotal = m.total; RamUsed = m.total - m.avail;
            if (tick++ % 2 == 0) GpuTemp = ReadGpuTemp();
            long rx = 0, tx = 0; foreach (var i in NetworkInterface.GetAllNetworkInterfaces()) if (i.OperationalStatus == OperationalStatus.Up && i.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211 && i.GetIPProperties().GatewayAddresses.Count > 0) { var s = i.GetIPStatistics(); rx += s.BytesReceived; tx += s.BytesSent; }
            var now = DateTime.UtcNow; double dt = (now - lastNet).TotalSeconds; if (lastRx > 0 && dt is > .05 and < 10) { Down = Math.Max(0, (rx - lastRx) / dt); Up = Math.Max(0, (tx - lastTx) / dt); } lastRx = rx; lastTx = tx; lastNet = now;
            Application.Current?.Dispatcher.BeginInvoke(() => Changed?.Invoke());
        }
        catch (Exception e) { Log.Write("Capteurs : " + e.Message); } finally { Monitor.Exit(l); }
    }
    public static string Net(double b) => Settings.Now.NetMbps ? $"{b * 8 / 1e6:0.0} Mb/s" : Ui.Size(b) + "/s";
    public static string RestText() { if (restUntil == 0) { restUntil = 1; Use(2000); } return Cpu < .5f && CpuTemp == 0 && GpuTemp == 0 ? "CPU" : $"{Cpu:0} %" + (CpuTemp > 0 ? $"  {CpuTemp:0}°" : ""); }
    public static void RestOff() { if (restUntil == 1 && Settings.Now.Rest != "cpu") { restUntil = 0; Release(); } }

    static void Array(IntPtr c, Action<string, double> f)
    {
        uint size = 0; uint n = 0; if (c == IntPtr.Zero) return; PdhGetFormattedCounterArray(c, 0x200, ref size, ref n, IntPtr.Zero); if (size == 0) return; var p = Marshal.AllocHGlobal((int)size);
        try { if (PdhGetFormattedCounterArray(c, 0x200, ref size, ref n, p) == 0) { var it = (ITEM*)p; for (int i = 0; i < n; i++) if (it[i].v.status is 0 or 1) f(Marshal.PtrToStringUni(it[i].name), it[i].v.d); } } finally { Marshal.FreeHGlobal(p); }
    }
    [StructLayout(LayoutKind.Explicit, Size = 16)] struct VAL { [FieldOffset(0)] public uint status; [FieldOffset(8)] public double d; }
    [StructLayout(LayoutKind.Sequential)] struct ITEM { public IntPtr name; public VAL v; }
    [DllImport("pdh", CharSet = CharSet.Unicode)] static extern int PdhOpenQuery(string s, IntPtr u, out IntPtr q);
    [DllImport("pdh", CharSet = CharSet.Unicode, EntryPoint = "PdhAddEnglishCounterW")] static extern int PdhAddEnglishCounter(IntPtr q, string p, IntPtr u, out IntPtr c);
    [DllImport("pdh")] static extern int PdhCollectQueryData(IntPtr q);
    [DllImport("pdh")] static extern int PdhCloseQuery(IntPtr q);
    [DllImport("pdh")] static extern int PdhGetFormattedCounterValue(IntPtr c, uint f, out uint t, out VAL v);
    [DllImport("pdh", CharSet = CharSet.Unicode, EntryPoint = "PdhGetFormattedCounterArrayW")] static extern int PdhGetFormattedCounterArray(IntPtr c, uint f, ref uint s, ref uint n, IntPtr p);

    // température du GPU par la même voie que le Gestionnaire des tâches : pas de pilote, pas de droits administrateur
    [StructLayout(LayoutKind.Sequential)] struct ADAPTER { public uint h; public uint luidLo; public int luidHi; public uint src; public int pr; }
    [StructLayout(LayoutKind.Sequential)] struct ENUM2 { public uint n; public ADAPTER* a; }
    [StructLayout(LayoutKind.Sequential)] struct QUERY { public uint h; public int type; public void* data; public uint size; }
    [StructLayout(LayoutKind.Explicit, Size = 64)] struct PERF { [FieldOffset(0)] public uint idx; [FieldOffset(56)] public uint temp; }
    [DllImport("gdi32")] static extern int D3DKMTEnumAdapters2(ref ENUM2 e);
    [DllImport("gdi32")] static extern int D3DKMTQueryAdapterInfo(ref QUERY q);
    [DllImport("gdi32")] static extern int D3DKMTCloseAdapter(ref uint h);
    static float ReadGpuTemp()
    {
        var a = stackalloc ADAPTER[16]; var e = new ENUM2 { n = 16, a = a }; if (D3DKMTEnumAdapters2(ref e) != 0) return 0; float best = 0;
        for (int i = 0; i < e.n; i++) { PERF p = default; var q = new QUERY { h = a[i].h, type = 62, data = &p, size = 64 }; if (D3DKMTQueryAdapterInfo(ref q) == 0 && p.temp is > 100 and < 1300) best = Math.Max(best, p.temp / 10f); uint h = a[i].h; D3DKMTCloseAdapter(ref h); } return best;
    }
}

public static class Power
{
    [StructLayout(LayoutKind.Sequential)] struct SPS { public byte ac, flag, pct, saver; public int life, full; }
    [DllImport("kernel32")] static extern bool GetSystemPowerStatus(out SPS s);
    static SPS Get() { GetSystemPowerStatus(out var s); return s; }
    public static int? Percent { get { var s = Get(); return s.pct <= 100 && (s.flag & 128) == 0 ? s.pct : null; } }
    public static bool Plugged => Get().ac == 1;
    public static int Minutes => Get().life > 0 ? Get().life / 60 : 0;
    public static string Glyph { get { int p = (Percent ?? 100) / 10; return ((char)((Plugged ? 0xEBAB : 0xEBA0) + Math.Min(10, p))).ToString(); } }
    static readonly Guid[] modes = { new("961cc777-2547-4f9d-8174-7d86181b8a7a"), Guid.Empty, new("ded574b5-45a0-4f42-8737-46345c09c238") };
    /// <summary>0 = économie, 1 = équilibré, 2 = performances.</summary>
    public static int Mode { get { try { Native.PowerGetEffectiveOverlayScheme(out var g); int i = Array.IndexOf(modes, g); return i < 0 ? 1 : i; } catch { return 1; } } set => Log.Try(() => Native.PowerSetActiveOverlayScheme(modes[value]), "Alimentation"); }
}

/// <summary>Luminosité : écran du portable par WMI, écrans externes par DDC/CI. Tout se fait hors du fil de l'interface.</summary>
public static class Brightness
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct PHYS { public IntPtr h; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string d; }
    [DllImport("dxva2")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr m, out uint n);
    [DllImport("dxva2")] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr m, uint n, [Out] PHYS[] p);
    [DllImport("dxva2")] static extern bool GetMonitorBrightness(IntPtr h, out uint min, out uint cur, out uint max);
    [DllImport("dxva2")] static extern bool SetMonitorBrightness(IntPtr h, uint v);
    [DllImport("dxva2")] static extern bool DestroyPhysicalMonitors(uint n, PHYS[] p);
    static double? wanted; static bool busy; static IntPtr target; /// <summary>Dernière fois que LegendPixel l'a changée lui-même.</summary>
    public static DateTime Mine;
    static int? WmiMonitor() { try { using var s = new System.Management.ManagementObjectSearcher(@"root\wmi", "SELECT CurrentBrightness FROM WmiMonitorBrightness"); foreach (var o in s.Get()) return (byte)o["CurrentBrightness"]; } catch { } return null; }
    static double? Ddc(IntPtr m, double? set)
    {
        if (!GetNumberOfPhysicalMonitorsFromHMONITOR(m, out var n) || n == 0) return null; var p = new PHYS[n]; if (!GetPhysicalMonitorsFromHMONITOR(m, n, p)) return null;
        try { if (!GetMonitorBrightness(p[0].h, out var min, out var cur, out var max) || max <= min) return null; if (set is { } v) SetMonitorBrightness(p[0].h, (uint)(min + (max - min) * v)); return (cur - min) / (double)(max - min); } finally { DestroyPhysicalMonitors(n, p); }
    }
    public static void Read(IntPtr monitor, Action<double?> then) => Sta.Run(() => Ddc(monitor, null) ?? (WmiMonitor() is { } b ? b / 100.0 : (double?)null), then);
    /// <summary>L'écran du portable, où qu'il soit.</summary>
    public static void Internal(double v) { Mine = DateTime.Now; inner = v; if (innerBusy) return; innerBusy = true; Inner(); }
    static double? inner; static bool innerBusy;
    static void Inner() { if (inner is not { } v) { innerBusy = false; return; } inner = null; Sta.Run(() => { Wmi(v); return 0; }, _ => Inner()); }
    static void Wmi(double v) => Log.Try(() => { using var s = new System.Management.ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorBrightnessMethods"); foreach (System.Management.ManagementObject o in s.Get()) o.InvokeMethod("WmiSetBrightness", new object[] { 1u, (byte)Math.Clamp(v * 100, 0, 100) }); }, "Luminosité");
    public static void Set(IntPtr monitor, double v) { Mine = DateTime.Now; wanted = v; target = monitor; if (busy) return; busy = true; Next(); }
    static void Next()
    {
        if (wanted is not { } v) { busy = false; return; } wanted = null; var m = target;
        Sta.Run(() => { if (Ddc(m, v) == null) Wmi(v); return 0; }, _ => Next());
    }
}

/// <summary>Filtre chaud pour le soir, appliqué par la carte graphique. Remis à zéro quand l'application se ferme.</summary>
public static unsafe class Night
{
    public static bool On { get; private set; }
    public static void Set(bool on)
    {
        On = on; double k = on ? Settings.Now.NightStrength : 0; var r = stackalloc ushort[768]; foreach (var m in Native.Monitors())
        {
            var dc = Native.CreateDC(null, m.Name, null, IntPtr.Zero); if (dc == IntPtr.Zero) continue;
            for (int i = 0; i < 256; i++) { r[i] = (ushort)(i * 257); r[256 + i] = (ushort)(i * 257 * (1 - .24 * k)); r[512 + i] = (ushort)(i * 257 * (1 - .49 * k)); }
            Native.SetDeviceGammaRamp(dc, r); Native.DeleteDC(dc);
        }
    }
}

/// <summary>Détection des jeux, compteur d'images et temps passé.</summary>
public static class Games
{
    static readonly HashSet<string> notGames = new(StringComparer.OrdinalIgnoreCase) { "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "arc", "vlc", "mpc-hc64", "mpv", "spotify", "explorer", "powerpnt", "winword", "excel", "acrobat", "code", "devenv", "obs64", "mstsc", "applicationframehost", "video.ui", "microsoft.media.player", "discord", "teams", "ms-teams", "zoom", "netflix", "photos", "snippingtool", "lockapp", "claude", "windowsterminal", "wezterm-gui", "notepad" };
    public static bool IsGame(IntPtr h, string process) => process != "" && !notGames.Contains(process);

    // ---- images par seconde : un petit assistant, lancé avec ton accord, lit les événements d'affichage de Windows
    public static float Fps, Low, FrameMs, Worst; public static bool FpsOn { get; private set; }
    static CancellationTokenSource cts; static volatile int target; static bool starting, asked; static int visits;
    /// <summary>Vrai si ton compte Windows a déjà le droit de lire ces mesures : le compteur démarre alors sans aucune fenêtre d'autorisation.</summary>
    static readonly Lazy<bool> allowed = new(() => { try { using var me = System.Security.Principal.WindowsIdentity.GetCurrent(); return new System.Security.Principal.WindowsPrincipal(me).IsInRole(new System.Security.Principal.SecurityIdentifier("S-1-5-32-559")); } catch { return false; } });
    public static bool Allowed => allowed.Value;
    /// <summary>Un jeu commence : lance le compteur si c'est possible, sinon le propose une fois.</summary>
    public static void GameStarted()
    {
        visits++; if (!Settings.Now.StripFps || FpsOn || starting) return; if (Allowed) { StartFps(); return; } if (asked || !Settings.Now.FpsAsk || App.Testing) return; asked = true;
        App.Say(new Toast { Id = "fps", Glyph = "\uE7FC", Title = T("Afficher les FPS du jeu ?"), Text = T("Windows te demandera ton accord."), Seconds = 12, Buttons = { (T("Activer"), StartFps), (T("Ne plus demander"), () => { Settings.Now.FpsAsk = false; Settings.Touch(false); }) } });
    }
    /// <summary>Le jeu est fini : éteint l'assistant peu après, pour ne rien laisser tourner.</summary>
    public static void GameEnded() { Watch(0); int v = visits; if (Allowed) Log.Run(async () => { await Task.Delay(15000); if (v == visits) StopFps(); }); }
    public static event Action FpsChanged;
    public static void StartFps() => Log.Run(async () =>
    {
        if (FpsOn || starting) return; starting = true; try {
        var name = "LegendPixel-" + Guid.NewGuid().ToString("N"); cts = new(); using var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        try { Process.Start(new ProcessStartInfo(Environment.ProcessPath, $"--fps {name} {Environment.ProcessId}") { UseShellExecute = !Allowed, Verb = Allowed ? "" : "runas", CreateNoWindow = true })?.Dispose(); } catch (System.ComponentModel.Win32Exception) { return; } // refusé dans la fenêtre Windows
        using var to = CancellationTokenSource.CreateLinkedTokenSource(cts.Token); to.CancelAfter(20000); await pipe.WaitForConnectionAsync(to.Token); FpsOn = true; FpsChanged?.Invoke(); using var r = new BinaryReader(pipe); using var w = new BinaryWriter(pipe); var tok = cts.Token;
        try { await Task.Run(() => { while (!tok.IsCancellationRequested) { w.Write(target); w.Flush(); Fps = r.ReadSingle(); Low = r.ReadSingle(); FrameMs = r.ReadSingle(); Worst = Math.Max(Worst, FrameMs); } }); } catch (IOException) { } finally { FpsOn = false; Fps = 0; Application.Current?.Dispatcher.BeginInvoke(() => FpsChanged?.Invoke()); }
        } finally { starting = false; }
    }, "Compteur d'images");
    public static void StopFps() => cts?.Cancel();
    public static void Watch(int pid) => target = pid;

    // ---- temps passé par application, compté aux changements de fenêtre
    public static Dictionary<string, double> Today = new(), TodayGames = new(); static string day, last; static bool lastGame; static DateTime since = DateTime.Now;
    static string FilePath => Path.Combine(Settings.Dir, "usage.json");
    public static void Load() => Log.Try(() => { day = DateTime.Today.ToString("yyyy-MM-dd"); if (File.Exists(FilePath)) { var d = System.Text.Json.JsonSerializer.Deserialize<Usage>(File.ReadAllText(FilePath)); if (d.Day == day) { Today = d.Apps; TodayGames = d.Games; } } }, "Temps d'écran");
    public class Usage { public string Day { get; set; } public Dictionary<string, double> Apps { get; set; } = new(); public Dictionary<string, double> Games { get; set; } = new(); }
    public static void Mark()
    {
        var now = DateTime.Now; var d = now.ToString("yyyy-MM-dd"); if (d != day) { day = d; Today.Clear(); TodayGames.Clear(); since = now.Date > since ? now.Date : since; }
        double s = (now - since).TotalSeconds; if (last != null && s is > 0 and < 7200) { Today[last] = Today.GetValueOrDefault(last) + s; if (lastGame) TodayGames[last] = TodayGames.GetValueOrDefault(last) + s; }
        var h = Native.GetForegroundWindow(); bool shell = h == IntPtr.Zero || Native.IsShell(h) || Native.Pid(h) == Environment.ProcessId; last = shell ? null : Native.ProcessName(h); lastGame = !shell && Native.IsFullscreen(Native.MonitorOf(Native.MonitorFromWindow(h, 2)), out _) && IsGame(h, last); since = now;
    }
    public static void Save() => Log.Try(() => { Mark(); File.WriteAllText(FilePath, System.Text.Json.JsonSerializer.Serialize(new Usage { Day = day, Apps = Today, Games = TodayGames })); }, "Temps d'écran");
}

/// <summary>Le processus assistant (mode --fps) : compte les images du jeu par les événements ETW de Windows. Rien n'est injecté dans le jeu.</summary>
public static class FpsHelper
{
    public static void Run(string pipe, int parent)
    {
        using var p = Process.GetProcessById(parent); if (!string.Equals(p.ProcessName, "LegendPixel", StringComparison.OrdinalIgnoreCase)) return;
        using var c = new NamedPipeClientStream(".", pipe, PipeDirection.InOut); c.Connect(8000); using var r = new BinaryReader(c); using var w = new BinaryWriter(c);
        using var s = new Microsoft.Diagnostics.Tracing.Session.TraceEventSession("LegendPixelFps") { StopOnDispose = true, BufferSizeMB = 4 }; var dxgi = new Guid("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9"); var d3d9 = new Guid("783ACA0A-790E-4D7F-8451-AA850511C6B9"); var kernel = new Guid("802EC45A-1E99-4B83-9920-87C98277BA9D");
        s.EnableProvider(dxgi, Microsoft.Diagnostics.Tracing.TraceEventLevel.Informational, 2); s.EnableProvider(d3d9, Microsoft.Diagnostics.Tracing.TraceEventLevel.Informational, 2); s.EnableProvider(kernel, Microsoft.Diagnostics.Tracing.TraceEventLevel.Informational, 0x8000000);
        int target = 0; var own = new Queue<double>(); var ker = new Queue<double>(); var l = new object();
        s.Source.AllEvents += e => { if (e.ProcessID != target) return; int id = (int)e.ID; bool k = e.ProviderGuid == kernel; if (k ? id != 184 : e.ProviderGuid == dxgi ? id != 42 : id != 1) return; lock (l) { var q = k ? ker : own; q.Enqueue(e.TimeStampRelativeMSec); while (q.Count > 1 && q.Peek() < e.TimeStampRelativeMSec - 2000) q.Dequeue(); } };
        var t = new Thread(() => { try { s.Source.Process(); } catch { } }) { IsBackground = true }; t.Start(); var lastSeen = (n: 0, at: DateTime.UtcNow, v: 0.0);
        try
        {
            while (!p.HasExited)
            {
                int n = r.ReadInt32(); if (n != target) { target = n; lock (l) { own.Clear(); ker.Clear(); } } float fps = 0, low = 0, ms = 0;
                // DirectX d'abord ; sinon les événements du noyau (OpenGL, Vulkan : Minecraft Java...)
                lock (l) { var a = (own.Count > 4 ? own : ker).ToArray(); if (a.Length > 4) { if (a[^1] != lastSeen.v) lastSeen = (0, DateTime.UtcNow, a[^1]); if ((DateTime.UtcNow - lastSeen.at).TotalSeconds < 1.5) { var d = a.Skip(1).Zip(a, (x, y) => x - y).ToArray(); double recent = a.Count(x => x > a[^1] - 1000); fps = (float)Math.Min(recent, 1000 * (a.Length - 1) / Math.Max(1, a[^1] - a[0]) * 1.25); ms = (float)d[^1]; var sorted = d.OrderByDescending(x => x).ToArray(); low = (float)(1000 / Math.Max(.1, sorted[Math.Min(sorted.Length - 1, sorted.Length / 100)])); } } }
                w.Write(fps); w.Write(low); w.Write(ms); w.Flush(); Thread.Sleep(target == 0 ? 1000 : 100);
            }
        }
        catch (Exception) { }
    }
}

/// <summary>La bande fine affichée au-dessus des jeux.</summary>
public class GameStrip
{
    public readonly Border View = new() { Padding = new(2, 0, 2, 0), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; readonly Dictionary<string, TextBlock> t = new(); TextBlock fpsLabel; readonly Spark graph = new(40) { Width = 90, Height = 16, Max = 40 }; DispatcherTimer timer; Action resized; double width; bool on; int tick;
    public GameStrip()
    {
        var s = Settings.Now; var p = new StackPanel { Orientation = Orientation.Horizontal }; void Add(bool show, string key, string label) { if (!show) return; var v = Ui.Text("–", 12, "Fg", true); v.Margin = new(4, 0, 0, 0); var l = Ui.Text(label, 10, "Accent", true); l.Margin = new(p.Children.Count > 0 ? 12 : 0, 1, 0, 0); p.Children.Add(l); p.Children.Add(v); t[key] = v; if (key == "fps") fpsLabel = l; }
        Add(s.StripFps, "fps", "FPS"); if (s.StripGraph && s.StripFps) { graph.Margin = new(8, 0, 0, 0); p.Children.Add(graph); } Add(s.StripCpu, "cpu", "CPU"); Add(s.StripGpu, "gpu", "GPU"); Add(s.StripRam, "ram", "RAM"); Add(s.StripNet, "net", "NET"); View.Child = p;
    }
    public void Start(Action resized)
    {
        if (on) return; on = true; this.resized = resized; Stats.Use(); Games.GameStarted(); timer = new() { Interval = TimeSpan.FromMilliseconds(1000) }; timer.Tick += (_, _) => Step(); timer.Start(); Step();
    }
    public void Stop() { if (!on) return; on = false; timer.Stop(); Stats.Release(); Games.GameEnded(); if (View.Parent is Panel p) p.Children.Remove(View); }
    void Step()
    {
        bool ch = width == 0; void S(string k, string v) { if (t.TryGetValue(k, out var b) && b.Text != v) { b.Text = v; ch = true; } } bool temp = Settings.Now.StripTemp; var fg = Native.GetForegroundWindow(); int pid = Native.Pid(fg); if (pid != Environment.ProcessId && !Native.IsShell(fg)) Games.Watch(pid);
        timer.Interval = TimeSpan.FromMilliseconds(Games.FpsOn ? Settings.Now.StripGraph ? 250 : 500 : 1000); if (fpsLabel != null && (fpsLabel.Visibility == Visibility.Visible) != Games.FpsOn) { ch = true; fpsLabel.Visibility = t["fps"].Visibility = Games.FpsOn ? Visibility.Visible : Visibility.Collapsed; graph.Visibility = fpsLabel.Visibility; }
        bool slow = tick++ % 2 == 0 || !Games.FpsOn; if (slow) { S("fps", Games.FpsOn && Games.Fps > 0 ? $"{Games.Fps:0}" : "–"); S("cpu", $"{Stats.Cpu:0}%" + (temp && Stats.CpuTemp > 0 ? $" {Stats.CpuTemp:0}°" : "")); S("gpu", $"{Stats.Gpu:0}%" + (temp && Stats.GpuTemp > 0 ? $" {Stats.GpuTemp:0}°" : "")); S("ram", $"{Stats.Ram:0}%"); S("net", $"↓{Stats.Net(Stats.Down)} ↑{Stats.Net(Stats.Up)}"); }
        if (Settings.Now.StripGraph && Games.FpsOn) { graph.Add(Math.Max(Games.Worst, Games.FrameMs)); Games.Worst = 0; } if (!ch) return; // rien n'a changé de taille
        Ui.Fit(View); double w = Math.Ceiling(View.DesiredSize.Width / 12) * 12; if (w != width) { width = w; resized?.Invoke(); }
    }
}

/// <summary>Météo, qualité de l'air : Open-Meteo, gratuit et sans compte. Seulement si tu as choisi une ville.</summary>
public static class Weather
{
    public class Day { public DateTime D; public int Code; public double Max, Min; }
    public static double Temp, Feels, Wind, Humidity; public static int Code; public static bool IsDay = true; public static DateTime Sunrise, Sunset; public static List<Day> Days = new(); public static bool Ready; public static int Aqi; public static double Pm25, Pm10;
    static DateTime last, lastAir; public static event Action Changed;
    public static bool HasCity => Settings.Now.City != "";
    public static string Short { get { Refresh(); return Ready ? $"{Math.Round(Temp)}°" : null; } }
    static string N(double d) => d.ToString(System.Globalization.CultureInfo.InvariantCulture);
    public static void Reset() { Ready = false; last = lastAir = default; Aqi = 0; Refresh(); }
    public static void Refresh()
    {
        if (!HasCity || (DateTime.Now - last).TotalMinutes < 20) return; last = DateTime.Now; var s = Settings.Now; Log.Run(async () =>
        {
            var j = await Web.Json($"https://api.open-meteo.com/v1/forecast?latitude={N(s.Lat)}&longitude={N(s.Lon)}&current=temperature_2m,apparent_temperature,relative_humidity_2m,wind_speed_10m,weather_code,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min,sunrise,sunset&timezone=auto&forecast_days=6" + (s.Fahrenheit ? "&temperature_unit=fahrenheit" : "")); var c = j.GetProperty("current"); var d = j.GetProperty("daily");
            Temp = c.GetProperty("temperature_2m").GetDouble(); Feels = c.GetProperty("apparent_temperature").GetDouble(); Humidity = c.GetProperty("relative_humidity_2m").GetDouble(); Wind = c.GetProperty("wind_speed_10m").GetDouble(); Code = c.GetProperty("weather_code").GetInt32(); IsDay = c.GetProperty("is_day").GetInt32() == 1;
            Days = Enumerable.Range(0, d.GetProperty("time").GetArrayLength()).Select(i => new Day { D = DateTime.Parse(d.GetProperty("time")[i].GetString()), Code = d.GetProperty("weather_code")[i].GetInt32(), Max = d.GetProperty("temperature_2m_max")[i].GetDouble(), Min = d.GetProperty("temperature_2m_min")[i].GetDouble() }).ToList(); Sunrise = DateTime.Parse(d.GetProperty("sunrise")[0].GetString()); Sunset = DateTime.Parse(d.GetProperty("sunset")[0].GetString()); Ready = true; Changed?.Invoke();
        }, "Météo");
    }
    public static void RefreshAir()
    {
        if (!HasCity || (DateTime.Now - lastAir).TotalMinutes < 40) return; lastAir = DateTime.Now; Log.Run(async () => { var c = (await Web.Json($"https://air-quality-api.open-meteo.com/v1/air-quality?latitude={N(Settings.Now.Lat)}&longitude={N(Settings.Now.Lon)}&current=european_aqi,pm2_5,pm10")).GetProperty("current"); Aqi = (int)c.GetProperty("european_aqi").GetDouble(); Pm25 = c.GetProperty("pm2_5").GetDouble(); Pm10 = c.GetProperty("pm10").GetDouble(); Changed?.Invoke(); }, "Air");
    }
    public static async Task<bool> SetCity(string name)
    {
        var s = Settings.Now; if (string.IsNullOrWhiteSpace(name)) { s.City = ""; Ready = false; Settings.Touch(); return true; }
        var j = await Web.Json("https://geocoding-api.open-meteo.com/v1/search?count=1&language=" + s.Lang + "&name=" + Uri.EscapeDataString(name.Trim())); if (!j.TryGetProperty("results", out var r) || r.GetArrayLength() == 0) return false;
        s.City = r[0].GetProperty("name").GetString(); s.Lat = r[0].GetProperty("latitude").GetDouble(); s.Lon = r[0].GetProperty("longitude").GetDouble(); Reset(); Settings.Touch(); return true;
    }
    public static string Emoji(int c, bool day = true) => c switch { 0 => day ? "☀️" : "🌙", 1 or 2 => day ? "🌤️" : "☁️", 3 => "☁️", 45 or 48 => "🌫️", >= 51 and <= 57 => "🌦️", >= 61 and <= 67 or >= 80 and <= 82 => "🌧️", >= 71 and <= 77 or 85 or 86 => "❄️", >= 95 => "⛈️", _ => "☁️" };
    public static string Words(int c) => T(c switch { 0 => "Ciel clair", 1 or 2 => "Peu nuageux", 3 => "Couvert", 45 or 48 => "Brouillard", >= 51 and <= 57 => "Bruine", >= 61 and <= 67 => "Pluie", 71 or 73 or 75 or 77 or 85 or 86 => "Neige", >= 80 and <= 82 => "Averses", >= 95 => "Orage", _ => "Nuageux" });
}
