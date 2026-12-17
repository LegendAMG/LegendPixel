using System.Diagnostics;
using System.Windows.Controls.Primitives;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;
using Panel = System.Windows.Controls.Panel;
namespace LegendPixel;

/// <summary>Le panneau rapide LegendPixel, ouvert par les icônes du son et de la batterie : réseau, Bluetooth, VPN, mode avion, accessibilité, luminosité, volume.</summary>
public class QuickPanel : Border
{
    readonly Native.Monitor mon; readonly Action close; readonly ContentControl page = new() { Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch }; readonly Dictionary<string, (Border tile, TextBlock icon, TextBlock arrow, TextBlock label)> tiles = new();
    static Settings S => Settings.Now; string bt, vpn; bool alive, main; Slider vol; Action volIcon;
    public QuickPanel(Native.Monitor m, Action shut)
    {
        mon = m; close = shut; Width = 344; Padding = new(14); CornerRadius = new(18); BorderThickness = new(1); SetResourceReference(BackgroundProperty, "Menu"); SetResourceReference(BorderBrushProperty, "Line"); Child = page; Main();
        Loaded += (_, _) => { alive = true; Air.Changed += Refresh; Audio.Changed += Sound; Air.Load(); Slow(); }; Unloaded += (_, _) => { alive = false; Air.Changed -= Refresh; Audio.Changed -= Sound; };
    }
    void Leave(string uri) { close(); Ui.Open(uri); }

    // ---- page principale
    void Main()
    {
        main = true; tiles.Clear(); var g = new UniformGrid { Columns = 3, Margin = new(-4, 0, -4, 0) };
        Tile(g, "wifi", "\uE701", "Wi-Fi", () => { if (Air.Has(RadioKind.WiFi)) Air.Set(RadioKind.WiFi, !Air.On(RadioKind.WiFi)); else Leave("ms-settings:network-wifi"); }, Wifi);
        Tile(g, "vpn", "\uE705", "VPN", VpnClick, () => Leave("ms-settings:network-vpn"));
        Tile(g, "bt", "\uE702", "Bluetooth", () => { if (Air.Has(RadioKind.Bluetooth)) Air.Set(RadioKind.Bluetooth, !Air.On(RadioKind.Bluetooth)); else Leave("ms-settings:bluetooth"); }, Bluetooth);
        Tile(g, "cam", "\uE960", T("Effets caméra"), () => Leave("ms-settings:camera"), null);
        Tile(g, "plane", "\uE709", T("Mode avion"), Air.TogglePlane, null);
        Tile(g, "access", "\uE776", T("Accessibilité"), Access, Access);
        Tile(g, "night", "\uE793", T("Lumière nocturne"), () => { Night.Set(!Night.On); Refresh(); }, null);
        Tile(g, "mic", "\uE720", T("Micro"), Audio.ToggleMic, () => Devices(tiles["mic"].tile, true));
        Tile(g, "power", "\uE945", T("Alimentation"), () => { Power.Mode = (Power.Mode + 1) % 3; Refresh(); }, () => Leave("ms-settings:powersleep"));
        var bri = new ContentControl { Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch, MinHeight = 32, Content = Ui.Dim(T("Lecture de la luminosité..."), 11) }; Brightness.Read(mon.H, v => bri.Content = v is { } b ? Line(Ui.Icon("\uE706", 16), Ui.Slide(b, 0, 1, x => Brightness.Set(mon.H, x)), null) : Ui.Dim(T("Cet écran ne laisse pas régler sa luminosité."), 11));
        var mute = Ui.IconBtn("\uE995", () => Audio.Muted = !Audio.Muted, T("Couper le son"), 16, false, 32); vol = Ui.Slide(Audio.Volume, 0, 1, v => { if (Audio.Muted && v > 0) Audio.Muted = false; Audio.Volume = (float)v; }); volIcon = () => { float v = Audio.Volume; bool off = Audio.Muted; mute.Content = Ui.Icon(off || v == 0 ? "\uE74F" : v < .34 ? "\uE993" : v < .67 ? "\uE994" : "\uE995", 16); vol.Opacity = off ? .45 : 1; }; volIcon(); vol.ToolTip = T("Règle :") + " " + Audio.RealName;
        var snd = Line(mute, vol, Ui.IconBtn("\uE76C", Mixer, T("Sortie et volume par application"), 11, false, 28));
        var bat = Ui.Stack(Orientation.Horizontal, 8, Ui.Icon("", 18), Ui.Text("", 12.5)); Ui.Live(bat, 5000, () => { if (Power.Percent is not { } p) { bat.Visibility = Visibility.Hidden; return; } ((TextBlock)bat.Children[0]).Text = Power.Glyph; ((TextBlock)bat.Children[1]).Text = $"{p} %" + (Power.Plugged ? " · " + T("Sur secteur") : Power.Minutes > 0 ? $" · {Power.Minutes / 60} h {Power.Minutes % 60:00}" : ""); }); Ui.Click(bat, () => Leave("ms-settings:batterysaver")); bat.Background = Brushes.Transparent;
        var foot = Ui.Cols("*,auto", 8, bat, Ui.IconBtn("\uE713", () => Leave("ms-settings:"), T("Paramètres Windows"), 15, false, 32));
        page.Content = Ui.Stack(Orientation.Vertical, 4, g, bri, snd, Ui.Line(), foot); Refresh();
    }
    static FrameworkElement Line(FrameworkElement ic, Slider s, FrameworkElement end)
    {
        ic.HorizontalAlignment = HorizontalAlignment.Center; var t = Ui.Text($"{s.Value * 100:0}", 12); t.TextAlignment = TextAlignment.Right; s.ValueChanged += (_, e) => t.Text = $"{e.NewValue * 100:0}"; s.VerticalAlignment = VerticalAlignment.Center; return Ui.Cols("32,*,26,28", 6, ic, s, t, end);
    }
    void Tile(Panel g, string id, string glyph, string name, Action click, Action more)
    {
        var ic = Ui.Icon(glyph, 17); ic.HorizontalAlignment = HorizontalAlignment.Center; var left = new Border { Child = ic, Background = Brushes.Transparent }; Ui.Click(left, click); TextBlock ar = null; FrameworkElement inner = left;
        if (more != null) { ar = Ui.Icon("\uE76C", 10); ar.HorizontalAlignment = HorizontalAlignment.Center; var right = new Border { Child = ar, Background = Brushes.Transparent, BorderThickness = new(1, 0, 0, 0) }; right.SetResourceReference(BorderBrushProperty, "Line"); Ui.Click(right, more); inner = Ui.Cols("*,36", 0, left, right); }
        var b = Ui.Tile(inner, 0); b.Height = 46; b.CornerRadius = new(12); b.MouseEnter += (_, _) => b.Opacity = .85; b.MouseLeave += (_, _) => b.Opacity = 1; var l = Ui.Text(name, 11.5); l.HorizontalAlignment = HorizontalAlignment.Center; l.MaxWidth = 100; var s = Ui.Stack(Orientation.Vertical, 5, b, l); s.Margin = new(4, 0, 4, 10); g.Children.Add(s); tiles[id] = (b, ic, ar, l);
    }
    void Show(string id, bool on, string label, string glyph = null)
    {
        if (!tiles.TryGetValue(id, out var t)) return; t.tile.SetResourceReference(BackgroundProperty, on ? "Accent" : "Tile"); t.icon.SetResourceReference(TextBlock.ForegroundProperty, on ? "OnAccent" : "Fg"); t.arrow?.SetResourceReference(TextBlock.ForegroundProperty, on ? "OnAccent" : "Fg"); t.label.Text = label; t.label.ToolTip = label; if (glyph != null) t.icon.Text = glyph;
    }
    void Refresh()
    {
        if (!main) return; string Radio(RadioKind k, string n, string sub) => !Air.Has(k) ? Air.Seen ? T("Indisponible") : n : Air.On(k) ? sub ?? n : n;
        Show("wifi", Air.On(RadioKind.WiFi), Radio(RadioKind.WiFi, "Wi-Fi", ssid)); Show("bt", Air.On(RadioKind.Bluetooth), Radio(RadioKind.Bluetooth, "Bluetooth", bt)); Show("vpn", vpn != null, vpn ?? "VPN"); Show("plane", Air.Plane, T("Mode avion")); Show("night", Night.On, T("Lumière nocturne"));
        Show("mic", Audio.HasMic && !Audio.MicMuted, T(Audio.MicMuted ? "Micro coupé" : "Micro"), Audio.MicMuted ? "\uF781" : "\uE720"); int m = Power.Mode; Show("power", m == 2, T(new[] { "Économie", "Équilibré", "Performances" }[m]));
    }
    string ssid;
    /// <summary>Les noms du réseau, du VPN et de l'appareil Bluetooth, lus hors du fil de l'interface.</summary>
    void Slow() => Log.Run(async () =>
    {
        var (w, v) = await Task.Run(() => (Wlan.List()?.FirstOrDefault(n => n.Connected)?.Name, Vpn.Active())); ssid = w; vpn = v; if (alive) Refresh(); bt = (await Paired()).FirstOrDefault(d => d.on).name; if (alive) Refresh();
    }, "Panneau rapide");
    void Sound() { if (main) { Ui.Glide(vol, Audio.Volume); volIcon(); Refresh(); } }

    // ---- VPN et accessibilité
    void VpnClick()
    {
        var l = Vpn.Names(); var now = Vpn.Active(); if (l.Count == 0) { Leave("ms-settings:network-vpn"); return; }
        void Go(string n) { bool on = n != now; Show("vpn", on, T(on ? "Connexion..." : "Déconnexion...")); Log.Run(async () => { bool ok = await Vpn.Set(n, on); vpn = await Task.Run(Vpn.Active); if (!ok && on) { if (alive) Leave("ms-settings:network-vpn"); else Ui.Open("ms-settings:network-vpn"); } else if (alive) Refresh(); }, "VPN"); }
        if (l.Count == 1) Go(l[0]); else Ui.ShowMenu(tiles["vpn"].tile, l.Select(n => ((n == now ? "● " : "") + n, (Action)(() => Go(n)))).ToArray());
    }
    /// <summary>Utilise les raccourcis officiels de Windows, qui allument et éteignent chaque aide.</summary>
    void Access() => Ui.ShowMenu(tiles["access"].tile,
        (T("Loupe"), () => { if (Process.GetProcessesByName("Magnify").Length > 0) Native.Key(0x5B, 0x1B); else Native.Key(0x5B, 0xBB); }),
        (T("Narrateur"), () => Native.Key(0x5B, 0x11, 0x0D)), (T("Clavier visuel"), () => Native.Key(0x5B, 0x11, 0x4F)), (T("Sous-titres en direct"), () => Native.Key(0x5B, 0x11, 0x4C)), (T("Tous les réglages"), () => Leave("ms-settings:easeofaccess")));
    static void Devices(FrameworkElement at, bool mic) => Ui.ShowMenu(at, Audio.Devices(mic).Select(d => ((d.current ? "● " : "") + d.name, (Action)(() => Audio.SetDevice(d.id)))).ToArray());

    // ---- sous-pages
    StackPanel Sub(string title, string link, string uri)
    {
        main = false; var p = new StackPanel(); var sc = Ui.Scroll(p); sc.Height = 330; page.Content = Ui.Stack(Orientation.Vertical, 10, Ui.Cols("auto,*", 8, Ui.IconBtn("\uE72B", () => { Main(); Slow(); }, T("Retour"), 13, false, 30), Ui.Text(title, 14, "Fg", true)), sc, Ui.Btn(link, () => Leave(uri))); return p;
    }
    static Border Row(string glyph, string name, string sub, bool on, Action go) { var r = Ui.Tile(Ui.Cols("24,*", 10, Ui.Icon(glyph, 16, on ? "Accent" : "Fg"), Ui.Stack(Orientation.Vertical, 1, Ui.Text(name, 13, "Fg", on), sub == "" ? null : Ui.Dim(sub, 11))), 9); r.Margin = new(0, 0, 0, 6); if (go != null) { Ui.HoverTile(r); Ui.Click(r, go); } return r; }
    void Wifi()
    {
        var p = Sub("Wi-Fi", T("Réglages Wi-Fi"), "ms-settings:network-wifi"); if (Air.Has(RadioKind.WiFi) && !Air.On(RadioKind.WiFi)) { p.Children.Add(Row("\uE701", T("Activer le Wi-Fi"), T("Il est désactivé"), false, () => { Air.Set(RadioKind.WiFi, true); Task.Delay(1500).ContinueWith(_ => Dispatcher.BeginInvoke(() => { if (alive && !main) Wifi(); })); })); return; } p.Children.Add(Ui.Dim(T("Recherche des réseaux..."))); Log.Run(async () =>
        {
            for (int k = 0; k < 2; k++)
            {
                var l = await Task.Run(() => { if (k == 0) Wlan.Scan(); return Wlan.List(); }); if (!alive || main || !p.IsVisible) return; p.Children.Clear();
                if (l == null || l.Count == 0) { p.Children.Add(Ui.Dim(T(l == null ? "Windows ne partage la liste que si la localisation est activée." : "Aucun réseau trouvé."), 12, true)); if (l == null) { var r = Row("\uE701", T("Ouvrir la liste de Windows"), "", false, () => Leave("ms-availablenetworks:")); r.Margin = new(0, 10, 0, 0); p.Children.Add(r); } }
                else foreach (var n in l) p.Children.Add(Row(n.Signal > 75 ? "\uE701" : n.Signal > 50 ? "\uE874" : n.Signal > 25 ? "\uE873" : "\uE872", n.Name, n.Connected ? T("Connecté, clic pour couper") : n.Profile != "" ? T("Enregistré") : T(n.Locked ? "Sécurisé" : "Ouvert"), n.Connected, () => Join(n)));
                if (k == 0) await Task.Delay(3500);
            }
        }, "Wi-Fi");
    }
    void Join(Wlan.Net n)
    {
        if (n.Profile == "") { Leave("ms-availablenetworks:"); return; } // Windows demande lui-même le mot de passe
        Log.Run(async () => { await Task.Run(() => { if (n.Connected) Wlan.Disconnect(); else Wlan.Connect(n.Profile); }); await Task.Delay(1800); if (alive && !main) Wifi(); }, "Wi-Fi");
    }
    static async Task<List<(string name, bool on)>> Paired()
    {
        var r = new List<(string, bool)>(); try { foreach (var (sel, le) in new[] { (BluetoothDevice.GetDeviceSelectorFromPairingState(true), false), (BluetoothLEDevice.GetDeviceSelectorFromPairingState(true), true) }) foreach (var d in await DeviceInformation.FindAllAsync(sel)) { bool on; if (le) { using var x = await BluetoothLEDevice.FromIdAsync(d.Id); on = x?.ConnectionStatus == BluetoothConnectionStatus.Connected; } else { using var x = await BluetoothDevice.FromIdAsync(d.Id); on = x?.ConnectionStatus == BluetoothConnectionStatus.Connected; } if (d.Name != "" && !r.Any(y => y.Item1 == d.Name)) r.Add((d.Name, on)); } } catch (Exception e) { Log.Write("Bluetooth : " + e.Message); } return r.OrderByDescending(x => x.Item2).ToList();
    }
    void Bluetooth()
    {
        var p = Sub("Bluetooth", T("Ajouter ou connecter un appareil"), "ms-settings:bluetooth"); p.Children.Add(Ui.Dim(T("Recherche des appareils..."))); Log.Run(async () => { var l = await Paired(); if (!alive || main || !p.IsVisible) return; p.Children.Clear(); if (l.Count == 0) p.Children.Add(Ui.Dim(T("Aucun appareil associé."))); foreach (var (n, on) in l) p.Children.Add(Row("\uE702", n, T(on ? "Connecté" : "Non connecté"), on, null)); }, "Bluetooth");
    }
    void Mixer()
    {
        var p = Sub(T("Son"), T("Réglages du son"), "ms-settings:sound"); void Head(string h) { var t = Ui.Text(h, 12.5, "Fg2", true); t.Margin = new(2, p.Children.Count > 0 ? 8 : 0, 0, 8); p.Children.Add(t); }
        var apps = ControlsModule.AppVolumes(84).ToList(); if (apps.Count > 0) { Head(T("Volume par application")); foreach (var r in apps) p.Children.Add(r); }
        Head(T("Sortie du son")); foreach (var d in Audio.Devices(false).OrderByDescending(d => d.current)) { var id = d.id; var r = Row(d.current ? "\uE73E" : "\uE7F5", d.name, "", d.current, () => { Audio.SetDevice(id); Task.Delay(400).ContinueWith(_ => Dispatcher.BeginInvoke(() => { if (alive && !main) Mixer(); })); }); r.ToolTip = d.name; p.Children.Add(r); }
    }
}
