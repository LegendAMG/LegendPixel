namespace LegendPixel;

/// <summary>Musique en cours : pochette, contrôles, déplacement dans le morceau, paroles synchronisées.</summary>
public class MusicModule : Module
{
    public override string Id => "music"; public override string Title => "Musique"; public override string Icon => ""; public override int Order => 10;
    public override Size Size => new(640, Settings.Now.Lyrics ? 336 : 180);

    public override FrameworkElement Build()
    {
        string shown = null; var host = new ContentControl { Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        void Draw() { var t = Media.Now; var key = t == null ? "" : t.Title + t.Artist + t.CoverId + t.Playing + t.Shuffle + t.CanSeek; if (key == shown) return; shown = key; host.Content = t == null ? Ui.Empty("", T("Lance de la musique ou une vidéo : elle apparaîtra ici.")) : View(t); }
        Draw(); host.Loaded += (_, _) => Media.Changed += Draw; host.Unloaded += (_, _) => Media.Changed -= Draw; return host;
    }
    public override string SceneKey => Settings.Now.CoverBackground && Media.Now?.Cover is BitmapSource ? Media.Now.CoverId : null;
    public override ImageSource Scene(double w, double h, double dpi) => CoverArt.Scene((BitmapSource)Media.Now.Cover, w, h, dpi);
    UIElement View(Track t)
    {
        var S = Settings.Now; bool big = S.SameSize && !S.Lyrics; /* la place en plus sert à agrandir */ double side = big ? 138 : 92; bool art = SceneKey != null; Brush tint = null; if (art) { tint = new SolidColorBrush(CoverArt.Tint(t.Color)); tint.Freeze(); } FrameworkElement Dye(Button b, double o = 1) { if (tint != null && b.Content is TextBlock x) x.Foreground = tint; b.Opacity = o; return b; }
        var cover = t.Cover != null ? (FrameworkElement)Ui.Image(t.Cover, side, side, big ? 18 : 14) : new Border { Width = side, Height = side, CornerRadius = new(big ? 18 : 14), Background = Theme.B("Hover"), Child = Ui.Icon("\uE8D6", 30, "Fg2") };
        var note = Ui.Icon("\uE8D6", 13, "Accent"); if (tint != null) note.Foreground = tint; var badge = new Border { Width = 28, Height = 28, CornerRadius = new(9), BorderThickness = new(2), Child = note, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new(0, 0, -7, -6), ToolTip = t.AppName }; badge.SetResourceReference(Border.BackgroundProperty, Theme.Now.glass ? "Menu" : "Bg"); if (tint != null) badge.BorderBrush = tint; else badge.SetResourceReference(Border.BorderBrushProperty, "Line");
        var pic = new Grid { Width = side, Height = side }; pic.Children.Add(cover); pic.Children.Add(badge);
        var name = new Marquee(Ui.Text(t.Title, big ? 22 : 18, "Fg", true)); var by = Ui.Text(t.Artist + (t.Album != "" && t.Album != t.Title ? " · " + t.Album : ""), big ? 14.5 : 13); by.Opacity = .8; var text = Ui.Stack(Orientation.Vertical, 3, name, by); text.VerticalAlignment = VerticalAlignment.Center;
        var vis = S.Visualizer == "aucun" || !t.Playing ? null : new Visualizer(S.Visualizer, 7) { Width = big ? 44 : 36, Height = big ? 30 : 24, Tint = tint };
        var keys = Ui.Stack(Orientation.Horizontal, 4, Ui.IconBtn("\uF8AC", Media.Prev, T("Précédent"), big ? 22 : 19, false, big ? 46 : 42), Ui.IconBtn(t.Playing ? "\uF8AE" : "\uF5B0", Media.PlayPause, null, big ? 30 : 25, false, big ? 54 : 48), Ui.IconBtn("\uF8AD", Media.Next, T("Suivant"), big ? 22 : 19, false, big ? 46 : 42)); keys.VerticalAlignment = VerticalAlignment.Center;
        var top = Ui.Cols("auto,*,auto,auto", 16, pic, text, vis, keys);
        var bar = new ProgressBar2 { Height = big ? 40 : 28, Tint = tint, Seed = (t.Title + t.Artist).Aggregate(17, (h, c) => h * 31 + c), Seek = t.CanSeek && t.Length > TimeSpan.Zero ? v => Media.Seek(t.Length * v) : null };
        var a = Ui.Text("0:00", 12, "Fg", true); var b = Ui.Text("", 12, "Fg", true); a.Opacity = b.Opacity = .8; a.MinWidth = b.MinWidth = 110; b.TextAlignment = TextAlignment.Right; a.VerticalAlignment = b.VerticalAlignment = VerticalAlignment.Center;
        Ui.Live(bar, 500, () => { if (Media.Now is not { } n) return; bar.Set(n.Length > TimeSpan.Zero ? n.Position / n.Length : 0); a.Text = Ui.Dur(n.Position); b.Text = n.Length > TimeSpan.Zero ? "-" + Ui.Dur(n.Length - n.Position) : ""; });
        var (vol, wheel) = Volume(t); var more = Ui.Stack(Orientation.Horizontal, 8, Dye(Ui.IconBtn("\uE8B1", Media.Shuffle, T("Aléatoire"), 13, false, 28), t.Shuffle ? 1 : .5), vol, Dye(Ui.IconBtn("\uED1E", ToggleLyrics, T("Paroles"), 13, false, 28), S.Lyrics ? 1 : .5)); more.HorizontalAlignment = HorizontalAlignment.Center;
        var main = Ui.Stack(Orientation.Vertical, 0, top, bar, Ui.Cols("auto,*,auto", 0, a, more, b)); bar.Margin = big ? new(0, 24, 0, 8) : new(0, 13, 0, 3); if (big) main.VerticalAlignment = VerticalAlignment.Center; main.Background = Brushes.Transparent; main.MouseWheel += (_, e) => { wheel(Math.Sign(e.Delta) * .04f); e.Handled = true; };
        UIElement body = S.Lyrics ? Ui.Rows("auto,*", 8, main, LyricsView(t)) : main; var card = new Border { CornerRadius = new(16), Padding = new(6, 2, 6, 0), Child = body }; if (!art) { card.Padding = new(14, 8, 14, 6); card.SetResourceReference(Border.BackgroundProperty, "Tile"); } return card;
    }
    /// <summary>Le volume de l'application qui joue, sans toucher au jeu ni à l'appel. La molette marche sur toute la carte.</summary>
    static (FrameworkElement view, Action<float> step) Volume(Track t)
    {
        var l = new List<NAudio.CoreAudioApi.SimpleAudioVolume>(); float Get() { try { return l.Count > 0 ? l[0].Volume : 0; } catch { l.Clear(); return 0; } } bool Off() { try { return l.Count > 0 && l[0].Mute; } catch { return false; } }
        var ic = Ui.IconBtn("\uE767", null, T("Volume de la musique"), 13, false, 26); Slider s = null; void Show() { float v = Get(); bool off = Off(); ic.Content = Ui.Icon(off || v == 0 ? "\uE74F" : v < .34 ? "\uE993" : v < .67 ? "\uE994" : "\uE995", 13); s.Opacity = off ? .4 : 1; s.ToolTip = $"{t.AppName} : {v * 100:0} %"; }
        void Set(double v) { foreach (var x in l) { x.Volume = (float)Math.Clamp(v, 0, 1); if (x.Mute && v > 0) x.Mute = false; } Show(); }
        s = Ui.Slide(Get(), 0, 1, Set); s.Width = 66; s.VerticalAlignment = VerticalAlignment.Center; ic.Click += (_, _) => { bool m = !Off(); foreach (var x in l) x.Mute = m; Show(); };
        var p = Ui.Stack(Orientation.Horizontal, 2, ic, s); p.VerticalAlignment = VerticalAlignment.Center; p.Visibility = l.Count > 0 ? Visibility.Visible : Visibility.Hidden; Show();
        // chercher l'application dans la liste des sons est lent : on attend la fin de l'ouverture
        var late = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) }; late.Tick += (_, _) => { late.Stop(); if (!s.IsLoaded) return; l = Audio.Of(t); if (l.Count > 0) { s.Value = Get(); Show(); p.Visibility = Visibility.Visible; } }; s.Loaded += (_, _) => late.Start(); s.Unloaded += (_, _) => late.Stop();
        bool calm = false; Ui.Live(s, 1500, () => { if (!calm) { calm = true; return; } if (l.Count == 0) { l = Audio.Of(t); if (l.Count > 0) p.Visibility = Visibility.Visible; } if (l.Count > 0 && !s.IsMouseOver && Math.Abs(s.Value - Get()) > .005) { s.Value = Get(); Show(); } });
        return (p, d => { if (l.Count == 0) return; float v = Math.Clamp(Get() + d, 0, 1); Set(v); s.Value = v; });
    }
    void ToggleLyrics() { Settings.Now.Lyrics = !Settings.Now.Lyrics; Settings.Touch(false); App.Main.Dispatcher.BeginInvoke(() => App.Refresh("music")); }

    static FrameworkElement LyricsView(Track t)
    {
        var p = new StackPanel(); var sc = Ui.Scroll(p); p.Children.Add(Ui.Dim(T("Recherche des paroles...")));
        Log.Run(async () =>
        {
            var (lines, synced) = await Media.Lyrics(t); p.Children.Clear(); if (lines.Count == 0) { p.Children.Add(Ui.Dim(T("Pas de paroles trouvées pour ce titre."))); return; }
            if (!synced) p.Children.Add(Ui.Dim(T("Paroles sans minutage : fais défiler toi-même."), 11)); var tb = new List<TextBlock>();
            foreach (var l in lines) { var x = Ui.Text(l.Text == "" ? "♪" : l.Text, 15, "Fg", true, true); x.Opacity = synced ? .35 : .9; x.Margin = new(0, 3, 0, 3); if (synced) { var at = l.At; x.Cursor = Cursors.Hand; x.MouseLeftButtonUp += (_, _) => Media.Seek(at); } tb.Add(x); p.Children.Add(x); }
            if (!synced) return; int cur = -1; var tm = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
            tm.Tick += (_, _) =>
            {
                if (Media.Now is not { } n || n.Title != t.Title) return; int i = lines.FindLastIndex(l => l.At <= n.Position + TimeSpan.FromMilliseconds(150)); if (i == cur || i < 0) return; if (cur >= 0) tb[cur].Opacity = .35; cur = i; tb[i].Opacity = 1;
                if (!sc.IsMouseOver) { var y = tb[i].TranslatePoint(new(0, 0), p).Y - sc.ViewportHeight / 2 + 14; Smooth(sc, Math.Max(0, y)); }
            };
            if (sc.IsLoaded) tm.Start(); else sc.Loaded += (_, _) => tm.Start(); sc.Unloaded += (_, _) => tm.Stop();
        }, "Paroles"); return sc;
    }
    static void Smooth(ScrollViewer s, double to) { double from = s.VerticalOffset; var w = System.Diagnostics.Stopwatch.StartNew(); void F(object o, EventArgs e) { double k = Math.Min(1, w.ElapsedMilliseconds / 260.0); s.ScrollToVerticalOffset(from + (to - from) * (1 - Math.Pow(1 - k, 3))); if (k >= 1) CompositionTarget.Rendering -= F; } CompositionTarget.Rendering += F; }
}
