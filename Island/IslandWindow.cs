using System.Windows.Controls.Primitives;
using Shape = System.Windows.Shapes.Path;
namespace LegendPixel;

/// <summary>
/// L'île : fermée, elle ne fait rien du tout (aucune minuterie rapide). Ouverte, elle construit l'onglet demandé,
/// et le libère en se refermant. Les animations ne tournent que pendant un mouvement.
/// </summary>
public class IslandWindow : Window
{
    const double CanvasW = 980, CanvasH = 620;
    public enum Mode { Rest, Toast, Open }
    public Native.Monitor Mon;
    public Mode State { get; private set; } = Mode.Rest;
    public string Tab { get; private set; }
    public bool PinnedOpen;
    public IntPtr H { get; private set; }

    readonly Grid root = new();
    readonly Canvas shapeHost = new() { IsHitTestVisible = true };
    readonly Shape back = new(), glassShape = new(), edgeLine = new() { StrokeThickness = 1, IsHitTestVisible = false };
    readonly Grid body = new() { Background = null };
    readonly Grid restView = new(), toastView = new(), openView = new(); public Grid RestView => restView; public Grid OpenView => openView;
    /// <summary>Porte le contenu et reste immobile à l'écran pendant que la forme grandit autour : rien ne peut trembler.</summary>
    readonly Grid stage = new(); readonly Image scene = new() { Stretch = Stretch.Fill, IsHitTestVisible = false }; string sceneKey; bool restArt;
    readonly EffectLayer effects = new();
    readonly ContentControl page = new() { Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
    readonly StackPanel tabBar = new() { Orientation = Orientation.Horizontal };
    readonly DispatcherTimer openTimer = new(), closeTimer = new() { Interval = TimeSpan.FromMilliseconds(60) }, toastTimer = new(), clock = new(), raise = new() { Interval = TimeSpan.FromSeconds(2) };
    Spring sw = new(150), sh = new(32); TimeSpan lastFrame; bool animating;
    Toast toast; readonly Queue<Toast> queue = new(); int outside; bool typing; IntPtr before; GlassBackdrop glass; Module current;
    bool fullscreen, slim, gameStrip; string fgName = ""; GameStrip strip;
    Settings S => Settings.Now;
    bool Side => S.Edge != "haut"; bool Notch => S.Shape == "notch";

    public IslandWindow(Native.Monitor m)
    {
        Mon = m; Title = "LegendPixel"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; Topmost = true; ResizeMode = ResizeMode.NoResize;
        Width = CanvasW; Height = CanvasH; UseLayoutRounding = true; WindowStartupLocation = WindowStartupLocation.Manual; AllowDrop = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        back.SetResourceReference(Shape.FillProperty, "Bg"); edgeLine.SetResourceReference(Shape.StrokeProperty, "Line");
        shapeHost.Children.Add(glassShape); shapeHost.Children.Add(back); shapeHost.Children.Add(effects); shapeHost.Children.Add(edgeLine);
        openView.Visibility = toastView.Visibility = Visibility.Collapsed;
        body.Children.Add(shapeHost); stage.Children.Add(scene); stage.Children.Add(restView); stage.Children.Add(toastView); stage.Children.Add(openView); body.Children.Add(stage);
        root.Children.Add(body); Content = root;

        openTimer.Tick += (_, _) => { openTimer.Stop(); if (Hovering() && !Pressed()) Open(); };
        closeTimer.Tick += CloseCheck; toastTimer.Tick += (_, _) => { if (Hovering() || ShelfModule.Dragging || gauge?.IsMouseCaptured == true) return; EndToast(); };
        clock.Tick += (_, _) => { RefreshRest(); ArmClock(); }; raise.Tick += (_, _) => { CheckForeground(); Raise(); };
        body.MouseEnter += (_, _) => { if (State == Mode.Rest || State == Mode.Toast && toast.Buttons.Count == 0 && toast.Click == null && toast.Set == null && !toast.Small) { openTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(1, S.OpenDelay)); openTimer.Start(); } };
        body.MouseLeave += (_, _) => openTimer.Stop();
        body.MouseLeftButtonUp += (_, _) => { if (State == Mode.Rest) Open(); else if (State == Mode.Toast && toast?.Click != null) { var c = toast.Click; EndToast(); Log.Try(c, "toast"); } };
        body.MouseWheel += (_, e) => { if (State == Mode.Rest && Activities.Top?.Tab is null) Audio.Step(e.Delta > 0 ? .02f : -.02f); };
        PreviewMouseDown += (_, e) => { if (e.OriginalSource is DependencyObject d && (Up<TextBoxBase>(d) != null || Up<PasswordBox>(d) != null)) BeginTyping(); };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { PinnedOpen = false; Close2(); } };
        DragEnter += (_, e) => { if (ShelfModule.Accepts(e.Data)) { e.Effects = DragDropEffects.Copy; Open("shelf"); } };
        DragOver += (_, e) => { e.Effects = ShelfModule.Accepts(e.Data) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
        Drop += (_, e) => { Module.Get<ShelfModule>().AddData(e.Data); e.Handled = true; };
        Settings.Changed += Restyle; Theme.Changed += Restyle; Activities.Changed += RefreshRest; Media.Changed += RefreshRest; Module.SmallChanged += RefreshRest; Ambi.Changed += RefreshRest;
        Closed += (_, _) => { Settings.Changed -= Restyle; Theme.Changed -= Restyle; Activities.Changed -= RefreshRest; Media.Changed -= RefreshRest; Module.SmallChanged -= RefreshRest; Ambi.Changed -= RefreshRest; if (ShowsClock) { ShowsClock = false; ClockMoved?.Invoke(); } CompositionTarget.Rendering -= Frame; clock.Stop(); raise.Stop(); closeTimer.Stop(); glass?.Dispose(); strip?.Stop(); };
    }
    static T Up<T>(DependencyObject d) where T : DependencyObject { while (d != null && d is not T) d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d); return d as T; }
    static bool Pressed() => Native.GetAsyncKeyState(1) < 0;

    public void Launch()
    {
        H = Native.Handle(this); Native.ExStyle(H, Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW); Place(); Show(); Place(); Restyle();
        sw.Jump(); sh.Jump(); Shapes(); ArmClock(); raise.Start();
    }
    void Place()
    {
        int w = (int)(CanvasW * Mon.Dpi), h = (int)(CanvasH * Mon.Dpi); var b = Mon.Bounds;
        int x = S.Edge switch { "gauche" => b.Left, "droite" => b.Right - w, _ => b.Left + (b.Width - w) / 2 }, y = Side ? b.Top + (b.Height - h) / 2 : b.Top;
        if (App.Testing) y -= App.Away; Native.SetWindowPos(H, Native.TOPMOST, x, y, w, h, Native.SWP_NOACTIVATE | Native.KeepMenus);
    }
    public void Raise() { if (IsVisible && !Snip.On && Ui.OpenMenus == 0) Native.SetWindowPos(H, Native.TOPMOST, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE); }

    void Restyle()
    {
        if (H == IntPtr.Zero) return;
        Place(); Margin = default;
        bool g = Theme.Now.glass;
        Native.SetWindowDisplayAffinity(H, S.HideFromCapture || g ? 0x11u : 0);
        if (g && glass == null) { glass = new GlassBackdrop(this, b => { glassShape.Fill = b; }); } else if (!g && glass != null) { glass.Dispose(); glass = null; glassShape.Fill = null; }
        body.HorizontalAlignment = S.Edge == "droite" ? HorizontalAlignment.Right : HorizontalAlignment.Left; body.VerticalAlignment = VerticalAlignment.Top;
        stage.HorizontalAlignment = Side ? HorizontalAlignment.Stretch : HorizontalAlignment.Left; stage.VerticalAlignment = Side ? VerticalAlignment.Top : VerticalAlignment.Stretch;
        effects.Set(S.Effects ? Theme.Now.effect : ""); RefreshRest(); Shapes();
        if (State == Mode.Open) BuildTabs();
    }

    // ------------------------------------------------------------------ état fermé
    void ArmClock()
    {
        // se réveille une fois par minute, ou chaque seconde s'il y a un minuteur ou un appel à afficher
        clock.Stop(); var n = DateTime.Now;
        clock.Interval = ticking ? TimeSpan.FromMilliseconds(1000 - n.Millisecond + 5) : S.Rest is "cpu" ? TimeSpan.FromSeconds(2) : TimeSpan.FromMilliseconds(60000 - n.Second * 1000 - n.Millisecond + 20);
        clock.Start();
    }
    Visualizer vis; string restKey; TextBlock restText, restDate; bool ticking;
    /// <summary>Vrai quand l'île fermée montre l'heure et la date : la barre du même écran cache alors les siennes.</summary>
    public bool ShowsClock { get; private set; }
    public static event Action ClockMoved;
    /// <summary>Le seul onglet que l'île fermée doit montrer, ou null en automatique.</summary>
    Module Alone => S.RestTab == "" ? null : Module.All.FirstOrDefault(x => x.Id == S.RestTab && x.HasSmall && !S.HiddenTabs.Contains(x.Id));
    static string DateText => DateTime.Now.ToString("ddd d MMM", L.Culture);
    public void RefreshRest()
    {
        if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(RefreshRest); return; }
        if (H == IntPtr.Zero || gone) return;
        bool was = ShowsClock; ShowsClock = ticking = restArt = false; DrawRest(); Scenery(); if (was != ShowsClock) ClockMoved?.Invoke();
    }
    void DrawRest()
    {
        CheckForeground();
        if (gameStrip && (State == Mode.Rest || strip != null))
        {
            if (State != Mode.Rest) return; // onglet ou message affiché : la bande attend dessous
            void Fit() { if (State != Mode.Rest || strip == null) return; Ui.Fit(strip.View); Target(Math.Ceiling(strip.View.DesiredSize.Width / 12) * 12 + 18, 24); }
            strip ??= new GameStrip(); if (!restView.Children.Contains(strip.View)) { restView.Children.Clear(); vis = null; restView.Children.Add(strip.View); restKey = "strip"; strip.Start(Fit); }
            Fit(); return; // toujours redemander la petite taille : après un onglet ou un message, l'île est encore grande
        }
        if (strip != null) { strip.Stop(); strip = null; }
        var alone = Alone; var act = alone == null ? Activities.Top : Activities.List.Where(a => a.Tab == alone.Id).OrderByDescending(a => a.Priority).FirstOrDefault();
        var m = Media.Now; bool music = m != null && m.Playing && (alone == null || alone.Id == "music"); string small = alone != null && act == null && !music ? alone.Small() : null;
        if (slim || S.HideUntilHover && act == null)
        {
            restView.Children.Clear(); vis = null; restKey = null; if (State == Mode.Rest) { if (Side) Target(S.HideUntilHover ? 2 : 7, 130); else Target(130, S.HideUntilHover && !slim ? 2 : 7); }
            body.Opacity = State == Mode.Rest && S.HideUntilHover ? .02 : 1; return;
        }
        body.Opacity = 1; restArt = music && act == null && m.Cover != null;
        ShowsClock = act == null && !music && small == null && S.Rest == "heuredate" && !Side; ticking = act != null || ShowsClock;
        string text = act != null ? act.Text() : music && (S.RestSongTitle || alone != null) ? m.Title : small ?? (ShowsClock ? L.Hour(DateTime.Now, true) : RestLine());
        if (Side && text.Length > 7 && S.Rest != "cpu") text = "";
        bool badge = S.LightsBadge && Ambi.Syncing;
        string key = $"{S.CoverBackground}|{act?.Id}|{act?.Icon}|{music}|{m?.CoverId}|{Side}|{S.Visualizer}|{Theme.Now.id}|{S.Accent}|{S.Rest}|{S.RestTab}|{small != null}|{badge}";
        if (key != restKey) // ne reconstruit que si la disposition change ; sinon seul le texte est mis à jour
        {
            restKey = key; restView.Children.Clear(); vis = null; restDate = null;
            restText = Ui.Text(text, Side ? 11 : 12.5, "Fg", true); restText.TextAlignment = TextAlignment.Center; restText.MaxWidth = Side ? 40 : 260;
            FrameworkElement left = null, right = null;
            if (act != null) { var ic = Ui.Icon(act.Icon, 14, "Accent"); if (act.Color is { } c) ic.Foreground = new SolidColorBrush(c); left = ic; if (act.Pulse) { var a = new DoubleAnimation(1, .35, TimeSpan.FromSeconds(.9)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever }; Timeline.SetDesiredFrameRate(a, 8); ic.BeginAnimation(OpacityProperty, a); } }
            else if (small != null) left = Ui.Icon(alone.Icon, 14, "Accent");
            else if (music) left = m.Cover != null ? Ui.Image(m.Cover, 22, 22, Math.Min(11, S.Corner / 3)) : Ui.Icon("", 14, "Accent");
            if (music && S.Visualizer != "aucun") right = vis = new Visualizer(S.Visualizer) { Width = 22, Height = 14, Tint = restArt && S.CoverBackground ? new SolidColorBrush(CoverArt.Tint(m.Color)) : null };
            else if (ShowsClock) { restText.TextAlignment = TextAlignment.Left; right = restDate = Ui.Dim(DateText, 12); }
            else if (S.Rest == "familier" && act == null && !music && small == null) left = new PixelPet();
            var p = new StackPanel { Orientation = Side ? Orientation.Vertical : Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            foreach (var e in new[] { left, text == "" && act == null && small == null && S.Rest != "cpu" ? null : restText, right }) if (e != null) { if (p.Children.Count > 0) e.Margin = Side ? new(0, 8, 0, 0) : new(11, 0, 0, 0); p.Children.Add(e); }
            if (badge) p.Children.Add(new System.Windows.Shapes.Ellipse { Width = 7, Height = 7, Fill = Halo.Glow, Margin = Side ? new(0, 8, 0, 0) : new(10, 1, 0, 0), ToolTip = T("Synchronisation des lumières active") });
            restView.Children.Add(p);
        }
        else if (restText != null) { restText.Text = text; if (restDate != null) restDate.Text = DateText; }
        if (restDate != null) { Ui.Fit(restText); restText.MinWidth = Math.Max(restText.MinWidth, Math.Ceiling(restText.DesiredSize.Width)); } // les secondes qui changent ne font pas bouger la date
        if (State == Mode.Rest)
        {
            Ui.Fit(restView); var d = restView.DesiredSize;
            if (Side) Target(40, Math.Max(90, d.Height + 30)); else Target(Math.Max(120, Math.Ceiling(d.Width / 6) * 6 + 30), fullscreen && alone != null ? 26 : 32);
        }
        ArmClock();
    }
    string RestLine()
    {
        var n = DateTime.Now; var t = Side ? L.Hour(n).Replace(":", "\n").Replace(" ", "\n") : L.Hour(n);
        return S.Rest switch { "date" => n.ToString(Side ? "d\nMMM" : "ddd d MMM", L.Culture), "meteo" => Weather.Short ?? t, "batterie" => Power.Percent is { } p ? p + " %" : t, "cpu" => Stats.RestText(), "evenement" => CalendarModule.NextShort() ?? t, "familier" or "rien" => "", _ => t };
    }

    /// <summary>Appelée quand la fenêtre active change (événement Windows), pas en boucle.</summary>
    bool gone; protected override void OnClosing(System.ComponentModel.CancelEventArgs e) { gone = true; base.OnClosing(e); }
    public void CheckForeground()
    {
        if (gone) return;
        bool full = Native.IsFullscreen(Mon, out var fg); if (App.Testing) { full = false; fg = IntPtr.Zero; } fgName = full ? Native.ProcessName(fg) : "";
        bool max = !full && S.SlimMax && fg != IntPtr.Zero && Native.IsZoomed(fg) && Native.MonitorFromWindow(fg, 2) == Mon.H && Native.Pid(fg) != Environment.ProcessId;
        var alone = Alone; bool inGame = full && S.Fullscreen == "jeu" && (S.StripEveryApp || Games.IsGame(fg, fgName));
        bool game = alone == null ? S.StripAlways || inGame : alone.Id == "games" && (inGame || !full && !max); // « que cet onglet » remplace aussi la bande de jeu
        bool hide = full && S.Fullscreen == "cacher" && State == Mode.Rest;
        bool nslim = !game && (full || max) && !(alone == null ? Activities.Top is { Priority: >= 80 } : inGame);
        if (hide == IsVisible) { if (hide) Hide(); else { Show(); Raise(); } }
        if (full == fullscreen && nslim == slim && game == gameStrip) return;
        fullscreen = full; slim = nslim; gameStrip = game; restKey = null; Dispatcher.BeginInvoke(RefreshRest);
    }

    // ------------------------------------------------------------------ ouverture et fermeture
    public bool Hovering()
    {
        if (!IsVisible || !Native.GetCursorPos(out var p) || !Native.GetWindowRect(H, out var r)) return false;
        double d = Mon.Dpi, pad = State == Mode.Open ? 14 : 3, w = sw.Target, h = sh.Target, x = (p.X - r.Left) / d, y = (p.Y - r.Top) / d;
        double o = Notch ? 0 : S.TopOffset, left = S.Edge switch { "gauche" => o, "droite" => CanvasW - w - o, _ => (CanvasW - w) / 2 }, top = Side ? (CanvasH - h) / 2 : o;
        return x >= left - pad && x <= left + w + pad && y >= top - pad - o && y <= top + h + pad;
    }
    public void Toggle(string tab = null) { if (State == Mode.Open && (tab == null || tab == Tab)) { PinnedOpen = false; Close2(); } else { Open(tab); PinnedOpen = true; } }
    public void Open(string tab = null)
    {
        openTimer.Stop(); if (gone) return; if (!IsVisible) { Show(); Raise(); }
        var vis0 = Module.Visible().ToList(); if (vis0.Count == 0) return;
        tab ??= S.ReopenTab switch { "musique" => "music", "encours" => Activities.Top?.Tab ?? S.LastTab, _ => S.LastTab };
        var m = Module.All.FirstOrDefault(x => x.Id == tab) ?? vis0[0];
        if (State == Mode.Open && current == m) return;
        bool first = State != Mode.Open;
        if (toast != null) { toastTimer.Stop(); toast = null; toastView.Children.Clear(); toastView.Visibility = Visibility.Collapsed; }
        State = Mode.Open; Tab = m.Id; current = m; S.LastTab = m.Id; Settings.Touch(false); body.Opacity = 1;
        if (first) { BuildFrame(); outside = 0; closeTimer.Start(); Raise(); }
        restView.Visibility = Visibility.Collapsed; openView.Visibility = Visibility.Visible;
        var size = new Size(m.Shown.Width, m.Shown.Height + 54); double k = S.OpenScale;
        // le contenu garde sa taille finale pendant l'animation : seule la forme bouge, donc aucun recalcul de mise en page
        openView.Width = size.Width; openView.Height = size.Height; openView.LayoutTransform = k == 1 ? null : new ScaleTransform(k, k);
        FrameworkElement v; try { v = m.Build(); } catch (Exception e) { Log.Write($"Onglet {m.Id} : {e}"); v = Ui.Empty("", T("Cet onglet a rencontré un problème. Détails dans log.txt.")); }
        page.Content = v; BuildTabs(); Scenery();
        Fade(first ? openView : v, 0, 1, 180); effects.Run(true); Target(size.Width * k, size.Height * k);
    }
    /// <summary>Le décor : la pochette floutée, derrière l'onglet musique et derrière l'encoche fermée quand elle montre la musique. C'est la même image dans les deux cas, la forme en découpe juste plus ou moins : l'ouverture est continue.</summary>
    void Scenery()
    {
        if (H == IntPtr.Zero || gone) return; var m = State == Mode.Open ? current : restArt ? Module.Get<MusicModule>() : null; var key = m?.SceneKey;
        if (key == null) { if (sceneKey == null) return; sceneKey = null; Fade(scene, scene.Opacity, 0, 110, () => { if (sceneKey != null) return; scene.Source = null; Shapes(); }); return; }
        double k = S.OpenScale, w = m.Shown.Width * k + (Side ? 0 : 24), h = (m.Shown.Height + 54) * k + (Side ? 24 : 0); key += $"|{w}x{h}|{S.Edge}|{Theme.Now.id}"; if (key == sceneKey) return; bool was = sceneKey != null; sceneKey = key;
        scene.Width = w; scene.Height = h; scene.HorizontalAlignment = S.Edge switch { "gauche" => HorizontalAlignment.Left, "droite" => HorizontalAlignment.Right, _ => HorizontalAlignment.Center }; scene.VerticalAlignment = Side ? VerticalAlignment.Center : VerticalAlignment.Top;
        ImageSource i = null; Log.Try(() => i = m.Scene(w, h, Mon.Dpi), "Décor"); scene.Source = i; if (!was) Fade(scene, 0, 1, 180); Shapes();
    }
    public void Reopen(string tab) { current = null; Open(tab); }
    void BuildFrame()
    {
        foreach (FrameworkElement x in new FrameworkElement[] { tabBar, page }) (x.Parent as Panel)?.Children.Remove(x);
        openView.Children.Clear(); openView.HorizontalAlignment = S.Edge switch { "gauche" => HorizontalAlignment.Left, "droite" => HorizontalAlignment.Right, _ => HorizontalAlignment.Center }; openView.VerticalAlignment = Side ? VerticalAlignment.Center : VerticalAlignment.Top;
        var pin = Ui.IconBtn(PinnedOpen ? "" : "", null, T("Garder ouvert"), 12, false, 28); pin.Click += (_, _) => { PinnedOpen = !PinnedOpen; pin.Content = Ui.Icon(PinnedOpen ? "" : "", 12, PinnedOpen ? "Accent" : "Fg"); };
        only = Ui.IconBtn("\uE73F", null, null, 12, false, 28); only.Click += (_, _) => { S.RestTab = S.RestTab == Tab ? "" : Tab; Settings.Touch(); BuildTabs(); };
        var gear = Ui.IconBtn("", () => { PinnedOpen = false; Close2(); SettingsWindow.Open(); }, T("Réglages"), 13, false, 28);
        var top = Ui.Cols("*,auto,auto,auto", 2, tabBar, only, pin, gear); tabBar.Margin = default; top.Margin = new(12, 8, 12, 0); top.Height = 32;
        top.MouseWheel += (_, e) => { var l = Module.Visible().ToList(); int i = l.FindIndex(x => x.Id == Tab) - Math.Sign(e.Delta); if (i >= 0 && i < l.Count) Open(l[i].Id); e.Handled = true; };
        top.Background = Brushes.Transparent; page.Margin = new(14, 8, 14, 14); openView.Children.Add(Ui.Rows("auto,*", 0, top, page));
    }
    Button only;
    void BuildTabs()
    {
        bool mine = S.RestTab == Tab; only.Visibility = current.HasSmall ? Visibility.Visible : Visibility.Collapsed; only.Content = Ui.Icon("\uE73F", 12, mine ? "Accent" : "Fg"); only.ToolTip = T(mine ? "En petit, seul cet onglet s'affiche. Clique pour revenir à l'automatique." : "En petit, n'afficher que cet onglet");
        tabBar.Children.Clear(); var l = Module.Visible().ToList(); double box = Math.Min(34, (current.Shown.Width - 158) / Math.Max(1, l.Count));
        foreach (var m in l)
        {
            var mm = m; bool on = m.Id == Tab; var b = Ui.IconBtn(m.Icon, () => Open(mm.Id), T(m.Title), 14, false, box); b.Height = 30; b.MouseRightButtonUp += (_, e) => { e.Handled = true; TabMenu(b, mm); }; b.Opacity = on ? 1 : .55;
            if (on) { b.SetResourceReference(BackgroundProperty, "Tile"); ((TextBlock)b.Content).SetResourceReference(TextBlock.ForegroundProperty, "Accent"); }
            tabBar.Children.Add(b);
        }
        Button plus = null; plus = Ui.IconBtn("\uE710", () => TabMenu(plus, null), T("Choisir les onglets"), 12, false, Math.Min(26, box)); plus.Height = 30; plus.Opacity = .9; tabBar.Children.Add(plus);
    }
    /// <summary>Choisir les onglets sans quitter l'île : clic droit sur un onglet, ou le petit « + ».</summary>
    public ContextMenu TabMenu(FrameworkElement at, Module m)
    {
        var l = Module.Visible().ToList(); void Save() { Settings.Touch(); if (State == Mode.Open) { if (S.HiddenTabs.Contains(Tab)) Open(Module.Visible().First().Id); else BuildTabs(); } }
        void Move(int d) { int i = l.IndexOf(m), j = i + d; if (j < 0 || j >= l.Count) return; (l[i], l[j]) = (l[j], l[i]); S.TabOrder = l.Concat(Module.All.Where(x => S.HiddenTabs.Contains(x.Id))).Select(x => x.Id).ToList(); Save(); }
        void Flip(Module x) { if (!S.HiddenTabs.Remove(x.Id)) { if (Module.Visible().Count() < 2) return; S.HiddenTabs.Add(x.Id); } Save(); }
        var items = new List<(string, Action, bool)>(); if (m != null) { items.Add((T("Déplacer à gauche"), () => Move(-1), false)); items.Add((T("Déplacer à droite"), () => Move(1), false)); items.Add((T("Retirer cet onglet"), () => Flip(m), false)); }
        else foreach (var x in Module.All) { var y = x; items.Add((T(x.Title), () => Flip(y), !S.HiddenTabs.Contains(x.Id))); }
        var menu = Ui.Menu(items.ToArray()); if (m == null) foreach (var i in menu.Items.OfType<MenuItem>()) i.IsCheckable = i.StaysOpenOnClick = true; /* on coche plusieurs onglets d'affilée */ menu.HorizontalOffset = at.TranslatePoint(new(0, 0), tabBar).X; at = tabBar; menu.PlacementTarget = at; menu.Placement = PlacementMode.Bottom; menu.IsOpen = true; return menu;
    }
    void CloseCheck(object s, EventArgs e)
    {
        if (PinnedOpen || typing && IsActive || Ui.OpenMenus > 0 || Pressed() || Hovering() || ShelfModule.Dragging) { outside = 0; return; }
        if (++outside > 4) Close2();
    }
    public void Close2()
    {
        if (State != Mode.Open) return;
        closeTimer.Stop(); State = Mode.Rest; current = null; EndTyping(); effects.Run(false); restKey = null;
        var old = page.Content as FrameworkElement; Fade(openView, openView.Opacity, 0, 110, () => { if (State == Mode.Open) return; openView.Visibility = Visibility.Collapsed; page.Content = null; tabBar.Children.Clear(); App.TrimSoon(); });
        restView.Visibility = Visibility.Visible; Fade(restView, 0, 1, 260); RefreshRest();
        if (queue.Count > 0) Dispatcher.BeginInvoke(() => ShowToast(queue.Dequeue()));
    }
    void BeginTyping() { if (typing) return; typing = true; before = Native.GetForegroundWindow(); Native.ExStyle(H, 0, Native.WS_EX_NOACTIVATE); Activate(); }
    public void FocusInput(FrameworkElement box) { BeginTyping(); box.Dispatcher.BeginInvoke(DispatcherPriority.Input, () => { box.Focus(); Keyboard.Focus(box); }); }
    void EndTyping() { if (!typing) return; typing = false; Native.ExStyle(H, Native.WS_EX_NOACTIVATE); if (IsActive && before != IntPtr.Zero && before != H) Native.SetForegroundWindow(before); }

    // ------------------------------------------------------------------ messages
    public void ShowToast(Toast t)
    {
        if (gone) return;
        bool note = t.Tab == "notifications"; if (note && queue.Count < 4 && (State == Mode.Open || State == Mode.Toast && toast.Tab == t.Tab && toast.Id != t.Id)) { queue.Enqueue(t); return; } // une notification attend son tour au lieu d'être perdue
        if (State == Mode.Open) { if (t.Level == null && !t.Small && t.Buttons.Count > 0) queue.Enqueue(t); return; }
        if (State == Mode.Toast && toast.Id != t.Id && toast.Buttons.Count > 0 && t.Buttons.Count == 0) { if (!t.Small) queue.Enqueue(t); return; }
        if (t.Level is { } up && State == Mode.Toast && toast.Id == t.Id && gauge != null && toastView.IsVisible) { toast = t; gaugeIcon.Text = t.Glyph; Ui.Glide(gauge, up); toastTimer.Stop(); toastTimer.Interval = TimeSpan.FromSeconds(t.Seconds); toastTimer.Start(); return; } // la jauge déjà à l'écran glisse vers sa nouvelle valeur
        gauge = null; bool same = State == Mode.Toast && toast.Id == t.Id && t.Id != ""; toast = t; State = Mode.Toast; if (!IsVisible) Show();
        toastView.Children.Clear(); FrameworkElement v;
        if (t.Level is { } lv)
        {
            var n = Ui.Text(Math.Round(lv * 100) + "", 12.5, "Fg", true); n.Width = 28; n.TextAlignment = TextAlignment.Right; gauge = Ui.Slide(lv, 0, 1, x => toast?.Set?.Invoke(x)); gauge.Width = 176; gauge.VerticalAlignment = VerticalAlignment.Center; gauge.IsHitTestVisible = t.Set != null; gauge.ValueChanged += (_, e) => n.Text = Math.Round(e.NewValue * 100) + ""; gaugeIcon = Ui.Icon(t.Glyph, 16, "Accent"); gaugeIcon.Width = 20; v = Ui.Stack(Orientation.Horizontal, 10, gaugeIcon, gauge, n);
        }
        else if (t.View != null) v = t.View();
        else if (t.Small) v = Ui.Stack(Orientation.Horizontal, 9, Ui.Icon(t.Glyph, 14, "Accent"), Ui.Text(t.Title, 12.5, "Fg", true));
        else
        {
            var ic = t.Image != null ? (FrameworkElement)(t.Drag != null ? Ui.Image(t.Image, 104, 62, 9) : Ui.Image(t.Image, 36, 36, 9)) : Ui.Icon(t.Glyph, 20, "Accent"); ic.VerticalAlignment = VerticalAlignment.Top;
            var ti = Ui.Text(t.Title, 13, "Fg", true); var tx = string.IsNullOrEmpty(t.Text) ? null : Ui.Dim(t.Text, 12, true); if (tx != null) { tx.MaxHeight = 52; tx.Margin = new(0, 2, 0, 0); }
            StackPanel bt = null; if (t.Buttons.Count > 0) { bt = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 9, 0, 0) }; foreach (var (text, click) in t.Buttons) { var b = Ui.Btn(text, () => { EndToast(); click?.Invoke(); }, null, bt.Children.Count == 0); b.Margin = new(0, 0, 7, 0); bt.Children.Add(b); } }
            var col = Ui.Stack(Orientation.Vertical, 2, ti, tx, bt); col.Width = 290; v = Ui.Stack(Orientation.Horizontal, 13, ic, col);
        }
        v.Margin = t.Level != null || t.Small || t.View != null ? new(16, 0, 16, 0) : new(18, 13, 18, 14); v.HorizontalAlignment = HorizontalAlignment.Center; v.VerticalAlignment = VerticalAlignment.Center;
        if (t.Drag != null) { var all = new Border { Background = Brushes.Transparent, Child = v }; Ui.DragFile(all, t.Drag, t.Click == null ? null : () => { var c = t.Click; EndToast(); c(); }); v = all; }
        toastView.Children.Add(v); toastView.Visibility = Visibility.Visible; restView.Visibility = Visibility.Collapsed; body.Opacity = 1;
        v.Measure(new(double.PositiveInfinity, double.PositiveInfinity)); if (!same) Fade(toastView, 0, 1, 200);
        Target(v.DesiredSize.Width + 8, Math.Max(36, v.DesiredSize.Height)); toastTimer.Stop(); if (!double.IsInfinity(t.Seconds)) { toastTimer.Interval = TimeSpan.FromSeconds(t.Seconds); toastTimer.Start(); } Raise();
    }
    Slider gauge; TextBlock gaugeIcon;
    public void EndToast(string id = null)
    {
        if (id != null && toast?.Id != id) return; toastTimer.Stop(); if (State != Mode.Toast) return;
        toast = null; State = Mode.Rest; toastView.Visibility = Visibility.Collapsed; toastView.Children.Clear(); restKey = null; restView.Visibility = Visibility.Visible; Fade(restView, 0, 1, 260); RefreshRest();
        if (queue.Count > 0) ShowToast(queue.Dequeue());
    }

    // ------------------------------------------------------------------ mouvement
    static void Fade(UIElement e, double from, double to, int ms, Action done = null)
    {
        var a = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms / Math.Max(.3, Settings.Now.AnimSpeed))) { EasingFunction = new QuadraticEase() }; if (done != null) a.Completed += (_, _) => done(); e.BeginAnimation(OpacityProperty, a);
    }
    public Size Wanted => new(sw.Target, sh.Target);
    void Target(double w, double h)
    {
        w = Math.Min(w, CanvasW - 40); h = Math.Min(h, CanvasH - 20);
        if (sw.Target == w && sh.Target == h && !animating && sw.Value == w) return; sw.Target = w; sh.Target = h; if (animating) return; animating = true; lastFrame = default; CompositionTarget.Rendering += Frame; glass?.Wake();
    }
    void Frame(object s, EventArgs e)
    {
        var t = ((RenderingEventArgs)e).RenderingTime; if (t == lastFrame) return; double dt = lastFrame == default ? 1 / 60.0 : Math.Min(.034, (t - lastFrame).TotalSeconds); lastFrame = t;
        double k = 420 * S.AnimSpeed * S.AnimSpeed, z = .96; // pas de rebond
        bool go = false; go |= sw.Step(dt, k, z); go |= sh.Step(dt, k, z); Shapes(); if (go) return;
        animating = false; CompositionTarget.Rendering -= Frame;
    }
    void Shapes()
    {
        // tout tombe sur des pixels entiers, et la forme grandit d'autant de chaque côté : sinon l'arrondi de Windows décale le contenu d'un pixel à gauche, à droite, à gauche...
        double dp = Mon.Dpi, w = Math.Max(1, sw.Value), h = Math.Max(1, sh.Value), o = Notch ? 0 : S.TopOffset; int all = (int)((Side ? CanvasH : CanvasW) * dp), at = (int)Math.Round((all - (Side ? h : w) * dp) / 2); double full = all / dp, off = at / dp, size = (all - 2 * at) / dp;
        if (Side) { h = size; w = Math.Round(w * dp) / dp; stage.Width = double.NaN; stage.Height = full; stage.Margin = new(0, -off, 0, -off); body.Margin = S.Edge == "gauche" ? new(o, off, 0, 0) : new(0, off, o, 0); }
        else { w = size; h = Math.Round(h * dp) / dp; stage.Height = double.NaN; stage.Width = full; stage.Margin = new(-off, 0, -off, 0); body.Margin = new(off, o, 0, 0); }
        body.Width = w; body.Height = h;
        var g = Outline(w, h, S.Edge, Notch, S.Corner); back.Data = g; if (glass != null) glassShape.Data = g; edgeLine.Data = Theme.Now.glass || Theme.Now.id is "blanc" or "noir" or "graphite" ? g : null; effects.Clip = g; effects.Width = w; effects.Height = h;
        openView.Clip = null; body.Clip = scene.Source != null || State == Mode.Open || openView.Visibility == Visibility.Visible ? g : null;
    }
    /// <summary>Le contour : pilule flottante, ou encoche avec ses deux petites courbes vers le bord de l'écran.</summary>
    public static Geometry Outline(double w, double h, string edge, bool notch, double corner)
    {
        double along = edge == "haut" || edge == "bas" ? w : h, deep = edge == "haut" || edge == "bas" ? h : w, r = Math.Min(corner, Math.Min(deep / 2, along / 2)) * (deep < 60 ? .75 : 1), ear = Math.Min(deep < 60 ? 7 : 12, deep / 2);
        if (!notch) { var rg = new RectangleGeometry(new(0, 0, w, h), Math.Min(corner, Math.Min(w, h) / 2), Math.Min(corner, Math.Min(w, h) / 2)); rg.Freeze(); return rg; }
        Point P(double a, double d) => edge switch { "gauche" => new(d, a), "droite" => new(w - d, a), "bas" => new(a, h - d), _ => new(a, d) };
        bool flip = edge is "gauche" or "bas"; SweepDirection cw = flip ? SweepDirection.Counterclockwise : SweepDirection.Clockwise, ccw = flip ? SweepDirection.Clockwise : SweepDirection.Counterclockwise;
        var g = new StreamGeometry(); using (var c = g.Open())
        {
            c.BeginFigure(P(-ear, 0), true, true); var es = new Size(ear, ear); var rs = new Size(r, r);
            c.ArcTo(P(0, ear), es, 0, false, cw, true, true); c.LineTo(P(0, deep - r), true, true); c.ArcTo(P(r, deep), rs, 0, false, ccw, true, true);
            c.LineTo(P(along - r, deep), true, true); c.ArcTo(P(along, deep - r), rs, 0, false, ccw, true, true); c.LineTo(P(along, ear), true, true); c.ArcTo(P(along + ear, 0), es, 0, false, cw, true, true);
        }
        g.Freeze(); return g;
    }
    /// <summary>Position du corps de l'île à l'écran, en pixels réels.</summary>
    public Native.RECT BodyRect()
    {
        Native.GetWindowRect(H, out var r); double d = Mon.Dpi, w = sw.Value * d, h = sh.Value * d, o = (Notch ? 0 : S.TopOffset) * d;
        int x = (int)(S.Edge switch { "gauche" => r.Left + o, "droite" => r.Right - w - o, _ => r.Left + (r.Width - w) / 2 }), y = (int)(Side ? r.Top + (r.Height - h) / 2 : r.Top + o);
        return new() { Left = x, Top = y, Right = x + (int)w, Bottom = y + (int)h };
    }
    public FrameworkElement Body => body;
    public void JumpToEnd() { sw.Jump(); sh.Jump(); Shapes(); UpdateLayout(); }
}

/// <summary>Un ressort amorti : un mouvement naturel qui peut changer de cible en cours de route.</summary>
public struct Spring(double v)
{
    public double Value = v, Target = v, Speed = 0;
    public void Jump() { Value = Target; Speed = 0; }
    public bool Step(double dt, double k, double damping)
    {
        double c = 2 * Math.Sqrt(k) * damping;
        for (int i = 0; i < 4; i++) { double s = dt / 4; Speed += (k * (Target - Value) - c * Speed) * s; Value += Speed * s; }
        if (Math.Abs(Target - Value) < .3 && Math.Abs(Speed) < 4) { Jump(); return false; }
        return true;
    }
}
