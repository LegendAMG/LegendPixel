using System.Security.Cryptography;
namespace LegendPixel;

/// <summary>Historique du presse-papiers. Reste sur ce PC, effacé à la fermeture sauf ce que tu épingles. Ignore les gestionnaires de mots de passe.</summary>
public class ClipboardModule : Module
{
    public override string Id => "clipboard"; public override string Title => "Presse-papiers"; public override string Icon => ""; public override int Order => 20; public override Size Size => new(700, 330);
    public override string Small() => Items.Count == 0 ? null : Items.Count + " " + T(Items.Count > 1 ? "copies" : "copie"); // jamais le texte : il peut contenir un mot de passe
    public class Item { public string Kind, Text, File; public string[] Files; public DateTime At = DateTime.Now; }
    public readonly List<Item> Items = new(); string filter = "tout", search = ""; string mine; static string Dir => Path.Combine(Settings.Dir, "clips");

    public override void Start() { Wipe(); foreach (var p in Settings.Now.PinnedClips) Items.Add(new Item { Kind = IsLink(p) ? "lien" : "texte", Text = p, At = DateTime.Now }); }
    public override void Stop() => Wipe();
    static void Wipe() => Log.Try(() => { if (Directory.Exists(Dir)) Directory.Delete(Dir, true); });
    static bool IsLink(string s) => s.Length < 2000 && !s.Contains('\n') && Uri.TryCreate(s.Trim(), UriKind.Absolute, out var u) && u.Scheme is "http" or "https" && !s.Trim().Contains(' ');

    /// <summary>Appelé par Windows à chaque copie.</summary>
    public void OnCopy(int attempt = 0)
    {
        if (!Settings.Now.ClipEnabled) return; IDataObject d;
        try { d = Clipboard.GetDataObject(); } catch { if (attempt < 4) { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) }; t.Tick += (_, _) => { t.Stop(); OnCopy(attempt + 1); }; t.Start(); } return; }
        Log.Try(() =>
        {
            if (d == null || d.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing") || d.GetDataPresent("Clipboard Viewer Ignore")) return; if (d.GetDataPresent("CanIncludeInClipboardHistory") && d.GetData("CanIncludeInClipboardHistory") is MemoryStream ms && ms.ReadByte() == 0) return;
            Item i = null;
            if (d.GetDataPresent(DataFormats.FileDrop) && d.GetData(DataFormats.FileDrop) is string[] f && f.Length > 0) i = new() { Kind = "fichier", Files = f, Text = string.Join("\n", f) };
            else if (d.GetDataPresent(DataFormats.UnicodeText) && d.GetData(DataFormats.UnicodeText) is string s && s.Trim() != "") { if (s.Length > 200_000) s = s[..200_000]; i = new() { Kind = IsLink(s) ? "lien" : "texte", Text = s }; }
            else if (d.GetDataPresent(DataFormats.Bitmap) && Clipboard.GetImage() is { } img) { Directory.CreateDirectory(Dir); using var m = new MemoryStream(); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(img)); e.Save(m); var b = m.ToArray(); var h = Convert.ToHexString(SHA256.HashData(b))[..20]; var p = Path.Combine(Dir, h + ".png"); if (!File.Exists(p)) File.WriteAllBytes(p, b); i = new() { Kind = "image", File = p, Text = h }; }
            if (i == null) return; Items.RemoveAll(x => x.Kind == i.Kind && x.Text == i.Text); Items.Insert(0, i);
            while (Items.Count(x => !Pinned(x)) > Settings.Now.ClipMax) { var old = Items.Last(x => !Pinned(x)); Items.Remove(old); if (old.File != null) Log.Try(() => File.Delete(old.File)); }
            Notify(); PhoneServer.Copied(i.Kind is "texte" or "lien" ? i.Text : null);
        }, "Presse-papiers");
    }
    static bool Pinned(Item i) => i.Kind is "texte" or "lien" && Settings.Now.PinnedClips.Contains(i.Text);
    void Pin(Item i) { var l = Settings.Now.PinnedClips; if (!l.Remove(i.Text)) l.Insert(0, i.Text); Settings.Touch(false); Notify(); }
    void Put(Item i, bool plain = false) => Log.Try(() =>
    {
        if (i.Kind == "image") Clipboard.SetImage(Load(i.File, 0)); else if (i.Kind == "fichier" && !plain) { var c = new System.Collections.Specialized.StringCollection(); c.AddRange(i.Files); Clipboard.SetFileDropList(c); } else Clipboard.SetDataObject(i.Text, true); mine = i.Kind + i.Text; Notify();
    }, "Copie");
    static BitmapImage Load(string f, int w) { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; if (w > 0) b.DecodePixelWidth = w; b.UriSource = new(f); b.EndInit(); b.Freeze(); return b; }

    public override FrameworkElement Build()
    {
        search = ""; var s = Ui.Input(T("Rechercher"), "", null, v => { search = v; Notify(); }); s.Width = 170;
        var list = Rebuild(List); var chips = Rebuild(() => { var p = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var (k, n) in new[] { ("tout", "Tout"), ("texte", "Texte"), ("lien", "Liens"), ("image", "Images"), ("fichier", "Fichiers"), ("epingle", "Épinglés"), ("snippet", "Modèles") }) { var c = Ui.Chip(T(n), filter == k, () => { filter = k; Notify(); }); c.Margin = new(0, 0, 5, 0); p.Children.Add(c); } return p; });
        return Ui.Rows("auto,*", 10, Ui.Cols("*,auto,auto", 6, chips, s, Ui.IconBtn("", () => { Items.RemoveAll(x => !Pinned(x)); Wipe(); Notify(); }, T("Vider l'historique"), 14)), list);
    }
    UIElement List()
    {
        if (filter == "snippet") return Snippets(); var q = Items.Where(i => filter == "tout" || filter == "epingle" && Pinned(i) || i.Kind == filter).Where(i => search == "" || i.Kind != "image" && i.Text.Contains(search, StringComparison.CurrentCultureIgnoreCase)).OrderByDescending(Pinned).Take(40).ToList();
        if (q.Count == 0) return Ui.Empty("", !Settings.Now.ClipEnabled ? T("L'historique est désactivé dans les réglages.") : search != "" ? T("Aucun résultat.") : T("Copie quelque chose, ça apparaîtra ici."));
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, VerticalAlignment = VerticalAlignment.Top };
        foreach (var i in q)
        {
            FrameworkElement c = i.Kind switch { "image" => File.Exists(i.File) ? new Image { Source = Load(i.File, 260), Height = 44, HorizontalAlignment = HorizontalAlignment.Left, Stretch = Stretch.Uniform } : Ui.Dim(T("Image effacée")), "fichier" => Ui.Cols("auto,*", 8, Ui.FileImage(i.Files[0], 32, true), Ui.Text(Path.GetFileName(i.Files[0]) + (i.Files.Length > 1 ? $" +{i.Files.Length - 1}" : ""), 12.5)), _ => Short(i) };
            var tools = Ui.Stack(Orientation.Horizontal, 0); var it = i;
            if (i.Kind is "texte" or "lien") tools.Children.Add(Ui.IconBtn(Pinned(i) ? "" : "", () => Pin(it), T("Épingler"), 11, false, 24)); if (i.Kind == "lien") tools.Children.Add(Ui.IconBtn("", () => Ui.OpenUrl(it.Text.Trim()), T("Ouvrir"), 11, false, 24)); if (i.Kind == "image") tools.Children.Add(Ui.IconBtn("", () => Ocr(it.File), T("Copier le texte de l'image"), 11, false, 24));
            if (i.Kind == "fichier") tools.Children.Add(Ui.IconBtn("", () => Put(it, true), T("Copier le chemin"), 11, false, 24)); tools.Children.Add(Ui.IconBtn("", () => { if (Pinned(it)) Pin(it); Items.Remove(it); Notify(); }, T("Supprimer"), 10, false, 24)); tools.VerticalAlignment = VerticalAlignment.Top;
            var foot = Ui.Dim(mine == i.Kind + i.Text ? "✓ " + T("Copié") : Ui.Ago(i.At), 10.5); if (mine == i.Kind + i.Text) foot.SetResourceReference(TextBlock.ForegroundProperty, "Accent"); var tile = Ui.Tile(Ui.Cols("*,auto", 4, Ui.Stack(Orientation.Vertical, 4, c, foot), tools), 10); tile.Margin = new(0, 0, 7, 7); tile.MinHeight = 62; Ui.HoverTile(tile); Ui.Click(tile, () => Put(it)); g.Children.Add(tile);
        }
        return Ui.Scroll(g);
    }
    static TextBlock Short(Item i) { var t = Ui.Text(i.Text.Trim().Length > 160 ? i.Text.Trim()[..160] : i.Text.Trim(), 12.5, i.Kind == "lien" ? "Accent" : "Fg", false, true); t.MaxHeight = 36; return t; }
    UIElement Snippets()
    {
        var p = new StackPanel(); var l = Settings.Now.Snippets; var inp = Ui.Input(T("Nouveau modèle de texte, puis Entrée"), "", v => { if (v.Trim() == "") return; l.Insert(0, v); Settings.Touch(false); Notify(); }); p.Children.Add(inp);
        foreach (var s in l.ToList()) { var t = Ui.Tile(Ui.Cols("*,auto", 6, Ui.Text(s, 12.5), Ui.IconBtn("", () => { l.Remove(s); Settings.Touch(false); Notify(); }, null, 10, false, 24)), 9); t.Margin = new(0, 7, 7, 0); Ui.HoverTile(t); Ui.Click(t, () => { Ui.CopyText(s); App.Say(new Toast { Title = T("Copié"), Glyph = "", Small = true, Seconds = 1.2 }); }); p.Children.Add(t); } return Ui.Scroll(p);
    }
    /// <summary>Lit le texte d'une image, avec le moteur de Windows, sans Internet.</summary>
    public static void Ocr(string file, bool temp = false) => Log.Run(async () =>
    {
        try { await Read(file); } finally { if (temp) File.Delete(file); }
    }, "Lecture d'image");
    static async Task Read(string file)
    {
        var f = await Windows.Storage.StorageFile.GetFileFromPathAsync(file); using var s = await f.OpenReadAsync(); var dec = await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(s); using var bmp = await dec.GetSoftwareBitmapAsync(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied);
        var en = Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages(); var r = en == null ? null : await en.RecognizeAsync(bmp); var txt = r == null ? "" : string.Join("\r\n", r.Lines.Select(l => l.Text)); if (txt != "") Ui.CopyText(txt);
        App.Say(new Toast { Title = txt == "" ? T("Aucun texte trouvé dans l'image") : T("Texte copié"), Glyph = txt == "" ? "" : "", Small = true, Seconds = 2 });
    }
}
