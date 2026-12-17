using System.Globalization;
using System.Text;
namespace LegendPixel;

public record AppEntry(string Name, string Id, string Path);
/// <summary>La liste des applications installées (classiques et Microsoft Store), lue à la demande puis oubliée.</summary>
public static class AppList
{
    static WeakReference<List<AppEntry>> cache; static DateTime at;
    public static void Get(Action<List<AppEntry>> then)
    {
        if (cache != null && cache.TryGetTarget(out var l) && (DateTime.Now - at).TotalMinutes < 5) { then(l); return; }
        Sta.Run(() => { var r = new List<AppEntry>(); dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); foreach (dynamic i in sh.NameSpace("shell:AppsFolder").Items()) { string n = i.Name, p = i.Path; if (!string.IsNullOrWhiteSpace(n)) r.Add(new(n, p, "shell:AppsFolder\\" + p)); } return r.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList(); }, r => { cache = new(r); at = DateTime.Now; then(r); });
    }
    public static void Run(string path, bool admin = false)
    {
        var r = Settings.Now.Recent; r.Remove(path); r.Insert(0, path); if (r.Count > 8) r.RemoveRange(8, r.Count - 8); Settings.Touch(false);
        if (path.StartsWith("shell:")) { if (admin) { Ui.Open("explorer.exe", path); } else System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe") { ArgumentList = { path } })?.Dispose(); } else Ui.Open(path, null, admin);
    }
    static string Fold(string s) => new(s.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).Select(char.ToLowerInvariant).Select(c => c == 'ı' ? 'i' : c).ToArray());
    public static IEnumerable<AppEntry> Search(List<AppEntry> l, string q)
    {
        q = Fold(q); int Score(AppEntry a) { var n = Fold(a.Name); if (n == q) return 0; if (n.StartsWith(q)) return 1; if (n.Split(' ', '-', '.').Any(w => w.StartsWith(q))) return 2; if (string.Concat(n.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => w[0])).StartsWith(q)) return 3; if (n.Contains(q)) return 4; return Path.GetFileNameWithoutExtension(Fold(a.Id)).StartsWith(q) ? 5 : 99; }
        return l.Select(a => (a, s: Score(a))).Where(x => x.s < 99).OrderBy(x => x.s).ThenBy(x => x.a.Name.Length).Select(x => x.a);
    }
    /// <summary>Réglages et outils de Windows : nom affiché, autres mots qui marchent aussi (anglais, synonymes), ce qu'on ouvre. Ajoute les tiens ici.</summary>
    static readonly (string name, string words, string open)[] sets =
    {
        ("Gestionnaire de périphériques", "device manager pilotes drivers materiel", "devmgmt.msc"),
        ("Gestionnaire des tâches", "task manager processus performances", "taskmgr.exe"),
        ("Panneau de configuration", "control panel", "control.exe"),
        ("Gestion des disques", "disk management partition", "diskmgmt.msc"),
        ("Gestion de l'ordinateur", "computer management", "compmgmt.msc"),
        ("Services", "services", "services.msc"),
        ("Observateur d'événements", "event viewer journaux erreurs logs", "eventvwr.msc"),
        ("Planificateur de tâches", "task scheduler", "taskschd.msc"),
        ("Éditeur du registre", "registry editor regedit", "regedit.exe"),
        ("Configuration du système", "system configuration msconfig demarrage boot", "msconfig.exe"),
        ("Informations système", "system information msinfo", "msinfo32.exe"),
        ("Diagnostic DirectX", "dxdiag directx carte graphique", "dxdiag.exe"),
        ("Moniteur de ressources", "resource monitor resmon", "resmon.exe"),
        ("Analyseur de performances", "performance monitor perfmon", "perfmon.msc"),
        ("Nettoyage de disque", "disk cleanup cleanmgr", "cleanmgr.exe"),
        ("Défragmenter et optimiser les lecteurs", "defragment optimize drives ssd", "dfrgui.exe"),
        ("Connexions réseau", "network connections adapter carte reseau ethernet ip", "ncpa.cpl"),
        ("Programmes et fonctionnalités", "programs and features uninstall desinstaller", "appwiz.cpl"),
        ("Fenêtre de son classique", "sound control panel peripherique enregistrement lecture micro", "mmsys.cpl"),
        ("Options d'alimentation", "power options", "powercfg.cpl"),
        ("Propriétés de la souris", "mouse properties pointeur", "main.cpl"),
        ("Contrôleurs de jeu", "game controllers manette joystick", "joy.cpl"),
        ("Propriétés système", "system properties avancees variables environnement restauration", "sysdm.cpl"),
        ("Pare-feu Windows", "windows firewall", "firewall.cpl"),
        ("Invite de commandes", "command prompt cmd terminal", "cmd.exe"),
        ("Calculatrice", "calculator calc", "calc.exe"),
        ("Bloc-notes", "notepad texte", "notepad.exe"),
        ("Table des caractères", "character map symboles", "charmap.exe"),
        ("Clavier visuel", "on-screen keyboard osk", "osk.exe"),
        ("Loupe", "magnifier zoom", "magnify.exe"),
        ("Version de Windows", "winver windows version", "winver.exe"),
        ("Corbeille", "recycle bin trash", "shell:RecycleBinFolder"),
        ("Téléchargements", "downloads", "shell:Downloads"),
        ("Documents", "documents", "shell:Personal"),
        ("Dossier de démarrage", "startup folder", "shell:Startup"),
        ("Paramètres", "settings reglages", "ms-settings:"),
        ("Sécurité Windows", "windows security defender antivirus virus", "windowsdefender:"),
        ("Affichage", "display ecran resolution moniteur luminosite brightness", "ms-settings:display"),
        ("Affichage avancé", "advanced display hz frequence rafraichissement", "ms-settings:display-advanced"),
        ("Éclairage nocturne", "night light", "ms-settings:nightlight"),
        ("Son", "sound audio volume", "ms-settings:sound"),
        ("Mélangeur de volume", "volume mixer son application", "ms-settings:apps-volume"),
        ("Wi-Fi", "wifi reseau", "ms-settings:network-wifi"),
        ("Réseau et Internet", "network internet", "ms-settings:network-status"),
        ("Point d'accès mobile", "mobile hotspot partage connexion", "ms-settings:network-mobilehotspot"),
        ("Proxy", "proxy", "ms-settings:network-proxy"),
        ("VPN", "vpn", "ms-settings:network-vpn"),
        ("Bluetooth", "bluetooth appareils devices", "ms-settings:bluetooth"),
        ("Notifications", "notifications ne pas deranger do not disturb", "ms-settings:notifications"),
        ("Batterie et alimentation", "battery power veille sleep", "ms-settings:powersleep"),
        ("Stockage", "storage disque espace", "ms-settings:storagesense"),
        ("Applications installées", "installed apps desinstaller uninstall", "ms-settings:appsfeatures"),
        ("Applications par défaut", "default apps navigateur", "ms-settings:defaultapps"),
        ("Applications au démarrage", "startup apps", "ms-settings:startupapps"),
        ("Fonctionnalités facultatives", "optional features", "ms-settings:optionalfeatures"),
        ("Fond d'écran", "background wallpaper", "ms-settings:personalization-background"),
        ("Couleurs", "colors sombre dark theme", "ms-settings:colors"),
        ("Thèmes", "themes", "ms-settings:themes"),
        ("Écran de verrouillage", "lock screen", "ms-settings:lockscreen"),
        ("Barre des tâches", "taskbar", "ms-settings:taskbar"),
        ("Windows Update", "mise a jour update", "ms-settings:windowsupdate"),
        ("Récupération", "recovery reinitialiser reset", "ms-settings:recovery"),
        ("Résolution des problèmes", "troubleshoot depannage", "ms-settings:troubleshoot"),
        ("Activation", "activation licence", "ms-settings:activation"),
        ("Souris", "mouse touchpad", "ms-settings:mousetouchpad"),
        ("Clavier", "keyboard saisie typing", "ms-settings:typing"),
        ("Langue", "language region", "ms-settings:regionlanguage"),
        ("Date et heure", "date time horloge", "ms-settings:dateandtime"),
        ("Confidentialité", "privacy", "ms-settings:privacy"),
        ("Autorisations du micro", "microphone privacy", "ms-settings:privacy-microphone"),
        ("Autorisations de la caméra", "camera webcam privacy", "ms-settings:privacy-webcam"),
        ("Imprimantes", "printers scanner", "ms-settings:printers"),
        ("Mode jeu", "game mode", "ms-settings:gaming-gamemode"),
        ("Accessibilité", "accessibility", "ms-settings:easeofaccess"),
        ("Comptes", "accounts", "ms-settings:yourinfo"),
        ("Options de connexion", "sign-in options mot de passe password pin", "ms-settings:signinoptions"),
        ("À propos du PC", "about specs nom", "ms-settings:about")
    };
    static string[] Words(string s) => Fold(s).Split(new[] { ' ', '-', '\'', '’' }, StringSplitOptions.RemoveEmptyEntries);
    static readonly HashSet<string> small = new() { "de", "des", "du", "d", "l", "la", "le", "les", "et", "a", "au", "the", "of", "and" };
    /// <summary>Chaque mot tapé doit être le début d'un mot connu : « gest periph », « device man » et « pilotes » trouvent tous le gestionnaire de périphériques.</summary>
    public static IEnumerable<(string name, string uri)> SearchSettings(string q)
    {
        var w = Words(q); var k = w.Where(x => !small.Contains(x)).ToArray(); if (k.Length > 0) w = k; if (w.Length == 0) return Array.Empty<(string, string)>(); var f = Fold(q.Trim());
        return sets.Select(s => (s, n: T(s.name))).Select(x => (x.s, x.n, a: Words(x.n), b: Words(x.s.name + " " + x.s.words))).Where(x => w.All(m => x.a.Concat(x.b).Any(y => y.StartsWith(m))))
            .OrderBy(x => Fold(x.n).StartsWith(f) || Fold(x.s.name).StartsWith(f) ? 0 : w.All(m => x.a.Any(y => y.StartsWith(m))) ? 1 : 2).ThenBy(x => x.n.Length).Select(x => (x.n, x.s.open));
    }
    public static string Kind(string uri) => T(uri.StartsWith("ms-settings:") ? "Réglage Windows" : uri.StartsWith("shell:") ? "Dossier" : "Outil Windows");
    public static void OpenSetting(string uri) { if (uri.StartsWith("shell:")) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe") { ArgumentList = { uri } })?.Dispose(); else { var f = Path.Combine(Environment.SystemDirectory, uri); if (!uri.Contains(':') && !File.Exists(f)) f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), uri); Ui.Open(uri.Contains(':') ? uri : f); } }
    /// <summary>Pour les essais : les outils dont le fichier n'existe pas sur ce PC.</summary>
    public static IEnumerable<string> Missing() => sets.Where(s => !s.open.Contains(':') && !File.Exists(Path.Combine(Environment.SystemDirectory, s.open)) && !File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), s.open))).Select(s => s.open);
    /// <summary>Calcule « 12*(3+4)/2 » : + - * / ^ % et parenthèses.</summary>
    public static double? Calc(string s)
    {
        s = s.Replace(" ", "").Replace(',', '.').Replace('×', '*').Replace('÷', '/'); if (s.Length == 0 || !s.Any(char.IsDigit) || s.Any(c => !char.IsDigit(c) && !"+-*/^%().".Contains(c))) return null; int i = 0, depth = 0;
        double Expr() { double v = Term(); while (i < s.Length && s[i] is '+' or '-') { if (i >= s.Length) break; char o = s[i++]; double r = Term(); v = o == '+' ? v + r : v - r; } return v; }
        double Term() { double v = Pow(); while (i < s.Length && (s[i] is '*' or '/')) { char o = s[i++]; double r = Pow(); v = o == '*' ? v * r : v / r; } return v; }
        double Pow() { double v = Unary(); if (i < s.Length && s[i] == '^') { i++; return Math.Pow(v, Pow()); } return v; }
        double Unary() { if (++depth > 400) throw new FormatException(); if (i < s.Length && s[i] == '-') { i++; return -Unary(); } if (i < s.Length && s[i] == '+') { i++; return Unary(); } double v; if (i < s.Length && s[i] == '(') { i++; v = Expr(); if (i >= s.Length || s[i++] != ')') throw new FormatException(); } else { int a = i; while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++; v = double.Parse(s[a..i], CultureInfo.InvariantCulture); } while (i < s.Length && s[i] == '%') { i++; v /= 100; } return v; }
        try { var v = Expr(); return i == s.Length && double.IsFinite(v) ? v : null; } catch { return null; }
    }
    public static string Num(double v) => Math.Round(v, 10).ToString("#,0.##########", L.Culture);
}

/// <summary>Lanceur : tes applis épinglées, une recherche, des calculs et les réglages Windows.</summary>
public class LauncherModule : Module
{
    public override string Id => "launcher"; public override string Title => "Lanceur"; public override string Icon => ""; public override int Order => 50; public override Size Size => new(660, 300); string q = ""; List<AppEntry> apps;
    public override bool HasSmall => false;
    public override FrameworkElement Build()
    {
        q = ""; AppList.Get(l => { apps = l; Notify(); }); var s = Ui.Input(T("Application, réglage ou calcul"), "", _ => First(), v => { q = v.Trim(); Notify(); }); var body = Rebuild(View); body.Unloaded += (_, _) => apps = null; return Ui.Rows("auto,*", 10, s, body);
    }
    void First() { if (q == "" || apps == null) return; if (AppList.Calc(q) is { } c) { Ui.CopyText(c.ToString(L.Culture)); App.Main.Close2(); return; } var a = AppList.Search(apps, q).FirstOrDefault(); if (a != null) Run(a.Path); else if (AppList.SearchSettings(q).FirstOrDefault() is { uri: not null } st) { AppList.OpenSetting(st.uri); App.Main.Close2(); } }
    static void Run(string p) { App.Main.PinnedOpen = false; App.Main.Close2(); AppList.Run(p); }
    UIElement View()
    {
        if (apps == null) return Ui.Dim(T("Lecture des applications...")); var w = new WrapPanel(); var S = Settings.Now; IEnumerable<AppEntry> show;
        if (q == "") { var all = apps.ToDictionary(a => a.Path, a => a); show = S.Pinned.Concat(S.Recent.Where(r => !S.Pinned.Contains(r))).Select(p => all.TryGetValue(p, out var a) ? a : new AppEntry(Path.GetFileNameWithoutExtension(p), p, p)).Take(21); if (S.Pinned.Count == 0 && S.Recent.Count == 0) show = apps.Take(21); }
        else { show = AppList.Search(apps, q).Take(14); if (AppList.Calc(q) is { } c) { var t = Ui.Tile(Ui.Stack(Orientation.Vertical, 2, Ui.Text("= " + AppList.Num(c), 18, "Accent", true), Ui.Dim(T("Entrée pour copier le résultat"))), 10); t.Width = 620; t.Margin = new(0, 0, 0, 8); w.Children.Add(t); } }
        foreach (var a in show) w.Children.Add(Tile(a));
        if (q != "") foreach (var (n, u) in AppList.SearchSettings(q).Take(4)) { var b = Ui.IconText("", n, () => { Ui.Open(u); App.Main.Close2(); }); b.Margin = new(0, 0, 6, 6); w.Children.Add(b); }
        if (w.Children.Count == 0) return Ui.Empty("", T("Aucun résultat.")); return Ui.Scroll(w);
    }
    static Border Tile(AppEntry a)
    {
        var P = Settings.Now.Pinned; var im = Ui.FileImage(a.Path, 34, true); im.HorizontalAlignment = HorizontalAlignment.Center; var n = Ui.Text(a.Name, 11); n.TextAlignment = TextAlignment.Center; var t = Ui.Tile(Ui.Stack(Orientation.Vertical, 5, im, n), 8); t.Background = Brushes.Transparent; t.Width = 88; t.ToolTip = a.Name; t.MouseEnter += (_, _) => t.SetResourceReference(Border.BackgroundProperty, "Hover"); t.MouseLeave += (_, _) => t.Background = Brushes.Transparent; Ui.Click(t, () => Run(a.Path));
        t.ContextMenu = Ui.Menu((T(P.Contains(a.Path) ? "Désépingler" : "Épingler"), () => { if (!P.Remove(a.Path)) P.Add(a.Path); Settings.Touch(false); Get<LauncherModule>().Notify(); }), (T("Mettre en premier"), () => { P.Remove(a.Path); P.Insert(0, a.Path); Settings.Touch(false); Get<LauncherModule>().Notify(); })); return t;
    }
}
