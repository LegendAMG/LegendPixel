using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
namespace LegendPixel;

/// <summary>Tous les réglages. Pour en ajouter un : une propriété ici, une ligne dans Island/SettingsWindow.cs.</summary>
public class Settings
{
    // Général
    public string Lang { get; set; } = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fr" ? "fr" : "en"; // celle de Windows la première fois
    public bool HideFromCapture { get; set; } = false;
    public string ReopenTab { get; set; } = "dernier";      // dernier | musique
    public bool Gpu { get; set; } = false;                  // dessiner avec la carte graphique (plus de RAM)
    public string LastTab { get; set; } = "music";
    /// <summary>Au départ il n'y a que l'essentiel : musique, presse-papiers, contrôles, widgets et appels. Le « + » de l'île ajoute les autres.</summary>
    public List<string> HiddenTabs { get; set; } = new() { "shelf", "lights", "keyboard", "launcher", "focus", "reminders", "calendar", "notifications", "auto", "captures", "games", "stream", "web", "deck" };
    public List<string> TabOrder { get; set; } = new();
    // Île
    public string Shape { get; set; } = "notch";            // notch | ile
    public string Edge { get; set; } = "haut";              // haut | gauche | droite
    public int Monitor { get; set; } = 0;                   // 0 = écran principal
    public bool EveryDisplay { get; set; } = false;
    public double OpenScale { get; set; } = 1;
    public bool SameSize { get; set; } = true;              // l'île ouverte garde la même taille sur tous les onglets
    public double Corner { get; set; } = 24;
    public double TopOffset { get; set; } = 8;              // seulement en forme d'île
    public double OpenDelay { get; set; } = 110;
    public double AnimSpeed { get; set; } = 1;
    public bool HideUntilHover { get; set; } = false;
    public bool SlimMax { get; set; } = true;               // fine bande au-dessus d'une fenêtre agrandie
    public string RestTab { get; set; } = "";               // "" = automatique, sinon le seul onglet montré par l'île fermée
    public string Rest { get; set; } = "heuredate";         // heuredate | heure | date | meteo | batterie | cpu | evenement | familier | rien
    public bool RestSongTitle { get; set; } = false;
    public string ClockFormat { get; set; } = "auto";       // auto | 24 | 12
    // Apparence
    public string Theme { get; set; } = "legend";
    public string Accent { get; set; } = "";
    public string Font { get; set; } = "Segoe UI Variable Text";
    public string Progress { get; set; } = "signal";        // signal | ligne | epaisse | vague | pixels | coeurs
    public string Visualizer { get; set; } = "pixels";      // pixels | barres | aucun
    public double GlassBlur { get; set; } = 4;
    public bool Effects { get; set; } = true;
    public bool CoverBackground { get; set; } = true;
    // Musique
    public string MusicFilter { get; set; } = "tout";       // tout | seulement | sauf
    public List<string> MusicApps { get; set; } = new();
    public bool Lyrics { get; set; } = false;
    // Presse-papiers
    public bool ClipEnabled { get; set; } = true;
    public double ClipMax { get; set; } = 60;
    public List<string> Snippets { get; set; } = new();
    public List<string> PinnedClips { get; set; } = new();
    // Étagère
    public List<string> Shelf { get; set; } = new();
    public bool CapturesOnShelf { get; set; } = true;
    // Téléphone
    public bool DeckOn { get; set; } = false;
    public int PhonePort { get; set; } = 47810;
    public Dictionary<string, string> DeckPhones { get; set; } = new(); // empreinte du jeton -> nom
    // Widgets
    public List<string> IslandWidgets { get; set; } = new() { "clock", "weather", "stats", "todo", "week", "battery" };
    public List<DeskWidget> Desk { get; set; } = new();
    public bool DeskLocked { get; set; } = false;
    public string City { get; set; } = "";
    public double Lat { get; set; }
    public double Lon { get; set; }
    public bool Fahrenheit { get; set; } = false;
    public List<string> WorldClocks { get; set; } = new() { "America/New_York", "Asia/Tokyo", "Europe/London" };
    public List<TodoItem> Todos { get; set; } = new();
    public string Note { get; set; } = "";
    public string PhotoFolder { get; set; } = "";
    public string CountdownName { get; set; } = "Nouvel An";
    public DateTime CountdownDate { get; set; } = new(DateTime.Now.Year + 1, 1, 1);
    public string PingHost { get; set; } = "1.1.1.1";
    public string Website { get; set; } = "";
    public string Currencies { get; set; } = "EUR,USD,GBP,CHF";
    public List<string> Stocks { get; set; } = new();
    public string BigText { get; set; } = "LEGEND";
    public string DayClockColor { get; set; } = "#FFFFFF";
    public bool NetMbps { get; set; } = true;
    // Focus
    public double FocusMin { get; set; } = 25;
    public double BreakMin { get; set; } = 5;
    // Rappels et calendrier
    public List<Reminder> Reminders { get; set; } = new();
    public bool Chime { get; set; } = true;
    public string CalendarUrl { get; set; } = "";            // chiffré
    // Appels
    public List<string> SensorIgnore { get; set; } = new();
    public bool MicWarn { get; set; } = true;
    public string DiscordId { get; set; } = "";
    public string DiscordSecret { get; set; } = "";          // chiffrés
    public string DiscordToken { get; set; } = "";
    public string DiscordRefresh { get; set; } = "";
    public DateTime DiscordUntil { get; set; }
    // Notifications
    public bool NotifOn { get; set; } = false;
    public bool OwnNotif { get; set; } = true;               // cache les bannières de Windows quand l'île montre déjà les notifications
    public double NotifSeconds { get; set; } = 5;
    public bool NotifClock { get; set; } = false;
    public List<string> NotifMuted { get; set; } = new();
    // Jeux
    public string Fullscreen { get; set; } = "jeu";          // jeu | bande | cacher
    public bool StripEveryApp { get; set; } = false;
    public bool StripAlways { get; set; } = false;
    public bool StripFps { get; set; } = true;
    public bool FpsAsk { get; set; } = true;                  // proposer le compteur au début d'un jeu
    public bool StripCpu { get; set; } = true;
    public bool StripGpu { get; set; } = true;
    public bool StripRam { get; set; } = true;
    public bool StripTemp { get; set; } = true;
    public bool StripNet { get; set; } = false;
    public bool StripGraph { get; set; } = false;
    public bool StripBackground { get; set; } = true;
    // Stream
    public string Twitch { get; set; } = "";
    public string YouTube { get; set; } = "";
    public bool Obs { get; set; } = false;
    public double ObsPort { get; set; } = 4455;
    public string ObsPassword { get; set; } = "";            // chiffré
    // Web
    public List<string> Sites { get; set; } = new() { "https://music.youtube.com", "https://www.youtube.com", "https://open.spotify.com" };
    public string ExtensionFolder { get; set; } = "";
    public double DrawerWidth { get; set; } = 900;
    public double DrawerHeight { get; set; } = 620;
    // Clavier lumineux
    public string KbColor { get; set; } = "#FFFFFF";
    public int KbMode { get; set; } = 0;
    public int KbSpeed { get; set; } = 1;
    // Lanceur
    public List<string> Pinned { get; set; } = new();
    public List<string> Recent { get; set; } = new();
    // Contrôles
    public double NightStrength { get; set; } = 0.5;
    public bool VolumePopup { get; set; } = true;
    public bool OwnOsd { get; set; } = true;                 // nos jauges de son, luminosité et mode à la place de celles de Windows
    public bool LockPopup { get; set; } = true;
    // Captures
    public bool OwnSnip { get; set; } = true;                // Impr. écran et Win+Maj+S ouvrent notre outil
    public string SnipKind { get; set; } = "zone";           // zone | fenetre | libre
    public string CaptureFolder { get; set; } = "";
    public bool RecordMic { get; set; } = false;
    public bool RecordSystem { get; set; } = true;
    // Barre des tâches
    public bool Taskbar { get; set; } = false;
    public string TaskbarEdge { get; set; } = "bas";         // bas | gauche | droite
    public double TaskbarSize { get; set; } = 100;           // taille en %, de 70 à 160
    public bool TaskbarFloating { get; set; } = false;
    public bool TaskbarEveryScreen { get; set; } = true;
    public bool TaskbarSame { get; set; } = true;            // toutes les applis sur chaque écran, sinon seulement celles de l'écran
    public bool TaskbarAutoHide { get; set; } = false;        // s'efface quand une fenêtre est agrandie
    public bool TaskbarDock { get; set; } = true;
    public bool TaskbarPreviews { get; set; } = true;
    public bool OwnStart { get; set; } = true;
    public bool OwnQuick { get; set; } = true;
    public bool WinKey { get; set; } = true;
    public List<string> TaskbarPins { get; set; } = null;    // null = reprend les épingles de Windows
    public string AltTab { get; set; } = "non";              // non | anneau | eventail | flip3d
    // Fond vidéo
    public string Wallpaper { get; set; } = "";
    public double WpHue { get; set; } = 0;
    public double WpSat { get; set; } = 1;
    public double WpBright { get; set; } = 1;
    public double WpContrast { get; set; } = 1;
    public bool WpBattery { get; set; } = true;
    // Lumières
    public bool LightsBadge { get; set; } = true;           // témoin discret pendant la synchronisation
    // Auto Keyboard
    public int ClickMs { get; set; } = 1000;                // délai entre deux clics
    public string ClickButton { get; set; } = "gauche";      // gauche | droit | milieu
    // Raccourcis
    public Dictionary<string, string> Hotkeys { get; set; } = new()
    {
        ["mic"] = "Ctrl+Alt+M", ["open"] = "Ctrl+Alt+Space", ["clipboard"] = "Ctrl+Alt+V", ["snip"] = "Ctrl+Alt+S", ["record"] = "Ctrl+Alt+R", ["launcher"] = "Ctrl+Alt+L", ["click"] = "F6"
    };

    // ------------------------------------------------------------------ mécanique
    public static Settings Now { get; private set; } = new();
    public static bool First;                              // tout premier lancement
    public static event Action Changed;
    public static string Dir = Environment.GetEnvironmentVariable("LEGENDPIXEL_DATA") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".legendpixel");
    static string File1 => Path.Combine(Dir, "settings.json");
    static readonly JsonSerializerOptions opt = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    static DispatcherTimer saver;

    public static void Load()
    {
        Directory.CreateDirectory(Dir); First = !File.Exists(File1);
        foreach (var f in new[] { File1, File1 + ".bak" })
            try { if (File.Exists(f)) { Now = JsonSerializer.Deserialize<Settings>(File.ReadAllText(f)) ?? new(); Now.Hotkeys.TryAdd("click", "F6"); return; } } catch (Exception e) { Log.Write("Réglages illisibles : " + e.Message); }
    }
    /// <summary>À appeler après toute modification : enregistre, et prévient l'interface si notify.</summary>
    public static void Touch(bool notify = true)
    {
        if (saver == null) { saver = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) }; saver.Tick += (_, _) => { saver.Stop(); Flush(); }; }
        saver.Stop(); saver.Start();
        if (notify) Changed?.Invoke();
    }
    public static void Flush()
    {
        try
        {
            var tmp = File1 + ".tmp"; File.WriteAllText(tmp, JsonSerializer.Serialize(Now, opt));
            if (File.Exists(File1)) File.Replace(tmp, File1, File1 + ".bak"); else File.Move(tmp, File1);
        }
        catch (Exception e) { Log.Write("Enregistrement : " + e.Message); }
    }
    public static string Protect(string s) => string.IsNullOrEmpty(s) ? "" : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(s), null, DataProtectionScope.CurrentUser));
    public static string Unprotect(string s) { try { return string.IsNullOrEmpty(s) ? "" : Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(s), null, DataProtectionScope.CurrentUser)); } catch { return ""; } }
}
public class DeskWidget { public string Id { get; set; } public double X { get; set; } public double Y { get; set; } public double Scale { get; set; } = 1; }
public class TodoItem { public string Text { get; set; } public bool Done { get; set; } }
public class Reminder { public string Text { get; set; } public DateTime When { get; set; } public string Repeat { get; set; } = ""; public bool Ringing; }

public static class Log
{
    static readonly object l = new();
    public static void Write(string s) { try { lock (l) { Directory.CreateDirectory(Settings.Dir); var f = Path.Combine(Settings.Dir, "log.txt"); if (File.Exists(f) && new FileInfo(f).Length > 500_000) File.Delete(f); File.AppendAllText(f, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {s}\n"); } } catch { } }
    /// <summary>Lance une tâche sans jamais faire tomber l'application.</summary>
    public static async void Run(Func<Task> t, string what = "") { try { await t(); } catch (OperationCanceledException) { } catch (Exception e) { Write($"{what} : {e.GetType().Name} {e.Message}"); } }
    public static void Try(Action a, string what = "") { try { a(); } catch (Exception e) { Write($"{what} : {e.GetType().Name} {e.Message}"); } }
}

/// <summary>Traductions : le français est dans le code, les autres langues dans lang/xx.json.</summary>
public static class L
{
    static Dictionary<string, string> map = new();
    public static void Load(string lang)
    {
        map = new();
        var f = Path.Combine(AppContext.BaseDirectory, "lang", lang + ".json");
        if (lang != "fr" && File.Exists(f)) Log.Try(() => map = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(f)), "langue");
    }
    public static string T(string s) => s != null && map.TryGetValue(s, out var t) ? t : s;
    public static System.Globalization.CultureInfo Culture { get { try { return System.Globalization.CultureInfo.CreateSpecificCulture(Settings.Now.Lang); } catch { return System.Globalization.CultureInfo.CurrentCulture; } } }
    public static string Hour(DateTime d, bool sec = false)
    {
        var cur = System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat;
        return d.ToString(Settings.Now.ClockFormat switch { "12" => sec ? "h:mm:ss tt" : "h:mm tt", "24" => sec ? "HH:mm:ss" : "HH:mm", _ => sec ? cur.LongTimePattern : cur.ShortTimePattern }, System.Globalization.CultureInfo.InvariantCulture);
    }
}
