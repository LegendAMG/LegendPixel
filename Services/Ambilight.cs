using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
namespace LegendPixel;

public class AmbiLight
{
    public string Id, Name, Link, Explain, Color, Zone; public bool Synced, Included; public bool? On; public double? Brightness, Limit; public int? Kelvin; public DateTime? ReadAt;
    /// <summary>La lampe ne répond pas en ce moment (occupée ailleurs, éteinte, Bluetooth coupé...).</summary>
    public bool Trouble => Link is "notFound" or "radioStuck" or "bluetoothOff" or "notPaired";
    public bool Busy => Link is "searching" or "connecting" or "reconnecting";
}
public record AmbiLater(string Id, DateTime At, string Label);

/// <summary>
/// Le lien avec Legend Ambilight. LegendPixel ne touche jamais au Bluetooth des lampes : il passe par l'API locale d'Ambilight,
/// qui pousse chaque changement (aucune interrogation en boucle). Le fichier api.json dit où elle est ; Windows prévient quand il change.
/// </summary>
public static class Ambi
{
    static readonly HttpClient http = new(new SocketsHttpHandler { UseProxy = false, PooledConnectionIdleTimeout = TimeSpan.FromSeconds(30) }) { Timeout = Timeout.InfiniteTimeSpan };
    static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LegendAmbilight"); static string InfoFile => Environment.GetEnvironmentVariable("LEGEND_AMBI_INFO") ?? Path.Combine(Folder, "api.json");
    static string url, key, exe; static FileSystemWatcher fw; static CancellationTokenSource life; static Timer again; static int tries; static bool stopped;

    public static bool Online { get; private set; } public static bool Syncing { get; private set; } public static bool Starting { get; private set; }
    public static string Profile { get; private set; } = ""; public static string ChosenProfile { get; private set; } = ""; public static bool AutoProfile { get; private set; } public static string Version { get; private set; }
    public static List<(string id, string name)> Profiles { get; private set; } = new(); public static List<AmbiLight> Lights { get; private set; } = new(); public static List<(string id, string name)> Routines { get; private set; } = new(); public static List<AmbiLater> Later { get; private set; } = new();
    public static (string name, string state)? Routine { get; private set; }
    /// <summary>Toujours levé sur le fil de l'interface.</summary>
    public static event Action Changed;
    public static AmbiLight Light(string id) => Lights.FirstOrDefault(l => l.Id == id);
    public static string ProfileName(string id) => Profiles.FirstOrDefault(p => p.id == id).name ?? id;

    public static void Start()
    {
        stopped = false; again = new Timer(_ => Connect());
        Log.Try(() => { if (!Directory.Exists(Path.GetDirectoryName(InfoFile))) return; fw = new FileSystemWatcher(Path.GetDirectoryName(InfoFile), Path.GetFileName(InfoFile)) { EnableRaisingEvents = true }; FileSystemEventHandler h = (_, _) => { tries = 0; again.Change(250, -1); }; fw.Created += h; fw.Changed += h; }, "Ambilight");
        again.Change(0, -1);
    }
    public static void Stop() { stopped = true; fw?.Dispose(); fw = null; again?.Dispose(); life?.Cancel(); }

    static bool ReadInfo()
    {
        try
        {
            if (!File.Exists(InfoFile)) return false; using var s = new FileStream(InfoFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); using var d = JsonDocument.Parse(s); var e = d.RootElement;
            url = e.GetProperty("url").GetString(); key = Settings.Unprotect(e.GetProperty("key").GetString()); exe = e.TryGetProperty("exe", out var x) ? x.GetString() : null; return key != "" && new Uri(url).IsLoopback;
        }
        catch (Exception) { return false; }
    }

    /// <summary>Écoute les événements tant qu'Ambilight tourne. Sans lui : trois essais espacés, puis silence jusqu'au prochain signal.</summary>
    static void Connect()
    {
        if (stopped) return; life?.Cancel(); var cts = life = new CancellationTokenSource(); if (!ReadInfo()) { Off(); return; }
        Log.Run(async () =>
        {
            try
            {
                using var q = Req(HttpMethod.Get, "/events"); using var r = await http.SendAsync(q, HttpCompletionOption.ResponseHeadersRead, cts.Token).ConfigureAwait(false); r.EnsureSuccessStatusCode(); using var rd = new StreamReader(await r.Content.ReadAsStreamAsync(cts.Token).ConfigureAwait(false)); tries = 0;
                while (await rd.ReadLineAsync(cts.Token).AsTask().WaitAsync(TimeSpan.FromSeconds(60), cts.Token).ConfigureAwait(false) is { } l) if (l.StartsWith("data: ")) Take(l[6..]);
            }
            catch (Exception) when (cts.IsCancellationRequested) { return; }
            catch (Exception e) when (e is HttpRequestException or IOException or TimeoutException) { }
            if (cts.IsCancellationRequested || stopped) return; Off(); if (++tries <= 3) again.Change(tries * 1500, -1);
        }, "Ambilight");
    }
    static HttpRequestMessage Req(HttpMethod m, string path, object body = null)
    {
        var q = new HttpRequestMessage(m, url + path); q.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key); if (body != null) q.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"); return q;
    }
    static void Ui2(Action a) => Application.Current?.Dispatcher.BeginInvoke(() => Log.Try(a, "Ambilight"));
    static void Off() => Ui2(() => { if (!Online) return; Online = Syncing = false; Lights = new(); Changed?.Invoke(); });
    static void Take(string json)
    {
        using var d = JsonDocument.Parse(json); var e = d.RootElement; var sy = e.GetProperty("sync"); bool on = sy.GetProperty("active").GetBoolean(), auto = sy.GetProperty("auto").GetBoolean(); string eff = S(sy, "effective"), cho = S(sy, "profile"), ver = S(e, "version");
        var pr = sy.GetProperty("profileNames").EnumerateObject().Select(p => (p.Name, p.Value.GetString())).ToList(); var ro = e.GetProperty("routines").EnumerateArray().Select(x => (S(x, "id"), S(x, "name"))).ToList(); var la = e.GetProperty("later").EnumerateArray().Select(x => new AmbiLater(S(x, "id"), x.GetProperty("at").GetDateTime(), S(x, "label"))).ToList();
        (string, string)? run = e.TryGetProperty("routine", out var rr) && rr.ValueKind == JsonValueKind.Object ? (S(rr, "name"), S(rr, "state")) : null; var li = e.GetProperty("lights").EnumerateArray().Select(Read).ToList();
        Ui2(() => { Online = true; Starting = false; Syncing = on; AutoProfile = auto; Profile = eff; ChosenProfile = cho; Version = ver; Profiles = pr; Routines = ro; Later = la; Routine = run; Lights = li; Changed?.Invoke(); });
    }
    static string S(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    static double? N(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
    static AmbiLight Read(JsonElement e)
    {
        var l = new AmbiLight { Id = S(e, "id"), Name = S(e, "name"), Link = S(e, "connection"), Explain = S(e, "explain"), Zone = S(e, "zone"), Synced = e.GetProperty("synced").GetBoolean(), Included = e.GetProperty("included").GetBoolean(), Limit = N(e, "limit") };
        if (e.TryGetProperty("state", out var s) && s.ValueKind == JsonValueKind.Object) { l.On = s.TryGetProperty("on", out var o) && o.ValueKind is JsonValueKind.True or JsonValueKind.False ? o.GetBoolean() : null; l.Brightness = N(s, "brightness"); l.Color = S(s, "color"); l.Kelvin = (int?)N(s, "kelvin"); if (s.TryGetProperty("readAt", out var t) && t.TryGetDateTime(out var at)) l.ReadAt = at; }
        return l;
    }

    // ------------------------------------------------------------------ ordres
    /// <summary>Envoie une demande. Renvoie null si tout va bien, sinon l'explication en français.</summary>
    public static async Task<string> Send(HttpMethod m, string path, object body = null)
    {
        if (!Online || url == null) return T("Legend Ambilight n'est pas ouvert.");
        try
        {
            using var c = new CancellationTokenSource(TimeSpan.FromSeconds(60)); using var q = Req(m, path, body); using var r = await http.SendAsync(q, c.Token); if (r.IsSuccessStatusCode) return null;
            using var d = JsonDocument.Parse(await r.Content.ReadAsStringAsync(c.Token)); return Error(d.RootElement) ?? T("La lampe n'a pas répondu.");
        }
        catch (OperationCanceledException) { return T("Legend Ambilight ne répond pas."); }
        catch (Exception e) when (e is HttpRequestException or JsonException) { return T("Legend Ambilight ne répond pas."); }
    }
    static string Error(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object) return null; if (S(e, "error") is { } s) return s;
        foreach (var p in e.EnumerateObject()) if (p.Value.ValueKind == JsonValueKind.Object && Error(p.Value) is { } x) return x; return null;
    }
    public static Task<string> Sync(bool on) => Send(HttpMethod.Post, "/sync", new { active = on });
    public static Task<string> Set(object o) => Send(HttpMethod.Post, "/sync", o);
    public static Task<string> Run(string id) => Send(HttpMethod.Post, "/routines/" + Uri.EscapeDataString(id) + "/run");
    public static Task<string> Cancel(string id) => Send(HttpMethod.Delete, "/later/" + id);
    public static Task<string> After(double minutes, string action, string target = null) => Send(HttpMethod.Post, "/later", new { minutes, action, target });
    /// <summary>Relit l'état réel des lampes : ouvre brièvement le Bluetooth, donc pas plus d'une fois par minute.</summary>
    static DateTime lastRead; public static void Refresh() { if (!Online || Syncing || (DateTime.Now - lastRead).TotalSeconds < 60) return; lastRead = DateTime.Now; Log.Run(() => Send(HttpMethod.Get, "/lights?refresh=1"), "Ambilight"); }

    class Lane { public object Next; public bool Busy; } static readonly Dictionary<string, Lane> lanes = new();
    /// <summary>Un ordre à la fois par lampe : pendant un glissement, seule la dernière valeur part. Les lampes ne sont jamais saturées.</summary>
    public static void Light(string id, object cmd, Action<string> done)
    {
        if (!lanes.TryGetValue(id, out var l)) lanes[id] = l = new(); l.Next = cmd; if (l.Busy) return; l.Busy = true;
        Log.Run(async () => { string err = null; try { while (l.Next is { } c) { l.Next = null; err = await Send(HttpMethod.Post, "/lights/" + id, c); } } finally { l.Busy = false; } done?.Invoke(err); }, "Ambilight");
    }

    static string Installed { get { if (exe != null && File.Exists(exe)) return exe; var p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "LegendAmbilight", "LegendAmbilight.exe"); return File.Exists(p) ? p : null; } }
    public static bool CanLaunch { get { if (exe == null) ReadInfo(); return Installed != null; } }
    /// <summary>Ouvre Ambilight. Il refuse lui-même une deuxième instance ; s'il tourne déjà, l'appel ne fait que le réveiller.</summary>
    public static void Launch(bool window)
    {
        var p = Installed; if (p == null) return; if (!Online && !window) { Starting = true; Changed?.Invoke(); Log.Run(async () => { await Task.Delay(15000); if (Starting) { Starting = false; Changed?.Invoke(); } }); }
        Log.Try(() => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(p) { UseShellExecute = true, Arguments = window ? "--api" : "--minimized --api", WorkingDirectory = Path.GetDirectoryName(p) })?.Dispose(), "Ambilight");
        // dossier créé à la première ouverture d'Ambilight : on commence alors à l'écouter
        if (fw == null) Log.Run(async () => { await Task.Delay(4000); if (fw == null && !stopped) { again?.Dispose(); Start(); } }, "Ambilight");
    }
    /// <summary>Ouvre Ambilight si besoin et attend qu'il réponde.</summary>
    public static async Task<bool> Ensure() { if (Online) return true; if (!CanLaunch) return false; Launch(false); for (int i = 0; i < 60 && !Online; i++) await Task.Delay(200); return Online; }
}
