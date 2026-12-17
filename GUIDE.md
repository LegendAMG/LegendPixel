# LegendPixel : comment le modifier

L'application est dans le dossier `App` (lance `LegendPixel.exe`). Le code est dans le dossier `LegendPixel`.

Après une modification du code, double-clique sur `construire.cmd` : il ferme LegendPixel, le reconstruit dans `App` et le relance. Il faut le SDK .NET 10, déjà installé sur ce PC.

## Où se trouve quoi

| Je veux changer... | Fichier |
|---|---|
| La forme de l'île, ses animations | `Island/IslandWindow.cs` |
| Les effets, le verre, le visualiseur, la barre de progression | `Island/Visuals.cs` |
| La fenêtre de réglages | `Island/SettingsWindow.cs` |
| Les valeurs de départ des réglages | `Core/Settings.cs` |
| Un thème | `themes/*.json` |
| Outils et réglages Windows trouvés par la recherche | `sets` dans `Modules/Launcher.cs` |
| Cacher la bulle ASUS (admin) | `Outils/LegendPixel-ASUS.cs`, lancé avec `desinstaller` pour tout enlever |
| Outil de capture et son éditeur | `Modules/Snip.cs` (les modes sont dans `Snip.Kinds`) |
| Jauges son / luminosité / mode du PC, pilote du clavier ASUS | `Services/Laptop.cs` |
| Musique, presse-papiers, étagère, contrôles, lanceur | `Modules/` (un fichier par onglet) |
| Focus, rappels, calendrier | `Modules/Time.cs` |
| Notifications, appels | `Modules/Live.cs` |
| Lien avec Discord (gens dans l'appel, micro, casque, stream) | `Services/Discord.cs` |
| Auto Keyboard (auto-clic) | `Modules/AutoKeyboard.cs` |
| Jeux, stream, web, téléphone | `Modules/Play.cs` |
| FPS, températures, météo, lumière nocturne | `Services/Stats.cs` |
| Lumières (Govee, Hue, synchronisation) | `Modules/Lights.cs` ; lien avec Legend Ambilight : `Services/Ambilight.cs` |
| Les 27 widgets | `Widgets/AllWidgets.cs` |
| Widgets posés sur le bureau, fond vidéo | `Desktop/Desktop.cs` |
| Barre des tâches | `Taskbar/Taskbar.cs` |
| Menu Démarrer, Alt+Tab, touche Windows | `Taskbar/StartMenu.cs` |
| Panneau rapide (Wi-Fi, VPN, Bluetooth, son...) | `Taskbar/QuickPanel.cs` et `Services/Net.cs` |
| Calendrier de la barre (clic sur la date) | `Taskbar/CalendarPanel.cs` |
| La page affichée sur le téléphone | `Assets/deck.html` |

## Créer un thème (sans coder)

Copie un fichier de `themes/` dans le dossier `.legendpixel\themes` de ton dossier utilisateur, change son nom et ses couleurs, puis relance. Le bouton « Ouvrir le dossier » de Réglages > Apparence t'y emmène.

Les couleurs s'écrivent `#AARRGGBB` : les deux premiers caractères sont l'opacité (`FF` = opaque).

## Ajouter un onglet

Crée un fichier dans `Modules/`. Rien d'autre à brancher, il apparaît tout seul dans l'île et dans les réglages :

```csharp
namespace LegendPixel;

public class DeModule : Module
{
    public override string Id => "de";
    public override string Title => "Dé";
    public override string Icon => "\uE7FC";        // codes : cherche « Segoe Fluent Icons »
    public override Size Size => new(360, 180);
    int valeur = 6;

    public override FrameworkElement Build() => Rebuild(() => Ui.Stack(Orientation.Vertical, 12,
        Ui.Text(valeur + "", 48, "Accent", true),
        Ui.Btn("Lancer", () => { valeur = Random.Shared.Next(1, 7); Notify(); }, null, true)));
}
```

`Notify()` redessine l'onglet. `App.Say(new Toast { Title = "Coucou" })` affiche un message dans l'île.

## Ajouter un widget

Même principe, avec une classe qui hérite de `Widget`. `Ui.Live(élément, millisecondes, action)` met à jour l'affichage seulement quand il est visible.

## Traduire

Le français est dans le code. Copie `lang/en.json`, renomme-le avec le code de ta langue (`es.json`, `de.json`...) et traduis la partie droite de chaque ligne.

## Garder l'application légère

- Rien ne tourne quand rien n'est affiché : utilise `Ui.Live` ou les événements, pas une minuterie permanente.
- Construis l'affichage dans `Build()`, pas dans `Start()`. Il est libéré quand l'île se ferme.
- Pour lire le processeur ou le son, appelle `Use()` à l'affichage et `Release()` à la fermeture.

## Vérifier après une modification

```powershell
..\App\LegendPixel.exe --shots C:\images
```

Dessine tous les onglets, thèmes et widgets hors de l'écran et les enregistre en images. `--shots memoire` cherche les fuites de mémoire, `--shots fonctions` essaie la météo, les paroles, les rappels et le partage. Les résultats sont dans `.legendpixel\log.txt`. Ces modes modifient les réglages : définis d'abord `$env:LEGENDPIXEL_DATA` sur un autre dossier pour garder les tiens.
