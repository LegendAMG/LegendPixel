using System.IO.Pipes;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
namespace LegendPixel;

/// <summary>
/// Parle à l'appli Discord du PC par sa connexion locale officielle : qui est dans l'appel, qui parle, micro, casque, caméra, stream.
/// Il faut la relier une fois avec une « application » Discord créée par l'utilisateur (onglet Appels). Les clés sont chiffrées sur ce PC.
/// Rien ne tourne en boucle : Discord prévient quand quelque chose change.
/// </summary>
public static class Discord
{
    public class Person { public string Id, Name, Avatar; public bool Mute, Deaf, Speaking, Hushed; public int Volume = 100; }
    public static readonly List<Person> People = new();
    public static string Channel, ChannelId, Guild, Me, Error;
    public static bool On, Busy, Mute, Deaf, Video, Stream;
    public static bool Linked => Settings.Now.DiscordRefresh != "";
    public static bool InCall => On && ChannelId != null;
    /// <summary>Quelque chose a changé (toujours sur le fil de l'interface).</summary>
    public static event Action Changed;
    public static event Action<string, bool> Spoke;
    public const string Redirect = "http://localhost";

    // remplacés par le faux Discord des essais
    internal static string PipeName = "discord-ipc-";
    internal static Func<Dictionary<string, string>, Task<JsonNode>> FakeToken;

    static NamedPipeClientStream pipe;
    static readonly SemaphoreSlim writing = new(1, 1), opening = new(1, 1);
    static readonly Dictionary<string, TaskCompletionSource<JsonNode>> waiting = new();
    static TaskCompletionSource<bool> ready; static DateTime next; static string access = ""; static int turn;
    class Refused(string m, int code) : Exception(m) { public int Code = code; }
    static Settings S => Settings.Now;
    static void Post(Action a) => Application.Current?.Dispatcher.BeginInvoke(() => Log.Try(a, "Discord"));
    static void Tell() => Post(() => Changed?.Invoke());

    // ---- relier et se reconnecter
    static readonly string[] basic = { "rpc", "rpc.voice.read", "rpc.voice.write" };
    static readonly string[] full = { "rpc", "rpc.voice.read", "rpc.voice.write", "rpc.video.read", "rpc.video.write", "rpc.screenshare.read", "rpc.screenshare.write" };
    /// <summary>Première fois : Discord affiche sa propre fenêtre « Autoriser ».</summary>
    public static void Link() => Run(async () =>
    {
        Drop(); await Connect(); JsonNode r;
        Task<JsonNode> Ask(string[] s) => Send("AUTHORIZE", new() { ["client_id"] = S.DiscordId, ["scopes"] = new JsonArray(s.Select(x => (JsonNode)x).ToArray()) }, null, 180);
        try { r = await Ask(full); } catch (Refused e) when (e.Message.Contains("scope", StringComparison.OrdinalIgnoreCase)) { Log.Write("Discord : pas d'accès direct au stream, on relie le reste"); r = await Ask(basic); }
        await Token(new() { ["grant_type"] = "authorization_code", ["code"] = (string)r["code"], ["redirect_uri"] = Redirect }); await Enter();
    });
    /// <summary>À appeler quand Discord sert : se reconnecte tout seul si c'est déjà relié, sans insister.</summary>
    public static void Wake()
    {
        if (On || Busy || !Linked || DateTime.Now < next) return; next = DateTime.Now.AddSeconds(20);
        Run(async () =>
        {
            await Connect(); if (access == "") access = Settings.Unprotect(S.DiscordToken); if (access == "" || S.DiscordUntil < DateTime.Now.AddHours(1)) await Refresh();
            try { await Enter(); } catch (Refused) { await Refresh(); await Enter(); }
        });
    }
    public static void Unstick() => next = default;
    public static void Unlink() { Drop(); access = ""; S.DiscordToken = S.DiscordRefresh = ""; Error = null; Settings.Touch(false); Tell(); }
    static void Run(Func<Task> a) => Task.Run(async () =>
    {
        if (!await opening.WaitAsync(0)) return; Busy = true; Error = null; Tell();
        try { await a(); } catch (Exception e) { Error = Why(e); Log.Write("Discord : " + e.GetType().Name + " " + e.Message); Drop(); } finally { Busy = false; opening.Release(); Tell(); }
    });
    static string Why(Exception e) => e switch
    {
        Refused { Code: 4000 } => T("Discord ne reconnaît pas ce Client ID."),
        Refused r when r.Message.Contains("denied", StringComparison.OrdinalIgnoreCase) => T("Tu as refusé dans Discord."),
        Refused r when r.Message.Contains("invalid_client") => T("Le Client Secret n'est pas le bon."),
        Refused r when r.Message.Contains("redirect") => T("Il manque l'adresse http://localhost dans Redirects."),
        Refused r when r.Message.Contains("invalid_grant") => T("L'autorisation a expiré, il faut relier Discord à nouveau."),
        Refused r => "Discord : " + r.Message,
        FileNotFoundException => T("Discord n'est pas ouvert."),
        TimeoutException => T("Discord n'a pas répondu."),
        HttpRequestException => T("Pas de connexion à Internet."),
        _ => T("La connexion à Discord a échoué.")
    };
    static Task Refresh() => Token(new() { ["grant_type"] = "refresh_token", ["refresh_token"] = Settings.Unprotect(S.DiscordRefresh) });
    static async Task Token(Dictionary<string, string> f)
    {
        f["client_id"] = S.DiscordId; f["client_secret"] = Settings.Unprotect(S.DiscordSecret); JsonNode j;
        if (FakeToken != null) j = await FakeToken(f);
        else
        {
            using var b = new FormUrlEncodedContent(f); using var a = await Web.Http.PostAsync("https://discord.com/api/oauth2/token", b); var t = await a.Content.ReadAsStringAsync();
            try { j = JsonNode.Parse(t); } catch { throw new Refused("HTTP " + (int)a.StatusCode, 0); }
        }
        if (j["error"] != null)
        {
            var e = j["error"].ToString(); if (e == "invalid_grant" && f["grant_type"] == "refresh_token") { S.DiscordRefresh = S.DiscordToken = ""; access = ""; Post(() => Settings.Touch(false)); }
            throw new Refused(e + " " + j["error_description"], 0);
        }
        if (j["access_token"] == null) throw new Refused(j["message"]?.ToString() ?? "réponse inattendue", 0);
        access = (string)j["access_token"]; S.DiscordToken = Settings.Protect(access); S.DiscordRefresh = Settings.Protect((string)j["refresh_token"]); S.DiscordUntil = DateTime.Now.AddSeconds((double)j["expires_in"]); Post(() => Settings.Touch(false));
    }

    // ---- la connexion
    [DllImport("kernel32")] static extern bool GetNamedPipeServerProcessId(IntPtr p, out int pid);
    /// <summary>N'importe quel programme peut créer un tuyau à ce nom : on vérifie que c'est bien Discord au bout avant de lui donner la clé.</summary>
    static bool Genuine(NamedPipeClientStream p)
    {
        if (App.Testing) return true;
        try { if (!GetNamedPipeServerProcessId(p.SafePipeHandle.DangerousGetHandle(), out int id)) return false; using var x = System.Diagnostics.Process.GetProcessById(id); return x.ProcessName is "Discord" or "DiscordCanary" or "DiscordPTB"; } catch { return false; }
    }
    static async Task Connect()
    {
        if (pipe != null) Drop();
        for (int i = 0; i < 10; i++)
        {
            var p = new NamedPipeClientStream(".", PipeName + i, PipeDirection.InOut, PipeOptions.Asynchronous);
            try { await p.ConnectAsync(60); } catch { p.Dispose(); continue; } if (!Genuine(p)) { p.Dispose(); continue; }
            pipe = p; var r = ready = new(TaskCreationOptions.RunContinuationsAsynchronously); _ = Task.Run(() => Read(p));
            await Write(0, new JsonObject { ["v"] = 1, ["client_id"] = S.DiscordId }); await r.Task.WaitAsync(TimeSpan.FromSeconds(10)); return;
        }
        throw new FileNotFoundException("aucune connexion locale");
    }
    static async Task Read(NamedPipeClientStream p)
    {
        try
        {
            var h = new byte[8];
            while (true)
            {
                await p.ReadExactlyAsync(h); int op = BitConverter.ToInt32(h, 0), n = BitConverter.ToInt32(h, 4); if (n is < 0 or > 8_000_000) throw new InvalidDataException(); var b = new byte[n]; await p.ReadExactlyAsync(b);
                if (op == 3) { await Write(4, JsonNode.Parse(b)); continue; }
                if (op == 2) { var c = JsonNode.Parse(b); throw new Refused(c["message"]?.ToString() ?? "", (int?)c["code"] ?? 0); }
                if (op != 1) continue;
                var j = JsonNode.Parse(b); string evt = (string)j["evt"], id = (string)j["nonce"]; TaskCompletionSource<JsonNode> w = null; if (id != null) lock (waiting) waiting.Remove(id, out w);
                if (w != null) { if (evt == "ERROR") w.TrySetException(new Refused(j["data"]?["message"]?.ToString() ?? "", (int?)j["data"]?["code"] ?? 0)); else w.TrySetResult(j["data"]); }
                else if (evt == "READY") ready?.TrySetResult(true);
                else if ((string)j["cmd"] == "DISPATCH") { var d = j["data"]; Post(() => { if (pipe == p) Event(evt, d); }); }
            }
        }
        catch (Exception e) { if (pipe == p) Drop(e as Refused); }
    }
    static void Drop(Exception why = null)
    {
        var p = pipe; pipe = null; bool was = On; On = false; ChannelId = Channel = Guild = null; turn++; p?.Dispose(); why ??= new IOException("connexion fermée"); ready?.TrySetException(why); _ = ready?.Task.Exception;
        List<TaskCompletionSource<JsonNode>> l; lock (waiting) { l = waiting.Values.ToList(); waiting.Clear(); } foreach (var w in l) { w.TrySetException(why); _ = w.Task.Exception; }
        Post(() => { if (pipe != null) return; People.Clear(); Mute = Deaf = Video = Stream = false; if (was) Changed?.Invoke(); });
    }
    static async Task Write(int op, JsonNode j)
    {
        var p = pipe ?? throw new IOException("connexion fermée"); var b = System.Text.Encoding.UTF8.GetBytes(j.ToJsonString()); var m = new byte[b.Length + 8]; BitConverter.TryWriteBytes(m, op); BitConverter.TryWriteBytes(m.AsSpan(4), b.Length); b.CopyTo(m, 8);
        await writing.WaitAsync(); try { await p.WriteAsync(m); } finally { writing.Release(); }
    }
    static async Task<JsonNode> Send(string cmd, JsonObject args = null, string evt = null, int seconds = 10)
    {
        var id = Guid.NewGuid().ToString(); var w = new TaskCompletionSource<JsonNode>(TaskCreationOptions.RunContinuationsAsynchronously); lock (waiting) waiting[id] = w;
        var j = new JsonObject { ["nonce"] = id, ["cmd"] = cmd, ["args"] = args ?? new() }; if (evt != null) j["evt"] = evt;
        try { await Write(1, j); return await w.Task.WaitAsync(TimeSpan.FromSeconds(seconds)); } finally { lock (waiting) waiting.Remove(id); }
    }

    // ---- l'appel
    static async Task Enter()
    {
        var a = await Send("AUTHENTICATE", new() { ["access_token"] = access }); Me = (string)a["user"]?["id"];
        foreach (var e in new[] { "VOICE_CHANNEL_SELECT", "VOICE_SETTINGS_UPDATE" }) await Send("SUBSCRIBE", null, e);
        foreach (var e in new[] { "VIDEO_STATE_UPDATE", "SCREENSHARE_STATE_UPDATE" }) try { await Send("SUBSCRIBE", null, e); } catch (Refused) { } // pas dans la doc de Discord : tant pis si elles manquent
        var v = await Send("GET_VOICE_SETTINGS"); await Load(); Post(() => { if (pipe == null) return; On = true; Voice(v); });
    }
    static readonly string[] room = { "VOICE_STATE_CREATE", "VOICE_STATE_UPDATE", "VOICE_STATE_DELETE", "SPEAKING_START", "SPEAKING_STOP" };
    static async Task Load()
    {
        int t = ++turn; string old = ChannelId; var c = await Send("GET_SELECTED_VOICE_CHANNEL"); if (t != turn) return; var id = (string)c?["id"];
        if (old != id)
        {
            if (old != null) foreach (var e in room) try { await Send("UNSUBSCRIBE", new() { ["channel_id"] = old }, e); } catch (Refused) { }
            if (id != null) foreach (var e in room) await Send("SUBSCRIBE", new() { ["channel_id"] = id }, e);
        }
        string g = null; if ((string)c?["guild_id"] is { Length: > 0 } gid) try { g = (string)(await Send("GET_GUILD", new() { ["guild_id"] = gid }))?["name"]; } catch (Refused) { }
        if (t != turn) return;
        Post(() =>
        {
            if (t != turn) return; ChannelId = id; Guild = g; Channel = (string)c?["name"]; People.Clear();
            if (id == null) Video = Stream = false; else foreach (var s in c["voice_states"]?.AsArray() ?? new()) Put(s); Changed?.Invoke();
        });
    }
    static void Put(JsonNode s)
    {
        var u = s["user"]; var id = (string)u?["id"]; if (id == null) return; var p = People.FirstOrDefault(x => x.Id == id); if (p == null) People.Add(p = new() { Id = id }); var v = s["voice_state"];
        p.Name = (string)s["nick"] ?? (string)u["global_name"] ?? (string)u["username"] ?? "?"; p.Avatar = (string)u["avatar"]; p.Deaf = B(v, "self_deaf") || B(v, "deaf"); p.Mute = p.Deaf || B(v, "self_mute") || B(v, "mute") || B(v, "suppress");
        p.Hushed = B(s, "mute"); p.Volume = (int)((double?)s["volume"] ?? 100); if (p.Mute) p.Speaking = false;
    }
    static bool B(JsonNode n, string k) => (bool?)n?[k] == true;
    static void Voice(JsonNode v)
    {
        if (v?["mute"] != null) Mute = B(v, "mute"); if (v?["deaf"] != null) Deaf = B(v, "deaf"); if (People.FirstOrDefault(p => p.Id == Me) is { } me) { me.Mute = Mute || Deaf; me.Deaf = Deaf; } Changed?.Invoke();
    }
    static void Event(string evt, JsonNode d)
    {
        switch (evt)
        {
            case "VOICE_CHANNEL_SELECT": Quiet(Load); break;
            case "VOICE_SETTINGS_UPDATE": Voice(d); break;
            case "VOICE_STATE_CREATE" or "VOICE_STATE_UPDATE": if (ChannelId == null) break; Put(d); if (d["voice_state"] is { } vs && (string)d["user"]?["id"] == Me) { Mute = B(vs, "self_mute"); Deaf = B(vs, "self_deaf"); } Changed?.Invoke(); break;
            case "VOICE_STATE_DELETE": People.RemoveAll(p => p.Id == (string)d["user"]?["id"]); Changed?.Invoke(); break;
            case "SPEAKING_START" or "SPEAKING_STOP": var id = (string)d["user_id"]; bool on = evt == "SPEAKING_START"; if (People.FirstOrDefault(p => p.Id == id) is { } q) q.Speaking = on; Spoke?.Invoke(id, on); break;
            case "VIDEO_STATE_UPDATE": Video = B(d, "active"); Changed?.Invoke(); break;
            case "SCREENSHARE_STATE_UPDATE": Stream = B(d, "active"); Changed?.Invoke(); break;
        }
    }
    static void Quiet(Func<Task> a, Action refused = null) => Task.Run(async () => { try { await a(); } catch (Exception e) { Log.Write("Discord : " + e.Message); if (refused != null) Post(refused); } });

    // ---- les boutons
    static void Set(bool mute, bool deaf) => Quiet(async () => { var v = await Send("SET_VOICE_SETTINGS", new() { ["mute"] = mute, ["deaf"] = deaf }); Post(() => Voice(v)); }, Sorry);
    public static void ToggleMute() => Set(!(Mute || Deaf), false);   // comme dans Discord : rouvrir le micro rallume aussi le casque
    public static void ToggleDeaf() => Set(Mute, !Deaf);
    public static void ToggleVideo() => Quiet(() => Send("TOGGLE_VIDEO"), Sorry);
    public static void ToggleStream() => Quiet(() => Send("TOGGLE_SCREENSHARE", null, null, 120), Sorry); // Discord peut d'abord demander quoi partager
    public static void Leave() => Quiet(() => Send("SELECT_VOICE_CHANNEL", new() { ["channel_id"] = null }), Sorry);
    public static void Hush(Person p, bool on) => Quiet(async () => { await Send("SET_USER_VOICE_SETTINGS", new() { ["user_id"] = p.Id, ["mute"] = on }); Post(() => { p.Hushed = on; Changed?.Invoke(); }); }, Sorry);
    public static void Volume(Person p, int v) => Quiet(async () => { await Send("SET_USER_VOICE_SETTINGS", new() { ["user_id"] = p.Id, ["volume"] = v }); Post(() => { p.Volume = v; Changed?.Invoke(); }); }, Sorry);
    /// <summary>Un petit mot à montrer dans l'onglet pendant quelques secondes.</summary>
    public static string Note => DateTime.Now < noteEnd ? T("Discord ne permet pas ça d'ici, fais-le dans Discord.") : null; static DateTime noteEnd;
    static void Sorry() { noteEnd = DateTime.Now.AddSeconds(6); Changed?.Invoke(); }

    // ---- les photos
    static readonly Dictionary<string, ImageSource> faces = new();
    public static void Face(Person p, Action<ImageSource> show)
    {
        if (string.IsNullOrEmpty(p.Avatar) || !p.Id.All(char.IsAsciiDigit) || !p.Avatar.All(c => char.IsAsciiLetterOrDigit(c) || c == '_')) return;
        var k = p.Id + "/" + p.Avatar; if (faces.TryGetValue(k, out var i)) { show(i); return; }
        Task.Run(async () =>
        {
            try
            {
                var b = await Web.Http.GetByteArrayAsync($"https://cdn.discordapp.com/avatars/{k}.png?size=128"); var m = new BitmapImage(); m.BeginInit(); m.CacheOption = BitmapCacheOption.OnLoad; m.DecodePixelWidth = 96; m.StreamSource = new MemoryStream(b); m.EndInit(); m.Freeze();
                Post(() => { if (faces.Count > 60) faces.Clear(); faces[k] = m; show(m); });
            }
            catch { }
        });
    }
}
