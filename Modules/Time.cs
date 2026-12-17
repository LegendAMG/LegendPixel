using System.Text.RegularExpressions;
namespace LegendPixel;

/// <summary>Minuteur de concentration (travail / pause), visible dans l'île fermée.</summary>
public class FocusModule : Module
{
    public override string Id => "focus"; public override string Title => "Focus"; public override string Icon => "\uE916"; public override int Order => 60; public override Size Size => new(460, 210);
    public static DateTime End; public static TimeSpan Left, Total; public static bool Running, Break; static int rounds; static readonly DispatcherTimer t = new();
    static TimeSpan Now => Running ? End - DateTime.Now is var d && d > TimeSpan.Zero ? d : TimeSpan.Zero : Left;
    public override void Start() => t.Tick += (_, _) => Finish();
    public void Begin(double min, bool brk = false) { Break = brk; Left = Total = TimeSpan.FromMinutes(min); Resume(); }
    public void Resume() { End = DateTime.Now + Left; Running = true; t.Interval = Left; t.Start(); Activities.Set(new("focus", Break ? "\uEC32" : "\uE916", () => Ui.Dur(Now), 50, Id)); Notify(); }
    public void Pause() { Left = Now; Running = false; t.Stop(); Activities.Set(new("focus", "\uE769", () => Ui.Dur(Now), 50, Id)); Notify(); }
    public void Reset() { Running = false; Total = Left = TimeSpan.Zero; t.Stop(); Activities.Clear("focus"); Notify(); }
    void Finish()
    {
        t.Stop(); bool was = Break; if (!was) rounds++; Reset(); RemindersModule.Ring();
        App.Say(new Toast { Id = "focus", Glyph = was ? "\uE916" : "\uEC32", Title = T(was ? "Pause terminée" : "Bien joué, c'est l'heure de la pause"), Text = $"{rounds} " + T("séances aujourd'hui"), Seconds = 30, Tab = Id, Buttons = { (T(was ? "Reprendre le travail" : "Commencer la pause"), () => Begin(was ? Settings.Now.FocusMin : Settings.Now.BreakMin, !was)), (T("Plus tard"), null) } });
    }
    public override FrameworkElement Build() => Rebuild(View);
    UIElement View()
    {
        var S = Settings.Now; if (Total == TimeSpan.Zero)
        {
            var big = Ui.Text($"{S.FocusMin:0} min", 40, "Fg", true); big.HorizontalAlignment = HorizontalAlignment.Center; var sl = Ui.Slide(S.FocusMin, 1, 120, v => { S.FocusMin = Math.Round(v); big.Text = $"{S.FocusMin:0} min"; Settings.Touch(false); }); sl.Width = 320; var presets = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            foreach (var m in new[] { 5, 10, 15, 25, 45, 60 }) { var mm = m; var c = Ui.Chip(m + "", false, () => Begin(mm)); c.Margin = new(3, 0, 3, 0); presets.Children.Add(c); } var go = Ui.IconText("\uE768", T("Démarrer"), () => Begin(S.FocusMin), true); go.HorizontalAlignment = HorizontalAlignment.Center; var col = Ui.Stack(Orientation.Vertical, 11, big, sl, presets, go); col.VerticalAlignment = VerticalAlignment.Center; return col;
        }
        var time = Ui.Text("", 46, "Fg", true); time.HorizontalAlignment = HorizontalAlignment.Center; var bar = new ProgressBar2 { Width = 340 }; Ui.Live(time, 250, () => { time.Text = Ui.Dur(Now); bar.Set(Total > TimeSpan.Zero ? 1 - Now / Total : 0); });
        var ctl = Ui.Stack(Orientation.Horizontal, 8, Running ? Ui.IconText("\uE769", T("Pause"), Pause, true) : Ui.IconText("\uE768", T("Reprendre"), Resume, true), Ui.Btn("+5 min", () => { Left = Now + TimeSpan.FromMinutes(5); Total += TimeSpan.FromMinutes(5); if (Running) Resume(); else Notify(); }), Ui.IconText("\uE71A", T("Arrêter"), Reset)); ctl.HorizontalAlignment = HorizontalAlignment.Center; var st = Ui.Dim(T(Break ? "Pause" : "Concentration"), 13); st.HorizontalAlignment = HorizontalAlignment.Center;
        var c2 = Ui.Stack(Orientation.Vertical, 7, st, time, bar, ctl); c2.VerticalAlignment = VerticalAlignment.Center; return c2;
    }
}

/// <summary>Rappels : « appeler Léa demain 18h30 », « pause dans 20 min ». Ils sonnent dans l'île, même par-dessus un jeu.</summary>
public class RemindersModule : Module
{
    public override string Id => "reminders"; public override string Title => "Rappels"; public override string Icon => "\uE787"; public override int Order => 70; public override Size Size => new(600, 280); static readonly DispatcherTimer t = new(); static System.Windows.Media.MediaPlayer snd;
    public override string Small() { var r = R.Where(x => !x.Ringing).OrderBy(x => x.When).FirstOrDefault(); return r == null ? null : Hour(r.When) + " " + (r.Text.Length > 22 ? r.Text[..22] + "…" : r.Text); }
    static List<Reminder> R => Settings.Now.Reminders; string repeat = "", err;
    public override void Start() { t.Tick += (_, _) => Check(); Arm(); Microsoft.Win32.SystemEvents.PowerModeChanged += (_, e) => { if (e.Mode == Microsoft.Win32.PowerModes.Resume) Application.Current?.Dispatcher.BeginInvoke(Check); }; }
    void Arm() { t.Stop(); var n = R.Where(r => !r.Ringing).Select(r => (DateTime?)r.When).Min(); if (n == null) return; var d = n.Value - DateTime.Now; t.Interval = d < TimeSpan.FromMilliseconds(50) ? TimeSpan.FromMilliseconds(50) : d > TimeSpan.FromHours(6) ? TimeSpan.FromHours(6) : d; t.Start(); }
    void Check()
    {
        foreach (var r in R.Where(r => !r.Ringing && r.When <= DateTime.Now.AddMilliseconds(200)).ToList())
        {
            r.Ringing = true; Ring(); void Snooze(int m) { Quiet(); r.When = DateTime.Now.AddMinutes(m); r.Ringing = false; Save(); }
            App.Say(new Toast { Id = "r" + r.GetHashCode(), Glyph = "\uEA8F", Title = r.Text, Text = Hour(r.When), Seconds = double.PositiveInfinity, Tab = Id, Buttons = { (T("Fait"), () => { Quiet(); Done(r); }), ("+5 min", () => Snooze(5)), ("+1 h", () => Snooze(60)) } });
        }
        Arm(); Notify();
    }
    void Done(Reminder r)
    {
        if (r.Repeat == "") R.Remove(r); else { do r.When = r.Repeat switch { "semaine" => r.When.AddDays(7), _ => r.When.AddDays(1) }; while (r.When <= DateTime.Now || r.Repeat == "ouvres" && r.When.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday); r.Ringing = false; } Save();
    }
    void Save() { Settings.Touch(false); Arm(); Notify(); }
    public static void Ring() { if (!Settings.Now.Chime) return; Log.Try(() => { snd = new(); snd.Open(new(@"C:\Windows\Media\Windows Notify Calendar.wav")); snd.Volume = .7; snd.Play(); }, "Sonnerie"); }
    static void Quiet() { snd?.Close(); snd = null; }
    public void Add(string text, DateTime when, string rep = "") { R.Add(new() { Text = text, When = when, Repeat = rep }); Save(); }

    /// <summary>Comprend « dans 10 min », « 18h30 », « demain 9h », « lundi 14:00 ».</summary>
    public static (string text, DateTime? when) Parse(string s)
    {
        DateTime n = DateTime.Now; DateTime? w = null; const RegexOptions I = RegexOptions.IgnoreCase; var m = Regex.Match(s, @"\b(?:dans|in)\s+(\d+)\s*(secondes?|s|minutes?|min|m|heures?|hours?|h|jours?|days?|j|d)\b", I);
        var hm = Regex.Match(s, @"\b(?:dans|in)\s+(\d+)\s*h\s*(\d{1,2})\b(?:\s*min)?", I); if (hm.Success) return (Clean(s.Remove(hm.Index, hm.Length)), n.AddMinutes(int.Parse(hm.Groups[1].Value) * 60 + int.Parse(hm.Groups[2].Value)));
        if (m.Success) { double v = double.Parse(m.Groups[1].Value); w = char.ToLower(m.Groups[2].Value[0]) switch { 's' => n.AddSeconds(v), 'm' => n.AddMinutes(v), 'h' => n.AddHours(v), _ => n.AddDays(v) }; return (Clean(s.Remove(m.Index, m.Length)), w); }
        DateTime day = n.Date; bool hasDay = false; m = Regex.Match(s, @"\b(après-demain|demain|tomorrow|aujourd'hui|today|ce soir|tonight)\b", I); int def = 9;
        if (m.Success) { hasDay = true; var v = m.Value.ToLower(); day = v is "demain" or "tomorrow" ? day.AddDays(1) : v == "après-demain" ? day.AddDays(2) : day; if (v is "ce soir" or "tonight") def = 20; s = s.Remove(m.Index, m.Length); }
        else { string[][] dn = { new[] { "dimanche", "sunday" }, new[] { "lundi", "monday" }, new[] { "mardi", "tuesday" }, new[] { "mercredi", "wednesday" }, new[] { "jeudi", "thursday" }, new[] { "vendredi", "friday" }, new[] { "samedi", "saturday" } }; for (int i = 0; i < 7 && !hasDay; i++) foreach (var d in dn[i]) { m = Regex.Match(s, $@"\b{d}\b", I); if (!m.Success) continue; int k = (i - (int)n.DayOfWeek + 7) % 7; day = day.AddDays(k == 0 ? 7 : k); hasDay = true; s = s.Remove(m.Index, m.Length); break; } }
        m = Regex.Match(s, @"(?:\b(?:à|a|at)\s+)?\b([01]?\d|2[0-3])\s*(?:h|:)\s*([0-5]\d)?\b(?:\s*(am|pm))?", I);
        if (m.Success) { int h = int.Parse(m.Groups[1].Value), mi = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 0; if (m.Groups[3].Value.ToLower() == "pm" && h < 12) h += 12; w = day.AddHours(h).AddMinutes(mi); if (!hasDay && w <= n) w = w.Value.AddDays(1); s = s.Remove(m.Index, m.Length); } else if (hasDay) w = day.AddHours(def);
        return (Clean(s), w);
    }
    static string Clean(string s) { s = Regex.Replace(s, @"\s+", " ").Trim(' ', ',', '-'); s = Regex.Replace(s, @"\s+(à|a|at)$", "", RegexOptions.IgnoreCase); return s == "" ? T("Rappel") : s; }
    public override FrameworkElement Build()
    {
        repeat = ""; err = null; TextBox box = null; void Go(string s) { var (x, w) = Parse(s); if (w == null) { err = T("Ajoute un moment : « dans 10 min », « 18h30 », « demain 9h »."); Notify(); return; } err = null; Add(x, w.Value, repeat); box.Text = ""; }
        box = Ui.Input(T("Appeler Léa demain 18h30"), "", Go); var rep = Ui.Choice(new[] { ("", T("Une fois")), ("jour", T("Chaque jour")), ("ouvres", T("Jours ouvrés")), ("semaine", T("Chaque semaine")) }, "", v => repeat = v); return Ui.Rows("auto,*", 10, Ui.Cols("*,auto,auto", 7, box, rep, Ui.IconBtn("\uE710", () => Go(box.Text), null, 14, true)), Rebuild(View));
    }
    static string Hour(DateTime d) => (d.Date == DateTime.Today ? T("Aujourd'hui") : d.Date == DateTime.Today.AddDays(1) ? T("Demain") : d.ToString("ddd d MMM", L.Culture)) + " " + L.Hour(d);
    UIElement View()
    {
        var p = new StackPanel(); if (err != null) { var e = Ui.Text(err, 12.5, "Accent"); e.Margin = new(0, 0, 0, 8); p.Children.Add(e); }
        foreach (var r in R.OrderBy(r => r.When)) { var t = Ui.Tile(Ui.Cols("auto,*,auto", 10, Ui.Icon("\uEA8F", 14, r.Ringing ? "Accent" : "Fg2"), Ui.Stack(Orientation.Vertical, 1, Ui.Text(r.Text, 13, "Fg", true), Ui.Dim(Hour(r.When) + (r.Repeat switch { "jour" => " · " + T("Chaque jour"), "ouvres" => " · " + T("Jours ouvrés"), "semaine" => " · " + T("Chaque semaine"), _ => "" }))), Ui.IconBtn("\uE711", () => { R.Remove(r); Save(); App.EndToast("r" + r.GetHashCode()); }, T("Supprimer"), 10, false, 26)), 9); t.Margin = new(0, 0, 7, 7); p.Children.Add(t); }
        return R.Count == 0 && err == null ? Ui.Empty("\uE787", T("Aucun rappel. Écris par exemple « pause dans 20 min ».")) : Ui.Scroll(p);
    }
}

/// <summary>Calendrier du mois, plus les événements de ton agenda (lien iCal privé de Google, Outlook, Apple...).</summary>
public class CalendarModule : Module
{
    public override string Id => "calendar"; public override string Title => "Calendrier"; public override string Icon => "\uE8BF"; public override int Order => 75; public override Size Size => new(620, 270);
    public override string Small() => NextShort();
    public record Ev(string Title, DateTime Start, DateTime End, bool AllDay, string Link); public static List<Ev> Events = new(); static DateTime last; static string error; DateTime month = DateTime.Today, day = DateTime.Today; static readonly DispatcherTimer t = new() { Interval = TimeSpan.FromMinutes(15) };
    public override void Start() { t.Tick += (_, _) => Load(); if (Settings.Now.CalendarUrl != "") { t.Start(); Load(); } }
    public void Reset() { last = default; Events.Clear(); if (Settings.Now.CalendarUrl == "") t.Stop(); else { t.Start(); Load(); } Notify(); }
    void Load()
    {
        var url = Settings.Unprotect(Settings.Now.CalendarUrl).Replace("webcal://", "https://"); if (url == "" || (DateTime.Now - last).TotalMinutes < 14) return; last = DateTime.Now;
        Log.Run(async () => { try { var s = await Web.Get(url); var l = await Task.Run(() => ParseIcs(s)); Events = l; error = null; } catch (Exception) { error = T("Agenda injoignable. Vérifie le lien dans les réglages."); } Notify(); }, "Agenda");
    }
    public static Ev Next() => Events.Where(e => !e.AllDay && e.End > DateTime.Now).OrderBy(e => e.Start).FirstOrDefault();
    public static string NextShort() { var e = Next(); return e == null || e.Start.Date > DateTime.Today.AddDays(1) ? null : L.Hour(e.Start) + " " + (e.Title.Length > 22 ? e.Title[..22] + "…" : e.Title); }
    public static List<Ev> ParseIcs(string s)
    {
        s = Regex.Replace(s, "\r?\n[ \t]", ""); var r = new List<Ev>(); DateTime from = DateTime.Today.AddDays(-31), to = DateTime.Today.AddDays(95);
        foreach (Match b in Regex.Matches(s, "BEGIN:VEVENT(.*?)END:VEVENT", RegexOptions.Singleline))
        {
            var lines = b.Groups[1].Value.Split('\n').Select(x => x.Trim('\r')).ToList(); (string p, string v) G(string k) { var l = lines.FirstOrDefault(x => x.StartsWith(k + ":") || x.StartsWith(k + ";")); if (l == null) return ("", ""); int i = l.IndexOf(':'); if (l[..i].Contains('"')) i = l.IndexOf(':', l.LastIndexOf('"')); return (l[..i], l[(i + 1)..]); }
            static string U(string x) => x.Replace("\\n", "\n").Replace("\\N", "\n").Replace("\\,", ",").Replace("\\;", ";").Replace("\\\\", "\\");
            DateTime? D((string p, string v) x) { if (x.v.Length < 8) return null; if (x.v.Length == 8) return DateTime.ParseExact(x.v, "yyyyMMdd", null); if (!DateTime.TryParseExact(x.v.TrimEnd('Z'), "yyyyMMddTHHmmss", null, System.Globalization.DateTimeStyles.None, out var d)) return null; if (x.v.EndsWith('Z')) return DateTime.SpecifyKind(d, DateTimeKind.Utc).ToLocalTime(); var z = Regex.Match(x.p, "TZID=\"?([^;\":]+)"); if (z.Success) try { return TimeZoneInfo.ConvertTime(d, TimeZoneInfo.FindSystemTimeZoneById(z.Groups[1].Value), TimeZoneInfo.Local); } catch { } return d; }
            var sd = D(G("DTSTART")); if (sd == null) continue; bool all = G("DTSTART").v.Length == 8; var len = (D(G("DTEND")) ?? sd.Value.AddHours(all ? 24 : 1)) - sd.Value; string title = U(G("SUMMARY").v), link = Regex.Match(U(G("X-GOOGLE-CONFERENCE").v + " " + G("LOCATION").v + " " + G("DESCRIPTION").v), @"https://[^\s<>""]*(?:meet\.google|zoom\.us|teams\.microsoft|teams\.live|webex|whereby|discord)[^\s<>""]*").Value;
            var ex = lines.Where(x => x.StartsWith("EXDATE")).SelectMany(x => x[(x.IndexOf(':') + 1)..].Split(',').Select(v => D((x[..x.IndexOf(':')], v)))).ToHashSet(); void Put(DateTime d) { if (d + len >= from && d <= to && !ex.Contains(d)) r.Add(new(title, d, d + len, all, link)); }
            var rule = G("RRULE").v.Split(';').Select(x => x.Split('=')).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1]); if (rule.Count == 0) { Put(sd.Value); continue; }
            int step = int.Parse(rule.GetValueOrDefault("INTERVAL", "1")), count = int.Parse(rule.GetValueOrDefault("COUNT", "100000")); var until = rule.TryGetValue("UNTIL", out var un) ? D(("", un)) ?? to : to; var days = rule.GetValueOrDefault("BYDAY", "").Split(',').Where(x => x.Length == 2).Select(x => Array.IndexOf(new[] { "SU", "MO", "TU", "WE", "TH", "FR", "SA" }, x)).ToHashSet(); var d0 = sd.Value;
            for (int i = 0, n = 0; i < 6000 && n < count; i++) { DateTime d; if (rule["FREQ"] == "WEEKLY") { d = d0.AddDays(i); int wk = (int)((d.Date.AddDays(-((int)d.DayOfWeek + 6) % 7) - d0.Date.AddDays(-((int)d0.DayOfWeek + 6) % 7)).TotalDays / 7); if (d > until || d > to) break; if (wk % step != 0 || (days.Count > 0 ? !days.Contains((int)d.DayOfWeek) : d.DayOfWeek != d0.DayOfWeek)) continue; } else { d = rule["FREQ"] switch { "DAILY" => d0.AddDays(i * step), "MONTHLY" => d0.AddMonths(i * step), "YEARLY" => d0.AddYears(i * step), _ => DateTime.MaxValue }; if (d > until || d > to) break; if (rule["FREQ"] == "DAILY" && days.Count > 0 && !days.Contains((int)d.DayOfWeek)) continue; } n++; Put(d); }
        }
        return r.OrderBy(e => e.Start).ToList();
    }
    public override FrameworkElement Build() { month = day = DateTime.Today; Load(); return Rebuild(View); }
    /// <summary>La grille du mois. Sert à l'onglet et au panneau de la barre.</summary>
    public static StackPanel Month(DateTime month, DateTime day, Action<DateTime> pick, Action<int> move)
    {
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 7 }; var first = new DateTime(month.Year, month.Month, 1); int off = ((int)first.DayOfWeek + 6) % 7; for (int i = 0; i < 7; i++) { var h = Ui.Dim(new DateTime(2024, 1, 1 + i).ToString("ddd", L.Culture)[..2], 10.5); h.TextAlignment = TextAlignment.Center; g.Children.Add(h); }
        for (int i = 0; i < 42; i++) { var d = first.AddDays(i - off); bool sel = d == day, now = d == DateTime.Today, has = Events.Any(e => e.Start.Date <= d && (e.AllDay ? e.End.Date > d : e.End >= d)); var n = Ui.Text(d.Day + "", 12, sel ? "OnAccent" : now ? "Accent" : "Fg", now); n.TextAlignment = TextAlignment.Center; var gr = new Grid(); gr.Children.Add(n); if (has) { var dot = new System.Windows.Shapes.Ellipse { Width = 4, Height = 4, VerticalAlignment = VerticalAlignment.Bottom, Margin = new(0, 0, 0, 2), Fill = Theme.B(sel ? "OnAccent" : "Accent") }; gr.Children.Add(dot); } var b = new Border { Child = gr, Width = 32, Height = 27, CornerRadius = new(9), Opacity = d.Month == month.Month ? 1 : .35 }; if (sel) b.Background = Theme.B("Accent"); Ui.Click(b, () => { pick(d); }); g.Children.Add(b); }
        var head = Ui.Cols("*,auto,auto", 0, Ui.Text(char.ToUpper(month.ToString("MMMM yyyy", L.Culture)[0]) + month.ToString("MMMM yyyy", L.Culture)[1..], 14, "Fg", true), Ui.IconBtn("\uE76B", () => { move(-1); }, null, 11, false, 26), Ui.IconBtn("\uE76C", () => { move(1); }, null, 11, false, 26)); return Ui.Stack(Orientation.Vertical, 6, head, g);
    }
    /// <summary>Les événements et rappels d'un jour.</summary>
    public static StackPanel Agenda(DateTime day)
    {
        var p = new StackPanel(); p.Children.Add(Ui.Text(day.ToString("dddd d MMMM", L.Culture), 13.5, "Fg", true)); foreach (var e in Events.Where(e => e.Start.Date <= day && (e.AllDay ? e.End.Date > day : e.End >= day)).Take(30)) { var t = Ui.Tile(Ui.Cols("*,auto", 8, Ui.Stack(Orientation.Vertical, 1, Ui.Text(e.Title, 12.5, "Fg", true), Ui.Dim(e.AllDay ? T("Toute la journée") : L.Hour(e.Start) + " – " + L.Hour(e.End))), e.Link != "" ? Ui.Btn(T("Rejoindre"), () => Ui.OpenUrl(e.Link), null, true) : null), 9); t.Margin = new(0, 7, 7, 0); p.Children.Add(t); }
        foreach (var r in Settings.Now.Reminders.Where(r => r.When.Date == day)) { var t = Ui.Tile(Ui.Cols("auto,*", 8, Ui.Icon("\uEA8F", 13, "Accent"), Ui.Text(r.Text + " · " + L.Hour(r.When), 12.5)), 9); t.Margin = new(0, 7, 7, 0); p.Children.Add(t); }
        if (p.Children.Count == 1) { var e = Ui.Dim(error ?? (Settings.Now.CalendarUrl == "" ? T("Rien de prévu. Ajoute le lien iCal de ton agenda dans les réglages pour voir tes événements.") : T("Rien de prévu.")), 12, true); e.Margin = new(0, 10, 0, 0); p.Children.Add(e); } return p;
    }
    UIElement View()
    {
        var left = Month(month, day, d => { day = d; Notify(); }, n => { month = month.AddMonths(n); Notify(); }); left.Width = 250; return Ui.Cols("auto,*", 22, left, Ui.Scroll(Agenda(day)));
    }
}
