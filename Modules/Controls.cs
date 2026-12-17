using Windows.Devices.Radios;
namespace LegendPixel;

/// <summary>Contrôles rapides : volume par application, luminosité, Wi-Fi, Bluetooth, lumière nocturne, mode d'alimentation.</summary>
public class ControlsModule : Module
{
    public override string Id => "controls"; public override string Title => "Contrôles"; public override string Icon => ""; public override int Order => 40; public override Size Size => new(680, 310);
    public override void Start() => Audio.Changed += SmallSoon;
    public override string Small() => Audio.Muted ? T("Son coupé") : $"{Audio.Volume * 100:0} %";
    List<Radio> radios = new(); bool mixer, seen;
    public override FrameworkElement Build()
    {
        Log.Run(async () => { if (await Radio.RequestAccessAsync() == RadioAccessStatus.Allowed) { radios = (await Radio.GetRadiosAsync()).ToList(); } seen = true; Notify(); }, "Radios"); var v = Rebuild(View); void Snd() { if (Mouse.Captured == null) Notify(); } v.Loaded += (_, _) => { Audio.Changed += Snd; Asus.Changed += Snd; }; v.Unloaded += (_, _) => { Audio.Changed -= Snd; Asus.Changed -= Snd; }; return v;
    }
    Border Big(string g, string t, string sub, bool on, Action click, Action hold = null)
    {
        var s = Ui.Dim(sub, 11); if (on) s.SetResourceReference(TextBlock.ForegroundProperty, "OnAccent"); var b = Ui.Tile(Ui.Cols("auto,*", 10, Ui.Icon(g, 17, on ? "OnAccent" : "Fg"), Ui.Stack(Orientation.Vertical, 1, Ui.Text(t, 12.5, on ? "OnAccent" : "Fg", true), s)), 11, on ? "Accent" : "Tile"); b.Margin = new(0, 0, 8, 8); b.Height = 56; Ui.Click(b, click); if (hold != null) { b.MouseRightButtonUp += (_, e) => { e.Handled = true; hold(); }; b.ToolTip = T("Clic droit : plus d'options"); } return b;
    }
    Border RadioTile(RadioKind k, string g, string name, string uri)
    {
        var r = radios.FirstOrDefault(x => x.Kind == k); bool on = r?.State == RadioState.On; return Big(g, name, r == null ? (seen ? T("Indisponible") : "…") : on ? T("Activé") : T("Désactivé"), on, () => Log.Run(async () => { if (r == null) { Ui.Open(uri); return; } await r.SetStateAsync(on ? RadioState.Off : RadioState.On); await Task.Delay(250); Notify(); }, name), () => Ui.Open(uri));
    }
    UIElement View()
    {
        if (mixer) return Mixer(); var S = Settings.Now; var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 };
        g.Children.Add(RadioTile(RadioKind.WiFi, "", "Wi-Fi", "ms-availablenetworks:")); g.Children.Add(RadioTile(RadioKind.Bluetooth, "", "Bluetooth", "ms-settings:bluetooth"));
        g.Children.Add(Big("", T("Lumière nocturne"), Night.On ? $"{S.NightStrength * 100:0} %" : T("Désactivé"), Night.On, () => { Night.Set(!Night.On); Notify(); }));
        string[] pm = { "Économie", "Équilibré", "Performances" }; int m = Power.Mode; g.Children.Add(Big(m == 2 ? "" : "", T("Alimentation"), T(pm[m]) + (Asus.Mode >= 0 ? " · " + T(Asus.Modes[Asus.Mode].name) : ""), m == 2, () => { Power.Mode = (m + 1) % 3; Notify(); }, () => Ui.Open("ms-settings:powersleep"))); g.Children.Add(Big(Audio.MicMuted ? "" : "", T("Micro"), T(Audio.MicMuted ? "Coupé partout" : "Ouvert"), !Audio.MicMuted && Audio.HasMic, Audio.ToggleMic)); g.Children.Add(Big("", T("Ne pas déranger"), T("Réglages Windows"), false, () => Ui.Open("ms-settings:notifications")));
        var bri = new ContentControl { Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch, Content = Ui.Dim(T("Lecture de la luminosité..."), 11) }; var mon = App.Main.Mon.H; Brightness.Read(mon, v => bri.Content = v is { } b ? Line("", Ui.Slide(b, 0, 1, x => Brightness.Set(mon, x)), null) : Ui.Dim(T("Cet écran ne laisse pas régler sa luminosité."), 11));
        FrameworkElement Line(string ic, Slider s, FrameworkElement end) { var t = Ui.Text($"{s.Value * 100:0}", 12); t.Width = 26; t.TextAlignment = TextAlignment.Right; s.ValueChanged += (_, e) => t.Text = $"{e.NewValue * 100:0}"; s.VerticalAlignment = VerticalAlignment.Center; return Ui.Cols("24,*,auto,auto", 10, Ui.Icon(ic, 15), s, t, end ?? new Border { Width = 26 }); }
        Button Dev(bool mic) { var b = Ui.IconBtn("", null, T("Choisir l'appareil"), 10, false, 26); b.Click += (_, _) => Ui.ShowMenu(b, Audio.Devices(mic).Select(d => ((d.current ? "● " : "") + d.name, (Action)(() => Audio.SetDevice(d.id)))).ToArray()); return b; }
        var vol = Line(Audio.Muted ? "" : "", Ui.Slide(Audio.Volume, 0, 1, v => { if (Audio.Muted) Audio.Muted = false; Audio.Volume = (float)v; }), Dev(false)); vol.ToolTip = T("Règle :") + " " + Audio.RealName; var micro = Audio.HasMic ? Line("", Ui.Slide(Audio.MicVolume, 0, 1, v => Audio.MicVolume = (float)v), Dev(true)) : null;
        var more = Ui.IconText("", T("Volume par application"), () => { mixer = true; Notify(); }); more.HorizontalAlignment = HorizontalAlignment.Left; var night = Night.On ? Line("\uE706", Ui.Slide(S.NightStrength, .1, 1, v => { S.NightStrength = v; Settings.Touch(false); Night.Set(true); }), null) : null; if (night != null) night.ToolTip = T("Force de la lumière nocturne"); return Ui.Scroll(Ui.Stack(Orientation.Vertical, 5, g, vol, micro, bri, night, more));
    }
    /// <summary>Une ligne par application qui joue du son : icône, nom, curseur, muet.</summary>
    public static IEnumerable<FrameworkElement> AppVolumes(int name)
    {
        foreach (var (n, path, vol) in Audio.Apps()) { var v = vol; var sl = Ui.Slide(v.Volume, 0, 1, x => v.Volume = (float)x); sl.VerticalAlignment = VerticalAlignment.Center; Button mb = null; mb = Ui.IconBtn(v.Mute ? "" : "", () => { v.Mute = !v.Mute; mb.Content = Ui.Icon(v.Mute ? "" : "", 14); }, null, 14); var t = Ui.Tile(Ui.Cols($"26,{name},*,auto", 10, path != null ? Ui.FileImage(path, 24, true) : Ui.Icon("", 16), Ui.Text(n, 12.5), sl, mb), 8); t.Margin = new(0, 0, 7, 7); yield return t; }
    }
    UIElement Mixer()
    {
        var p = new StackPanel(); foreach (var r in AppVolumes(120)) p.Children.Add(r);
        if (p.Children.Count == 0) p.Children.Add(Ui.Dim(T("Aucune application ne joue de son."))); var b = Ui.IconText("", T("Retour"), () => { mixer = false; Notify(); }); b.HorizontalAlignment = HorizontalAlignment.Left; return Ui.Rows("*,auto", 8, Ui.Scroll(p), b);
    }
}
