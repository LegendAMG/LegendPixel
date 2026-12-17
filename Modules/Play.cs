using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace LegendPixel;

/// <summary>Jeux : mesures en direct, compteur d'images par seconde, temps de jeu, réglage de la bande.</summary>
public class GamesModule : Module
{
    public override string Id => "games"; public override string Title => "Jeux"; public override string Icon => ""; public override int Order => 120; public override Size Size => new(640, 300);
    public override FrameworkElement Build() { var v = Rebuild(View); v.Loaded += (_, _) => { Games.FpsChanged += Notify; Games.Mark(); }; v.Unloaded += (_, _) => Games.FpsChanged -= Notify; return v; }
    UIElement View()
    {
        var S = Settings.Now; var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4 }; var ups = new List<Action>();
        void Card(string n, Func<float> v, Func<string> t, Func<string> sub) { var big = Ui.Text("–", 20, "Fg", true); var s = Ui.Dim("", 11); var sp = new Spark(40) { Height = 28 }; var c = Ui.Tile(Ui.Stack(Orientation.Vertical, 3, Ui.Dim(n, 11), big, s, sp), 10); c.Margin = new(0, 0, 8, 0); g.Children.Add(c); ups.Add(() => { big.Text = t(); s.Text = sub(); sp.Add(v()); }); }
        Card("CPU", () => Stats.Cpu, () => $"{Stats.Cpu:0} %", () => Stats.CpuTemp > 0 ? $"{Stats.CpuTemp:0} °C" : " "); Card("GPU", () => Stats.Gpu, () => $"{Stats.Gpu:0} %", () => Stats.GpuTemp > 0 ? $"{Stats.GpuTemp:0} °C" : " "); Card("RAM", () => Stats.Ram, () => $"{Stats.Ram:0} %", () => Ui.Size(Stats.RamUsed)); Card(T("Réseau"), () => (float)Math.Min(100, Stats.Down / 125000), () => Stats.Net(Stats.Down), () => "↑ " + Stats.Net(Stats.Up));
        void Up() { foreach (var u in ups) u(); } g.Loaded += (_, _) => { Stats.Use(); Stats.Changed += Up; }; g.Unloaded += (_, _) => { Stats.Changed -= Up; Stats.Release(); };
        var fps = Ui.IconText(Games.FpsOn ? "" : "", T(Games.FpsOn ? "Arrêter le compteur FPS" : "Activer le compteur FPS"), () => { if (Games.FpsOn) Games.StopFps(); else Games.StartFps(); }, !Games.FpsOn); fps.ToolTip = T("Windows demande une autorisation administrateur pour lire les images affichées. Rien n'est injecté dans le jeu.");
        var tg = new WrapPanel(); void Tg(string n, bool on, Action<bool> set) { var c = Ui.Toggle(T(n), on, v => { set(v); Settings.Touch(); }); c.Margin = new(0, 0, 14, 8); tg.Children.Add(c); } Tg("FPS", S.StripFps, v => S.StripFps = v); Tg("Courbe", S.StripGraph, v => S.StripGraph = v); Tg("CPU", S.StripCpu, v => S.StripCpu = v); Tg("GPU", S.StripGpu, v => S.StripGpu = v); Tg("RAM", S.StripRam, v => S.StripRam = v); Tg("Réseau", S.StripNet, v => S.StripNet = v); Tg("Températures", S.StripTemp, v => S.StripTemp = v); Tg("Bande toujours visible", S.StripAlways, v => S.StripAlways = v);
        var time = Games.TodayGames.OrderByDescending(x => x.Value).Take(3).Select(x => $"{x.Key} {Ui.Dur(TimeSpan.FromSeconds(x.Value))}").ToList(); var pt = Ui.Dim(T("Joué aujourd'hui :") + " " + (time.Count > 0 ? string.Join("  ·  ", time) : T("pas encore")), 12); return Ui.Stack(Orientation.Vertical, 13, g, Ui.Stack(Orientation.Horizontal, 14, fps, pt), tg);
    }
}

/// <summary>Stream : chat Twitch en direct, chat YouTube, et pilotage d'OBS.</summary>
public class StreamModule : Module
{
    public override string Id => "stream"; public override string Title => "Stream"; public override string Icon => ""; public override int Order => 130; public override Size Size => new(560, 340);
    readonly List<(string who, string text, Color c)> chat = new(); CancellationTokenSource cts, obsCts; bool obsOn, rec, live; DateTime recAt; ClientWebSocket obs; string obsErr; readonly SemaphoreSlim obsSend = new(1);
    public override void Start() { if (Settings.Now.Obs) ConnectObs(); }
    public override void Stop() { cts?.Cancel(); obsCts?.Cancel(); }
    static string Channel => Regex.Replace(Settings.Now.Twitch.Split('/')[^1].ToLowerInvariant(), "[^a-z0-9_]", "");
    void Join()
    {
        var ch = Channel; if (ch == "" || cts != null) return; cts = new(); var tok = cts.Token; chat.Clear(); Log.Run(async () =>
        {
            while (!tok.IsCancellationRequested) try
                {
                    using var ws = new ClientWebSocket(); await ws.ConnectAsync(new("wss://irc-ws.chat.twitch.tv:443"), tok); async Task Send(string s) => await ws.SendAsync(Encoding.UTF8.GetBytes(s), WebSocketMessageType.Text, true, tok); await Send("CAP REQ :twitch.tv/tags"); await Send("NICK justinfan" + Random.Shared.Next(10000, 99999)); await Send("JOIN #" + ch); var buf = new byte[16384]; var sb = new StringBuilder();
                    while (ws.State == WebSocketState.Open)
                    {
                        var r = await ws.ReceiveAsync(buf, tok); if (r.MessageType == WebSocketMessageType.Close) break; sb.Append(Encoding.UTF8.GetString(buf, 0, r.Count)); if (!r.EndOfMessage) continue; var lines = sb.ToString().Split("\r\n", StringSplitOptions.RemoveEmptyEntries); sb.Clear();
                        foreach (var l in lines) { if (l.StartsWith("PING")) { await Send("PONG" + l[4..]); continue; } var m = Regex.Match(l, @"^@(\S+) :(\w+)!\S+ PRIVMSG #\S+ :(.*)$"); if (!m.Success) continue; var tags = m.Groups[1].Value.Split(';').Select(x => x.Split('=', 2)).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1]); var who = tags.GetValueOrDefault("display-name", ""); if (who == "") who = m.Groups[2].Value; var col = tags.GetValueOrDefault("color", ""); if (col == "") col = "#9AA4FF"; var tx = m.Groups[3].Value; _ = Application.Current.Dispatcher.BeginInvoke(() => { chat.Add((who, tx, Theme.C(col))); if (chat.Count > 120) chat.RemoveAt(0); Notify(); }); }
                    }
                }
                catch (OperationCanceledException) { return; } catch (Exception e) { Log.Write("Twitch : " + e.Message); await Task.Delay(5000, tok); }
        }, "Twitch");
    }
    void Leave() { cts?.Cancel(); cts = null; chat.Clear(); }
    public void ConnectObs()
    {
        obsCts?.Cancel(); obsCts = new(); var tok = obsCts.Token; obsErr = null; Log.Run(async () =>
        {
            int wait = 5; while (!tok.IsCancellationRequested)
            {
                try
                {
                    using var ws = new ClientWebSocket(); await ws.ConnectAsync(new($"ws://127.0.0.1:{Settings.Now.ObsPort:0}"), tok); obs = ws; var buf = new byte[65536]; var sb = new StringBuilder(); wait = 5;
                    while (ws.State == WebSocketState.Open)
                    {
                        var r = await ws.ReceiveAsync(buf, tok); if (r.MessageType == WebSocketMessageType.Close) { if ((int?)ws.CloseStatus == 4009) { obsErr = T("Mot de passe OBS refusé."); Notify(); return; } break; } sb.Append(Encoding.UTF8.GetString(buf, 0, r.Count)); if (!r.EndOfMessage) continue; using var j = JsonDocument.Parse(sb.ToString()); sb.Clear(); var d = j.RootElement.GetProperty("d");
                        switch (j.RootElement.GetProperty("op").GetInt32())
                        {
                            case 0: string auth = null; if (d.TryGetProperty("authentication", out var a)) { static string H(string s) => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(s))); auth = H(H(Settings.Unprotect(Settings.Now.ObsPassword) + a.GetProperty("salt").GetString()) + a.GetProperty("challenge").GetString()); } await Obs(new { op = 1, d = new { rpcVersion = 1, authentication = auth, eventSubscriptions = 64 } }); break;
                            case 2: obsOn = true; Notify(); await Ask("GetRecordStatus"); await Ask("GetStreamStatus"); break;
                            case 5: if (d.TryGetProperty("eventData", out var ed) && ed.TryGetProperty("outputActive", out var act)) Flag(d.GetProperty("eventType").GetString() == "RecordStateChanged", act.GetBoolean()); break;
                            case 7: if (d.TryGetProperty("responseData", out var rd) && rd.ValueKind == JsonValueKind.Object && rd.TryGetProperty("outputActive", out var ac)) Flag(d.GetProperty("requestType").GetString() == "GetRecordStatus", ac.GetBoolean()); break;
                        }
                    }
                }
                catch (OperationCanceledException) { } catch (WebSocketException) { } finally { obs = null; if (obsOn) { obsOn = false; Flag(true, false); Flag(false, false); } }
                if (!tok.IsCancellationRequested) { await Task.Delay(wait * 1000, tok); wait = Math.Min(60, wait * 2); }
            }
        }, "OBS");
    }
    async Task Obs(object o) { await obsSend.WaitAsync(); try { if (obs is { State: WebSocketState.Open }) await obs.SendAsync(JsonSerializer.SerializeToUtf8Bytes(o, new JsonSerializerOptions { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull }), WebSocketMessageType.Text, true, default); } finally { obsSend.Release(); } }
    Task Ask(string req) => Obs(new { op = 6, d = new { requestType = req, requestId = Guid.NewGuid().ToString("N") } });
    void Flag(bool isRec, bool on) => Application.Current?.Dispatcher.BeginInvoke(() => { if (isRec) { if (on && !rec) recAt = DateTime.Now; rec = on; } else { if (on && !live) recAt = DateTime.Now; live = on; } if (rec || live) Activities.Set(new("obs", "", () => (live ? "LIVE " : "REC ") + Ui.Dur(DateTime.Now - recAt), 85, Id, Colors.Red, true)); else Activities.Clear("obs"); Notify(); });
    public override FrameworkElement Build() { Join(); var v = Rebuild(View); v.Unloaded += (_, _) => Leave(); return v; }
    UIElement View()
    {
        var S = Settings.Now; var top = new WrapPanel(); void Add(FrameworkElement e) { e.Margin = new(0, 0, 7, 7); top.Children.Add(e); }
        if (obsOn) { Add(Ui.IconText(rec ? "" : "", T(rec ? "Arrêter OBS" : "Enregistrer avec OBS"), () => Log.Run(() => Ask("ToggleRecord")), rec)); Add(Ui.IconText("", T(live ? "Couper le live" : "Lancer le live"), () => App.Say(new Toast { Glyph = "", Title = T(live ? "Couper le live ?" : "Lancer le live maintenant ?"), Seconds = 12, Buttons = { (T("Oui"), () => Log.Run(() => Ask("ToggleStream"))), (T("Non"), null) } }), live)); }
        else Add(Ui.IconText("", S.Obs ? obsErr ?? T("OBS non connecté") : T("Connecter OBS"), () => { if (!S.Obs) { S.Obs = true; Settings.Touch(false); } ConnectObs(); SettingsWindow.Open("stream"); }));
        if (Channel != "") Add(Ui.IconText("", T("Chat détaché"), () => Drawer.Show($"https://www.twitch.tv/popout/{Channel}/chat", 360, 560))); var yt = Regex.Match(S.YouTube, @"(?:v=|live/|youtu\.be/|^)([\w-]{11})(?:$|[?&])"); if (yt.Success) Add(Ui.IconText("", T("Chat YouTube"), () => Drawer.Show($"https://www.youtube.com/live_chat?v={yt.Groups[1].Value}&is_popout=1", 360, 560)));
        if (Channel == "") return Ui.Rows("auto,*", 4, top, Ui.Empty("", T("Indique ta chaîne Twitch dans les réglages pour voir le chat ici."), Ui.Btn(T("Ouvrir les réglages"), () => SettingsWindow.Open("stream"), null, true))); var p = new StackPanel();
        foreach (var (who, text, c) in chat.TakeLast(60)) { var t = Ui.Text("", 13, "Fg", false, true); t.Inlines.Clear(); t.Inlines.Add(new System.Windows.Documents.Run(who + "  ") { Foreground = new SolidColorBrush(c), FontWeight = FontWeights.SemiBold }); t.Inlines.Add(new System.Windows.Documents.Run(text)); t.Margin = new(0, 0, 0, 4); p.Children.Add(t); }
        if (chat.Count == 0) p.Children.Add(Ui.Dim("#" + Channel + " · " + T("en attente de messages..."))); var sc = Ui.Scroll(p); sc.Loaded += (_, _) => sc.ScrollToEnd(); return Ui.Rows("auto,*", 4, top, sc);
    }
}

/// <summary>Tes sites épinglés, ouverts dans un tiroir arrondi sous l'île.</summary>
public class WebModule : Module
{
    static string Site(string host) { var p = host.Split('.'); if (p.Length < 2) return host; var n = char.ToUpper(p[^2][0]) + p[^2][1..]; return p.Length > 2 && p[0] is not ("open" or "app" or "m") ? n + " " + p[0] : n; }
    public override string Id => "web"; public override string Title => "Web"; public override string Icon => ""; public override int Order => 140; public override Size Size => new(560, 220);
    public override bool HasSmall => false;
    public override FrameworkElement Build()
    {
        void Go(string s) { s = s.Trim(); if (s == "") return; var url = s.Contains("://") ? s : s.Contains('.') && !s.Contains(' ') ? "https://" + s : "https://duckduckgo.com/?q=" + Uri.EscapeDataString(s); if (Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme is "http" or "https") { App.Main.PinnedOpen = false; App.Main.Close2(); Drawer.Show(u.AbsoluteUri); } }
        TextBox b = null; b = Ui.Input(T("Adresse ou recherche"), "", Go); return Ui.Rows("auto,*", 12, Ui.Cols("*,auto", 7, b, Ui.IconText("", T("Épingler"), () => { var s = b.Text.Trim(); if (!s.Contains('.')) return; if (!s.Contains("://")) s = "https://" + s; if (Uri.TryCreate(s, UriKind.Absolute, out var u) && u.Scheme is "http" or "https") { Settings.Now.Sites.Add(u.AbsoluteUri); Settings.Touch(false); b.Text = ""; Notify(); } })), Rebuild(() =>
        {
            var w = new WrapPanel(); foreach (var s in Settings.Now.Sites.ToList()) { var host = Uri.TryCreate(s, UriKind.Absolute, out var u) ? u.Host.Replace("www.", "") : s; var l = Ui.Text(Site(host)[..1].ToUpper(), 20, "OnAccent", true); l.HorizontalAlignment = HorizontalAlignment.Center; var ic = new Border { Width = 42, Height = 42, CornerRadius = new(12), Child = l, HorizontalAlignment = HorizontalAlignment.Center }; ic.SetResourceReference(Border.BackgroundProperty, "Accent"); Icon2(ic, host); var n = Ui.Text(Site(host), 11.5); n.TextAlignment = TextAlignment.Center; var t = Ui.Tile(Ui.Stack(Orientation.Vertical, 6, ic, n), 10); t.Width = 96; t.Margin = new(0, 0, 8, 8); t.ToolTip = s; Ui.HoverTile(t); Ui.Click(t, () => Go(s)); t.ContextMenu = Ui.Menu((T("Ouvrir dans le navigateur"), () => Ui.OpenUrl(s)), (T("Retirer"), () => { Settings.Now.Sites.Remove(s); Settings.Touch(false); Notify(); })); w.Children.Add(t); }
            return Ui.Scroll(w);
        }));
    }
    // les logos sont mémorisés par le tiroir après la première visite du site, sans passer par un service tiers
    public static string IconFile(string host) => Path.Combine(Settings.Dir, "icons", Regex.Replace(host.Replace("www.", ""), @"[^\w.-]", "") + ".png");
    static void Icon2(Border b, string host) { var f = IconFile(host); if (!File.Exists(f)) return; Log.Try(() => { var i = new BitmapImage(); i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.UriSource = new(f); i.EndInit(); b.Background = new ImageBrush(i) { Stretch = Stretch.Uniform }; b.Child = null; }); }
}

/// <summary>PC Deck : ton téléphone devient pavé tactile, télécommande et lanceur, par une simple page web (aucune appli à installer).</summary>
public class DeckModule : Module
{
    public override string Id => "deck"; public override string Title => "Téléphone"; public override string Icon => ""; public override int Order => 150; public override Size Size => new(580, 260);
    public override string Small() => PhoneServer.Online.Count is > 0 and var n ? n + " " + T(n > 1 ? "téléphones" : "téléphone") : null;
    public override void Start() { if (Settings.Now.DeckOn) PhoneServer.Deck(true, Notify); }
    public override void Stop() => PhoneServer.Kill();
    public override FrameworkElement Build() { PhoneServer.NewPair(); var v = Rebuild(View); v.Unloaded += (_, _) => PhoneServer.PairCode = null; return v; }
    UIElement View()
    {
        var S = Settings.Now; if (!S.DeckOn) return Ui.Empty("", T("Transforme ton téléphone en pavé tactile, télécommande de musique et lanceur d'applis pour ce PC. Éteint tant que tu ne l'actives pas."), Ui.Btn(T("Activer"), () => { S.DeckOn = true; Settings.Touch(false); PhoneServer.Deck(true, Notify); PhoneServer.NewPair(); Notify(); }, null, true)); if (PhoneServer.DeckUrl == null) return Ui.Empty("", PhoneServer.Error ?? T("Préparation..."));
        var p = Ui.Stack(Orientation.Vertical, 7, Ui.Text(T("Scanne pour connecter"), 16, "Fg", true), Ui.Dim(T("Même Wi-Fi que le PC. Chaque nouveau téléphone doit être accepté ici. N'utilise cette fonction que sur un réseau de confiance."), 12, true)); foreach (var (h, n) in S.DeckPhones.ToList()) p.Children.Add(Ui.Cols("auto,*,auto", 9, Ui.Icon("", 13, PhoneServer.Online.Contains(h) ? "Accent" : "Fg2"), Ui.Text(n, 12.5), Ui.IconBtn("", () => { S.DeckPhones.Remove(h); PhoneServer.Online.Remove(h); Settings.Touch(false); Notify(); }, T("Oublier"), 10, false, 24)));
        var off = Ui.Btn(T("Désactiver"), () => { S.DeckOn = false; Settings.Touch(false); PhoneServer.Deck(false, null); Notify(); }); off.HorizontalAlignment = HorizontalAlignment.Left; return Ui.Cols("auto,*", 20, Qr.Image(PhoneServer.DeckUrl + "#" + PhoneServer.PairCode, 200), Ui.Rows("*,auto", 8, Ui.Scroll(p), off));
    }
}
