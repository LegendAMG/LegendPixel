using System.Runtime.InteropServices;
using Microsoft.Win32;
namespace LegendPixel;

/// <summary>Les jauges LegendPixel à la place de celles de Windows : luminosité et mode du PC. Tout arrive par des notifications, rien ne tourne en boucle.</summary>
public static class Osd
{
    [StructLayout(LayoutKind.Sequential)] struct SETTING { public Guid id; public int size, value; }
    [DllImport("user32")] static extern IntPtr RegisterPowerSettingNotification(IntPtr h, ref Guid g, int flags);
    [DllImport("user32")] static extern IntPtr GetShellWindow();
    [DllImport("user32")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint f);
    static Guid bright = new("aded5e82-b909-4619-9949-f5d71dac0bcb"), scheme = new("31f9f286-5084-42fe-b720-2b0264993763"); static int last = -1; static IntPtr gauge; static DispatcherTimer seek;
    public static void Start(IntPtr window) { RegisterPowerSettingNotification(window, ref bright, 0); RegisterPowerSettingNotification(window, ref scheme, 0); Asus.Start(); Sync(); }
    /// <summary>Message d'alimentation de Windows : la luminosité ou le mode d'alimentation vient de changer.</summary>
    public static void Power(IntPtr l)
    {
        var id = Marshal.PtrToStructure<Guid>(l);
        if (id == bright) { int v = Marshal.ReadInt32(l, 20), old = last; last = v; if (old >= 0 && Settings.Now.OwnOsd) Seek(); if (old >= 0 && old != v && Settings.Now.OwnOsd && (DateTime.Now - Brightness.Mine).TotalSeconds > 1.5 && !Asus.Switching()) ShowBright(v / 100.0); }
        else if (id == scheme) Asus.Scheme(Marshal.PtrToStructure<Guid>(l + 20));
    }
    public static void ShowBright(double v) => App.Say(new Toast { Id = "bri", Glyph = "\uE706", Level = v, Seconds = 1.6, Set = x => Brightness.Internal(x) });
    /// <summary>
    /// Rend transparente la petite jauge de Windows. L'explorateur garde la même fenêtre d'une fois sur l'autre : une seule retouche suffit, sans surveillance ni clignotement.
    /// Elle n'existe pas avant son premier affichage, d'où la recherche courte quand la luminosité bouge.
    /// </summary>
    public static void Sync()
    {
        if (!Settings.Now.OwnOsd || App.Testing) { Stop(); return; } if (gauge != IntPtr.Zero && IsWindow(gauge)) return; gauge = Gauge(); if (gauge == IntPtr.Zero) return; Native.ExStyle(gauge, 0x80020); SetLayeredWindowAttributes(gauge, 0, 0, 2);
    }
    static void Seek()
    {
        if (gauge != IntPtr.Zero && IsWindow(gauge)) return; gauge = IntPtr.Zero; int n = 0; seek?.Stop(); var t = seek = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(20) }; t.Tick += (_, _) => { Sync(); if (gauge != IntPtr.Zero || ++n > 40) t.Stop(); }; t.Start();
    }
    public static void Stop() { seek?.Stop(); if (gauge != IntPtr.Zero) Restore(); gauge = IntPtr.Zero; }
    /// <summary>Remet la jauge de Windows comme avant. Aussi appelé par le gardien si l'application plante.</summary>
    public static void Restore() { var h = Gauge(); if (h == IntPtr.Zero || (Native.GetWindowLongPtr(h, -20).ToInt64() & 0x80000) == 0) return; SetLayeredWindowAttributes(h, 0, 255, 2); Native.ExStyle(h, 0, 0x80020); }
    static IntPtr Gauge() { Native.GetWindowThreadProcessId(GetShellWindow(), out var shell); for (var h = IntPtr.Zero; (h = Native.FindWindowEx(IntPtr.Zero, h, "XamlExplorerHostIslandWindow", null)) != IntPtr.Zero;) if (Native.Pid(h) == shell && IsFlyout(h)) return h; return IntPtr.Zero; }
    /// <summary>La jauge de Windows : une petite fenêtre sans titre, centrée au bas de l'écran. Les autres panneaux (ancrage, vue des tâches) sont bien plus grands ou ont un titre.</summary>
    static bool IsFlyout(IntPtr h)
    {
        if (Native.ClassName(h) != "XamlExplorerHostIslandWindow" || Native.Title(h) != "" || !Native.GetWindowRect(h, out var r) || Native.MonitorOf(Native.MonitorFromWindow(h, 2)) is not { } m) return false;
        double d = m.Dpi, cx = (r.Left + r.Right) / 2.0; return r.Width < 420 * d && r.Height < 110 * d && r.Bottom > m.Bounds.Bottom - 190 * d && cx > m.Bounds.Left + m.Bounds.Width * .38 && cx < m.Bounds.Left + m.Bounds.Width * .62;
    }
}

/// <summary>Les portables ASUS (TUF, ROG) : le mode choisi avec Fn+F5 et le clavier lumineux. Ne fait rien sur les autres PC.</summary>
public static class Asus
{
    // ---- mode Silent / Performance / Turbo : Armoury Crate note le sien dans le registre, on écoute ce changement
    const string Key = @"SOFTWARE\ASUS\Armoury Crate Service\ThrottlePlugin\External";
    [DllImport("advapi32")] static extern int RegNotifyChangeKeyValue(SafeHandle k, bool tree, int filter, SafeHandle ev, bool async);
    static RegistryKey key; static readonly AutoResetEvent moved = new(false); static int mode = -1, scheme = -1;
    public static readonly (string name, string icon, string color)[] Modes = { ("Windows", "\uE770", "#FF4CC2FF"), ("Silent", "\uE708", "#FF5AD1A0"), ("Performance", "\uE945", "#FFFFB02E"), ("Turbo", "\uECAD", "#FFFF4D4D"), ("Manuel", "\uE713", "#FFB58CFF") };
    static readonly Dictionary<Guid, int> schemes = new() { [new("64a64f24-65b9-4b56-befd-5ec1eaced9b3")] = 1, [new("27fa6203-3987-4dcc-918d-748559d549ec")] = 2, [new("6fecc5ae-f350-48a5-b669-b472cb895ccf")] = 3 };
    public static int Mode => mode;
    public static event Action Changed;
    static int Read(string name) { try { return key?.GetValue(name) is int v ? v : 0; } catch { return 0; } }
    static int Index(int bit) { for (int i = 0; i < Modes.Length; i++) if (bit == 1 << i) return i; return -1; }
    public static void Start()
    {
        Log.Try(() => key = Registry.LocalMachine.OpenSubKey(Key), "Mode ASUS"); if (key == null) return; mode = Index(Read("SelectedMode")); Arm();
        ThreadPool.RegisterWaitForSingleObject(moved, (_, _) => { Arm(); Application.Current?.Dispatcher.BeginInvoke(() => Set(Index(Read("SelectedMode")))); }, null, -1, false);
    }
    static void Arm() { try { RegNotifyChangeKeyValue(key.Handle, false, 4 | 0x10000000, moved.SafeWaitHandle, true); } catch { } }
    /// <summary>Filet de sécurité : Armoury Crate change aussi le mode de gestion d'alimentation, au cas où sa note tarde.</summary>
    public static void Scheme(Guid g) { if (!schemes.TryGetValue(g, out int i)) return; bool first = scheme < 0; scheme = i; if (!first) at = DateTime.Now; if (!first && key != null) Log.Run(async () => { await Task.Delay(400); if (scheme == i) Set(i); }); }
    /// <summary>
    /// Vrai pendant un changement de mode. Chaque mode a sa propre luminosité dans Windows : elle bouge en même temps, et sa jauge recouvrait le mode.
    /// On compare aussi le mode d'alimentation, car la luminosité peut être annoncée avant lui.
    /// </summary>
    public static bool Switching() { if (key == null) return false; if ((DateTime.Now - at).TotalSeconds < 2.5) return true; if (Active() is { } g && schemes.TryGetValue(g, out int i) && i != mode && i != scheme) { at = DateTime.Now; return true; } return false; }
    static DateTime at; [DllImport("powrprof")] static extern int PowerGetActiveScheme(IntPtr root, out IntPtr g);
    static Guid? Active() { if (PowerGetActiveScheme(IntPtr.Zero, out var p) != 0) return null; var g = Marshal.PtrToStructure<Guid>(p); Marshal.FreeHGlobal(p); return g; }
    static void Set(int i) { if (i < 0 || i == mode) return; mode = i; at = DateTime.Now; Log.Write("mode du PC : " + Modes[i].name); Changed?.Invoke(); if (Settings.Now.OwnOsd) ShowMode(); }
    /// <summary>Pour les essais : rejoue un changement de mode, sans toucher au PC.</summary>
    public static void Play(int i) { if (App.Testing) { mode = -1; Set(i); } }
    public static void ShowMode() => App.Say(new Toast { Id = "mode", Seconds = 2.2, View = ModeView });
    static FrameworkElement ModeView()
    {
        int on = Math.Max(0, mode), all = Read("EnabledModes"); if (all == 0) all = 15; var p = new StackPanel { Orientation = Orientation.Horizontal };
        for (int i = 0; i < Modes.Length; i++)
        {
            if ((all & 1 << i) == 0 && i != on) continue; var (n, ic, c) = Modes[i]; bool me = i == on; var br = new SolidColorBrush(Theme.C(c)); var g = Ui.Icon(ic, me ? 18 : 14, "Fg2"); if (me) g.Foreground = br;
            var t = Ui.Text(T(n), me ? 14 : 11.5, me ? "Fg" : "Fg2", me); var b = new Border { CornerRadius = new(13), Padding = new(me ? 14 : 9, 7, me ? 16 : 9, 7), Margin = new(p.Children.Count > 0 ? 4 : 0, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Child = me ? Ui.Stack(Orientation.Horizontal, 9, g, t) : g, Opacity = me ? 1 : .6, ToolTip = T(n) };
            if (me) b.Background = new SolidColorBrush(Color.FromArgb(46, br.Color.R, br.Color.G, br.Color.B)); p.Children.Add(b);
        }
        return p;
    }

    // ---- clavier lumineux : le même pilote ASUS que la touche Fn
    [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)] static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string n, uint a, uint s, IntPtr p, uint c, uint f, IntPtr t);
    [DllImport("kernel32", SetLastError = true)] static extern bool DeviceIoControl(SafeHandle h, uint c, byte[] i, int il, byte[] o, int ol, out int r, IntPtr v);
    const uint KbLight = 0x00050021, KbColor = 0x00100056;
    static uint? Call(uint method, byte[] args)
    {
        using var h = CreateFile(@"\\.\ATKACPI", 0xC0000000, 3, IntPtr.Zero, 3, 0x80, IntPtr.Zero); if (h.IsInvalid) return null; var b = new byte[8 + args.Length]; BitConverter.GetBytes(method).CopyTo(b, 0); BitConverter.GetBytes(args.Length).CopyTo(b, 4); args.CopyTo(b, 8);
        var o = new byte[16]; return DeviceIoControl(h, 0x0022240C, b, b.Length, o, o.Length, out _, IntPtr.Zero) ? BitConverter.ToUInt32(o, 0) : null;
    }
    /// <summary>Lit un réglage. Le bit 16 dit si ce PC le connaît.</summary>
    static uint? Get(uint id) { var a = new byte[8]; BitConverter.GetBytes(id).CopyTo(a, 0); return Call(0x53545344, a) is { } v && v != 0xFFFFFFFE && (v & 0x10000) != 0 ? v : null; }
    static bool Put(uint id, params byte[] data) { var a = new byte[4 + Math.Max(4, data.Length)]; BitConverter.GetBytes(id).CopyTo(a, 0); data.CopyTo(a, 4); return Call(0x53564544, a) == 1; }
    /// <summary>Niveau du clavier de 0 à 3, ou null si ce PC n'a pas de clavier ASUS réglable.</summary>
    public static int? Light() => Get(KbLight) is { } v ? (int)Math.Min(3, v & 0x7F) : null;
    public static bool HasColor() => Get(KbColor) != null;
    public static bool Light(int level) => Put(KbLight, (byte)(0x80 | Math.Clamp(level, 0, 3)));
    static readonly byte[] speeds = { 0xE1, 0xEB, 0xF5 };
    /// <summary>mode : 0 fixe, 1 respiration, 2 couleurs qui défilent, 10 flash. keep : garde la couleur après un redémarrage.</summary>
    public static bool Paint(int mode, Color c, int speed, bool keep) => Put(KbColor, (byte)(keep ? 0xB4 : 0xB3), (byte)mode, c.R, c.G, c.B, speeds[Math.Clamp(speed, 0, 2)]);
}

/// <summary>
/// Le clavier vu par l'« Éclairage dynamique » de Windows. Quand cette option est active, c'est Windows qui choisit la couleur des claviers compatibles :
/// on lui donne donc la même, sinon il repeindrait par-dessus.
/// </summary>
public static class WinLight
{
    const string Root = @"Software\Microsoft\Lighting";
    static RegistryKey Board(bool write)
    {
        using var all = Registry.CurrentUser.OpenSubKey(Root + @"\Devices"); if (all == null) return null;
        foreach (var n in all.GetSubKeyNames()) if (n.StartsWith("HID#ITE", StringComparison.OrdinalIgnoreCase) || n.Contains("VID_0B05", StringComparison.OrdinalIgnoreCase)) return Registry.CurrentUser.OpenSubKey(Root + @"\Devices\" + n, write);
        return null;
    }
    public static bool Drives { get { try { using var r = Registry.CurrentUser.OpenSubKey(Root); using var b = Board(false); return r?.GetValue("AmbientLightingEnabled") is 1 && b?.GetValue("AmbientLightingEnabled") is 1; } catch { return false; } } }
    public static void Paint(int mode, Color c, int speed) => Log.Try(() =>
    {
        using var b = Board(true); if (b == null) return; b.SetValue("UseSystemAccentColor", 0, RegistryValueKind.DWord); b.SetValue("EffectType", mode switch { 1 => 1, 2 => 2, _ => 0 }, RegistryValueKind.DWord); b.SetValue("Speed", 3 + speed * 3, RegistryValueKind.DWord); b.SetValue("Color", unchecked((int)(0xFF000000u | (uint)c.B << 16 | (uint)c.G << 8 | c.R)), RegistryValueKind.DWord);
    }, "Éclairage Windows");
}
