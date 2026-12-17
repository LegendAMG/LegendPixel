using System.Diagnostics;
using System.Text;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Windows.Devices.Radios;
namespace LegendPixel;

/// <summary>Wi-Fi, Bluetooth et mode avion, par l'API officielle des radios de Windows.</summary>
public static class Air
{
    static List<Radio> all = new(); static List<RadioKind> before; static bool hooked; public static bool Seen; public static event Action Changed;
    static void Tell() => Application.Current?.Dispatcher.BeginInvoke(() => Changed?.Invoke());
    public static void Load() => Log.Run(async () => { if (await Radio.RequestAccessAsync() == RadioAccessStatus.Allowed) { var l = (await Radio.GetRadiosAsync()).ToList(); if (!hooked || l.Count != all.Count) { all = l; hooked = true; foreach (var r in all) r.StateChanged += (_, _) => Tell(); } } Seen = true; Tell(); }, "Radios");
    static Radio Get(RadioKind k) => all.FirstOrDefault(r => r.Kind == k);
    public static bool Has(RadioKind k) => Get(k) != null;
    public static bool On(RadioKind k) => Get(k)?.State == RadioState.On;
    public static void Set(RadioKind k, bool on) => Log.Run(async () => { if (Get(k) is { } r) await r.SetStateAsync(on ? RadioState.On : RadioState.Off); Tell(); }, "Radio");
    /// <summary>Mode avion : toutes les radios coupées. En sortant, seules celles qui marchaient avant se rallument.</summary>
    public static bool Plane => all.Count > 0 && all.All(r => r.State != RadioState.On);
    public static void TogglePlane() => Log.Run(async () =>
    {
        if (!Plane) { before = all.Where(r => r.State == RadioState.On).Select(r => r.Kind).ToList(); foreach (var r in all) await r.SetStateAsync(RadioState.Off); }
        else { foreach (var r in all) if (before == null || before.Count == 0 || before.Contains(r.Kind)) await r.SetStateAsync(RadioState.On); before = null; } Tell();
    }, "Mode avion");
}

/// <summary>Réseaux Wi-Fi à portée, par l'API officielle (wlanapi). Les mots de passe restent l'affaire de Windows.</summary>
public static class Wlan
{
    public record Net(string Name, string Profile, int Signal, bool Locked, bool Connected);
    [DllImport("wlanapi")] static extern int WlanOpenHandle(uint v, IntPtr r, out uint n, out IntPtr h); [DllImport("wlanapi")] static extern int WlanCloseHandle(IntPtr h, IntPtr r); [DllImport("wlanapi")] static extern void WlanFreeMemory(IntPtr p);
    [DllImport("wlanapi")] static extern int WlanEnumInterfaces(IntPtr h, IntPtr r, out IntPtr l); [DllImport("wlanapi")] static extern int WlanScan(IntPtr h, ref Guid i, IntPtr s, IntPtr d, IntPtr r); [DllImport("wlanapi")] static extern int WlanGetAvailableNetworkList(IntPtr h, ref Guid i, uint f, IntPtr r, out IntPtr l);
    [DllImport("wlanapi")] static extern int WlanConnect(IntPtr h, ref Guid i, ref CP p, IntPtr r); [DllImport("wlanapi")] static extern int WlanDisconnect(IntPtr h, ref Guid i, IntPtr r);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct CP { public int mode; [MarshalAs(UnmanagedType.LPWStr)] public string profile; public IntPtr ssid, bssids; public int type; public uint flags; }
    static T With<T>(Func<IntPtr, Guid, T> f, T no)
    {
        if (WlanOpenHandle(2, IntPtr.Zero, out _, out var h) != 0) return no; try { if (WlanEnumInterfaces(h, IntPtr.Zero, out var l) != 0) return no; try { return Marshal.ReadInt32(l) == 0 ? no : f(h, Marshal.PtrToStructure<Guid>(l + 8)); } finally { WlanFreeMemory(l); } } finally { WlanCloseHandle(h, IntPtr.Zero); }
    }
    public static void Scan() => With((h, g) => WlanScan(h, ref g, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero), 0);
    /// <summary>null si Windows refuse la liste (localisation désactivée) ou s'il n'y a pas de Wi-Fi.</summary>
    public static List<Net> List() => With<List<Net>>((h, g) =>
    {
        if (WlanGetAvailableNetworkList(h, ref g, 0, IntPtr.Zero, out var l) != 0) return null; try
        {
            var r = new List<Net>(); int n = Marshal.ReadInt32(l); for (int i = 0; i < n; i++)
            {
                var p = l + 8 + i * 628; int len = Math.Clamp(Marshal.ReadInt32(p + 512), 0, 32); var b = new byte[len]; Marshal.Copy(p + 516, b, 0, len); var name = Encoding.UTF8.GetString(b); if (name == "") continue; int f = Marshal.ReadInt32(p + 620); r.Add(new(name, (f & 2) != 0 ? Marshal.PtrToStringUni(p) : "", Marshal.ReadInt32(p + 604), Marshal.ReadInt32(p + 608) != 0, (f & 1) != 0));
            }
            return r.GroupBy(x => x.Name).Select(x => x.OrderByDescending(y => y.Connected).ThenByDescending(y => y.Profile != "").First()).OrderByDescending(x => x.Connected).ThenByDescending(x => x.Signal).ToList();
        }
        finally { WlanFreeMemory(l); }
    }, null);
    public static bool Connect(string profile) => With((h, g) => { var c = new CP { profile = profile, type = 1 }; return WlanConnect(h, ref g, ref c, IntPtr.Zero); }, -1) == 0;
    public static void Disconnect() => With((h, g) => WlanDisconnect(h, ref g, IntPtr.Zero), 0);
}

/// <summary>Les VPN enregistrés dans Windows. La connexion se fait avec les identifiants que Windows a déjà gardés.</summary>
public static class Vpn
{
    public static List<string> Names()
    {
        var r = new List<string>(); foreach (var d in new[] { Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.CommonApplicationData }) try { var f = Path.Combine(Environment.GetFolderPath(d), @"Microsoft\Network\Connections\Pbk\rasphone.pbk"); if (File.Exists(f)) r.AddRange(File.ReadLines(f).Where(l => l.Length > 2 && l[0] == '[' && l[^1] == ']').Select(l => l[1..^1])); } catch { } return r.Distinct().ToList();
    }
    static readonly string[] marks = { "wireguard", "wintun", "openvpn", "tap-", "tailscale", "nordlynx", "proton", "vpn", "cloudflare" };
    /// <summary>Le nom du VPN connecté, y compris ceux des applis (NordVPN, WireGuard...), ou null.</summary>
    public static string Active()
    {
        try { foreach (var n in NetworkInterface.GetAllNetworkInterfaces()) if (n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback && (n.NetworkInterfaceType == NetworkInterfaceType.Ppp || marks.Any(m => n.Description.Contains(m, StringComparison.OrdinalIgnoreCase)))) return n.Name; } catch { } return null;
    }
    public static async Task<bool> Set(string name, bool on)
    {
        var s = new ProcessStartInfo("rasdial.exe") { CreateNoWindow = true, UseShellExecute = false }; s.ArgumentList.Add(name); if (!on) s.ArgumentList.Add("/disconnect"); using var p = Process.Start(s); await p.WaitForExitAsync(); return p.ExitCode == 0;
    }
}
