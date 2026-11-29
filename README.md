# Launchr

Lanceur local pour vos jeux et applications Windows · A local launcher for your Windows games and apps.

- [Français](#français)
- [English](#english)

## Français

Launchr rassemble au même endroit vos jeux Steam, Epic Games et Battle.net, vos applications Windows et vos propres ajouts. Aucun compte, aucune connexion réseau : tout reste sur votre PC.

### Télécharger

1. Ouvrez la page [Releases](https://github.com/Chuckycharmz/Launchr/releases) et téléchargez `Launchr.exe` (Windows 10 ou 11, 64 bits).
2. Placez le fichier où vous voulez (par exemple dans un dossier `Programmes` de votre profil), puis double-cliquez dessus. Il n'y a rien à installer ni à décompresser, et .NET n'est pas requis : tout est inclus dans l'EXE.
3. L'application n'est pas signée : Windows SmartScreen peut afficher « Windows a protégé votre ordinateur ». Cliquez sur **Informations complémentaires**, puis sur **Exécuter quand même**.

### Utiliser

- Au démarrage, Launchr ouvre vos **Favoris** (séparés en Jeux et Applications) et actualise la bibliothèque. Les onglets sous la barre de recherche (Favoris, Récents, Tous, Jeux, Applications) changent de vue. **Actualiser** (F5, bouton ↻ en haut) relance la recherche dans toutes les sources.
- La barre du bas indique l'état de chaque source : Steam, Epic Games, Battle.net et Applications Windows sont **trouvées** (avec le nombre d'éléments), **introuvables** ou en **erreur**. Le bouton ↻ à côté d'une source la rafraîchit seule, sans toucher aux autres.
- **Rechercher** : Ctrl+F. Filtrez par source avec les boutons à droite des onglets, triez avec la liste déroulante et passez de la grille à la liste.
- Au survol (ou au clavier), une jaquette affiche **Jouer** ; son étoile l'ajoute aux favoris et le crayon permet de la renommer ou de changer son image (clic droit : mêmes actions).
- **Ajouter** (Ctrl+N) : choisissez un raccourci `.lnk` ou un programme `.exe`. Pour un `.exe`, vous pouvez indiquer des **arguments de lancement** et un **dossier de travail** (facultatifs) ; un raccourci `.lnk` garde ses propres réglages. Un ajout manuel peut être retiré sans désinstaller le programme.
- **Paramètres** (Ctrl+, ou l'engrenage en haut à droite) : langue, catégories visibles (Jeux / Applications) et dossier de données. Au premier lancement, Launchr suit la langue de Windows (français si Windows est en français, sinon anglais) ; votre choix est ensuite **mémorisé**.
- En cas de problème, Launchr affiche un message clair ; les détails techniques sont enregistrés dans le journal `launchr.log`.

### Vos données

Tout est enregistré dans `%LOCALAPPDATA%\Launchr` :

- `library.json` : favoris, ajouts manuels, noms et images personnalisés, affichage et langue ;
- `images\` : copies des images que vous avez choisies ;
- `launchr.log` : journal des erreurs (détails techniques).

Si `library.json` devient illisible, une copie `library.illisible-<date>.json` est conservée dans le même dossier.

### Désinstaller

1. Fermez Launchr et supprimez `Launchr.exe`.
2. Pour effacer aussi vos réglages, supprimez le dossier `%LOCALAPPDATA%\Launchr`.
3. Facultatif : supprimez `%TEMP%\.net\Launchr`, où Windows extrait les bibliothèques de l'EXE au lancement.

Launchr ne modifie ni le registre ni vos jeux : rien d'autre n'est à nettoyer.

### Limites

- Seuls Steam, Epic Games et Battle.net sont détectés automatiquement ; ajoutez les jeux d'autres lanceurs par leur raccourci ou leur `.exe`.
- Un jeu Battle.net inconnu de Launchr est lancé avec son code produit, que Battle.net peut refuser : ajoutez alors son raccourci.
- Une application du Microsoft Store désinstallée entre deux actualisations peut ne pas signaler d'erreur ; actualisez pour la retirer.

### Développement

**Prérequis** : Windows, [SDK .NET 8](https://dotnet.microsoft.com/download/dotnet/8.0), PowerShell 5.1 ou 7.

```powershell
.\build.ps1 -Task Build     # compile en Release
.\build.ps1 -Task Test      # exécute les tests (Launchr.Tests, application console)
.\build.ps1 -Task Publish   # publie artifacts\publish\Launchr.exe
```

- `Publish` produit un seul fichier `Launchr.exe` autonome (`win-x64`, fichier unique compressé, sans `.pdb`) et échoue si le dossier contient autre chose.
- Les licences tierces (`THIRD-PARTY-NOTICES.txt`, runtime .NET) et ce guide sont intégrés à l'EXE : `Launchr.exe --export-licenses <dossier>` les extrait. La commande refuse d'écraser un fichier existant (code de sortie 1).
- Code : `Launchr/` (WPF, MVVM ; noyau sans dépendance WPF dans `Launchr/Core`), tests : `Launchr.Tests/`.
- Textes de l'interface : `Launchr/Resources/Strings.fr.xaml` et `Strings.en.xaml`, qui doivent avoir exactement les mêmes clés (vérifié par les tests).
- Logo : `Launchr/Assets/Launchr.png` ; après l'avoir remplacé, lancez `.\tools\make-icon.ps1` pour régénérer l'icône de l'EXE.

## English

Launchr gathers your Steam, Epic Games and Battle.net games, your Windows apps and your own additions in one place. No account, no network connection: everything stays on your PC.

### Download

1. Open the [Releases](https://github.com/Chuckycharmz/Launchr/releases) page and download `Launchr.exe` (Windows 10 or 11, 64-bit).
2. Put the file wherever you like (for example a `Programs` folder in your profile) and double-click it. There is nothing to install or extract, and .NET is not required: everything is bundled in the EXE.
3. The app is not signed, so Windows SmartScreen may show "Windows protected your PC". Click **More info**, then **Run anyway**.

### Use

- At startup, Launchr opens your **Favorites** (split into Games and Apps) and refreshes the library. The tabs under the search bar (Favorites, Recent, All, Games, Apps) switch views. **Refresh** (F5, the ↻ button at the top) scans every source again.
- The bottom bar shows the state of each source: Steam, Epic Games, Battle.net and Windows apps are **found** (with their item count), **not found** or in **error**. The ↻ button next to a source refreshes that source only, leaving the others untouched.
- **Search**: Ctrl+F. Filter by source with the buttons to the right of the tabs, sort with the drop-down and switch between grid and list.
- On hover (or keyboard focus), a cover shows **Play**; its star adds it to favorites and the pencil lets you rename it or change its image (right-click: same actions).
- **Add** (Ctrl+N): pick a `.lnk` shortcut or an `.exe` program. For an `.exe`, you can set optional **launch arguments** and a **working folder**; a `.lnk` shortcut keeps its own settings. A manual addition can be removed without uninstalling the program.
- **Settings** (Ctrl+, or the gear at the top right): language, visible categories (Games / Apps) and data folder. On first launch, Launchr follows the Windows language (French if Windows is in French, English otherwise); your choice is then **remembered**.
- When something goes wrong, Launchr shows a clear message; technical details are written to the `launchr.log` log file.

### Your data

Everything is stored in `%LOCALAPPDATA%\Launchr`:

- `library.json`: favorites, manual additions, custom names and images, view and language;
- `images\`: copies of the images you picked;
- `launchr.log`: error log (technical details).

If `library.json` becomes unreadable, a `library.illisible-<date>.json` copy is kept in the same folder.

### Uninstall

1. Close Launchr and delete `Launchr.exe`.
2. To also erase your settings, delete the `%LOCALAPPDATA%\Launchr` folder.
3. Optional: delete `%TEMP%\.net\Launchr`, where Windows extracts the EXE's libraries at launch.

Launchr doesn't change the registry or your games: there is nothing else to clean up.

### Limitations

- Only Steam, Epic Games and Battle.net are detected automatically; add games from other launchers through their shortcut or `.exe`.
- A Battle.net game unknown to Launchr is launched with its product code, which Battle.net may reject: add its shortcut instead.
- A Microsoft Store app uninstalled between two refreshes may not report an error; refresh to remove it.

### Development

**Requirements**: Windows, [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), PowerShell 5.1 or 7.

```powershell
.\build.ps1 -Task Build     # Release build
.\build.ps1 -Task Test      # runs the tests (Launchr.Tests console app)
.\build.ps1 -Task Publish   # publishes artifacts\publish\Launchr.exe
```

- `Publish` produces a single self-contained `Launchr.exe` (`win-x64`, compressed single file, no `.pdb`) and fails if the folder contains anything else.
- Third-party licenses (`THIRD-PARTY-NOTICES.txt`, .NET runtime) and this guide are embedded in the EXE: `Launchr.exe --export-licenses <folder>` extracts them. The command refuses to overwrite an existing file (exit code 1).
- Code: `Launchr/` (WPF, MVVM; WPF-free core in `Launchr/Core`), tests: `Launchr.Tests/`.
- UI strings: `Launchr/Resources/Strings.fr.xaml` and `Strings.en.xaml`, which must have exactly the same keys (checked by the tests).
- Logo: `Launchr/Assets/Launchr.png`; after replacing it, run `.\tools\make-icon.ps1` to regenerate the EXE icon.

## Licence / License

Code sous licence MIT — voir [LICENSE](LICENSE). Les composants tiers gardent leur propre licence (voir les avis intégrés à l'EXE).

MIT-licensed — see [LICENSE](LICENSE). Third-party components keep their own licenses (see the notices embedded in the EXE).
