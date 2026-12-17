using System.Text.Json;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;
namespace LegendPixel;

/// <summary>Les notifications Windows dans l'île. Désactivé au départ : tu l'actives dans l'onglet.</summary>
public class NotificationsModule : Module
{
    public override string Id => "notifications"; public override string Title => "Notifications"; public override string Icon => ""; public override int Order => 80; public override Size Size => new(560, 320);
    public override string Small() => list.Count == 0 ? null : list.Count + " " + T(list.Count > 1 ? "notifications" : "notification");
    class N { public uint Id; public string App, Aumid, Title, Text; public DateTime At; } List<N> list = new(); static readonly DispatcherTimer t = new() { Interval = TimeSpan.FromMilliseconds(500) }; readonly HashSet<uint> seen = new(); bool primed, busy, up; int tick; string open;
    public override void Start() { t.Tick += (_, _) => Tick(); if (Settings.Now.NotifOn) t.Start(); }
    /// <summary>On relit la liste toutes les 3 s, et tout de suite quand Windows sort une bannière (regarder sa taille ne coûte presque rien).</summary>
    void Tick() { bool b = Banner.Sync(), fresh = b && !up; up = b; if (fresh || ++tick >= 6) { tick = 0; Poll(); } }
    void Poll()
    {
        if (busy) return; busy = true; Log.Run(async () =>
        {
            try
            {
                var l = UserNotificationListener.Current; if (l.GetAccessStatus() != UserNotificationListenerAccessStatus.Allowed) { Banner.Allowed = false; return; } Banner.Allowed = true; var all = await l.GetNotificationsAsync(NotificationKinds.Toast); bool ch = all.Count != list.Count; var fresh = new List<N>(); var n2 = new List<N>();
                foreach (var u in all) { var old = list.FirstOrDefault(x => x.Id == u.Id); if (old != null) { n2.Add(old); continue; } ch = true; string app = "", id = ""; try { app = u.AppInfo.DisplayInfo.DisplayName; id = u.AppInfo.AppUserModelId; } catch { } var tx = u.Notification.Visual?.GetBinding(KnownNotificationBindings.ToastGeneric)?.GetTextElements().Select(x => x.Text).Where(x => !string.IsNullOrWhiteSpace(x)).ToList() ?? new(); if (tx.Count == 0) tx.Add(app); var n = new N { Id = u.Id, App = app, Aumid = id, Title = tx[0], Text = string.Join("\n", tx.Skip(1)), At = u.CreationTime.LocalDateTime }; n2.Add(n); if (seen.Add(u.Id) && primed) fresh.Add(n); }
                list = n2.OrderByDescending(x => x.At).ToList(); primed = true; foreach (var n in fresh.Where(n => !Settings.Now.NotifMuted.Contains(n.App)).OrderBy(n => n.At)) { var nn = n; Sta.Run(() => Native.ShellImage("shell:AppsFolder\\" + nn.Aumid, 64, true), im => App.Say(new Toast { Id = "n" + nn.App, Title = nn.Title, Text = nn.Text != "" ? nn.Text : nn.App, Image = im, Glyph = "", Seconds = Settings.Now.NotifSeconds, Tab = Id, Click = () => { if (nn.Aumid != "") AppList.Run("shell:AppsFolder\\" + nn.Aumid); else App.Main.Open(Id); } })); }
                if (ch) Notify();
            }
            finally { busy = false; }
        }, "Notifications");
    }
    void Enable() => Log.Run(async () => { var r = await UserNotificationListener.Current.RequestAccessAsync(); if (r != UserNotificationListenerAccessStatus.Allowed) { Ui.Open("ms-settings:privacy-notifications"); return; } Settings.Now.NotifOn = true; Settings.Touch(false); primed = false; t.Start(); Poll(); Notify(); }, "Notifications");
    public void Set(bool on) { if (on) Enable(); else { Settings.Now.NotifOn = false; t.Stop(); Banner.Sync(); list.Clear(); Settings.Touch(false); Notify(); } }
    void Drop(IEnumerable<N> l) { foreach (var n in l.ToList()) { Log.Try(() => UserNotificationListener.Current.RemoveNotification(n.Id)); list.Remove(n); } Notify(); }
    public override FrameworkElement Build() { if (Settings.Now.NotifOn) Poll(); return Rebuild(View); }
    UIElement View()
    {
        if (!Settings.Now.NotifOn) return Ui.Empty("", T("Affiche tes notifications Windows dans l'île. Elles restent sur ce PC."), Ui.Btn(T("Activer"), Enable, null, true)); if (list.Count == 0) return Ui.Empty("", T("Aucune notification.")); var p = new StackPanel();
        foreach (var g in list.GroupBy(n => n.App))
        {
            var items = g.ToList(); bool big = open == g.Key; foreach (var n in big ? items : items.Take(1))
            {
                var nn = n; var ic = Ui.FileImage("shell:AppsFolder\\" + n.Aumid, 28, true); ic.VerticalAlignment = VerticalAlignment.Top; Ui.Click(ic, () => { AppList.Run("shell:AppsFolder\\" + nn.Aumid); App.Main.Close2(); }); var tx = Ui.Dim(n.Text, 12, true); tx.MaxHeight = big ? 300 : 34;
                var t = Ui.Tile(Ui.Cols("auto,*,auto", 11, ic, Ui.Stack(Orientation.Vertical, 2, Ui.Text(n.Title, 13, "Fg", true), n.Text != "" ? tx : null, Ui.Dim(n.App + " · " + (Settings.Now.NotifClock ? L.Hour(n.At) : Ui.Ago(n.At)) + (!big && items.Count > 1 ? $" · +{items.Count - 1}" : ""), 10.5)), Ui.IconBtn("", () => Drop(big ? new[] { nn } : items), T("Effacer"), 10, false, 26)), 10); t.Margin = new(0, 0, 7, 7); Ui.HoverTile(t); Ui.Click(t, () => { open = big ? null : g.Key; Notify(); }); t.ContextMenu = Ui.Menu((T("Ne plus afficher dans l'île :") + " " + g.Key, () => { Settings.Now.NotifMuted.Add(g.Key); Settings.Touch(false); })); p.Children.Add(t);
            }
        }
        var clr = Ui.IconText("", T("Tout effacer"), () => Drop(list)); clr.HorizontalAlignment = HorizontalAlignment.Right; return Ui.Rows("*,auto", 6, Ui.Scroll(p), clr);
    }
}

/// <summary>Les bannières de notification de Windows : rendues transparentes tant que l'île les montre. Aucun réglage Windows n'est changé.</summary>
public static class Banner
{
    [System.Runtime.InteropServices.DllImport("user32")] static extern bool IsWindow(IntPtr h);
    [System.Runtime.InteropServices.DllImport("user32")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint f);
    static readonly string[] names = { "New notification", "Nouvelle notification" }; static IntPtr win; static bool hidden;
    /// <summary>Windows nous laisse lire les notifications. Sinon on ne cache rien : elles seraient perdues.</summary>
    public static bool Allowed;
    /// <summary>Applique le réglage. Répond vrai si une bannière est affichée en ce moment.</summary>
    public static bool Sync()
    {
        if (App.Testing) return false; if (win == IntPtr.Zero || !IsWindow(win)) { win = Find(); hidden = false; } if (win == IntPtr.Zero) return false;
        bool want = Settings.Now.OwnNotif && Settings.Now.NotifOn && Allowed; if (want != hidden) { if (want) { Native.ExStyle(win, 0x80020); SetLayeredWindowAttributes(win, 0, 0, 2); } else Restore(); hidden = want; }
        return Native.GetWindowRect(win, out var r) && r.Height > 4;
    }
    /// <summary>Remet les bannières comme avant (fermeture, réglage coupé, ou gardien après un plantage).</summary>
    public static void Restore() { hidden = false; var h = Find(); if (h == IntPtr.Zero || (Native.GetWindowLongPtr(h, -20).ToInt64() & 0x80000) == 0) return; SetLayeredWindowAttributes(h, 0, 255, 2); Native.ExStyle(h, 0, 0x80020); }
    static IntPtr Find() { foreach (var n in names) { var h = Native.FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Windows.UI.Core.CoreWindow", n); if (h != IntPtr.Zero) return h; } return IntPtr.Zero; }
}

/// <summary>Appels : micro et caméra en cours d'utilisation, durée, test du micro, miroir, prochaine réunion.</summary>
public class CallsModule : Module
{
    public override string Id => "calls"; public override string Title => "Appels"; public override string Icon => ""; public override int Order => 100; public override Size Size => new(600, 230); static string micApp, camApp; static DateTime since; Timer t; bool warned, told; int busy;
    public override void Start() { t = new Timer(_ => Check(), null, 3000, 3000); Discord.Changed += () => { Show(); Notify(); Task.Run(Check); }; }
    /// <summary>Windows note lui-même quelle application utilise la caméra ; on lit cette note. Pour le micro, voir CallWatch.</summary>
    static string User(string kind)
    {
        using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\" + kind); if (k == null) return null;
        string Find(Microsoft.Win32.RegistryKey r) { foreach (var n in r.GetSubKeyNames()) { if (n == "NonPackaged") { using var s = r.OpenSubKey(n); var f = Find(s); if (f != null) return f; continue; } using var x = r.OpenSubKey(n); if (x?.GetValue("LastUsedTimeStop") is 0L && x.GetValue("LastUsedTimeStart") is long st && st > 0) { var nm = n.Contains('#') ? Path.GetFileNameWithoutExtension(n.Replace('#', '\\')) : n.Split('_')[0].Split('.')[^1]; if (nm.Equals("LegendPixel", StringComparison.OrdinalIgnoreCase) || Settings.Now.SensorIgnore.Contains(nm, StringComparer.OrdinalIgnoreCase)) continue; return nm; } } return null; } return Find(k);
    }
    void Check()
    {
        string m = null, c = null; if (Interlocked.Exchange(ref busy, 1) == 1) return; try { m = CallWatch.Find(n => Settings.Now.SensorIgnore.Contains(n, StringComparer.OrdinalIgnoreCase)); if (Discord.On) m = Discord.InCall ? "Discord" : IsDiscord(m) ? null : m; else if (IsDiscord(m)) Discord.Wake(); /* relié : Discord dit lui-même si on est en appel */ c = User("webcam"); } catch (Exception e) { if (!told) { told = true; Log.Write("Appels : " + e.Message); } } finally { busy = 0; } if (m == micApp && c == camApp) return; Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            bool was = micApp != null; micApp = m; camApp = c; if (m != null && !was) { since = DateTime.Now; warned = false; } Show();
            if (m != null && Audio.MicMuted && Settings.Now.MicWarn && !warned) { warned = true; App.Say(new Toast { Id = "mw", Glyph = "\uF781", Title = m + " " + T("écoute, mais ton micro est coupé"), Seconds = 6, Buttons = { (T("Rouvrir le micro"), () => Audio.ToggleMic()), (T("Laisser coupé"), null) } }); } Notify();
        });
    }
    static bool IsDiscord(string n) => n?.StartsWith("Discord", StringComparison.OrdinalIgnoreCase) == true;
    static bool Muted => Audio.MicMuted || Discord.InCall && (Discord.Mute || Discord.Deaf);
    /// <summary>Le rappel dans l'île fermée.</summary>
    static void Show()
    {
        if (micApp != null) Activities.Set(new("call", Muted ? "\uF781" : camApp != null ? "\uE714" : "\uE717", () => Ui.Dur(DateTime.Now - since), 60, "calls", Muted ? Colors.OrangeRed : Colors.LimeGreen));
        else if (camApp != null) Activities.Set(new("call", "\uE714", () => camApp, 60, "calls", Colors.LimeGreen)); else Activities.Clear("call");
    }
    public override FrameworkElement Build() { form = null; if (IsDiscord(micApp)) Discord.Wake(); var v = Rebuild(View); v.Loaded += (_, _) => Audio.Changed += Notify; v.Unloaded += (_, _) => { Audio.Changed -= Notify; }; return v; }
    // ---- relier Discord
    public static bool Setup; FrameworkElement form;
    FrameworkElement Form()
    {
        if (form != null) return form; var S = Settings.Now; var state = Ui.Dim("", 12); var go = Ui.IconText("\uE71B", T("Relier"), null, true);
        void Look() { bool id = S.DiscordId.Length is > 15 and < 23 && S.DiscordId.All(char.IsAsciiDigit); go.IsEnabled = id && S.DiscordSecret != "" && !Discord.Busy; go.Opacity = go.IsEnabled ? 1 : .4; state.Text = Discord.Busy ? T("Regarde Discord : clique sur « Autoriser ».") : Discord.Error ?? (S.DiscordId != "" && !id ? T("Le Client ID est une suite de chiffres.") : ""); }
        var idBox = Ui.Input("Client ID", S.DiscordId, null, v => { v = v.Trim(); if (v != S.DiscordId) { S.DiscordId = v; Settings.Touch(false); } Look(); });
        var pw = new PasswordBox(); var hint = Ui.Dim(S.DiscordSecret != "" ? "Client Secret ✓" : "Client Secret", 12.5); hint.IsHitTestVisible = false; hint.Margin = new(12, 0, 0, 0); hint.VerticalAlignment = VerticalAlignment.Center;
        pw.PasswordChanged += (_, _) => { hint.Visibility = pw.Password == "" ? Visibility.Visible : Visibility.Hidden; if (pw.Password != "") { S.DiscordSecret = Settings.Protect(pw.Password.Trim()); Settings.Touch(false); } Look(); };
        go.Click += (_, _) => Discord.Link();
        FrameworkElement Step(int n, string text, UIElement b) { var x = Ui.Cols("22,*,auto", 6, Ui.Text(n + ".", 13, "Fg", true), Ui.Text(text, 12.5, "Fg", false, true), b); x.MinHeight = 30; foreach (FrameworkElement f in x.Children) f.VerticalAlignment = VerticalAlignment.Center; return x; }
        var back = Ui.IconBtn("\uE72B", () => { Setup = false; form = null; Notify(); }, T("Retour"), 12, false, 26); var top = Ui.Cols("auto,*", 8, back, Ui.Text(T("Relier Discord (une seule fois)"), 14.5, "Fg", true));
        var g = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        foreach (var e in new FrameworkElement[] { top,
            Step(1, T("« New Application », nom : LegendPixel, puis « Create »"), Ui.IconText("\uE774", T("Ouvrir le site"), () => Ui.OpenUrl("https://discord.com/developers/applications"))),
            Step(2, T("Onglet OAuth2 : dans « Redirects », ajoute http://localhost et enregistre"), Ui.IconText("\uE8C8", T("Copier"), () => Ui.CopyText(Discord.Redirect))),
            Step(3, T("Au même endroit, copie Client ID et Client Secret (« Reset Secret ») ici :"), null),
            Ui.Cols("*,*,auto", 8, idBox, new Grid { Children = { pw, hint } }, go), state }) { e.Margin = new(0, g.Children.Count == 0 ? 0 : 5, 0, 0); g.Children.Add(e); }
        ((Grid)g.Children[4]).Children[1].SetValue(FrameworkElement.MarginProperty, new Thickness(8, 0, 0, 0)); go.Margin = new(8, 0, 0, 0);
        void Ch() => Look(); g.Loaded += (_, _) => { Discord.Changed -= Ch; Discord.Changed += Ch; Look(); }; g.Unloaded += (_, _) => Discord.Changed -= Ch; Look(); return form = g;
    }
    // ---- l'appel Discord
    static readonly Brush green = Frozen(0x3B, 0xC4, 0x6E), red = Frozen(0xE5, 0x48, 0x4D);
    static Brush Frozen(byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromRgb(r, g, b)); x.Freeze(); return x; }
    static FrameworkElement Face(Discord.Person p)
    {
        var first = Ui.Text(p.Name[..Math.Min(1, p.Name.Length)].ToUpper(), 18, "Fg", true); first.HorizontalAlignment = HorizontalAlignment.Center; first.VerticalAlignment = VerticalAlignment.Center;
        var pic = new Border { Width = 46, Height = 46, CornerRadius = new(23), Child = first }; pic.SetResourceReference(Border.BackgroundProperty, "Hover"); RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality);
        Discord.Face(p, i => { pic.Child = null; pic.Background = new ImageBrush(i) { Stretch = Stretch.UniformToFill }; });
        var ring = new Border { Tag = p.Id, Width = 54, Height = 54, CornerRadius = new(27), BorderThickness = new(2.5), BorderBrush = p.Speaking ? green : Brushes.Transparent, Child = pic, Opacity = p.Hushed ? .4 : 1 };
        var g = new Grid { Width = 54, HorizontalAlignment = HorizontalAlignment.Center }; g.Children.Add(ring);
        if (p.Deaf || p.Mute) { var bi = Ui.Icon(p.Deaf ? "\uE7F6" : "\uF781", 10); bi.Foreground = Brushes.White; g.Children.Add(new Border { Width = 20, Height = 20, CornerRadius = new(10), Background = red, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Child = bi }); }
        var n = Ui.Text(p.Name, 11.5, p.Id == Discord.Me ? "Fg" : "Fg2"); n.TextTrimming = TextTrimming.CharacterEllipsis; n.MaxWidth = 68; n.HorizontalAlignment = HorizontalAlignment.Center;
        var s = new Border { Width = 72, Margin = new(0, 0, 2, 4), ToolTip = p.Name, Child = Ui.Stack(Orientation.Vertical, 3, g, n) };
        if (p.Id != Discord.Me) Ui.Click(s, () =>
        {
            var l = new List<(string, Action, bool)> { (T("Couper pour moi"), () => Discord.Hush(p, !p.Hushed), p.Hushed), ("-", null, false) }; foreach (var v in new[] { 25, 50, 75, 100, 150, 200 }) l.Add(($"Volume {v} %", () => Discord.Volume(p, v), p.Volume == v));
            var m = Ui.Menu(l.ToArray()); m.PlacementTarget = s; m.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom; m.IsOpen = true;
        });
        return s;
    }
    static FrameworkElement Round(string glyph, string name, bool lit, Brush fill, Action click)
    {
        var ic = Ui.Icon(glyph, 18, lit ? "OnAccent" : "Fg"); var b = new Border { Width = 46, Height = 46, CornerRadius = new(23), Child = ic }; if (fill != null) { b.Background = fill; ic.Foreground = Brushes.White; } else { b.SetResourceReference(Border.BackgroundProperty, lit ? "Accent" : "Tile"); if (!lit) Ui.HoverTile(b); }
        var n = Ui.Dim(name, 11); n.HorizontalAlignment = HorizontalAlignment.Center; var s = new Border { Width = 76, Child = Ui.Stack(Orientation.Vertical, 4, b, n) }; Ui.Click(s, click); return s;
    }
    UIElement DiscordView()
    {
        var l = Discord.People.OrderBy(p => p.Id == Discord.Me).ToList(); var others = l.Where(p => p.Id != Discord.Me).Select(p => p.Name).ToList(); string title = !string.IsNullOrEmpty(Discord.Channel) ? Discord.Channel : others.Count > 0 ? string.Join(", ", others) : T("Appel Discord");
        var tt = Ui.Text(title, 16, "Fg", true); tt.TextTrimming = TextTrimming.CharacterEllipsis; var sub = Ui.Dim("", 12); sub.TextTrimming = TextTrimming.CharacterEllipsis; Ui.Live(sub, 1000, () => sub.Text = Discord.Note ?? (Discord.Guild ?? "Discord") + " · " + Ui.Dur(DateTime.Now - since) + (Audio.MicMuted ? " · " + T("micro coupé dans Windows") : ""));
        var top = Ui.Cols("*,auto,auto", 4, Ui.Stack(Orientation.Vertical, 1, tt, sub), Ui.IconBtn("\uE767", () => RemindersModule.Ring(), T("Tester le son"), 14), Ui.IconBtn("\uE8B8", () => Drawer.Mirror(), T("Miroir"), 14));
        var who = new WrapPanel(); foreach (var p in l) who.Children.Add(Face(p)); var sc = Ui.Scroll(who);
        void Spoke(string id, bool on) { foreach (Border f in who.Children) if (((StackPanel)f.Child).Children[0] is Grid g && g.Children[0] is Border r && (string)r.Tag == id) r.BorderBrush = on ? green : Brushes.Transparent; }
        who.Loaded += (_, _) => Discord.Spoke += Spoke; who.Unloaded += (_, _) => Discord.Spoke -= Spoke; bool mute = Discord.Mute || Discord.Deaf; var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        bar.Children.Add(Round(mute ? "\uF781" : "\uE720", T("Micro"), false, mute ? red : null, Discord.ToggleMute)); bar.Children.Add(Round("\uE7F6", T("Casque"), false, Discord.Deaf ? red : null, Discord.ToggleDeaf));
        bar.Children.Add(Round("\uE714", T("Caméra"), Discord.Video, null, Discord.ToggleVideo)); bar.Children.Add(Round("\uE7F4", T("Stream"), Discord.Stream, null, Discord.ToggleStream)); bar.Children.Add(Round("\uE778", T("Quitter"), false, red, Discord.Leave));
        return Ui.Rows("auto,*,auto", 8, top, sc, bar);
    }
    UIElement View()
    {
        if (Discord.InCall) { form = null; Setup = false; return DiscordView(); } if (Setup && !Discord.Linked) return Form();
        bool mute = Audio.MicMuted; var ic = Ui.Icon(mute ? "" : "", 30, mute ? "Fg2" : "OnAccent"); var big = new Border { Width = 96, Height = 96, CornerRadius = new(48), Child = ic }; big.SetResourceReference(Border.BackgroundProperty, mute ? "Hover" : "Accent"); big.RenderTransformOrigin = new(.5, .5); var sc = new ScaleTransform(); big.RenderTransform = sc; Ui.Click(big, Audio.ToggleMic);
        // la mesure du niveau n'ouvre le micro que le temps du test
        NAudio.CoreAudioApi.WasapiCapture cap = null; var test = Ui.IconText("", T("Tester mon micro"), null); DispatcherTimer tm = null; void End() { tm?.Stop(); tm = null; var c = cap; cap = null; sc.ScaleX = sc.ScaleY = 1; if (c != null) Task.Run(() => Log.Try(() => { c.StopRecording(); c.Dispose(); })); }
        test.Click += (_, _) => Log.Try(() => { if (cap != null) { End(); return; } cap = new(); cap.DataAvailable += (_, _) => { }; cap.StartRecording(); tm = new() { Interval = TimeSpan.FromMilliseconds(40) }; int n = 0; tm.Tick += (_, _) => { double l = 1 + Math.Min(.35, Audio.MicLevel * .7); sc.ScaleX = sc.ScaleY = sc.ScaleX * .6 + l * .4; if (++n > 250) End(); }; tm.Start(); }, "Test du micro"); big.Unloaded += (_, _) => End();
        var spk = Ui.IconText("", T("Tester le son"), () => RemindersModule.Ring()); var mir = Ui.IconText("", T("Miroir"), () => Drawer.Mirror()); var ev = CalendarModule.Next(); var st = Ui.Text(micApp != null ? micApp : T("Aucun appel en cours"), 16, "Fg", true); var dur = Ui.Dim("", 13); if (micApp != null) Ui.Live(dur, 1000, () => dur.Text = Ui.Dur(DateTime.Now - since) + (camApp != null ? " · " + T("caméra active") : "")); else dur.Text = T(mute ? "Micro coupé dans toutes les applis" : "Micro ouvert") + " · " + Settings.Now.Hotkeys.GetValueOrDefault("mic");
        FrameworkElement next = ev == null ? null : Ui.Tile(Ui.Cols("*,auto", 8, Ui.Stack(Orientation.Vertical, 1, Ui.Text(ev.Title, 12.5, "Fg", true), Ui.Dim(ev.Start.ToString("ddd", L.Culture) + " " + L.Hour(ev.Start))), ev.Link != "" ? Ui.Btn(T("Rejoindre"), () => Ui.OpenUrl(ev.Link), null, true) : null), 9); if (next != null) next.Margin = new(0, 10, 0, 0); FrameworkElement link = Discord.Linked && Discord.Error == null ? null : Ui.IconText("\uE71B", Discord.Linked ? T("Réessayer avec Discord") : T("Relier Discord : qui est là, micro, casque, stream"), () => { if (Discord.Linked) { Discord.Unstick(); Discord.Wake(); } else { Setup = true; Notify(); } });
        if (link != null) { link.HorizontalAlignment = HorizontalAlignment.Left; link.Margin = new(0, 8, 0, 0); if (Discord.Error != null) link.ToolTip = Discord.Error; }
        var r = Ui.Stack(Orientation.Vertical, 5, st, dur, next, link, new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 12, 0, 0) }); var bt = (StackPanel)r.Children[^1]; foreach (var b in new[] { test, spk, mir }) { b.Margin = new(0, 0, 7, 0); bt.Children.Add(b); } r.VerticalAlignment = VerticalAlignment.Center; var g = Ui.Cols("150,*", 14, big, r); g.VerticalAlignment = VerticalAlignment.Center; return g;
    }
}
