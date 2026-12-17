namespace LegendPixel;

/// <summary>
/// Un onglet de l'île. Pour en créer un : ajoute un fichier dans Modules/ avec une classe qui hérite de Module.
/// Elle apparaît toute seule dans l'île et dans les réglages, rien d'autre à brancher.
/// </summary>
public abstract class Module
{
    public abstract string Id { get; }
    public abstract string Title { get; }
    public abstract string Icon { get; }            // code Segoe Fluent Icons
    public virtual int Order => 100;                // position dans la barre d'onglets
    public virtual Size Size => new(700, 300);      // taille de la carte ouverte
    /// <summary>La taille utilisée à l'écran : la même pour tous les onglets, sauf si l'utilisateur préfère que chacun ait la sienne.</summary>
    public static readonly Size Common = new(700, 310);
    public Size Shown => Settings.Now.SameSize ? Common : Size;
    public virtual void Start() { }                 // au lancement de l'application
    public virtual void Stop() { }                  // à la fermeture
    public virtual bool HasSmall => true;          // faux = rien d'utile à montrer dans l'île fermée
    /// <summary>Le résumé montré par l'île fermée quand elle n'affiche que cet onglet. null = rien en ce moment.</summary>
    public virtual string Small() => null;
    public static event Action SmallChanged;
    protected void SmallSoon() { if (Settings.Now.RestTab == Id) SmallChanged?.Invoke(); }
    public abstract FrameworkElement Build();       // appelé à chaque ouverture de l'onglet
    /// <summary>Une image derrière toute l'île pendant que l'onglet est ouvert, ou null pour le fond du thème. La clé dit quand elle change.</summary>
    public virtual string SceneKey => null;
    public virtual ImageSource Scene(double w, double h, double dpi) => null;

    public event Action Changed;
    /// <summary>À appeler quand les données changent : les vues affichées se redessinent.</summary>
    public void Notify() => Application.Current?.Dispatcher.BeginInvoke(() => { Changed?.Invoke(); SmallSoon(); });
    protected ContentControl Rebuild(Func<UIElement> build) => Ui.Rebuild(build, a => Changed += a, a => Changed -= a);

    public static List<Module> All = new();
    public static T Get<T>() where T : Module => All.OfType<T>().First();
    public static void LoadAll()
    {
        All = typeof(Module).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(Module)) && !t.IsAbstract).Select(t => (Module)Activator.CreateInstance(t)).OrderBy(m => m.Order).ToList();
        foreach (var m in All) Log.Try(m.Start, "Démarrage de " + m.Id);
    }
    public static IEnumerable<Module> Visible()
    {
        var o = Settings.Now.TabOrder;
        return All.Where(m => !Settings.Now.HiddenTabs.Contains(m.Id)).OrderBy(m => o.IndexOf(m.Id) is var i && i >= 0 ? i : 1000 + m.Order);
    }
}

/// <summary>Un petit widget, affiché dans l'onglet Widgets ou posé sur le bureau. Même principe : hérite de Widget, c'est tout.</summary>
public abstract class Widget
{
    public abstract string Id { get; }
    public abstract string Title { get; }
    public virtual bool Bare => false;              // vrai = posé sur le bureau sans cadre
    public virtual double W => 200;
    public virtual double H => 120;
    public abstract FrameworkElement Build();
    public static List<Widget> All = new();
    public static void LoadAll() => All = typeof(Widget).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(Widget)) && !t.IsAbstract).Select(t => (Widget)Activator.CreateInstance(t)).OrderBy(w => w.Title).ToList();
    public static Widget Find(string id) => All.FirstOrDefault(w => w.Id == id);
}

/// <summary>Ce qui vit dans l'île fermée : minuteur, appel, auto-clic, enregistrement... La priorité la plus haute gagne.</summary>
public record Activity(string Id, string Icon, Func<string> Text, int Priority, string Tab, Color? Color = null, bool Pulse = false);
public static class Activities
{
    static readonly List<Activity> list = new();
    public static event Action Changed;
    public static Activity Top => list.OrderByDescending(a => a.Priority).FirstOrDefault();
    public static IReadOnlyList<Activity> List => list;
    public static void Set(Activity a) { var old = list.FirstOrDefault(x => x.Id == a.Id); if (old != null && old.Icon == a.Icon && old.Priority == a.Priority && old.Color == a.Color && old.Pulse == a.Pulse) { list[list.IndexOf(old)] = a; return; } list.RemoveAll(x => x.Id == a.Id); list.Add(a); Changed?.Invoke(); }
    public static void Clear(string id) { if (list.RemoveAll(x => x.Id == id) > 0) Changed?.Invoke(); }
}

/// <summary>Un message qui agrandit l'île quelques secondes.</summary>
public class Toast
{
    public string Id = "", Title = "", Text = "", Glyph = "", Tab;
    public ImageSource Image;
    public double Seconds = 4;
    public double? Level;                                   // 0-1 : affiche une jauge (volume, luminosité)
    public bool Small;                                      // une seule ligne
    public List<(string text, Action click)> Buttons = new();
    public Action Click;
    public string Drag;                                    // un fichier à glisser depuis le message
    public Action<double> Set;                             // jauge : on peut la glisser directement
    public Func<FrameworkElement> View;                    // contenu dessiné sur mesure
}
