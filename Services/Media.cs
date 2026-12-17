using Windows.Media.Control;
using MM = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
namespace LegendPixel;

public class Track
{
    public string Title = "", Artist = "", Album = "", App = "", AppName = "", CoverId = ""; public bool Playing, CanSeek, Shuffle; public ImageSource Cover; public Color Color = Colors.DimGray;
    public TimeSpan Length, At; public DateTimeOffset AtTime; public double Rate = 1;
    public TimeSpan Position { get { var p = At + (Playing ? (DateTimeOffset.Now - AtTime) * Rate : TimeSpan.Zero); return Length > TimeSpan.Zero && p > Length ? Length : p < TimeSpan.Zero ? TimeSpan.Zero : p; } }
}

/// <summary>La musique en cours dans n'importe quelle application (Spotify, navigateur, VLC...), par l'API multimédia de Windows.</summary>
public static class Media
{
    static MM man; static Session ses; static int version;
    public static Track Now { get; private set; }
    public static event Action Changed;
    /// <summary>Essais seulement : affiche un morceau inventé.</summary>
    public static void Show(Track t) { Now = t; Changed?.Invoke(); }
    public static void Start() => Log.Run(async () => { man = await MM.RequestAsync(); man.SessionsChanged += (_, _) => Pick(); man.CurrentSessionChanged += (_, _) => Pick(); Pick(); }, "Musique");
    static bool Allowed(string app) { var s = Settings.Now; bool hit = s.MusicApps.Any(a => app.Contains(a, StringComparison.OrdinalIgnoreCase)); return s.MusicFilter switch { "seulement" => hit, "sauf" => !hit, _ => true }; }
    public static void Pick() => Application.Current?.Dispatcher.BeginInvoke(() => Log.Try(() =>
    {
        if (man == null) return; var all = man.GetSessions().Where(x => Allowed(x.SourceAppUserModelId)).ToList(); var cur = man.GetCurrentSession();
        bool Plays(Session x) { try { return x.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing; } catch { return false; } }
        var n = all.FirstOrDefault(x => cur != null && x.SourceAppUserModelId == cur.SourceAppUserModelId && Plays(x)) ?? all.FirstOrDefault(Plays) ?? all.FirstOrDefault(x => x.SourceAppUserModelId == ses?.SourceAppUserModelId) ?? all.FirstOrDefault();
        if (ses != null) { ses.MediaPropertiesChanged -= P; ses.PlaybackInfoChanged -= B; ses.TimelinePropertiesChanged -= L2; }
        ses = n; if (n == null) { Now = null; Changed?.Invoke(); return; }
        n.MediaPropertiesChanged += P; n.PlaybackInfoChanged += B; n.TimelinePropertiesChanged += L2; Refresh(true);
    }, "Musique"));
    static void P(Session s, object e) => Refresh(true);
    static void B(Session s, object e) { Refresh(false); if (Now is { Playing: false }) Pick(); }
    static void L2(Session s, object e) => Refresh(false);
    static void Refresh(bool props) => Application.Current?.Dispatcher.BeginInvoke(() => Log.Run(async () =>
    {
        var s = ses; if (s == null) return; int v = props ? ++version : version; var old = Now; var t = new Track { App = s.SourceAppUserModelId, AppName = Name(s.SourceAppUserModelId) };
        if (props || old == null)
        {
            var p = await s.TryGetMediaPropertiesAsync(); if (v != version) return; t.Title = p.Title; t.Artist = string.IsNullOrEmpty(p.Artist) ? p.AlbumArtist : p.Artist; t.Album = p.AlbumTitle;
            if (old != null && old.Title == t.Title && old.Artist == t.Artist && old.Cover != null) { t.Cover = old.Cover; t.Color = old.Color; t.CoverId = old.CoverId; }
            if (p.Thumbnail != null) try
                {
                    using var st = await p.Thumbnail.OpenReadAsync(); using var ms = new MemoryStream(); await st.AsStreamForRead().CopyToAsync(ms); if (v != version) return; ms.Position = 0;
                    var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = 320; b.StreamSource = ms; b.EndInit(); b.Freeze(); t.Cover = b; t.Color = Average(b); t.CoverId = t.Title + t.Artist + ms.Length;
                }
                catch { }
        }
        else { t.Title = old.Title; t.Artist = old.Artist; t.Album = old.Album; t.Cover = old.Cover; t.Color = old.Color; t.CoverId = old.CoverId; }
        var i = s.GetPlaybackInfo(); t.Playing = i.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing; t.CanSeek = i.Controls.IsPlaybackPositionEnabled; t.Shuffle = i.IsShuffleActive == true; t.Rate = i.PlaybackRate ?? 1;
        var l = s.GetTimelineProperties(); t.Length = l.EndTime - l.StartTime; if (t.Length.TotalHours > 30) t.Length = TimeSpan.Zero; t.At = l.Position - l.StartTime; t.AtTime = l.LastUpdatedTime.Year > 2000 ? l.LastUpdatedTime : DateTimeOffset.Now;
        Now = t; Changed?.Invoke();
    }, "Musique"));
    static string Name(string id)
    {
        var s = id.Contains('!') ? id[..id.IndexOf('_')] : id; if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) s = s[..^4]; s = s.Split('.')[^1];
        return s.ToLowerInvariant() switch { "spotifymusic" or "spotify" => "Spotify", "chrome" => "Chrome", "msedge" => "Edge", "308046b0af4a39cb" or "firefox" => "Firefox", "zunemusic" => T("Lecteur multimédia"), "applemusicwin" => "Apple Music", "vlc" => "VLC", "brave" => "Brave", "opera" => "Opera", _ => s };
    }
    static Color Average(BitmapSource b)
    {
        var s = new FormatConvertedBitmap(new TransformedBitmap(b, new ScaleTransform(12.0 / b.PixelWidth, 12.0 / b.PixelHeight)), PixelFormats.Bgr32, null, 0); int w = s.PixelWidth, h = s.PixelHeight; var p = new int[w * h]; s.CopyPixels(p, w * 4, 0); double R = 0, G = 0, B = 0, n = 0;
        foreach (var c in p) { double r = c >> 16 & 255, g = c >> 8 & 255, bl = c & 255, sat = Math.Max(r, Math.Max(g, bl)) - Math.Min(r, Math.Min(g, bl)) + 8; R += r * sat; G += g * sat; B += bl * sat; n += sat; } return Color.FromRgb((byte)(R / n), (byte)(G / n), (byte)(B / n));
    }
    /// <summary>Sans musique connue, envoie la touche Lecture du clavier : une appli ouverte mais silencieuse y répond.</summary>
    public static void PlayPause() { if (ses == null) Native.Key(0xB3); else Do(s => s.TryTogglePlayPauseAsync().AsTask()); }
    public static void Next() => Do(s => s.TrySkipNextAsync().AsTask());
    public static void Prev() => Do(s => s.TrySkipPreviousAsync().AsTask());
    public static void Shuffle() => Do(s => s.TryChangeShuffleActiveAsync(!(Now?.Shuffle ?? false)).AsTask());
    public static void Seek(TimeSpan t) { if (Now != null) { Now.At = t; Now.AtTime = DateTimeOffset.Now; } Do(s => s.TryChangePlaybackPositionAsync(t.Ticks).AsTask()); }
    static void Do(Func<Session, Task<bool>> f) => Log.Run(async () => { if (ses != null) await f(ses); }, "Musique");
    public static IEnumerable<(string id, string name)> Apps() { try { return man.GetSessions().Select(s => (s.SourceAppUserModelId, Name(s.SourceAppUserModelId))).Distinct().ToList(); } catch { return Array.Empty<(string, string)>(); } }

    // ------------------------------------------------------------------ paroles (LRCLIB, gratuit, seulement si activé)
    public record Line(TimeSpan At, string Text);
    static string lyricKey; static (List<Line> lines, bool synced) lyric;
    public static async Task<(List<Line> lines, bool synced)> Lyrics(Track t)
    {
        var key = t.Artist + "|" + t.Title; if (key == lyricKey) return lyric; string body = null, artist = t.Artist, title = t.Title;
        if (artist.EndsWith(" - Topic")) artist = artist[..^8]; title = System.Text.RegularExpressions.Regex.Replace(title, @"\s*[\(\[][^\)\]]*(official|officiel|video|clip|audio|lyrics|paroles|remaster)[^\)\]]*[\)\]]", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (title.Contains(" - ")) { var p = title.Split(" - ", 2); artist = p[0]; title = p[1]; }
        string q = $"artist_name={Uri.EscapeDataString(artist)}&track_name={Uri.EscapeDataString(title)}", plain = null; var list = new List<Line>();
        try { body = await Web.Get("https://lrclib.net/api/search?" + q); } catch (Exception e) { Log.Write("Paroles : " + e.Message); return (list, false); }
        System.Text.Json.JsonElement best = default; double d = 1e9;
        foreach (var e in System.Text.Json.JsonDocument.Parse(body).RootElement.EnumerateArray()) { double dd = Math.Abs((e.TryGetProperty("duration", out var du) && du.ValueKind == System.Text.Json.JsonValueKind.Number ? du.GetDouble() : 0) - t.Length.TotalSeconds) + (e.GetProperty("syncedLyrics").ValueKind == System.Text.Json.JsonValueKind.String ? 0 : 60); if (dd < d) { d = dd; best = e; } }
        if (d < 1e9)
        {
            if (best.GetProperty("syncedLyrics").GetString() is { } sy) foreach (var ln in sy.Split('\n')) { var m = System.Text.RegularExpressions.Regex.Match(ln, @"^\[(\d+):(\d+(?:\.\d+)?)\]\s*(.*)"); if (m.Success) list.Add(new(TimeSpan.FromSeconds(int.Parse(m.Groups[1].Value) * 60 + double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture)), m.Groups[3].Value.Trim())); }
            plain = best.GetProperty("plainLyrics").GetString();
        }
        bool synced = list.Count > 0; if (!synced && plain != null) list = plain.Split('\n').Select(x => new Line(TimeSpan.Zero, x)).ToList(); lyricKey = key; return lyric = (list, synced);
    }
}
