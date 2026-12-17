# LegendPixel

Une île en haut de l'écran et une barre des tâches pour Windows, légères et modifiables.
*(English below)*

- **Île** : musique (pochette, paroles, onde), presse-papiers, contrôles, widgets, appels. Le « + » ajoute les autres onglets : captures, minuteurs, notifications, lumières, téléphone...
- **Barre des tâches** (à activer dans les réglages) : sur tous les écrans, à gauche, à droite ou en bas, avec aperçus, menu Démarrer et Alt+Tab.
- **Discord** (facultatif) : qui est dans l'appel, micro, casque, stream.
- **Thèmes**, onglets et widgets à créer soi-même : voir [GUIDE.md](GUIDE.md).

## Installer

1. Télécharge `LegendPixel.zip` dans la [dernière version](../../releases/latest).
2. Extrais tout le dossier où tu veux.
3. Lance `LegendPixel.exe`, puis passe la souris en haut de l'écran.

Il faut Windows 10 ou 11, 64 bits. Rien d'autre à installer. Windows peut afficher « Windows a protégé votre ordinateur », parce que l'application n'est pas signée : clique sur « Informations complémentaires », puis « Exécuter quand même ».

Les réglages restent sur ton PC, dans `.legendpixel` de ton dossier utilisateur. Les clés que tu ajoutes y sont chiffrées. Pour désinstaller, quitte LegendPixel et supprime son dossier.

## English

An island at the top of your screen and a custom taskbar for Windows, light and easy to modify. Download `LegendPixel.zip` from the [latest release](../../releases/latest), extract the whole folder, run `LegendPixel.exe`, then move the mouse to the top of the screen. Windows 10 or 11, 64-bit, nothing else to install. The app follows your Windows language (French or English) the first time.

## Construire

Avec le SDK .NET 10, double-clique sur `construire.cmd`.

## Merci à

ManagedShell, NAudio, QRCoder, ScreenRecorderLib, WebView2 et TraceEvent.
