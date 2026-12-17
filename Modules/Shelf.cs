namespace LegendPixel;

/// <summary>L'étagère : dépose des fichiers sur l'île, reprends-les plus tard dans n'importe quelle application, ou envoie-les au téléphone.</summary>
public class ShelfModule : Module
{
    public override string Id => "shelf"; public override string Title => "Étagère"; public override string Icon => ""; public override int Order => 30; public override Size Size => new(660, 270);
    public override string Small() => L0.Count == 0 ? null : L0.Count + " " + T(L0.Count > 1 ? "fichiers" : "fichier");
    public static bool Dragging; readonly HashSet<string> sel = new(); bool phone; static string Own => Path.Combine(Settings.Dir, "shelf");
    static List<string> L0 => Settings.Now.Shelf;
    public static bool Accepts(IDataObject d) => !Dragging && d != null && (d.GetDataPresent(DataFormats.FileDrop) || d.GetDataPresent(DataFormats.Bitmap) || d.GetDataPresent(DataFormats.UnicodeText));
    public void Add(IEnumerable<string> files) { foreach (var f in files) { L0.RemoveAll(x => x == f); L0.Insert(0, f); } Settings.Touch(false); Notify(); }
    public void AddData(IDataObject d) => Log.Try(() =>
    {
        if (Dragging) return; if (d.GetData(DataFormats.FileDrop) is string[] f) { Directory.CreateDirectory(Own); Add(f.Where(File.Exists).Concat(f.Where(Directory.Exists)).Select(Keep)); return; }
        Directory.CreateDirectory(Own); var stamp = DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss"); if (d.GetData(DataFormats.Bitmap) is BitmapSource b) { var p = Path.Combine(Own, $"Image {stamp}.png"); using (var s = File.Create(p)) { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); e.Save(s); } Add(new[] { p }); }
        else if (d.GetData(DataFormats.UnicodeText) is string t) { var p = Path.Combine(Own, $"Texte {stamp}.txt"); File.WriteAllText(p, t); Add(new[] { p }); }
    }, "Dépôt");
    // les fichiers temporaires (pièces jointes, navigateurs) disparaissent vite : on en garde une copie
    static string Keep(string f) { if (!f.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase) || !File.Exists(f) || f.StartsWith(Settings.Dir, StringComparison.OrdinalIgnoreCase)) return f; var t = Path.Combine(Own, Path.GetFileName(f)); int i = 2; while (File.Exists(t)) t = Path.Combine(Own, $"{Path.GetFileNameWithoutExtension(f)} ({i++}){Path.GetExtension(f)}"); File.Copy(f, t); return t; }
    void Remove(string f) { L0.Remove(f); sel.Remove(f); if (f.StartsWith(Own, StringComparison.OrdinalIgnoreCase)) Log.Try(() => File.Delete(f)); Settings.Touch(false); Notify(); }
    string[] Chosen(string f = null) => (f != null && !sel.Contains(f) ? new[] { f } : sel.Count > 0 ? L0.Where(sel.Contains).ToArray() : L0.ToArray()).Where(x => File.Exists(x) || Directory.Exists(x)).ToArray();

    public override FrameworkElement Build() { sel.Clear(); phone = false; var v = Rebuild(View); v.Unloaded += (_, _) => { if (phone) { phone = false; PhoneServer.StopShare(); } }; return v; }
    UIElement View()
    {
        if (phone) return PhoneView(); if (L0.Count == 0) return Ui.Empty("", T("Glisse des fichiers sur l'île pour les garder sous la main."));
        var w = new WrapPanel();
        foreach (var f in L0.ToList())
        {
            bool on = sel.Contains(f), ok = File.Exists(f) || Directory.Exists(f); var name = Ui.Text(Path.GetFileName(f), 11.5); name.TextAlignment = TextAlignment.Center; var img = Ui.FileImage(f, 62, false, 8); img.HorizontalAlignment = HorizontalAlignment.Center; var g = new Grid(); g.Children.Add(Ui.Stack(Orientation.Vertical, 6, img, name));
            var x = Ui.IconBtn("", () => Remove(f), T("Retirer"), 9, false, 22); x.HorizontalAlignment = HorizontalAlignment.Right; x.VerticalAlignment = VerticalAlignment.Top; x.SetResourceReference(Control.BackgroundProperty, "Menu"); x.Visibility = Visibility.Hidden; g.Children.Add(x);
            var t = Ui.Tile(g, 8); t.Width = 104; t.Margin = new(0, 0, 8, 8); t.Opacity = ok ? 1 : .4; t.ToolTip = f; t.BorderThickness = new(1.5); t.SetResourceReference(Border.BorderBrushProperty, on ? "Accent" : "Tile"); Ui.HoverTile(t); t.MouseEnter += (_, _) => x.Visibility = Visibility.Visible; t.MouseLeave += (_, _) => x.Visibility = Visibility.Hidden;
            Point start = default; bool down = false; t.PreviewMouseLeftButtonDown += (_, e) => { start = e.GetPosition(t); down = true; if (e.ClickCount == 2) { down = false; Ui.Open(f); } };
            t.PreviewMouseMove += (_, e) => { if (!down || e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(t) - start).Length < 6) return; down = false; var files = Chosen(f); if (files.Length == 0) return; Dragging = true; try { DragDrop.DoDragDrop(t, new DataObject(DataFormats.FileDrop, files), DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link); } finally { Dragging = false; } };
            t.MouseLeftButtonUp += (_, e) => { e.Handled = true; if (!down) return; down = false; if (!sel.Remove(f)) sel.Add(f); Notify(); };
            t.ContextMenu = Ui.Menu((T("Ouvrir"), () => Ui.Open(f)), (T("Copier"), () => { var c = new System.Collections.Specialized.StringCollection(); c.AddRange(Chosen(f)); Clipboard.SetFileDropList(c); }), (T("Ouvrir l'emplacement"), () => System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{f}\"")), (T("Retirer"), () => Remove(f))); w.Children.Add(t);
        }
        var bar = Ui.Cols("*,auto,auto", 7, Ui.Dim(sel.Count > 0 ? $"{sel.Count} " + T("sélectionnés · glisse-les où tu veux") : T("Clique pour sélectionner, glisse pour reprendre")), Ui.IconText("", T("Vers le téléphone"), () => { var c = Chosen().Where(File.Exists).ToArray(); if (c.Length == 0) return; phone = true; PhoneServer.Share(c, Notify); Notify(); }, true), Ui.IconBtn("", () => { foreach (var f in (sel.Count > 0 ? sel.ToList() : L0.ToList())) Remove(f); }, T("Vider"), 14)); return Ui.Rows("*,auto", 8, Ui.Scroll(w), bar);
    }
    UIElement PhoneView()
    {
        var back = Ui.IconText("", T("Terminer"), () => { phone = false; PhoneServer.StopShare(); Notify(); }); back.HorizontalAlignment = HorizontalAlignment.Left; if (PhoneServer.ShareUrl == null) return Ui.Rows("*,auto", 8, Ui.Empty("", PhoneServer.Error ?? T("Préparation...")), back);
        var txt = Ui.Stack(Orientation.Vertical, 8, Ui.Text(T("Scanne avec ton téléphone"), 17, "Fg", true), Ui.Dim(T("Le téléphone doit être sur le même Wi-Fi. Les fichiers passent directement d'un appareil à l'autre et le lien meurt dès que tu quittes cet écran."), 12.5, true), Ui.Dim(T("Téléchargés :") + " " + PhoneServer.Downloads, 12), Ui.Dim(T("Si la page ne s'ouvre pas, autorise LegendPixel dans le pare-feu Windows (réseau privé)."), 11, true), back); txt.VerticalAlignment = VerticalAlignment.Center; return Ui.Cols("auto,*", 22, Qr.Image(PhoneServer.ShareUrl, 210), txt);
    }
}

public static class Qr
{
    public static FrameworkElement Image(string text, double size)
    {
        using var g = new QRCoder.QRCodeGenerator(); using var d = g.CreateQrCode(text, QRCoder.QRCodeGenerator.ECCLevel.M); var b = new QRCoder.PngByteQRCode(d).GetGraphic(8); var i = new BitmapImage(); i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.StreamSource = new MemoryStream(b); i.EndInit(); i.Freeze();
        var im = new Image { Source = i, Width = size, Height = size }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.NearestNeighbor); return new Border { Child = im, Background = Brushes.White, CornerRadius = new(14), Padding = new(4), VerticalAlignment = VerticalAlignment.Center };
    }
}
