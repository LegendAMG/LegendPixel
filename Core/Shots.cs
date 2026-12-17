namespace LegendPixel;

/// <summary>Mode test (--shots dossier) : dessine chaque onglet hors de l'écran et enregistre son image, pour vérifier après une modification.</summary>
public static class Shots
{
    static string dir;
    static async Task Pic(string n, FrameworkElement e, double pad = 16, int wait = 600, bool dark = false)
    {
        await Task.Delay(wait); e.UpdateLayout(); double W = e.ActualWidth + pad * 2, H = e.ActualHeight + pad * 2; var v = new DrawingVisual(); using (var d = v.RenderOpen()) { d.DrawRectangle(dark ? new SolidColorBrush(Theme.C(Theme.Now.menu)) : new LinearGradientBrush(Color.FromRgb(70, 110, 190), Color.FromRgb(190, 120, 170), 30), null, new(0, 0, W, H)); d.DrawRectangle(new VisualBrush(e) { Stretch = Stretch.None, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new(VisualTreeHelper.GetOffset(e).X - pad, VisualTreeHelper.GetOffset(e).Y - pad, W, H) }, null, new(0, 0, W, H)); }
        var r = new RenderTargetBitmap((int)(W * 1.5), (int)(H * 1.5), 144, 144, PixelFormats.Pbgra32); r.Render(v); using var s = File.Create(Path.Combine(dir, n + ".png")); var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(r)); p.Save(s);
    }
    /// <summary>--shots memoire : ouvre et ferme tout en boucle, et note la mémoire à chaque tour dans log.txt.</summary>
    static async Task Memory()
    {
        var w = App.Main; using var me = System.Diagnostics.Process.GetCurrentProcess(); for (int k = 0; k <= 8; k++)
        {
            if (k > 0) foreach (var m in Module.Visible().ToList()) { w.Open(m.Id); w.PinnedOpen = true; await Task.Delay(220); }
            if (k > 0) for (int i = 0; i < 6; i++) foreach (var f in new Func<FrameworkElement>[] { () => new CalendarPanel(() => { }), () => new QuickPanel(w.Mon, () => { }) }) { var h = new Window { Content = f(), SizeToContent = SizeToContent.WidthAndHeight, Top = -9000, ShowActivated = false, ShowInTaskbar = false }; h.Show(); await Task.Delay(120); h.Close(); }
            w.PinnedOpen = false; w.Close2(); await Task.Delay(6500); me.Refresh(); Log.Write($"Tour {k} : {me.PrivateMemorySize64 >> 20} Mo réservés, {GC.GetTotalMemory(false) >> 10} Ko d'objets, {me.HandleCount} poignées, {me.Threads.Count} fils");
        }
        App.Quit();
    }
    /// <summary>Joue du silence depuis LegendPixel et vérifie que le curseur de la musique ne règle que lui, puis prend l'image de l'onglet.</summary>
    static async Task MusicVolume(Func<Task> shot)
    {
        using var o = new NAudio.Wave.WaveOutEvent(); o.Init(new NAudio.Wave.SilenceProvider(new NAudio.Wave.WaveFormat(44100, 2))); o.Play(); await Task.Delay(700); string me = Path.GetFileNameWithoutExtension(Environment.ProcessPath); var t = new Track { App = me + ".exe", AppName = me, Title = "Let's Get Married", Artist = "Essai", Playing = true, Length = TimeSpan.FromSeconds(216), At = TimeSpan.FromSeconds(80), AtTime = DateTimeOffset.Now };
        Dictionary<string, float> All() { var d = new Dictionary<string, float>(); foreach (var (n, _, v) in Audio.Apps()) d[n] = v.Volume; return d; }
        var l = Audio.Of(t); Log.Write($"Volume musique : {l.Count} session(s) trouvée(s)"); if (l.Count == 0) return; float v0 = l[0].Volume; var a = All(); float gen = Audio.Volume; foreach (var x in l) x.Volume = .4f; var b = All();
        Log.Write($"  {v0:0.00} -> {Audio.Of(t)[0].Volume:0.00}, autres applis changées : {a.Count(k => k.Key != me && b.TryGetValue(k.Key, out var z) && z != k.Value)} sur {a.Count(k => k.Key != me)}, volume général changé : {gen != Audio.Volume}"); if (shot != null) { Media.Show(t); await shot(); } foreach (var x in l) x.Volume = v0;
    }
    /// <summary>--shots fonctions : essaie les services sans écran et note le résultat dans log.txt.</summary>
    static async Task Functions()
    {
        foreach (var x in new[] { "pause dans 20 min", "Appeler Léa demain 18h30", "sport lundi 14:00", "call mom tomorrow 9:15", "pain 7h", "dans 1h30 four" }) { var (t, w) = RemindersModule.Parse(x); Log.Write($"Rappel « {x} » = « {t} » {w:ddd dd/MM HH:mm}"); }
        foreach (var x in new[] { "12*(3+4)", "2^10", "15% * 80", "10/4", "sqrt(81)", "1,5+1", "bonjour" }) Log.Write($"Calcul {x} = {AppList.Calc(x)}");
        var ev = CalendarModule.ParseIcs("BEGIN:VCALENDAR\r\nBEGIN:VEVENT\r\nDTSTART:20261216T090000Z\r\nDTEND:20261216T100000Z\r\nRRULE:FREQ=WEEKLY;COUNT=3\r\nSUMMARY:Réunion\\, équipe\r\nEND:VEVENT\r\nEND:VCALENDAR"); foreach (var e in ev) Log.Write($"Agenda : {e.Title} {e.Start:dd/MM HH:mm}");
        Log.Write("Météo Paris : " + await Weather.SetCity("Paris")); await Task.Delay(3000); Log.Write($"Météo : {Weather.Ready} {Weather.Temp}° {Weather.Words(Weather.Code)}, {Weather.Days.Count} jours"); Weather.RefreshAir(); await Task.Delay(2500); Log.Write("Air : " + Weather.Aqi);
        var ly = await Media.Lyrics(new Track { Artist = "Daft Punk", Title = "One More Time", Length = TimeSpan.FromSeconds(320) }); Log.Write($"Paroles : {ly.lines.Count} lignes, synchronisées {ly.synced}");
        var f = Path.Combine(Settings.Dir, "essai é.txt"); File.WriteAllText(f, "contenu"); PhoneServer.Share(new[] { f }, null); await Task.Delay(2500); var u = PhoneServer.ShareUrl; Log.Write("Partage : " + (u == null ? PhoneServer.Error : "adresse créée")); if (u != null) { var b = "http://localhost:" + new Uri(u).Port; var k = new Uri(u).AbsolutePath; Log.Write($"Page {(await Web.Http.GetAsync(b + k)).StatusCode}, fichier « {await Web.Http.GetStringAsync(b + k + "/0")} », mauvaise clé {(await Web.Http.GetAsync(b + "/s/faux/0")).StatusCode}, deck éteint {(await Web.Http.GetAsync(b + "/deck")).StatusCode}"); PhoneServer.StopShare(); await Task.Delay(2500); try { await Web.Http.GetAsync(b + k); Log.Write("Serveur : ENCORE OUVERT"); } catch { Log.Write("Serveur : bien fermé"); } }
        await MusicVolume(null); await Task.Run(() => { for (int i = 0; i < 6; i++) { var w = System.Diagnostics.Stopwatch.StartNew(); var n = CallWatch.Find(_ => false); Log.Write($"Appel : {n ?? "aucun"}, trouvé en {w.Elapsed.TotalMilliseconds:0.0} ms"); Thread.Sleep(300); } });
        var sec = Settings.Protect("secret"); Log.Write("Chiffrement : " + (sec != "secret" && Settings.Unprotect(sec) == "secret")); var l = new TaskCompletionSource<int>(); AppList.Get(a => l.TrySetResult(a.Count)); Log.Write("Applications : " + await l.Task); App.Quit();
    }
    /// <summary>--shots nouveau : jauges, clavier, captures, éditeur, spectre.</summary>
    /// <summary>Un faux changement de mode avec la luminosité qui bouge en même temps : le mode doit rester affiché.</summary>
    static async Task Mode(string d)
    {
        void Bright(int v) { var p = System.Runtime.InteropServices.Marshal.AllocHGlobal(24); System.Runtime.InteropServices.Marshal.StructureToPtr(new Guid("aded5e82-b909-4619-9949-f5d71dac0bcb"), p, false); System.Runtime.InteropServices.Marshal.WriteInt32(p, 16, 4); System.Runtime.InteropServices.Marshal.WriteInt32(p, 20, v); Osd.Power(p); System.Runtime.InteropServices.Marshal.FreeHGlobal(p); }
        Asus.Start(); Bright(60); await Task.Delay(3000); Bright(62); await Task.Delay(700); App.Main.JumpToEnd(); await Pic("luminosite", App.Main.Body, 14, 250); await Task.Delay(2500);
        Asus.Play(1); foreach (var v in new[] { 70, 80, 90, 96 }) { await Task.Delay(60); Bright(v); } await Task.Delay(700); App.Main.JumpToEnd(); await Pic("mode", App.Main.Body, 14, 250); App.EndToast("mode"); var isl = App.Main;
        App.Say(new Toast { Id = "n", Title = "Une notification", Text = "Avec un texte un peu plus long", Glyph = "\uEA8F", Seconds = 9 }); await Task.Delay(900); await Pic("message", isl.Body, 14, 250); App.EndToast("n");
        foreach (var e in new[] { "haut", "droite", "gauche" }) { Settings.Now.Edge = e; Settings.Touch(); await Task.Delay(1200); await Pic("ferme-" + e, isl.Body, 14, 250); isl.PinnedOpen = true; isl.Open("music"); await Task.Delay(1500); await Pic("ouvert-" + e, isl.Body, 14, 250); isl.PinnedOpen = false; isl.Close2(); await Task.Delay(1200); }
    }
    static async Task News(string d)
    {
        dir = d;
        Settings.Now.CaptureFolder = Path.Combine(d, "captures"); var w = App.Main; async Task P(string n) { await Task.Delay(500); w.JumpToEnd(); await Pic(n, w.Body, 14, 250); }
        Log.Write($"son : on règle « {Audio.RealName} » à {Audio.Volume * 100:0} %"); Asus.Start(); var lv = await Task.Run(Asus.Light); Log.Write($"clavier : niveau {lv}, couleur {await Task.Run(Asus.HasColor)}, Windows le pilote {WinLight.Drives}, mode {Asus.Mode}"); if (lv is { } z) Log.Write("clavier : même niveau renvoyé, accepté = " + await Task.Run(() => Asus.Light(z)));
        foreach (var i in await Windows.Devices.Enumeration.DeviceInformation.FindAllAsync(Windows.Devices.Lights.LampArray.GetDeviceSelector())) { var la = await Windows.Devices.Lights.LampArray.FromIdAsync(i.Id); Log.Write($"lampes : {i.Name} {la?.LampArrayKind} {la?.LampCount} lampes {i.Id}"); }
        App.Say(new Toast { Id = "vol", Glyph = Audio.Glyph, Level = .62, Seconds = 9, Set = _ => { } }); await P("jauge"); App.EndToast("vol"); Asus.ShowMode(); await P("mode"); App.EndToast("mode");
        foreach (var t in new[] { "keyboard", "controls" }) { w.Open(t); w.PinnedOpen = true; await Task.Delay(900); await P(t); } w.PinnedOpen = false; w.Close2(); await Task.Delay(600);
        Snip.Open("zone"); var sn = Application.Current.Windows.OfType<SnipWindow>().ToList(); await Task.Delay(700); var s0 = sn.First(x => x.Root.ActualWidth > 0 && x.Root is Grid g0 && g0.Children.OfType<Border>().Count() > 1); s0.Press(new(300, 250)); for (int i = 1; i <= 40; i++) s0.Move(new(300 + i * 16, 250 + i * 9)); await Pic("zone", s0.Root, 0, 200); s0.Release(new(940, 610)); await Task.Delay(1200); await P("capture"); App.EndToast("shot");
        Snip.Open("zone"); await Task.Delay(600); s0 = Application.Current.Windows.OfType<SnipWindow>().First(x => x.Root is Grid g0 && g0.Children.OfType<Border>().Count() > 1); await Pic("outils", s0.Root, 0, 100); Snip.Pick("libre", s0); s0.Press(new(500, 300)); for (int i = 0; i < 60; i++) s0.Move(new(600 - 100 * Math.Cos(i / 9.5), 300 + 100 * Math.Sin(i / 9.5))); s0.Release(new(501, 300)); await Task.Delay(1200); App.EndToast("shot");
        Snip.Open("fenetre"); await Task.Delay(500); s0 = Application.Current.Windows.OfType<SnipWindow>().First(x => x.Root is Grid g0 && g0.Children.OfType<Border>().Count() > 1); s0.Move(new(700, 500)); await Pic("fenetre", s0.Root, 0, 100); Snip.Close(); Log.Write($"captures : {string.Join(", ", Directory.GetFiles(CapturesModule.Folder).Select(f => Path.GetFileName(f) + " " + new FileInfo(f).Length / 1024 + " Ko"))}");
        w.Open("captures"); w.PinnedOpen = true; await Task.Delay(900); await P("captures"); w.PinnedOpen = false; w.Close2();
        var fl = Directory.GetFiles(CapturesModule.Folder)[0]; var ed = new CaptureEditor(fl) { WindowStartupLocation = WindowStartupLocation.Manual, Left = -9000, Top = -9000, ShowActivated = false }; ed.Show(); await Task.Delay(500); ed.Use("fleche"); ed.Press(new(60, 60)); ed.Drag(new(240, 160)); ed.Drop2(new(240, 160)); ed.Use("cadre"); ed.Press(new(280, 40)); ed.Drag(new(420, 150)); ed.Drop2(new(420, 150)); ed.Use("flou"); ed.Press(new(60, 200)); ed.Drag(new(300, 300)); ed.Drop2(new(300, 300)); await Pic("editeur", (FrameworkElement)ed.Content, 12, 500, true); ed.Use("rogner"); ed.Press(new(20, 20)); ed.Drag(new(440, 320)); ed.Drop2(new(440, 320)); Log.Write($"rogné : {ed.Flat().PixelWidth}×{ed.Flat().PixelHeight}"); ed.Undo(); Log.Write($"annulé : {ed.Flat().PixelWidth}×{ed.Flat().PixelHeight}"); ed.Save(); ed.Close();
        var pn = new StackPanel { Orientation = Orientation.Horizontal }; var rnd = new Random(3); foreach (var k in new[] { "pixels", "barres", "onde" }) { var vz = new Visualizer(k, 9) { Width = 92, Height = 52, Margin = new(12) }; var f0 = new float[9]; for (int i = 0; i < 12; i++) { for (int j = 0; j < 9; j++) f0[j] = (float)rnd.NextDouble(); vz.Feed(f0); } pn.Children.Add(vz); } var h1 = new Window { Content = pn, SizeToContent = SizeToContent.WidthAndHeight, Top = -9000, ShowActivated = false, ShowInTaskbar = false, Background = Brushes.Black }; h1.Show(); await Pic("spectre", pn, 0, 20, true); h1.Close();
        var tb = TaskbarHost.Test(); await Task.Delay(900); tb.UpdateLayout(); Log.Write($"barre : {tb.Thick} px réservés à {TaskbarHost.K:0.00} (avant {Math.Ceiling(54 * TaskbarHost.K * tb.Mon.Dpi)})"); File.WriteAllText(Path.Combine(d, "fini.txt"), "ok"); App.Quit(); return;
    }
    public static void Run(string d) => Log.Run(async () =>
    {
        if (d == "memoire") { await Memory(); return; } if (d == "fonctions") { await Functions(); return; }
        dir = d; Directory.CreateDirectory(dir); var w = App.Main; var S = Settings.Now; async Task Tab(string id, string name, int wait = 900) { w.Open(id); w.PinnedOpen = true; w.JumpToEnd(); await Pic(name, w.Body, 16, wait); } void Shut() { w.PinnedOpen = false; w.Close2(); w.JumpToEnd(); }
        if (Path.GetFileName(d) == "lumieres")
        {
            await Task.Delay(1500); Log.Write($"Ambilight : en ligne {Ambi.Online}, synchro {Ambi.Syncing}, {Ambi.Lights.Count} lampes, {Ambi.Profiles.Count} profils"); await Tab("lights", "1-arret", 6000); if (Ambi.Online) { var e = await Ambi.Sync(true); Log.Write("Démarrer : " + (e ?? "ok")); for (int k = 0; k < 60 && Ambi.Lights.Any(l => l.Included && l.Link != "connected"); k++) await Task.Delay(300); await Tab("lights", "2-synchro", 800); Shut(); await Pic("3-repos", w.Body, 24, 900, true); S.TaskbarEdge = "droite"; S.TaskbarSize = 138; var b = TaskbarHost.Test(); await Pic("4-barre", (FrameworkElement)b.Content, 0, 1500, true); b.Close(); Log.Write("Arrêter : " + (await Ambi.Sync(false) ?? "ok")); await Task.Delay(1500); Log.Write("Synchro après arrêt : " + Ambi.Syncing); } App.Quit(); return;
        }
        if (Path.GetFileName(d) == "telephone") { PhoneServer.Deck(true, null); await Task.Delay(45000); await MusicVolume(() => Task.Delay(120000)); App.Quit(); return; } if (Path.GetFileName(d) == "panneaux") { foreach (var (n, x) in new (string, FrameworkElement)[] { ("date", new CalendarPanel(() => { })), ("rapide", new QuickPanel(w.Mon, () => { })) }) { var h = new Window { Content = x, SizeToContent = SizeToContent.WidthAndHeight, WindowStyle = WindowStyle.None, Top = -9000, ShowActivated = false, ShowInTaskbar = false, Background = Brushes.Black }; h.Show(); await Pic("80-" + n, x, 10, 3000, true); h.Close(); } await Task.Delay(4000); await Tab("calls", "appels"); await Tab("calendar", "calendrier"); App.Quit(); return; } if (Path.GetFileName(d) == "barre") { foreach (var e in new[] { "bas", "gauche" }) { S.TaskbarEdge = e; S.TaskbarSize = 100; var b = TaskbarHost.Test(); await Task.Delay(1500); foreach (var z in new[] { 100, 70, 130, 160 }) { S.TaskbarSize = z; TaskbarHost.Resize(); await Task.Delay(900); await Pic($"90-{e}-{z}", (FrameworkElement)b.Content, 0, 300); Native.GetWindowRect(b.Handle, out var r); var o = b.Body.TranslatePoint(new(0, 0), b); Log.Write($"Barre {e} {z} % : fenêtre {r.Width}x{r.Height}, barre {b.Body.ActualWidth * TaskbarHost.K:0}x{b.Body.ActualHeight * TaskbarHost.K:0} à {o.X:0},{o.Y:0}"); } b.Close(); } SettingsWindow.Open("taskbar"); await Task.Delay(1500); App.Quit(); return; } if (Path.GetFileName(d) == "logos") { foreach (var z in new[] { 100, 138 }) { S.TaskbarEdge = "droite"; S.TaskbarSize = z; var b = TaskbarHost.Test(); await Task.Delay(3000); var e = b; var rt = new RenderTargetBitmap((int)(e.ActualWidth * 1.25), (int)(e.ActualHeight * 1.25), 120, 120, PixelFormats.Pbgra32); RenderOptions.SetBitmapScalingMode(rt, BitmapScalingMode.HighQuality); rt.Render(b); using (var f = File.Create(Path.Combine(d, $"logos-{z}.png"))) { var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(rt)); p.Save(f); } b.Close(); } App.Quit(); return; } if (Path.GetFileName(d) == "clic")
        {
            Log.Write("Windows accepte l'envoi : " + AutoClick.Probe()); foreach (var ms in new[] { 10, 50, 100, 1000 })
            {
                var at = new List<double>(); int downs = 0, ups = 0; var tm = System.Diagnostics.Stopwatch.StartNew(); AutoClick.Fake = dn => { if (dn) { at.Add(tm.Elapsed.TotalMilliseconds); downs++; } else ups++; }; S.ClickMs = ms; var cpu = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime; AutoClick.Start(); await Task.Delay(ms == 1000 ? 5500 : 3000); AutoClick.Stop(); cpu = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime - cpu;
                var gaps = at.Zip(at.Skip(1), (a, b) => b - a).ToList(); Log.Write($"{ms} ms : {downs} appuis, {ups} relâchés, écart moyen {gaps.Average():0.00}, mini {gaps.Min():0.0}, maxi {gaps.Max():0.0}, processeur {cpu.TotalMilliseconds / tm.Elapsed.TotalMilliseconds / Environment.ProcessorCount * 100:0.00} %");
            }
            { int c = 0; AutoClick.Fake = dn => { if (dn) c++; }; S.ClickMs = 3600000; AutoClick.Start(); await Task.Delay(300); int c1 = c; S.ClickMs = 100; await Task.Delay(1600); AutoClick.Stop(); int c2 = c; await Task.Delay(500); Log.Write($"Délai changé en marche : {c1} puis {c2} ; après l'arrêt {c}"); }
            S.ClickMs = 1000; w.PinnedOpen = true; w.Open("auto"); w.JumpToEnd(); await Pic("97-arret", w.OpenView, 8, 900, true); AutoKeyboardModule.Toggle(); await Task.Delay(2300); await Pic("98-marche", w.OpenView, 8, 300, true); w.PinnedOpen = false; w.Close2(); await Task.Delay(700); Log.Write("En petit : " + Activities.Top?.Text()); AutoKeyboardModule.Toggle(); Log.Write($"Arrêt par la touche : en marche {AutoClick.On}, activité {Activities.List.Any(a => a.Id == "click")}"); App.Quit(); return;
        }
        if (Path.GetFileName(d) == "nouveau") { await News(d); return; }
        if (Path.GetFileName(d) == "cherche")
        {
            foreach (var q in new[] { "Gestionnaire de périphériques", "gestionnaire de peripherique", "device man", "pilotes", "gest", "panneau", "parametres", "calculatrice", "son", "luminosite", "regedit", "de", "zzz" }) Log.Write(q + " -> " + string.Join(" | ", AppList.SearchSettings(q).Take(5).Select(x => x.name))); Log.Write("introuvables : " + string.Join(", ", AppList.Missing()));
            Settings.Now.OwnStart = true; StartWindow.Toggle(Native.Monitors()[0]); await Task.Delay(2500); int n = 0; foreach (var q in new[] { "Gestionnaire de périphériques", "gest", "zzzqq" }) { StartWindow.Now.Type(q); await Pic("r" + ++n, (FrameworkElement)StartWindow.Now.Content, 8, 1800); } App.Me.Shutdown(); return;
        }
        if (Path.GetFileName(d) == "ouvre")
        {
            await Task.Delay(2500); for (int r = 0; r < 4; r++) { var sw0 = System.Diagnostics.Stopwatch.StartNew(); var gaps = new List<double>(); double lt = 0; void F(object o, EventArgs e) { double n = sw0.Elapsed.TotalMilliseconds; gaps.Add(n - lt); lt = n; } CompositionTarget.Rendering += F; App.Main.PinnedOpen = true; App.Main.Open("music"); double b = sw0.Elapsed.TotalMilliseconds; await Task.Delay(900); CompositionTarget.Rendering -= F; Log.Write($"ouverture {r} : construction {b:0} ms, {gaps.Count} images, pires {string.Join(" ", gaps.OrderByDescending(x => x).Take(5).Select(x => x.ToString("0")))} ms"); if (r == 0) { App.Main.JumpToEnd(); await Pic("musique", App.Main.Body, 14, 250); } App.Main.Close2(); await Task.Delay(1500); }
            App.Me.Shutdown(); return;
        }
        if (Path.GetFileName(d) == "tremble")
        {
            App.Away = 0; await Task.Delay(1500); Snip.Open("zone"); await Task.Delay(900);
            foreach (var sn in Application.Current.Windows.OfType<SnipWindow>().ToList()) { Native.GetWindowRect(Native.Handle(sn), out var sr); var mb = sn.Mon.Bounds; var q = sn.Root.PointFromScreen(new(sr.Left + 1000, sr.Top + 700)); Log.Write($"capture {sn.Mon.Dpi} : fenêtre {sr.Width}×{sr.Height} pour un écran {mb.Width}×{mb.Height}, échelle {sn.Kx:0.000}, le point 1000,700 donne {q.X * sn.Kx:0.0},{q.Y * sn.Ky:0.0}"); }
            Snip.Close(); await Task.Delay(500);
            foreach (var isl in App.Islands.ToList()) { isl.Launch(); } await Task.Delay(500); foreach (var isl in App.Islands) { Native.GetWindowRect(isl.H, out var ir); Log.Write($"île {isl.Mon.Dpi} : échelle de la fenêtre {VisualTreeHelper.GetDpi(isl).DpiScaleX}, {ir.Width}×{ir.Height} en {ir.Left},{ir.Top}, intérieur {isl.ActualWidth}×{isl.ActualHeight}"); }
            foreach (var isl in App.Islands.ToList()) for (int r = 0; r < 2; r++)
            {
                var xs = new List<double>(); var ws = new List<double>(); double dp = isl.Mon.Dpi; void F(object o, EventArgs e) { var c = isl.OpenView; if (!c.IsVisible) return; var p0 = c.PointToScreen(new(0, 0)); xs.Add(p0.X); ws.Add(isl.Body.ActualWidth * dp); }
                var tm = System.Diagnostics.Stopwatch.StartNew(); var gp = new List<double>(); double pv = 0; void G(object o, EventArgs e) { double n0 = tm.Elapsed.TotalMilliseconds; if (n0 < 1300) gp.Add(n0 - pv); pv = n0; } CompositionTarget.Rendering += G; isl.PinnedOpen = true; CompositionTarget.Rendering += F; isl.Open("music"); await Task.Delay(1500); CompositionTarget.Rendering -= F;
                int jumps = xs.Zip(xs.Skip(1)).Count(q => Math.Abs(q.First - q.Second) > .01), back = 0; var dw = ws.Zip(ws.Skip(1), (u, v) => v - u).Where(u => u != 0).ToList(); back = dw.Zip(dw.Skip(1)).Count(q => q.First * q.Second < 0); Log.Write($"écran {dp} essai {r} : {xs.Count} images, contenu bouge {jumps} fois (de {xs.Min():0.00} à {xs.Max():0.00} px), largeur max {ws.Max():0.0} fin {ws[^1]:0.0}, demi-tours {back}"); CompositionTarget.Rendering -= G; Log.Write($"  pires pauses {string.Join(" ", gp.OrderByDescending(u => u).Take(6).Select(u => u.ToString("0")))} ms"); isl.Close2(); await Task.Delay(1500);
            }
            App.Me.Shutdown(); return;
        }
        if (Path.GetFileName(d) == "cout")
        {
            await Task.Delay(2500); var isl = App.Islands[^1]; var st = Settings.Now; var page = new Func<FrameworkElement>(() => isl.OpenView);
            foreach (var mode in new[] { "chauffe", "normal", "sans fond", "sans spectre", "sans fondu", "vide", "normal", "sans fond", "sans spectre", "sans fondu", "vide" })
            {
                st.CoverBackground = mode != "sans fond"; var oldv = st.Visualizer; if (mode == "sans spectre") st.Visualizer = "aucun"; var tm = System.Diagnostics.Stopwatch.StartNew(); var gp = new List<double>(); double pv = 0; void G(object o, EventArgs e) { double n0 = tm.Elapsed.TotalMilliseconds; if (isl.Body.ActualWidth < isl.Wanted.Width - 1 && pv > 0 && n0 - pv > 1) gp.Add(n0 - pv); pv = n0; }
                isl.PinnedOpen = true; isl.Open(mode == "vide" ? "timer" : "music"); if (mode == "sans fondu") isl.OpenView.BeginAnimation(UIElement.OpacityProperty, null); CompositionTarget.Rendering += G; await Task.Delay(1400); CompositionTarget.Rendering -= G; st.Visualizer = oldv; st.CoverBackground = true;
                gp.Sort(); if (gp.Count > 0) Log.Write($"{mode} ({isl.Tab}) : {gp.Count} images, moyenne {gp.Average():0.0} ms, médiane {gp[gp.Count / 2]:0.0}, pire {gp[^1]:0}"); isl.Close2(); await Task.Delay(1200);
            }
            App.Me.Shutdown(); return;
        }
        if (Path.GetFileName(d) == "musique")
        {
            await Task.Delay(2500); Settings.Now.Progress = "signal"; var isl = App.Main; var real = Media.Now; await Pic("0-ferme", isl.Body, 14, 900); App.Say(new Toast { Id = "vol", Glyph = Audio.Glyph, Level = .4, Seconds = 2 }); await Task.Delay(600); await Pic("1-son", isl.Body, 14, 100); App.EndToast("vol"); await Task.Delay(900); isl.PinnedOpen = true; isl.Open("music"); await Task.Delay(1800); await Pic("a-vraie", isl.Body, 14, 250);
            ImageSource Flat(params Color[] c) { var v = new DrawingVisual(); using (var x = v.RenderOpen()) for (int i = 0; i < c.Length; i++) x.DrawRectangle(new SolidColorBrush(c[i]), null, new(0, i * 320.0 / c.Length, 320, 320.0 / c.Length)); var r = new RenderTargetBitmap(320, 320, 96, 96, PixelFormats.Pbgra32); r.Render(v); r.Freeze(); return r; }
            int n = 0; foreach (var (cs, col) in new[] { (new[] { Colors.White, Colors.WhiteSmoke }, Colors.White), (new[] { Colors.Gold, Colors.HotPink, Colors.DeepSkyBlue }, Colors.HotPink) }) { Media.Show(new Track { Title = "Un titre vraiment très très long qui doit défiler parce qu'il ne rentre pas", Artist = "Artiste", Album = "Album", App = "Spotify.exe", AppName = "Spotify", CoverId = "x" + ++n, Cover = Flat(cs), Color = col, Playing = true, CanSeek = true, Length = TimeSpan.FromSeconds(200), At = TimeSpan.FromSeconds(80), AtTime = DateTimeOffset.Now }); await Task.Delay(900); await Pic("b-" + n, isl.Body, 14, 250); }
            Media.Show(real); Settings.Now.CoverBackground = false; isl.Reopen("music"); await Task.Delay(1500); await Pic("c-sans", isl.Body, 14, 250); Settings.Now.CoverBackground = true; isl.Open("clipboard"); await Task.Delay(1500); await Pic("e-autre", isl.Body, 14, 250); isl.PinnedOpen = false; isl.Close2(); await Task.Delay(60); for (int q = 0; q < 4; q++) { await Pic("f-ferme" + q, isl.Body, 14, 90); } await Task.Delay(900); await Pic("g-fin", isl.Body, 14, 250); App.Me.Shutdown(); return;
        }
        if (Path.GetFileName(d) == "menu")
        {
            await Task.Delay(2500); var isl = App.Main; isl.PinnedOpen = true; isl.Open("music"); await Task.Delay(1000); var mn = isl.TabMenu(isl.Body, null); mn.Closed += (_, _) => Log.Write("menu fermé par : " + string.Join(" < ", new System.Diagnostics.StackTrace().GetFrames().Select(f => f.GetMethod()?.DeclaringType?.Name + "." + f.GetMethod()?.Name).Where(x => !x.StartsWith("EventRoute") && !x.StartsWith("RoutedEvent")).Take(22))); await Task.Delay(500);
            string Order() { var ph = ((System.Windows.Interop.HwndSource)PresentationSource.FromVisual(mn))?.Handle ?? IntPtr.Zero; for (var q = Native.FindWindowEx(IntPtr.Zero, IntPtr.Zero, null, null); q != IntPtr.Zero; q = Native.FindWindowEx(IntPtr.Zero, q, null, null)) { if (q == ph) return "menu devant"; if (q == isl.H) return "ÎLE DEVANT"; } return "?"; }
            Log.Write("ouverture : " + Order()); await Task.Delay(5000); Log.Write("après 5 s : " + Order() + ", île " + isl.State);
            var it = mn.Items.OfType<MenuItem>().ToList()[3]; int before = Settings.Now.HiddenTabs.Count; for (int k = 0; k < 2; k++) { it.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); await Task.Delay(600); Log.Write($"onglet {it.Header} cliqué : {Order()}, menu ouvert {mn.IsOpen}, onglets cachés {before} -> {Settings.Now.HiddenTabs.Count}"); }
            isl.Raise(); await Task.Delay(200); Log.Write("remise au premier plan demandée : " + Order()); mn.IsOpen = false; await Task.Delay(400); Log.Write("menus ouverts après fermeture : " + Ui.OpenMenus); App.Me.Shutdown(); return;
        }
        if (Path.GetFileName(d) == "repos")
        {
            await Task.Delay(5000); var me = System.Diagnostics.Process.GetCurrentProcess(); var T0 = new Track { Title = "Essai", Artist = "A", Playing = true, CoverId = "q", Color = Colors.Teal, Length = TimeSpan.FromMinutes(4), AtTime = DateTimeOffset.Now, Cover = Media.Now?.Cover };
            async Task M(string n) { await Task.Delay(1500); me.Refresh(); var c = me.TotalProcessorTime; await Task.Delay(6000); me.Refresh(); Log.Write($"{n} : {(me.TotalProcessorTime - c).TotalMilliseconds / 6000 / Environment.ProcessorCount * 100:0.00} %  (musique {Media.Now?.Playing}, état {App.Main.State})"); }
            for (int r = 0; r < 2; r++) { Settings.Now.CoverBackground = true; Settings.Touch(); await M("avec fond"); Settings.Now.CoverBackground = false; Settings.Touch(); await M("sans fond"); Settings.Now.Visualizer = "aucun"; Settings.Touch(); await M("sans fond ni spectre"); Settings.Now.CoverBackground = true; Settings.Touch(); await M("fond sans spectre"); Settings.Now.Visualizer = "pixels"; }
            App.Me.Shutdown(); return;
        }
        if (Path.GetFileName(d) == "discord")
        {
            using var fake = new FakeDiscord(); var St = Settings.Now; St.DiscordId = St.DiscordSecret = St.DiscordToken = St.DiscordRefresh = ""; await Task.Delay(2500); var isl = App.Main; isl.PinnedOpen = true; isl.Open("calls"); await Task.Delay(1500); await Pic("0-avant", isl.Body, 14, 100); CallsModule.Setup = true; Module.Get<CallsModule>().Notify(); await Task.Delay(500); await Pic("a-relier", isl.Body, 14, 100);
            St.DiscordId = "123456789012345678"; St.DiscordSecret = Settings.Protect("secret-essai"); Discord.Link(); await Task.Delay(2500); Log.Write($"relié {Discord.Linked}, connecté {Discord.On}, erreur {Discord.Error ?? "aucune"}, salon {Discord.Channel}, serveur {Discord.Guild}, {Discord.People.Count} personnes"); await Pic("b-appel", isl.Body, 14, 100);
            fake.Say("SPEAKING_START", "{\"user_id\":\"11\"}"); await Task.Delay(400); await Pic("c-parle", isl.Body, 14, 50); fake.Say("SPEAKING_STOP", "{\"user_id\":\"11\"}");
            Discord.ToggleMute(); await Task.Delay(400); Log.Write($"micro : coupé {Discord.Mute}, casque {Discord.Deaf}"); Discord.ToggleDeaf(); await Task.Delay(400); Log.Write($"casque : micro {Discord.Mute}, casque {Discord.Deaf}"); await Pic("d-coupe", isl.Body, 14, 50); Discord.ToggleMute(); await Task.Delay(400); Log.Write($"rouvrir : micro {Discord.Mute}, casque {Discord.Deaf}");
            Discord.ToggleStream(); await Task.Delay(400); Log.Write("stream " + Discord.Stream); Discord.Volume(Discord.People[0], 50); Discord.Hush(Discord.People[1], true); await Task.Delay(400); Log.Write($"volume {Discord.People[0].Volume}, coupé pour moi {Discord.People[1].Hushed}");
            fake.Say("VOICE_STATE_CREATE", FakeDiscord.Who("15", "Nouveau", false)); fake.Say("VOICE_STATE_DELETE", FakeDiscord.Who("12", "x", false)); await Task.Delay(400); await Pic("e-stream", isl.Body, 14, 50); Discord.ToggleVideo(); await Task.Delay(500); await Pic("f-refus", isl.Body, 14, 50);
            Discord.Leave(); await Task.Delay(800); Log.Write($"après quitter : en appel {Discord.InCall}, connecté {Discord.On}"); await Pic("g-quitte", isl.Body, 14, 100); St.DiscordUntil = DateTime.Now; int cuts = 0; Discord.Changed += () => { if (!Discord.On) cuts++; }; fake.Cut(); await Task.Delay(500); Log.Write("coupures vues " + cuts); Log.Write($"Discord fermé : connecté {Discord.On}");
            Discord.Unstick(); Discord.Wake(); await Task.Delay(1500); Log.Write($"rouvert : connecté {Discord.On}, erreur {Discord.Error ?? "aucune"}, reçu : {string.Join(" ", fake.Seen.Distinct())}"); App.Me.Shutdown(); return;
        }
        if (Path.GetFileName(d) == "apercu")
        {
            await Task.Delay(2500); foreach (var mo in App.Islands.Select(x => x.Mon)) foreach (var ed in new[] { "droite", "gauche", "bas" }) foreach (var frac in new[] { .3, .98 })
            {
                int tk = (int)(58 * mo.Dpi); var bo = mo.Bounds; var pk = new Peek(Enumerable.Range(0, 2).Select(_ => new ManagedShell.WindowsTasks.ApplicationWindow(null, App.Main.H)).ToList(), new(bo.Left + bo.Width * (ed == "bas" ? frac : .5), bo.Top + bo.Height * frac), mo, ed, tk); pk.Show(); await Task.Delay(350); Native.GetWindowRect(Native.Handle(pk), out var pr);
                int space = ed switch { "droite" => bo.Right - tk - pr.Right, "gauche" => pr.Left - bo.Left - tk, _ => bo.Bottom - tk - pr.Bottom }; bool inside = pr.Left >= bo.Left && pr.Top >= bo.Top && pr.Right <= bo.Right && pr.Bottom <= bo.Bottom; double dz = VisualTreeHelper.GetDpi(pk).DpiScaleX;
                Log.Write($"écran {mo.Dpi}, barre à {ed}, {frac} : écart avec la barre {space} px, dans l'écran {inside}, fenêtre {pr.Width}×{pr.Height}, contenu {pk.ActualWidth * dz:0}×{pk.ActualHeight * dz:0}"); pk.Close();
            }
            App.Me.Shutdown(); return;
        }
        if (Path.GetFileName(d) == "onglets")
        {
            await Task.Delay(2500); var isl = App.Main; Log.Write($"premier lancement {Settings.First}, langue {Settings.Now.Lang}, onglets : {string.Join(", ", Module.Visible().Select(x => x.Id))}"); await Pic("00-ferme", isl.Body, 14, 100);
            Log.Write($"enregistrement vidéo : moteur chargé, {ScreenRecorderLib.Recorder.GetDisplays().Count} écran(s)"); App.Say(App.Hello()); await Task.Delay(900); await Pic("01-accueil", isl.Body, 14, 100); App.EndToast("hello"); await Task.Delay(700); isl.PinnedOpen = true; var sizes = new HashSet<string>(); int nb = 10;
            if (Settings.First) { isl.Open("controls"); await Task.Delay(900); await Pic("02-depart", isl.Body, 14, 300); } Settings.Now.HiddenTabs.Clear();
            foreach (var mo in Module.Visible().ToList()) { isl.Open(mo.Id); await Task.Delay(1100); isl.JumpToEnd(); sizes.Add($"{isl.OpenView.Width}x{isl.OpenView.Height}"); await Pic(nb++ + "-" + mo.Id, isl.Body, 14, 300); } Settings.Now.Lyrics = true; isl.Open("music"); await Task.Delay(2500); await Pic("90-paroles", isl.Body, 14, 300);
            Log.Write("tailles : " + string.Join(", ", sizes)); App.Me.Shutdown(); return;
        }
        if (Path.GetFileName(d) == "mode") { await Mode(d); App.Me.Shutdown(); return; }
        if (Path.GetFileName(d) == "glisse")
        {
            var sl = Ui.Slide(.5, 0, 1, v => File.AppendAllText(Path.Combine(d, "valeurs.txt"), $"{v:0.00} ")); sl.Width = 300; sl.VerticalAlignment = VerticalAlignment.Center; var h = new Window { Title = "Essai glisse", Content = sl, Width = 340, Height = 90, WindowStyle = WindowStyle.None, ShowActivated = false, ShowInTaskbar = false, Topmost = true, Left = 800, Top = 700, Background = Brushes.Black }; h.SourceInitialized += (_, _) => Native.ExStyle(Native.Handle(h), Native.WS_EX_NOACTIVATE); void N(string t) => File.AppendAllText(Path.Combine(d, "traces.txt"), t + "\n"); h.PreviewMouseDown += (_, e) => N($"appui {e.GetPosition(sl).X:0},{e.GetPosition(sl).Y:0} sur {e.OriginalSource.GetType().Name} largeur {sl.ActualWidth}"); h.PreviewMouseMove += (_, e) => N($"bouge {e.GetPosition(sl).X:0} capture={sl.IsMouseCaptured} bouton={e.LeftButton} valeur={sl.Value:0.00}"); sl.LostMouseCapture += (_, _) => N("capture perdue"); sl.GotMouseCapture += (_, _) => N("capture prise"); h.PreviewMouseUp += (_, _) => N("lache"); h.Show(); await Task.Delay(400); var a0 = sl.PointToScreen(new(7, 11)); var a1 = sl.PointToScreen(new(293, 11)); File.WriteAllText(Path.Combine(d, "place.txt"), $"{a0.X:0} {a0.Y:0} {a1.X:0}"); await Task.Delay(9000); App.Quit(); return;
        }
        if (Path.GetFileName(d) == "repos")
        {
            S.TaskbarEdge = "droite"; var b = TaskbarHost.Test(); await Task.Delay(3500); var spotify = Media.Now; int k = 0;
            async Task Say(string n) { w.RefreshRest(); await Task.Delay(700); await Task.Delay(120); string t = ""; void Go(DependencyObject o) { if (o is TextBlock { Text: var x }) t += "[" + (x.Length == 1 && x[0] > 0xE000 ? "icône" : x) + "]"; for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) Go(VisualTreeHelper.GetChild(o, i)); } Go(w.RestView); Log.Write($"{n} : île {t} {w.Wanted}, heure dans la barre {b.ClockShown}"); await Pic($"95-{++k}", w.RestView, 10, 100, true); }
            S.Rest = "heuredate"; Media.Show(null); await Say("Rien en cours"); var ws = new HashSet<double>(); for (int z = 0; z < 12; z++) { await Task.Delay(1000); if (Activities.Top == null) ws.Add(w.Wanted.Width); } Log.Write("Largeurs sur 12 s : " + string.Join(" ", ws));
            Media.Show(new Track { Title = "Chanson test", Playing = true }); await Say("Musique"); S.RestTab = "controls"; await Say("Musique, que Contrôles"); S.RestTab = "music"; await Say("Musique, que Musique"); Activities.Set(new("call", "", () => "1:23", 60, "calls")); await Say("Appel, que Musique"); S.RestTab = ""; await Say("Appel, automatique"); S.RestTab = "calls"; await Say("Appel, que Appels"); Activities.Clear("call"); await Say("Plus d'appel, que Appels"); S.RestTab = "reminders"; Module.Get<RemindersModule>().Add("Appeler Léa", DateTime.Now.AddHours(3)); await Say("Que Rappels"); S.RestTab = "shelf"; await Say("Que Étagère (vide)"); S.RestTab = "launcher"; await Say("Lanceur (rien à montrer)"); S.RestTab = "games"; w.CheckForeground(); await Task.Delay(1500); await Say("Que Jeux"); S.RestTab = ""; Media.Show(null); w.CheckForeground(); await Task.Delay(300); await Say("Retour automatique"); S.Rest = "heure"; await Say("Repos : heure seule"); S.Rest = "heuredate";
            w.PinnedOpen = true; w.Open("music"); w.JumpToEnd(); await Pic("96-ouvert", w.OpenView, 8, 900, true);
            Button Only(DependencyObject o) { if (o is Button { ToolTip: string x } bt && x.StartsWith("En petit")) return bt; for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) if (Only(VisualTreeHelper.GetChild(o, i)) is { } r) return r; return null; }
            foreach (var t in new[] { "music", "calendar", "calendar", "web" }) { w.Open(t); await Task.Delay(400); var bt = Only(w.OpenView); if (bt.IsVisible) bt.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); await Task.Delay(400); Log.Write($"Bouton sur {t} : visible {bt.IsVisible}, réglage « {S.RestTab} », info {bt.ToolTip}"); } App.Quit(); return;
        }
        if (Path.GetFileName(d) == "bande") { S.StripAlways = true; w.CheckForeground(); await Task.Delay(2500); Log.Write($"Bande au départ : {w.Wanted}"); for (int k = 0; k < 4; k++) { w.PinnedOpen = true; w.Open(k % 2 == 0 ? "music" : "calendar"); await Task.Delay(2500); var o = w.Wanted; w.PinnedOpen = false; w.Close2(); await Task.Delay(700); Log.Write($"Onglet : ouverte {o}, fermée {w.Wanted}"); } w.ShowToast(new Toast { Title = "Essai d'un message", Text = "Un texte un peu plus long", Glyph = "", Seconds = 60 }); await Task.Delay(400); var q = w.Wanted; w.EndToast(); await Task.Delay(700); Log.Write($"Message : affiché {q}, fini {w.Wanted}"); App.Quit(); return; } if (Path.GetFileName(d) == "appel") { for (int k = 0; k < 6; k++) { Log.Write("Appel trouvé : " + (await Task.Run(() => CallWatch.Find(_ => false)) ?? "aucun")); await Task.Delay(1500); } App.Quit(); return; } if (Path.GetFileName(d) == "onglet") { await Task.Delay(5000); foreach (var mode in new[] { "dernier", "musique", "encours" }) { S.ReopenTab = mode; w.Open("calendar"); Shut(); await Task.Delay(400); w.Open(); Log.Write($"Onglet, réglage {mode}, en cours {Activities.Top?.Tab ?? "rien"} : ouvre {w.Tab}"); Shut(); await Task.Delay(400); } App.Quit(); return; } if (Path.GetFileName(d) == "musique") { await MusicVolume(() => Tab("music", "volume", 1500)); App.Quit(); return; } await Pic("00-repos", w.Body, 30, 2000); S.StripAlways = true; Settings.Touch(); await Task.Delay(2500); w.JumpToEnd(); await Pic("00-jeu", w.Body, 30); S.StripAlways = false; Settings.Touch();
        int i = 1; foreach (var m in Module.Visible().ToList()) await Tab(m.Id, $"{i++:00}-{m.Id}", m.Id is "launcher" or "controls" ? 2500 : 800);
        Shut(); await Task.Delay(500); w.ShowToast(new Toast { Title = "Appeler Léa", Text = "Aujourd'hui 18:30", Glyph = "\uEA8F", Seconds = 60, Buttons = { ("Fait", null), ("+5 min", null), ("+1 h", null) } }); w.JumpToEnd(); await Pic("30-message", w.Body, 30); w.EndToast(); w.ShowToast(new Toast { Glyph = "\uE995", Level = .62, Seconds = 60 }); w.JumpToEnd(); await Pic("31-volume", w.Body, 30); w.EndToast();
        foreach (var t in Theme.All) { S.Theme = t.id; Theme.Apply(); Settings.Touch(); await Tab("music", "50-theme-" + t.id, 500); } S.Theme = "legend"; Theme.Apply(); Settings.Touch();
        foreach (var e in new[] { "gauche", "droite" }) { S.Edge = e; Settings.Touch(); Shut(); await Pic("60-repos-" + e, w.Body, 30, 900); await Tab("focus", "60-focus-" + e); } S.Edge = "haut"; S.Shape = "ile"; Settings.Touch(); Shut(); await Pic("61-ile", w.Body, 30, 2500); S.Shape = "notch"; Settings.Touch();
        var g = new WrapPanel { Width = 1100 }; foreach (var x in Widget.All) { FrameworkElement c; try { c = x.Build(); } catch (Exception e) { c = Ui.Text("ERREUR " + x.Id); Log.Write($"Widget {x.Id} : {e}"); } var b = Ui.Tile(c, 12); b.Width = x.W; b.Height = x.H; b.Margin = new(5); g.Children.Add(b); } var ww = new Window { Content = g, SizeToContent = SizeToContent.WidthAndHeight, Top = -9000, ShowActivated = false, ShowInTaskbar = false }; ww.SetResourceReference(Control.BackgroundProperty, "Menu"); ww.Show(); await Pic("70-widgets", g, 10, 4000, true); ww.Close();
        SettingsWindow.Open("look"); await Task.Delay(400); var sw = Application.Current.Windows.OfType<SettingsWindow>().First(); foreach (var pg in new[] { "look", "island", "tabs", "widgets", "keys", "general" }) { SettingsWindow.Open(pg); await Pic("40-reglages-" + pg, (FrameworkElement)sw.Content, 0, 400, true); } sw.Close();
        foreach (var e in new[] { "bas", "gauche" }) { S.TaskbarEdge = e; var b = TaskbarHost.Test(); await Pic("80-barre-" + e, b.Body, 20, 1500); b.Close(); } S.TaskbarEdge = "bas"; S.OwnStart = true; StartWindow.Toggle(Native.Monitors()[0]); await Pic("81-demarrer", (FrameworkElement)StartWindow.Now.Content, 16, 2500); StartWindow.Hide2(); foreach (var a in new[] { "anneau", "eventail", "flip3d" }) await Pic("82-alttab-" + a, AltTabWindow.Test(a), 0, 500);
        var game = System.Diagnostics.Process.GetProcessesByName("RobloxPlayerBeta").FirstOrDefault(); if (game != null) { Games.StartFps(); for (int k = 0; k < 8; k++) { Games.Watch(game.Id); await Task.Delay(1000); Log.Write($"Test FPS : actif {Games.FpsOn}, {Games.Fps:0} images/s, 1% bas {Games.Low:0}, {Games.FrameMs:0.0} ms"); } Games.StopFps(); }
        File.WriteAllText(Path.Combine(dir, "fini.txt"), "niveau audio " + AudioLevels.Peak); App.Quit();
    }, "Images de test");
}

/// <summary>Un faux Discord pour les essais : mêmes messages, aucune vraie connexion.</summary>
class FakeDiscord : IDisposable
{
    readonly string name = "legendpixel-essai-" + Guid.NewGuid().ToString("N")[..8] + "-"; System.IO.Pipes.NamedPipeServerStream p; bool stop, mute, deaf; string chan = "900"; public readonly List<string> Seen = new(); readonly object gate = new();
    public FakeDiscord() { Discord.PipeName = name; Discord.FakeToken = f => { Seen.Add("token:" + f["grant_type"]); return Task.FromResult(System.Text.Json.Nodes.JsonNode.Parse("{\"access_token\":\"A\",\"refresh_token\":\"R\",\"expires_in\":604800}")); }; Task.Run(Loop); }
    static string B(bool b) => b ? "true" : "false";
    public static string Who(string id, string n, bool m) => $$$"""{"nick":"{{{n}}}","volume":100,"mute":false,"voice_state":{"mute":false,"deaf":false,"self_mute":{{{B(m)}}},"self_deaf":false,"suppress":false},"user":{"id":"{{{id}}}","username":"u{{{id}}}","avatar":null} }""";
    void Put(int op, string j) { var b = System.Text.Encoding.UTF8.GetBytes(j); lock (gate) { p.Write(BitConverter.GetBytes(op)); p.Write(BitConverter.GetBytes(b.Length)); p.Write(b); } }
    public void Say(string evt, string data) => Put(1, $$$"""{"cmd":"DISPATCH","evt":"{{{evt}}}","data":{{{data}}} }""");
    public void Cut() => p.Disconnect();
    string V => $$$"""{"mute":{{{B(mute)}}},"deaf":{{{B(deaf)}}} }""";
    void Loop()
    {
        while (!stop) try
        {
            p = new(name + "0", System.IO.Pipes.PipeDirection.InOut, 1, System.IO.Pipes.PipeTransmissionMode.Byte, System.IO.Pipes.PipeOptions.Asynchronous); p.WaitForConnection(); var h = new byte[8];
            while (true)
            {
                p.ReadExactly(h); var b = new byte[BitConverter.ToInt32(h, 4)]; p.ReadExactly(b); var j = System.Text.Json.Nodes.JsonNode.Parse(b); if (BitConverter.ToInt32(h) == 0) { Put(1, """{"cmd":"DISPATCH","evt":"READY","data":{"v":1}}"""); continue; }
                string c = (string)j["cmd"], n = (string)j["nonce"]; Seen.Add(c); var a = j["args"]; string r = "null", after = null, err = null;
                if (c == "AUTHORIZE") { if (a["scopes"].AsArray().Count > 3) err = "OAuth2 Error: invalid_scope"; r = """{"code":"C"}"""; } else if (c == "AUTHENTICATE") r = """{"user":{"id":"10"}}"""; else if (c == "GET_GUILD") r = """{"id":"1","name":"Les potes"}"""; else if (c == "GET_VOICE_SETTINGS") r = V;
                else if (c == "SET_VOICE_SETTINGS") { mute = (bool)a["mute"]; deaf = (bool)a["deaf"]; r = V; }
                else if (c == "GET_SELECTED_VOICE_CHANNEL") { if (chan != null) r = $$$"""{"id":"900","name":"Vocal 1","type":2,"guild_id":"1","voice_states":[{{{Who("10", "Moi", mute)}}},{{{Who("11", "Alex", false)}}},{{{Who("12", "Un pseudo vraiment long", true)}}},{{{Who("13", "Zoé", false)}}}]}"""; }
                else if (c == "SELECT_VOICE_CHANNEL") { chan = null; after = "VOICE_CHANNEL_SELECT"; } else if (c == "TOGGLE_SCREENSHARE") after = "SCREENSHARE_STATE_UPDATE"; else if (c == "TOGGLE_VIDEO") err = "Invalid command";
                if (err != null) Put(1, $$$"""{"cmd":"{{{c}}}","evt":"ERROR","nonce":"{{{n}}}","data":{"code":5000,"message":"{{{err}}}"}}"""); else Put(1, $$$"""{"cmd":"{{{c}}}","nonce":"{{{n}}}","data":{{{r}}} }"""); if (after != null) Say(after, """{"active":true,"channel_id":null}""");
            }
        }
        catch (Exception) { try { p.Dispose(); } catch { } }
    }
    public void Dispose() { stop = true; try { p.Dispose(); } catch { } }
}
