using System.Globalization;
using System.Net.NetworkInformation;
using System.Windows.Shapes;
namespace LegendPixel;

// Chaque classe = un widget. Copie-en une, change Id, Title et Build : il apparaît tout seul dans la liste.

static class Wg
{
    public static StackPanel Mid(params UIElement[] c) { var s = Ui.Stack(Orientation.Vertical, 2, c); s.VerticalAlignment = VerticalAlignment.Center; return s; }
    public static TextBlock Big(string s = "", double z = 28) => Ui.Text(s, z, "Fg", true);
    public static Brush Own => new SolidColorBrush(Theme.C(Settings.Now.DayClockColor));
    /// <summary>Texte posé directement sur le fond d'écran : blanc avec une ombre douce.</summary>
    public static TextBlock Bare(string s, double z, bool bold = true) { var t = Ui.Text(s, z, "Fg", bold); t.Foreground = Own; t.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 10, ShadowDepth = 1, Opacity = .45 }; return t; }
    public static T Sub<T>(T e, Action a, Action<Action> add, Action<Action> rem) where T : FrameworkElement { void Run() => e.Dispatcher.BeginInvoke(() => Log.Try(a, "widget")); bool on = false; e.Loaded += (_, _) => { if (on) return; on = true; add(Run); Log.Try(a, "widget"); }; e.Unloaded += (_, _) => { if (on) { on = false; rem(Run); } }; return e; }
    public static FrameworkElement Need(string t) => Ui.Dim(t, 12, true);
    public static Grid Bar(double v) { var g = new Grid { Height = 6, Margin = new(0, 6, 0, 0) }; var a = new Border { CornerRadius = new(3) }; a.SetResourceReference(Border.BackgroundProperty, "Hover"); var b = new Border { CornerRadius = new(3), HorizontalAlignment = HorizontalAlignment.Left }; b.SetResourceReference(Border.BackgroundProperty, "Accent"); g.Children.Add(a); g.Children.Add(b); g.SizeChanged += (_, _) => b.Width = g.ActualWidth * Math.Clamp(v, 0, 1); return g; }
}

public class ClockWidget : Widget { public override string Id => "clock"; public override string Title => "Horloge"; public override FrameworkElement Build() { var a = Wg.Big("", 32); var b = Ui.Dim("", 12.5); return Ui.Live(Wg.Mid(a, b), 1000, () => { a.Text = L.Hour(DateTime.Now); b.Text = DateTime.Now.ToString("dddd d MMMM", L.Culture); }); } }

public class AnalogWidget : Widget
{
    public override string Id => "analog"; public override string Title => "Horloge à aiguilles"; public override bool Bare => true; public override double W => 150; public override double H => 150;
    class Face : FrameworkElement
    {
        protected override void OnRender(DrawingContext d)
        {
            double r = Math.Min(ActualWidth, ActualHeight) / 2; var c = new Point(ActualWidth / 2, ActualHeight / 2); var b = Wg.Own; var n = DateTime.Now; for (int i = 0; i < 12; i++) { double a = i * Math.PI / 6; d.DrawEllipse(b, null, new(c.X + Math.Sin(a) * r * .9, c.Y - Math.Cos(a) * r * .9), i % 3 == 0 ? 3 : 1.6, i % 3 == 0 ? 3 : 1.6); }
            void Hand(double a, double l, double w, Brush br) => d.DrawLine(new Pen(br, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, c, new(c.X + Math.Sin(a) * r * l, c.Y - Math.Cos(a) * r * l)); Hand((n.Hour % 12 + n.Minute / 60.0) * Math.PI / 6, .5, 5, b); Hand((n.Minute + n.Second / 60.0) * Math.PI / 30, .76, 3.5, b); Hand(n.Second * Math.PI / 30, .82, 1.5, Theme.B("Accent")); d.DrawEllipse(Theme.B("Accent"), null, c, 4, 4);
        }
    }
    public override FrameworkElement Build() { var f = new Face { MinHeight = 90 }; return Ui.Live(f, 1000, f.InvalidateVisual); }
}
public class DayClockWidget : Widget { public override string Id => "dayclock"; public override string Title => "Grand jour"; public override bool Bare => true; public override double W => 420; public override double H => 150; public override FrameworkElement Build() { var d = Wg.Bare("", 46); d.FontFamily = new("Segoe UI Black"); var s = Wg.Bare("", 16, false); d.TextAlignment = s.TextAlignment = TextAlignment.Center; var v = new Viewbox { Child = Wg.Mid(d, s), StretchDirection = StretchDirection.DownOnly }; return Ui.Live(v, 1000, () => { d.Text = string.Join(" ", DateTime.Now.ToString("dddd", L.Culture).ToUpper(L.Culture).ToCharArray()); s.Text = DateTime.Now.ToString("d MMMM yyyy", L.Culture) + "  —  " + L.Hour(DateTime.Now); }); } }
public class WorldWidget : Widget
{
    public override string Id => "world"; public override string Title => "Heures du monde"; public override double H => 130;
    public override FrameworkElement Build() { var rows = new List<(TextBlock t, TimeZoneInfo z)>(); var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; foreach (var id in Settings.Now.WorldClocks.Take(4)) try { var z = TimeZoneInfo.FindSystemTimeZoneById(id); var t = Ui.Text("", 14, "Fg", true); var g = Ui.Cols("*,auto", 8, Ui.Dim(id.Split('/')[^1].Replace('_', ' '), 12), t); g.Margin = new(0, 2, 0, 2); p.Children.Add(g); rows.Add((t, z)); } catch { } return Ui.Live(p, 5000, () => { foreach (var (t, z) in rows) t.Text = L.Hour(TimeZoneInfo.ConvertTime(DateTime.Now, z)); }); }
}
public class WeatherWidget : Widget
{
    public override string Id => "weather"; public override string Title => "Météo"; public override double W => 260;
    public override FrameworkElement Build()
    {
        if (!Weather.HasCity) return Wg.Need(T("Choisis ta ville dans Réglages > Widgets.")); var c = new ContentControl { Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Center };
        return Wg.Sub(c, () => { Weather.Refresh(); if (!Weather.Ready) { c.Content = Ui.Dim(Settings.Now.City + "..."); return; } var days = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 6, 0, 0) }; foreach (var d in Weather.Days.Skip(1).Take(4)) { var x = Ui.Stack(Orientation.Vertical, 0, Ui.Dim(d.D.ToString("ddd", L.Culture), 10), Ui.Text(Weather.Emoji(d.Code), 13), Ui.Dim($"{d.Max:0}°", 10.5)); x.Margin = new(0, 0, 12, 0); days.Children.Add(x); } c.Content = Wg.Mid(Ui.Stack(Orientation.Horizontal, 8, Wg.Big($"{Weather.Temp:0}°", 26), Ui.Text(Weather.Emoji(Weather.Code, Weather.IsDay), 20), Ui.Stack(Orientation.Vertical, 0, Ui.Text(Settings.Now.City, 12), Ui.Dim(Weather.Words(Weather.Code), 11))), days); }, a => Weather.Changed += a, a => Weather.Changed -= a);
    }
}
public class PlainWeatherWidget : Widget { public override string Id => "plainweather"; public override string Title => "Météo épurée"; public override bool Bare => true; public override FrameworkElement Build() { var t = Wg.Bare("", 40); var s = Wg.Bare(Weather.HasCity ? "" : T("Choisis ta ville"), 14, false); return Wg.Sub(Wg.Mid(t, s), () => { Weather.Refresh(); if (Weather.Ready) { t.Text = $"{Weather.Temp:0}° {Weather.Emoji(Weather.Code, Weather.IsDay)}"; s.Text = Settings.Now.City + " · " + Weather.Words(Weather.Code); } }, a => Weather.Changed += a, a => Weather.Changed -= a); } }
public class AirWidget : Widget { public override string Id => "air"; public override string Title => "Qualité de l'air"; public override FrameworkElement Build() { if (!Weather.HasCity) return Wg.Need(T("Choisis ta ville dans Réglages > Widgets.")); var a = Wg.Big("–"); var b = Ui.Dim(""); return Wg.Sub(Wg.Mid(Ui.Dim(T("Qualité de l'air")), a, b), () => { Weather.RefreshAir(); if (Weather.Aqi > 0) { int q = Weather.Aqi; a.Text = q + " · " + T(q <= 20 ? "Bon" : q <= 40 ? "Correct" : q <= 60 ? "Moyen" : q <= 80 ? "Mauvais" : "Très mauvais"); a.FontSize = 18; b.Text = $"PM2.5 {Weather.Pm25:0.#} · PM10 {Weather.Pm10:0.#}"; } }, x => Weather.Changed += x, x => Weather.Changed -= x); } }
public class SunWidget : Widget
{
    public override string Id => "sun"; public override string Title => "Soleil et lune";
    public override FrameworkElement Build() { double age = ((DateTime.UtcNow - new DateTime(2000, 1, 6, 18, 14, 0)).TotalDays % 29.530588853 + 29.53) % 29.53; string[] n = { "Nouvelle lune", "Premier croissant", "Premier quartier", "Gibbeuse croissante", "Pleine lune", "Gibbeuse décroissante", "Dernier quartier", "Dernier croissant" }, e = { "🌑", "🌒", "🌓", "🌔", "🌕", "🌖", "🌗", "🌘" }; int i = (int)(age / 29.53 * 8 + .5) % 8; var s = Ui.Text("", 13); return Wg.Sub(Wg.Mid(Ui.Stack(Orientation.Horizontal, 8, Ui.Text(e[i], 24), Ui.Text(T(n[i]), 13, "Fg", true)), s), () => { Weather.Refresh(); s.Text = Weather.Ready ? $"↑ {L.Hour(Weather.Sunrise)}   ↓ {L.Hour(Weather.Sunset)}" : ""; }, a => Weather.Changed += a, a => Weather.Changed -= a); }
}
public class TodoWidget : Widget
{
    public override string Id => "todo"; public override string Title => "À faire"; public override double H => 170;
    public override FrameworkElement Build()
    {
        var p = new StackPanel(); var l = Settings.Now.Todos; TextBox b = null; b = Ui.Input(T("Ajouter une tâche"), "", v => { if (v.Trim() == "") return; l.Add(new() { Text = v.Trim() }); b.Text = ""; Settings.Touch(); Draw(); }); b.FontSize = 12; b.Padding = new(6, 3, 6, 3);
        void Draw() { p.Children.Clear(); foreach (var t in l.OrderBy(t => t.Done).ToList()) { var tt = t; var tx = Ui.Text(t.Text, 12.5); tx.Margin = new(8, 0, 0, 0); if (t.Done) { tx.TextDecorations = TextDecorations.Strikethrough; tx.Opacity = .5; } var r = Ui.Cols("auto,*,auto", 0, Ui.Icon(t.Done ? "" : "", 14, t.Done ? "Accent" : "Fg2"), tx, Ui.IconBtn("", () => { l.Remove(tt); Settings.Touch(); Draw(); }, null, 8, false, 20)); r.Background = Brushes.Transparent; Ui.Click(r, () => { tt.Done = !tt.Done; Settings.Touch(); Draw(); }); p.Children.Add(r); } }
        Draw(); var sc = Ui.Scroll(p); sc.MaxHeight = 260; return Ui.Rows("auto,*", 6, b, sc);
    }
}
public class NoteWidget : Widget { public override string Id => "note"; public override string Title => "Note rapide"; public override double H => 150; public override FrameworkElement Build() { var t = Ui.Input(T("Écris ici..."), Settings.Now.Note, null, v => { Settings.Now.Note = v; Settings.Touch(false); }); t.AcceptsReturn = true; t.TextWrapping = TextWrapping.Wrap; t.VerticalContentAlignment = VerticalAlignment.Top; t.MinHeight = 80; return t; } }
public class PhotosWidget : Widget
{
    public override string Id => "photos"; public override string Title => "Photos"; public override double H => 150;
    public override FrameworkElement Build()
    {
        var d = Settings.Now.PhotoFolder; if (!Directory.Exists(d)) return Wg.Need(T("Choisis un dossier dans Réglages > Widgets.")); var b = new Border { CornerRadius = new(10), MinHeight = 90 }; var f = Directory.EnumerateFiles(d).Where(x => x.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || x.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || x.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)).Take(500).ToArray(); if (f.Length == 0) return Wg.Need(T("Aucune photo dans ce dossier."));
        return Ui.Live(b, 15000, () => { var i = new BitmapImage(); i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.DecodePixelWidth = 480; i.UriSource = new(f[Random.Shared.Next(f.Length)]); i.EndInit(); i.Freeze(); b.Background = new ImageBrush(i) { Stretch = Stretch.UniformToFill }; b.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(.2, 1, TimeSpan.FromMilliseconds(400))); });
    }
}
public class BatteryWidget : Widget
{
    public override string Id => "battery"; public override string Title => "Batteries";
    public override FrameworkElement Build()
    {
        var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; void Row(string n, int v, string g) { var r = Ui.Cols("auto,*,auto", 8, Ui.Icon(g, 14, v < 20 ? "Accent" : "Fg"), Ui.Text(n, 12), Ui.Text(v + " %", 13, "Fg", true)); r.Margin = new(0, 3, 0, 3); p.Children.Add(r); }
        return Ui.Live(p, 60000, () =>
        {
            p.Children.Clear(); if (Power.Percent is { } v) Row("PC" + (Power.Plugged ? " ⚡" : Power.Minutes > 0 ? $" · {Power.Minutes / 60} h {Power.Minutes % 60:00}" : ""), v, Power.Glyph);
            // appareils Bluetooth : Windows publie leur niveau de charge avec les propriétés de l'appareil
            Log.Run(async () => { const string K = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2", C = "System.Devices.Connected"; var l = await Windows.Devices.Enumeration.DeviceInformation.FindAllAsync("System.Devices.DevObjectType:=5 AND " + C + ":=System.StructuredQueryType.Boolean#True", new[] { K, C }, Windows.Devices.Enumeration.DeviceInformationKind.AssociationEndpoint); var seen = new HashSet<string>(); foreach (var d in l) if (d.Properties.TryGetValue(K, out var o) && o is byte b && seen.Add(d.Name)) Row(d.Name, b, ""); if (p.Children.Count == 0) p.Children.Add(Ui.Dim(T("Aucune batterie détectée."))); }, "Batteries");
        });
    }
}
public class TimerWidget : Widget { public override string Id => "timer"; public override string Title => "Minuteur"; public override FrameworkElement Build() { var f = Module.Get<FocusModule>(); var t = Wg.Big("", 28); var b = Ui.Stack(Orientation.Horizontal, 5, new[] { 5, 10, 25 }.Select(m => (UIElement)Ui.Chip(m + "", false, () => f.Begin(m))).ToArray()); b.Children.Add(Ui.IconBtn("", f.Reset, T("Arrêter"), 11, false, 26)); return Ui.Live(Wg.Mid(t, b), 500, () => { var s = FocusModule.Running ? FocusModule.End - DateTime.Now : FocusModule.Left; t.Text = Ui.Dur(s > TimeSpan.Zero ? s : TimeSpan.Zero); }); } }
public class StatsWidget : Widget
{
    public override string Id => "stats"; public override string Title => "État du PC";
    public override FrameworkElement Build()
    {
        var v = new TextBlock[4]; var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; string[] n = { "CPU", "GPU", "RAM", T("Réseau") }; for (int i = 0; i < 4; i++) { v[i] = Ui.Text("–", 12.5, "Fg", true); var g = Ui.Cols("*,auto", 8, Ui.Dim(n[i], 12), v[i]); g.Margin = new(0, 1.5, 0, 1.5); p.Children.Add(g); }
        void Up() { v[0].Text = $"{Stats.Cpu:0} %" + (Stats.CpuTemp > 0 ? $" · {Stats.CpuTemp:0}°" : ""); v[1].Text = $"{Stats.Gpu:0} %" + (Stats.GpuTemp > 0 ? $" · {Stats.GpuTemp:0}°" : ""); v[2].Text = $"{Stats.Ram:0} %"; v[3].Text = "↓ " + Stats.Net(Stats.Down); } bool on = false; p.Loaded += (_, _) => { if (on) return; on = true; Stats.Use(); Stats.Changed += Up; }; p.Unloaded += (_, _) => { if (!on) return; on = false; Stats.Changed -= Up; Stats.Release(); }; return p;
    }
}
public class PingWidget : Widget { public override string Id => "ping"; public override string Title => "Ping"; public override FrameworkElement Build() { var t = Wg.Big("–"); var sp = new Spark(40) { Height = 26, Max = 120 }; return Ui.Live(Wg.Mid(Ui.Dim("Ping · " + Settings.Now.PingHost), t, sp), 3000, () => Log.Run(async () => { using var p = new Ping(); var r = await p.SendPingAsync(Settings.Now.PingHost, 2000); t.Text = r.Status == IPStatus.Success ? r.RoundtripTime + " ms" : T("Hors ligne"); sp.Add(r.Status == IPStatus.Success ? r.RoundtripTime : 120); }, "Ping")); } }
public class SiteWidget : Widget { public override string Id => "site"; public override string Title => "Site en ligne ?"; public override FrameworkElement Build() { var u = Settings.Now.Website; if (!Uri.TryCreate(u, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) return Wg.Need(T("Ajoute une adresse https:// dans Réglages > Widgets.")); var t = Wg.Big("–", 20); var s = Ui.Dim(""); return Ui.Live(Wg.Mid(Ui.Dim(uri.Host), t, s), 60000, () => Log.Run(async () => { var w = System.Diagnostics.Stopwatch.StartNew(); try { using var r = await Web.Http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead); t.Text = (int)r.StatusCode < 400 ? T("En ligne") : T("Erreur") + " " + (int)r.StatusCode; s.Text = w.ElapsedMilliseconds + " ms"; } catch { t.Text = T("Hors ligne"); s.Text = L.Hour(DateTime.Now); } })); } }
public class PlayTimeWidget : Widget { public override string Id => "playtime"; public override string Title => "Temps de jeu"; public override FrameworkElement Build() { var t = Wg.Big("", 24); var s = Ui.Dim(""); return Ui.Live(Wg.Mid(Ui.Dim(T("Joué aujourd'hui")), t, s), 30000, () => { Games.Mark(); var x = TimeSpan.FromSeconds(Games.TodayGames.Values.Sum()); t.Text = $"{(int)x.TotalHours} h {x.Minutes:00}"; s.Text = Games.TodayGames.OrderByDescending(a => a.Value).Select(a => a.Key).FirstOrDefault() ?? ""; }); } }
public class ScreenTimeWidget : Widget { public override string Id => "screentime"; public override string Title => "Temps d'écran"; public override double H => 140; public override FrameworkElement Build() { var t = Wg.Big("", 22); var p = new StackPanel(); return Ui.Live(Wg.Mid(Ui.Dim(T("Temps d'écran aujourd'hui")), t, p), 30000, () => { Games.Mark(); var x = TimeSpan.FromSeconds(Games.Today.Values.Sum()); t.Text = $"{(int)x.TotalHours} h {x.Minutes:00}"; p.Children.Clear(); foreach (var a in Games.Today.OrderByDescending(a => a.Value).Take(3)) p.Children.Add(Ui.Cols("*,auto", 6, Ui.Dim(a.Key, 11), Ui.Dim($"{a.Value / 60:0} min", 11))); }); } }
public class CountdownWidget : Widget { public override string Id => "countdown"; public override string Title => "Compte à rebours"; public override FrameworkElement Build() { var t = Wg.Big("", 26); var s = Ui.Dim(""); return Ui.Live(Wg.Mid(Ui.Dim(Settings.Now.CountdownName), t, s), 1000, () => { var d = Settings.Now.CountdownDate - DateTime.Now; if (d < TimeSpan.Zero) { t.Text = T("C'est arrivé !"); s.Text = ""; } else { t.Text = $"{(int)d.TotalDays} " + T("jours"); s.Text = $"{d.Hours:00}:{d.Minutes:00}:{d.Seconds:00}"; } }); } }
public class CurrencyWidget : Widget { public override string Id => "currency"; public override string Title => "Devises"; public override double H => 140; public override FrameworkElement Build() { var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; p.Children.Add(Ui.Dim("...")); return Ui.Live(p, 3600000, () => Log.Run(async () => { var c = Settings.Now.Currencies.ToUpper().Split(',', ' ').Where(x => x.Length == 3 && x.All(char.IsAsciiLetter)).ToArray(); if (c.Length < 2) return; var j = (await Web.Json("https://open.er-api.com/v6/latest/" + c[0], 180)).GetProperty("rates"); p.Children.Clear(); p.Children.Add(Ui.Dim("1 " + c[0] + " =")); foreach (var x in c.Skip(1).Take(5)) if (j.TryGetProperty(x, out var v)) p.Children.Add(Ui.Cols("*,auto", 6, Ui.Dim(x, 12), Ui.Text(v.GetDouble().ToString("#,0.####", L.Culture), 13, "Fg", true))); }, "Devises")); } }
public class StocksWidget : Widget
{
    public override string Id => "stocks"; public override string Title => "Bourse"; public override double H => 140;
    public override FrameworkElement Build() { if (Settings.Now.Stocks.Count == 0) return Wg.Need(T("Ajoute des symboles (AAPL, BTC-USD) dans Réglages > Widgets.")); var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; return Ui.Live(p, 300000, () => Log.Run(async () => { var rows = new List<UIElement>(); foreach (var s in Settings.Now.Stocks.Take(6)) try { var m = (await Web.Json("https://query1.finance.yahoo.com/v8/finance/chart/" + Uri.EscapeDataString(s) + "?range=1d&interval=1d", 4)).GetProperty("chart").GetProperty("result")[0].GetProperty("meta"); double v = m.GetProperty("regularMarketPrice").GetDouble(), o = m.TryGetProperty("chartPreviousClose", out var q) ? q.GetDouble() : v, d = (v - o) / o * 100; var dt = Ui.Text($"{d:+0.0;-0.0} %", 11); dt.Foreground = d >= 0 ? Brushes.MediumSeaGreen : Brushes.IndianRed; rows.Add(Ui.Cols("*,auto,56", 6, Ui.Dim(s, 12), Ui.Text(v.ToString("#,0.##", L.Culture), 12.5, "Fg", true), dt)); } catch { rows.Add(Ui.Dim(s + " · " + T("indisponible"), 12)); } p.Children.Clear(); foreach (var r in rows) p.Children.Add(r); }, "Bourse")); }
}
public class CalcWidget : Widget { public override string Id => "calc"; public override string Title => "Calculatrice"; public override FrameworkElement Build() { var r = Wg.Big("0", 22); var b = Ui.Input("12*(3+4)", "", _ => Ui.CopyText(r.Text), v => r.Text = AppList.Calc(v) is { } x ? AppList.Num(x) : v == "" ? "0" : "…"); return Wg.Mid(r, b); } }
public class ProgressWidget : Widget { public override string Id => "progress"; public override string Title => "Jour et année"; public override FrameworkElement Build() { var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; return Ui.Live(p, 60000, () => { var n = DateTime.Now; double d = n.TimeOfDay.TotalDays, y = (n.DayOfYear - 1 + d) / (DateTime.IsLeapYear(n.Year) ? 366 : 365); p.Children.Clear(); void R(string t, double v) { p.Children.Add(Ui.Cols("*,auto", 6, Ui.Dim(t), Ui.Text($"{v * 100:0} %", 12, "Fg", true))); p.Children.Add(Wg.Bar(v)); } R(T("Journée"), d); R(n.Year + "", y); }); } }
public class WeekWidget : Widget
{
    public override string Id => "week"; public override string Title => "Semaine"; public override double W => 260;
    public override FrameworkElement Build() { var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; return Ui.Live(p, 60000, () => { p.Children.Clear(); var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 7 }; var m = DateTime.Today.AddDays(-((int)DateTime.Today.DayOfWeek + 6) % 7); for (int i = 0; i < 7; i++) { var d = m.AddDays(i); bool t = d == DateTime.Today; var n = Ui.Text(d.Day + "", 12.5, t ? "OnAccent" : "Fg", true); n.TextAlignment = TextAlignment.Center; var b = new Border { Child = n, CornerRadius = new(8), Width = 26, Height = 24 }; if (t) b.SetResourceReference(Border.BackgroundProperty, "Accent"); var l = Ui.Dim(d.ToString("ddd", L.Culture)[..1].ToUpper(), 10); l.TextAlignment = TextAlignment.Center; g.Children.Add(Ui.Stack(Orientation.Vertical, 2, l, b)); } p.Children.Add(g); var e = CalendarModule.Next(); var x = Ui.Dim(e != null ? L.Hour(e.Start) + " · " + e.Title : T("Rien de prévu."), 11.5); x.Margin = new(0, 8, 0, 0); p.Children.Add(x); }); }
}
public class CoverWidget : Widget
{
    public override string Id => "cover"; public override string Title => "Pochette"; public override double W => 170; public override double H => 170;
    public override FrameworkElement Build() { var b = new Border { CornerRadius = new(12), MinHeight = 100 }; var t = Ui.Text("", 12.5, "Fg", true); var a = Ui.Dim("", 11); Ui.Click(b, Media.PlayPause); return Wg.Sub(Ui.Rows("*,auto,auto", 3, b, t, a), () => { var m = Media.Now; if (m?.Cover != null) b.Background = new ImageBrush(m.Cover) { Stretch = Stretch.UniformToFill }; else b.SetResourceReference(Border.BackgroundProperty, "Hover"); t.Text = m?.Title ?? T("Rien en lecture"); a.Text = m?.Artist ?? ""; }, x => Media.Changed += x, x => Media.Changed -= x); }
}
public class VinylWidget : Widget
{
    public override string Id => "vinyl"; public override string Title => "Vinyle"; public override bool Bare => true; public override double W => 170; public override double H => 170;
    public override FrameworkElement Build()
    {
        var g = new Grid { RenderTransformOrigin = new(.5, .5) }; var rot = new RotateTransform(); g.RenderTransform = rot; g.Children.Add(new Ellipse { Fill = new SolidColorBrush(Color.FromRgb(16, 16, 18)) }); foreach (var m in new[] { .06, .12, .18 }) { var r = new Ellipse { Stroke = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)), StrokeThickness = 1 }; g.Children.Add(r); g.SizeChanged += (_, _) => r.Margin = new(g.ActualWidth * m); } var l = new Ellipse(); g.Children.Add(l); g.SizeChanged += (_, _) => l.Margin = new(g.ActualWidth * .27); g.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = Brushes.Black }); bool? was = null; var v = new Viewbox { Child = g, MinHeight = 90 }; g.Width = g.Height = 160; Ui.Click(new Border(), () => { }); v.MouseLeftButtonUp += (_, _) => Media.PlayPause();
        return Wg.Sub(v, () => { var m = Media.Now; l.Fill = m?.Cover != null ? new ImageBrush(m.Cover) { Stretch = Stretch.UniformToFill } : Theme.B("Accent"); bool p = m?.Playing == true; if (p == was) return; was = p; if (p) { var a = new DoubleAnimation(rot.Angle, rot.Angle + 360, TimeSpan.FromSeconds(4)) { RepeatBehavior = RepeatBehavior.Forever }; Timeline.SetDesiredFrameRate(a, 24); rot.BeginAnimation(RotateTransform.AngleProperty, a); } else { var k = rot.Angle; rot.BeginAnimation(RotateTransform.AngleProperty, null); rot.Angle = k % 360; } }, x => Media.Changed += x, x => Media.Changed -= x);
    }
}
public class TextWidget : Widget { public override string Id => "text"; public override string Title => "Texte chromé"; public override bool Bare => true; public override double W => 340; public override FrameworkElement Build() { var t = new TextBlock { Text = Settings.Now.BigText, FontSize = 64, FontFamily = new("Segoe UI Black"), Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 12, ShadowDepth = 2, Opacity = .5 } }; var g = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(0, 1) }; (string c, double o)[] s = { ("#FFFFFF", 0), ("#C9D2E0", .35), ("#5B6577", .5), ("#EEF2F8", .56), ("#8A95A8", 1) }; foreach (var (c, o) in s) g.GradientStops.Add(new(Theme.C(c), o)); t.Foreground = g; return new Viewbox { Child = t }; } }
