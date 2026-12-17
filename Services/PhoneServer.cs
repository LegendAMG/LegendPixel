using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
namespace LegendPixel;

/// <summary>
/// Le petit serveur local pour le téléphone. Il n'existe que pendant un partage ou si PC Deck est activé.
/// Partage : adresse à clé aléatoire, valable tant que le code est affiché. Deck : jeton par téléphone, accepté à la main.
/// </summary>
public static class PhoneServer
{
    static WebApplication app; static string key; static string[] files; static Action changed; static bool deck; static Action deckChanged; static string clip; public static int Downloads; public static string Error, ShareUrl, PairCode; public static string DeckUrl => deck && app != null && Ip != null ? $"http://{Ip}:{Settings.Now.PhonePort}/deck" : null; public static readonly HashSet<string> Online = new(); static bool asking;
    static string Rnd(int n) => Convert.ToBase64String(RandomNumberGenerator.GetBytes(n)).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    static string Ip => NetworkInterface.GetAllNetworkInterfaces().Where(i => i.OperationalStatus == OperationalStatus.Up && i.GetIPProperties().GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any))).OrderBy(i => i.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? 0 : i.NetworkInterfaceType == NetworkInterfaceType.Ethernet ? 1 : 2).SelectMany(i => i.GetIPProperties().UnicastAddresses).FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString();
    public static void NewPair() => PairCode = Rnd(12);
    public static void Copied(string t) { if (key != null && t != null) clip = t; }
    static void Tell() => Application.Current?.Dispatcher.BeginInvoke(() => { changed?.Invoke(); deckChanged?.Invoke(); });

    static async Task Up()
    {
        if (app != null) return; Error = Ip == null ? T("Pas de réseau local trouvé.") : null; if (Error != null) return; var b = WebApplication.CreateSlimBuilder(); b.Logging.ClearProviders(); b.WebHost.ConfigureKestrel(k => { if (App.Testing) k.ListenLocalhost(Settings.Now.PhonePort); else k.ListenAnyIP(Settings.Now.PhonePort); k.AddServerHeader = false; k.Limits.MaxRequestBodySize = 4096; k.Limits.MaxConcurrentConnections = 40; }); var a = b.Build(); a.UseWebSockets(new() { KeepAliveInterval = TimeSpan.FromSeconds(20) });
        a.Use(async (c, next) => { c.Response.Headers["X-Content-Type-Options"] = "nosniff"; c.Response.Headers["Referrer-Policy"] = "no-referrer"; c.Response.Headers["Cache-Control"] = "no-store"; c.Response.Headers["X-Frame-Options"] = "DENY"; await next(); });
        a.MapGet("/s/{k}", (string k) => Ok(k) ? Results.Content(SharePage(), "text/html; charset=utf-8") : Results.NotFound()); a.MapGet("/s/{k}/clip", (string k) => Ok(k) ? Results.Json(new { text = clip }) : Results.NotFound());
        a.MapGet("/s/{k}/{i:int}", (string k, int i) => { var f = files; if (!Ok(k) || f == null || i < 0 || i >= f.Length || !File.Exists(f[i])) return Results.NotFound(); Downloads++; Tell(); return Results.File(f[i], "application/octet-stream", Path.GetFileName(f[i]), enableRangeProcessing: true); });
        a.MapGet("/deck", () => deck ? Results.File(Path.Combine(AppContext.BaseDirectory, "Assets", "deck.html"), "text/html; charset=utf-8") : Results.NotFound()); a.MapGet("/deck/ws", Socket);
        try { await a.StartAsync(); app = a; } catch (IOException) { Error = T("Le port est déjà utilisé. Change-le dans les réglages."); await a.DisposeAsync(); }
    }
    static bool Ok(string k) => key != null && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(k), Encoding.UTF8.GetBytes(key));
    static void Down() { if (key != null || deck) return; var a = app; app = null; Online.Clear(); if (a != null) Task.Run(async () => { try { using var c = new CancellationTokenSource(1500); await a.StopAsync(c.Token); } catch { } await a.DisposeAsync(); }); }
    public static void Share(string[] f, Action onChange) => Log.Run(async () => { files = f; key = Rnd(18); clip = null; changed = onChange; Downloads = 0; ShareUrl = null; await Up(); if (app != null) ShareUrl = $"http://{Ip}:{Settings.Now.PhonePort}/s/{key}"; Tell(); }, "Partage");
    public static void StopShare() { key = null; files = null; ShareUrl = null; clip = null; changed = null; Down(); }
    public static void Deck(bool on, Action onChange) => Log.Run(async () => { deck = on; deckChanged = onChange; if (on) await Up(); else Down(); Tell(); }, "Deck");
    public static void Kill() { key = null; deck = false; Down(); }
    static string H(string s) => WebUtility.HtmlEncode(s);
    static string SharePage()
    {
        var sb = new StringBuilder("<!doctype html><meta charset=utf-8><meta name=viewport content='width=device-width,initial-scale=1'><title>LegendPixel</title><style>body{margin:0;background:#0e0c14;color:#fff;font:16px system-ui;padding:28px 18px}h1{font-size:22px}a,#c{display:flex;justify-content:space-between;gap:12px;background:#1d1928;border-radius:16px;padding:18px;margin:10px 0;color:#fff;text-decoration:none;word-break:break-word}a b{color:#ffb53a;white-space:nowrap}#c{display:none;white-space:pre-wrap;user-select:all}small{color:#9a93ad}</style><h1>LegendPixel</h1>");
        var f = files ?? Array.Empty<string>(); for (int i = 0; i < f.Length; i++) sb.Append($"<a href='{key}/{i}' download=\"{H(Path.GetFileName(f[i]))}\"><span>{H(Path.GetFileName(f[i]))}</span><b>{H(File.Exists(f[i]) ? Ui.Size(new FileInfo(f[i]).Length) : "?")}</b></a>");
        return sb.Append($"<small>{H(T("Ce que tu copies sur le PC s'affiche ici :"))}</small><div id=c></div><script>const k='{key}';setInterval(async()=>{{try{{const r=await(await fetch(k+'/clip')).json();if(r.text){{c.textContent=r.text;c.style.display='block'}}}}catch(e){{}}}},2000)</script>").ToString();
    }

    // ------------------------------------------------------------------ télécommande
    static async Task Socket(HttpContext c)
    {
        // seule notre propre page peut ouvrir cette connexion
        if (!deck || !c.WebSockets.IsWebSocketRequest || !Uri.TryCreate(c.Request.Headers.Origin, UriKind.Absolute, out var o) || o.Authority != c.Request.Host.Value) { c.Response.StatusCode = 403; return; }
        using var ws = await c.WebSockets.AcceptWebSocketAsync(); var buf = new byte[8192]; using var life = CancellationTokenSource.CreateLinkedTokenSource(c.RequestAborted); string id = null; var gate = new SemaphoreSlim(1);
        async Task Send(object x) { await gate.WaitAsync(); try { if (ws.State == WebSocketState.Open) await ws.SendAsync(JsonSerializer.SerializeToUtf8Bytes(x), WebSocketMessageType.Text, true, life.Token); } finally { gate.Release(); } }
        async Task<JsonElement?> Read() { int n = 0; while (true) { var r = await ws.ReceiveAsync(buf.AsMemory(n), life.Token); if (r.MessageType == WebSocketMessageType.Close) return null; n += r.Count; if (r.EndOfMessage) break; if (n >= buf.Length) return null; } try { using var j = JsonDocument.Parse(buf.AsMemory(0, n)); return j.RootElement.Clone(); } catch (JsonException) { return default(JsonElement); } }
        static string S(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null; static double D(JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;
        try
        {
            life.CancelAfter(TimeSpan.FromSeconds(60)); if (await Read() is not { } hello) return;
            if (S(hello, "token") is { } tk) { var h = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(tk))); if (Application.Current.Dispatcher.Invoke(() => Settings.Now.DeckPhones.ContainsKey(h))) id = h; }
            if (id == null)
            {
                if (S(hello, "pair") is not { } code || PairCode == null || code != PairCode || asking) { await Send(new { denied = true }); return; } asking = true; PairCode = null; var name = new string((S(hello, "name") ?? T("Téléphone")).Where(x => !char.IsControl(x)).Take(30).ToArray()); var tcs = new TaskCompletionSource<bool>();
                _ = Application.Current.Dispatcher.BeginInvoke(() => { App.Main.PinnedOpen = false; App.Main.Close2(); App.Say(new Toast { Id = "pair", Glyph = "", Title = T("Autoriser ce téléphone à contrôler le PC ?"), Text = name + " · " + c.Connection.RemoteIpAddress?.MapToIPv4(), Seconds = 45, Buttons = { (T("Autoriser"), () => tcs.TrySetResult(true)), (T("Refuser"), () => tcs.TrySetResult(false)) } }); });
                bool yes = await Task.WhenAny(tcs.Task, Task.Delay(45000, life.Token)) == tcs.Task && tcs.Task.Result; asking = false; if (!yes) { await Send(new { denied = true }); return; } var t = Rnd(32); id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(t))); var nid = id; Application.Current.Dispatcher.Invoke(() => { Settings.Now.DeckPhones[nid] = name; Settings.Touch(false); }); await Send(new { token = t });
            }
            life.CancelAfter(Timeout.Infinite); lock (Online) Online.Add(id); Tell(); List<string> paths = null; await Application.Current.Dispatcher.Invoke(async () => { paths = Settings.Now.Pinned.Take(16).ToList(); await Send(new { apps = paths.Select(p => new { n = p.StartsWith("shell:") ? p.Split('\\')[^1].Split('!')[0].Split('_')[0].Split('.')[^1] : Path.GetFileNameWithoutExtension(p), i = Png(Native.ShellImage(p, 96, true)) }) }); });
            string lastKey = null, from = null; var sound = new List<NAudio.CoreAudioApi.SimpleAudioVolume>(); int turn = 0; float? MusicVol() { try { return sound.Count > 0 ? sound[0].Volume : null; } catch { sound.Clear(); return null; } }
            object State()
            {
                var m = Media.Now; var ck = m?.CoverId ?? ""; if (m?.App != from || sound.Count == 0 && m != null && turn % 5 == 0) { from = m?.App; sound = Audio.Of(m); } turn++; var mv = MusicVol();
                var s = new { vol = Math.Round(Audio.Volume * 100), mute = Audio.Muted, mic = Audio.MicMuted, has = m != null, app = m?.AppName, title = m?.Title, artist = m?.Artist, play = m?.Playing ?? false, pos = m?.Position.TotalSeconds ?? 0, len = m?.Length.TotalSeconds ?? 0, mvol = mv == null ? -1 : Math.Round(mv.Value * 100), cover = ck != lastKey ? Png(m?.Cover as BitmapSource, true) ?? "" : null }; lastKey = ck; return s;
            }
            List<AppEntry> players = new(); await Application.Current.Dispatcher.BeginInvoke(() => AppList.Get(l => { players = Players.Select(x => l.Where(a => a.Name.StartsWith(x, StringComparison.OrdinalIgnoreCase)).OrderBy(a => a.Name.Length).FirstOrDefault()).Where(a => a != null).Take(4).ToList(); Log.Run(() => Send(new { players = players.Select(a => a.Name) }), "Téléphone"); }));
            _ = Task.Run(async () => { while (!life.IsCancellationRequested) { try { await Send(Application.Current.Dispatcher.Invoke(State)); await Task.Delay(1000, life.Token); } catch (Exception x) when (x is OperationCanceledException or WebSocketException or ObjectDisposedException or NullReferenceException && Application.Current == null) { return; } catch (Exception x) { Log.Write("Téléphone : " + x.GetType().Name + " " + x.Message); try { await Task.Delay(3000, life.Token); } catch { return; } } } });
            while (await Read() is { } e)
            {
                bool still = Application.Current.Dispatcher.Invoke(() => Settings.Now.DeckPhones.ContainsKey(id)); if (!still || !deck) return;
                switch (S(e, "t"))
                {
                    case "m": Native.mouse_event(1, (int)Math.Clamp(D(e, "x"), -800, 800), (int)Math.Clamp(D(e, "y"), -800, 800), 0, UIntPtr.Zero); break;
                    case "c": { bool r = D(e, "b") == 1; Native.mouse_event(r ? 8u : 2u, 0, 0, 0, UIntPtr.Zero); Native.mouse_event(r ? 16u : 4u, 0, 0, 0, UIntPtr.Zero); break; }
                    case "d": Native.mouse_event(D(e, "v") == 1 ? 2u : 4u, 0, 0, 0, UIntPtr.Zero); break;
                    case "s": Native.mouse_event(0x800, 0, 0, (int)Math.Clamp(D(e, "y"), -1200, 1200), UIntPtr.Zero); break;
                    case "x": var tx = S(e, "v"); if (tx != null) Native.TypeText(tx.Length > 2000 ? tx[..2000] : tx); break;
                    case "k": if (Keys.TryGetValue(S(e, "v") ?? "", out var vk)) Native.Key(vk); break;
                    case "a": { int i = (int)D(e, "i"); if (i >= 0 && i < paths.Count) await Application.Current.Dispatcher.BeginInvoke(() => AppList.Run(paths[i])); break; }
                    case "v": { var v = (float)D(e, "v") / 100; await Application.Current.Dispatcher.BeginInvoke(() => Audio.Volume = v); break; }
                    case "mv": { var v = (float)Math.Clamp(D(e, "v"), 0, 100) / 100; await Application.Current.Dispatcher.BeginInvoke(() => { foreach (var x in sound) Log.Try(() => { x.Volume = v; if (v > 0 && x.Mute) x.Mute = false; }, "volume"); }); break; }
                    case "open": { int i = (int)D(e, "i"); if (i >= 0 && i < players.Count) await Application.Current.Dispatcher.BeginInvoke(() => AppList.Run(players[i].Path)); break; }
                    case "q": { var v = D(e, "v"); await Application.Current.Dispatcher.BeginInvoke(() => Media.Seek(TimeSpan.FromSeconds(Math.Clamp(v, 0, 360000)))); break; }
                    case "do": { var v = S(e, "v"); await Application.Current.Dispatcher.BeginInvoke(() => { switch (v) { case "play": Media.PlayPause(); break; case "next": Media.Next(); break; case "prev": Media.Prev(); break; case "mic": Audio.ToggleMic(); break; case "mute": Audio.Muted = !Audio.Muted; break; case "shot": CapturesModule.Shot(); break; case "rec": CapturesModule.ToggleRecord(); break; } }); break; }
                }
            }
        }
        catch (OperationCanceledException) { } catch (WebSocketException) { } finally { asking = false; life.Cancel(); if (id != null) { lock (Online) Online.Remove(id); Tell(); } }
    }
    static readonly string[] Players = { "Spotify", "Deezer", "Apple Music", "YouTube Music", "Amazon Music", "TIDAL", "SoundCloud", "VLC" };
    // les seules touches que le téléphone peut envoyer
    static readonly Dictionary<string, byte[]> Keys = new() { ["enter"] = new byte[] { 13 }, ["back"] = new byte[] { 8 }, ["esc"] = new byte[] { 27 }, ["tab"] = new byte[] { 9 }, ["space"] = new byte[] { 32 }, ["left"] = new byte[] { 37 }, ["up"] = new byte[] { 38 }, ["right"] = new byte[] { 39 }, ["down"] = new byte[] { 40 }, ["f5"] = new byte[] { 0x74 }, ["f11"] = new byte[] { 0x7A }, ["b"] = new byte[] { 0x42 }, ["f"] = new byte[] { 0x46 }, ["w"] = new byte[] { 0x57 }, ["a"] = new byte[] { 0x41 }, ["s"] = new byte[] { 0x53 }, ["d"] = new byte[] { 0x44 }, ["e"] = new byte[] { 0x45 }, ["r"] = new byte[] { 0x52 }, ["win"] = new byte[] { 0x5B }, ["alttab"] = new byte[] { 0x12, 9 }, ["desktop"] = new byte[] { 0x5B, 0x44 } };
    static string Png(ImageSource s, bool jpg = false) { if (s is not BitmapSource b) return null; try { BitmapEncoder e = jpg ? new JpegBitmapEncoder { QualityLevel = 80 } : new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using var m = new MemoryStream(); e.Save(m); return $"data:image/{(jpg ? "jpeg" : "png")};base64," + Convert.ToBase64String(m.ToArray()); } catch { return null; } }
}
