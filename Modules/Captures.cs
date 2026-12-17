using System.Windows.Shapes;
namespace LegendPixel;

/// <summary>Captures d'écran, sélection de zone, pipette de couleur, enregistrement vidéo avec le son.</summary>
public class CapturesModule : Module
{
    public override string Id => "captures"; public override string Title => "Captures"; public override string Icon => ""; public override int Order => 110; public override Size Size => new(660, 260);
    static readonly string[] Ext = { ".png", ".mp4" };
    public static string Folder { get { var f = Settings.Now.CaptureFolder; if (string.IsNullOrEmpty(f)) f = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "LegendPixel"); Directory.CreateDirectory(f); return f; } }
    static string NewFile(string ext) => System.IO.Path.Combine(Folder, $"{DateTime.Now:yyyy-MM-dd HH-mm-ss}{ext}");
    public static Native.Monitor UnderCursor() { Native.GetCursorPos(out var p); return Native.Monitors().FirstOrDefault(m => m.Bounds.Contains(p)) ?? Native.Monitors()[0]; }
    static void After(Action a) { if (App.Main.State == IslandWindow.Mode.Open) { App.Main.PinnedOpen = false; App.Main.Close2(); } var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(320) }; t.Tick += (_, _) => { t.Stop(); Log.Try(a, "Capture"); }; t.Start(); }
    public static void Shot() => After(() => Save(Native.GrabBitmap(UnderCursor().Bounds)));
    public static void Open(string kind = null) => After(() => Snip.Open(kind));
    /// <summary>Copie tout de suite, puis écrit le fichier hors du fil de l'interface : pas d'à-coup, même sur un grand écran.</summary>
    public static void Save(BitmapSource b)
    {
        var f = NewFile(".png"); for (int i = 2; File.Exists(f); i++) f = NewFile($" ({i}).png"); if (!App.Testing) Log.Try(() => Clipboard.SetImage(b), "Copie de la capture"); Sta.Run(() => { Write(b, f); double k = Math.Min(1, 360.0 / Math.Max(b.PixelWidth, b.PixelHeight)); var t = new WriteableBitmap(new TransformedBitmap(b, new ScaleTransform(k, k))); t.Freeze(); return (ImageSource)t; }, t => Saved(f, t));
    }
    static void Write(BitmapSource b, string f) { using var s = File.Create(f); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); e.Save(s); }
    /// <summary>Lit le texte d'une image, sur ce PC, et le copie.</summary>
    public static void ReadText(BitmapSource b) { Directory.CreateDirectory(Settings.Dir); var f = System.IO.Path.Combine(Settings.Dir, $"texte-{Environment.TickCount64}.png"); Sta.Run(() => { Write(b, f); return 0; }, _ => ClipboardModule.Ocr(f, true)); }
    static void Saved(string f, ImageSource im)
    {
        bool film = f.EndsWith("mp4"); if (Settings.Now.CapturesOnShelf) Get<ShelfModule>().Add(new[] { f }); Get<CapturesModule>().Notify(); App.Say(new Toast { Id = "shot", Title = T(film ? "Vidéo enregistrée" : "Capture enregistrée et copiée"), Text = film ? System.IO.Path.GetFileName(f) : T("Clique pour la modifier, ou glisse-la où tu veux"), Image = im, Glyph = "\uE714", Seconds = 5, Drag = f, Click = () => CaptureEditor.Open(f) });
    }

    // ---- enregistrement vidéo
    static ScreenRecorderLib.Recorder rec; static DateTime started; public static bool Recording => rec != null;
    public static void ToggleRecord() { if (Recording) rec.Stop(); else After(Begin); }
    static void Begin()
    {
        var f = NewFile(".mp4"); var S = Settings.Now; var o = new ScreenRecorderLib.RecorderOptions
        {
            SourceOptions = new() { RecordingSources = new() { new ScreenRecorderLib.DisplayRecordingSource(UnderCursor().Name) } },
            AudioOptions = new() { IsAudioEnabled = S.RecordMic || S.RecordSystem, IsOutputDeviceEnabled = S.RecordSystem, IsInputDeviceEnabled = S.RecordMic },
            VideoEncoderOptions = new() { Framerate = 60, IsFixedFramerate = false, Bitrate = 12_000_000, IsHardwareEncodingEnabled = true }
        };
        rec = ScreenRecorderLib.Recorder.CreateRecorder(o); void End(string err) => Application.Current.Dispatcher.BeginInvoke(() => { var r = rec; rec = null; r?.Dispose(); Activities.Clear("rec"); if (err == null) Saved(f, null); else { Log.Write("Enregistrement : " + err); App.Say(new Toast { Glyph = "", Title = T("L'enregistrement a échoué"), Text = err }); } Get<CapturesModule>().Notify(); });
        rec.OnRecordingComplete += (_, _) => End(null); rec.OnRecordingFailed += (_, e) => End(e.Error); rec.Record(f); started = DateTime.Now; Activities.Set(new("rec", "", () => Ui.Dur(DateTime.Now - started), 90, "captures", Colors.Red, true)); Get<CapturesModule>().Notify();
    }
    public override void Stop() { if (Recording) Log.Try(() => { rec.Stop(); Thread.Sleep(900); }); }

    /// <summary>Nos captures, plus celles déjà faites avec l'outil de Windows.</summary>
    static IEnumerable<string> Folders() { yield return Folder; var w = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots"); if (Directory.Exists(w) && !w.Equals(Folder, StringComparison.OrdinalIgnoreCase)) yield return w; }
    void Trash(string f) { Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(f, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin); Settings.Now.Shelf.Remove(f); Settings.Touch(false); Notify(); }
    public override FrameworkElement Build() => Rebuild(View);
    UIElement View()
    {
        var S = Settings.Now; var top = new WrapPanel(); void B(string g, string t, Action a, bool acc = false) { var b = Ui.IconText(g, t, a, acc); b.Margin = new(0, 0, 7, 0); top.Children.Add(b); }
        if (Recording) B("\uE71A", T("Arrêter l'enregistrement"), ToggleRecord, true); else { B("\uF407", T("Zone"), () => Open("zone"), true); B("\uF7ED", T("Fenêtre"), () => Open("fenetre")); B("\uE740", T("Écran"), Shot); B("\uE8D2", T("Texte"), () => Open("texte")); B("\uEF3C", T("Pipette"), () => Open("couleur")); B("\uE714", T("Filmer"), ToggleRecord); }
        var opt = Ui.Stack(Orientation.Horizontal, 14, Ui.Toggle(T("Son du PC"), S.RecordSystem, v => { S.RecordSystem = v; Settings.Touch(false); }), Ui.Toggle(T("Micro"), S.RecordMic, v => { S.RecordMic = v; Settings.Touch(false); })); var w = new StackPanel { Orientation = Orientation.Horizontal };
        var files = Folders().SelectMany(d => new DirectoryInfo(d).EnumerateFiles()).Where(f => Ext.Contains(f.Extension.ToLower())).OrderByDescending(f => f.LastWriteTime).Take(16).ToList();
        foreach (var f in files)
        {
            var p = f.FullName; var im = new Border { Width = 190, Height = 112, CornerRadius = new(10) }; im.SetResourceReference(Border.BackgroundProperty, "Tile"); RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); Sta.Run(() => Native.ShellImage(p, 256), i => { if (i != null) im.Background = new ImageBrush(i) { Stretch = Stretch.UniformToFill }; });
            var x = Ui.IconBtn("\uE74D", () => Trash(p), T("Mettre à la corbeille"), 11, false, 26); x.HorizontalAlignment = HorizontalAlignment.Right; x.VerticalAlignment = VerticalAlignment.Top; x.Margin = new(5); x.SetResourceReference(Control.BackgroundProperty, "Menu"); x.Visibility = Visibility.Hidden; var g = new Grid(); g.Children.Add(im); g.Children.Add(x);
            var t = Ui.Stack(Orientation.Vertical, 4, g, Ui.Dim((f.Extension == ".mp4" ? "▶ " : "") + Ui.Ago(f.LastWriteTime), 11)); t.Margin = new(0, 0, 9, 0); t.Background = Brushes.Transparent; t.ToolTip = T("Clique pour la modifier, ou glisse-la où tu veux"); t.MouseEnter += (_, _) => x.Visibility = Visibility.Visible; t.MouseLeave += (_, _) => x.Visibility = Visibility.Hidden; Ui.DragFile(t, p, () => { CaptureEditor.Open(p); if (!App.Main.PinnedOpen) App.Main.Close2(); });
            t.ContextMenu = Ui.Menu((T("Modifier"), () => CaptureEditor.Open(p)), (T("Ouvrir"), () => Ui.Open(p)), (T("Copier"), () => { var c = new System.Collections.Specialized.StringCollection { p }; Clipboard.SetFileDropList(c); }), (T("Copier le texte de l'image"), () => ClipboardModule.Ocr(p)), (T("Ouvrir l'emplacement"), () => System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{p}\"")), (T("Mettre à la corbeille"), () => Trash(p))); w.Children.Add(t);
        }
        var sc = new ScrollViewer { Content = w, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false }; sc.PreviewMouseWheel += (_, e) => { sc.ScrollToHorizontalOffset(sc.HorizontalOffset - e.Delta); e.Handled = true; };
        return Ui.Rows("auto,auto,*", 11, top, opt, files.Count == 0 ? Ui.Dim(T("Tes captures apparaîtront ici.")) : sc);
    }
}
