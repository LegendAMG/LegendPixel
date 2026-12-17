using System.Text.Json;
namespace LegendPixel;

/// <summary>Un thème = un fichier dans themes/. Copie-en un, change les couleurs, relance.</summary>
public class Theme
{
    public string id { get; set; }
    public string name { get; set; }
    public string bg { get; set; } = "#FF000000";
    public string bg2 { get; set; } = "";        // si rempli : dégradé de bg vers bg2
    public string fg { get; set; } = "#FFFFFFFF";
    public string fg2 { get; set; } = "#99FFFFFF";
    public string accent { get; set; } = "#FFFFB53A";
    public string tile { get; set; } = "#14FFFFFF";
    public string hover { get; set; } = "#26FFFFFF";
    public string line { get; set; } = "#1FFFFFFF";
    public string menu { get; set; } = "#FF17171B";
    public bool glass { get; set; }
    public double refraction { get; set; } = 1;
    public string effect { get; set; } = "";     // coeurs | petales | etincelles | neige | chrome
    public string progress { get; set; } = "";   // force un style de barre

    public static List<Theme> All = new();
    public static Theme Now = new();
    public static event Action Changed;

    public static void LoadAll()
    {
        All.Clear();
        // themes/ à côté de l'application, puis tes thèmes perso dans .legendpixel/themes
        var dirs = new[] { Path.Combine(AppContext.BaseDirectory, "themes"), Path.Combine(Settings.Dir, "themes") };
        foreach (var d in dirs.Where(Directory.Exists)) foreach (var f in Directory.GetFiles(d, "*.json").OrderBy(x => x))
                Log.Try(() =>
                {
                    var t = JsonSerializer.Deserialize<Theme>(File.ReadAllText(f));
                    t.id = Path.GetFileNameWithoutExtension(f); // « 05-blanc » → « blanc »
                    if (char.IsDigit(t.id[0]) && t.id.Contains('-')) t.id = t.id[(t.id.IndexOf('-') + 1)..];
                    All.RemoveAll(a => a.id == t.id); All.Add(t);
                }, f);
    }
    public static Color C(string s) { try { return (Color)ColorConverter.ConvertFromString(s); } catch { return Colors.Magenta; } }
    public static void Apply()
    {
        Now = All.FirstOrDefault(t => t.id == Settings.Now.Theme) ?? All.FirstOrDefault() ?? new Theme();
        var r = Application.Current.Resources;
        void S(string k, string c) { var b = new SolidColorBrush(C(c)); b.Freeze(); r[k] = b; }
        S("Fg", Now.fg); S("Fg2", Now.fg2); S("Tile", Now.tile); S("Hover", Now.hover); S("Line", Now.line); S("Menu", Now.menu);
        var ac = C(string.IsNullOrEmpty(Settings.Now.Accent) ? Now.accent : Settings.Now.Accent);
        S("Accent", ac.ToString());
        S("OnAccent", (ac.R * 299 + ac.G * 587 + ac.B * 114) / 1000 > 140 ? "#FF111111" : "#FFFFFFFF");
        r["Bg"] = Background();
        r["UiFont"] = new FontFamily(Settings.Now.Font + ", Segoe UI");
        Changed?.Invoke();
    }
    static Brush Background()
    {
        if (string.IsNullOrEmpty(Now.bg2)) { var b = new SolidColorBrush(C(Now.bg)); b.Freeze(); return b; }
        var g = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, 1), SpreadMethod = GradientSpreadMethod.Reflect };
        Color a = C(Now.bg), c = C(Now.bg2);
        if (Now.effect != "chrome") { g.GradientStops.Add(new(a, 0)); g.GradientStops.Add(new(c, 1)); g.Freeze(); return g; }
        // métal liquide : des bandes claires et sombres qui glissent
        double[] p = { 0, .18, .3, .46, .6, .78, 1 };
        for (int i = 0; i < p.Length; i++) g.GradientStops.Add(new(i % 2 == 0 ? a : c, p[i]));
        g.EndPoint = new(.55, .5);
        if (Settings.Now.Effects)
        {
            var tr = new TranslateTransform(); g.RelativeTransform = tr;
            var an = new DoubleAnimation(0, 1.1, TimeSpan.FromSeconds(9)) { RepeatBehavior = RepeatBehavior.Forever };
            Timeline.SetDesiredFrameRate(an, 24); tr.BeginAnimation(TranslateTransform.XProperty, an);
        }
        return g;
    }
    public static Brush B(string key) => Application.Current.Resources[key] as Brush ?? Brushes.Magenta;
    public static Color Accent => ((SolidColorBrush)B("Accent")).Color;
}
