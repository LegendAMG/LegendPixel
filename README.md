# LegendPixel

Une île en haut de l'écran et une barre des tâches pour Windows, légères et modifiables.

- **Île** : musique (pochette, paroles, onde), appels, presse-papiers, captures, minuteurs, notifications, widgets...
- **Barre des tâches** : sur tous les écrans, à gauche, à droite ou en bas, avec aperçus, menu Démarrer et Alt+Tab.
- **Discord** (facultatif) : qui est dans l'appel, micro, casque, stream.
- **Thèmes**, onglets et widgets à créer soi-même : voir [GUIDE.md](GUIDE.md).

## Installer

1. Il faut Windows 10 ou 11 (64 bits), avec le [.NET 10 Desktop Runtime et le ASP.NET Core Runtime](https://dotnet.microsoft.com/download/dotnet/10.0).
2. Télécharge `LegendPixel.zip`, extrais tout le dossier et lance `LegendPixel.exe`.

Windows peut afficher « Windows a protégé votre ordinateur » : l'application n'est pas signée.

Les réglages restent sur ton PC, dans `.legendpixel` de ton dossier utilisateur. Les clés que tu ajoutes y sont chiffrées.

## Construire

Avec le SDK .NET 10, double-clique sur `construire.cmd`.

## Merci à

ManagedShell, NAudio, QRCoder, ScreenRecorderLib, WebView2 et TraceEvent.
