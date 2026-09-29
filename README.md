# Launchr

A local launcher for your Windows games and apps. WPF interface in English or French, no account and no network required.

## Getting started

Download `Launchr-1.1.0-win-x64.zip` from the [Releases](https://github.com/Chuckycharmz/Launchr/releases) page, extract it and double-click `Launchr.exe`. The build is self-contained: no .NET SDK or PowerShell is needed on the target PC. Windows may show a warning because the app is not signed.

To build with the .NET 8 SDK on Windows:

```powershell
dotnet build .\Launchr\Launchr.csproj -c Release
dotnet run --project .\Launchr.Tests\Launchr.Tests.csproj
dotnet publish .\Launchr\Launchr.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o .\publish\win-x64
```

The publish folder contains the executable to distribute and `THIRD-PARTY-NOTICES.txt` (Lucide icons license); keep them together. Source code lives in `Launchr/`, tests in `Launchr.Tests/`.

The source logo is `Launchr/Assets/Launchr.png`. After replacing it, run `./tools/make-icon.ps1` on Windows to regenerate the multi-resolution executable icon before publishing.

UI strings live in `Launchr/Resources/Strings.en.xaml` and `Strings.fr.xaml` (same keys). The app always starts in English; French can be selected in Settings and applies immediately, without being remembered.

## Usage

Launchr opens on Favorites, split into Games and Apps, and refreshes its library at startup and with Refresh (F5). Sources: app IDs returned by `shell:AppsFolder` (which already includes Start menu shortcuts), `appmanifest_*.acf` manifests from the Steam libraries listed in `libraryfolders.vdf`, Epic Games `*.item` manifests (`%ProgramData%\Epic\EpicGamesLauncher\Data\Manifests`) and the Battle.net product database (`%ProgramData%\Battle.net\Agent\product.db`). Only Steam games whose `steamapps/common` folder exists are kept; for Epic Games, DLCs and incomplete installs are skipped and games are launched through the Epic launcher; for Battle.net, only games marked playable are kept and they are launched with `Battle.net.exe --exec="launch <code>"`. Games from other launchers can be added manually through their shortcut or `.exe`.

Search is instant (Ctrl+F). Source and sort are picked from the drop-downs. Each card's star toggles favorites and the pencil lets you rename it or change its image; right-click opens the same actions. The add button (Ctrl+N) accepts `.lnk` or `.exe` files; manual additions can be removed without uninstalling the program. The last launch from Launchr feeds Recent.

Settings (Ctrl+,) lets you pick the language and turn off the Games or Apps section: its items are then hidden everywhere, favorites included, without being deleted. At least one category stays on. Preferences, additions and image copies are stored in `%LOCALAPPDATA%\Launchr`.

## Limitations and manual checks

- Games from launchers other than Steam, Epic Games and Battle.net are not detected automatically. Battle.net games unknown to Launchr are launched with their product code, which Battle.net may not accept; add their shortcut manually if needed. A Steam game whose folder was deleted is ignored; a manually added shortcut that later breaks stays visible and shows an error on launch.
- Windows apps are launched through their AppsFolder ID. A Store app uninstalled between two refreshes may not report a synchronous error from Explorer; refresh to remove its entry.
- Shortcut names are not enough to reliably tell whether an app is a game. Steam, Epic Games and Battle.net titles are classified as Games; other detected apps are classified as Apps.
- Distinct items with the same name stay separate; identical shortcuts to the same target and identical Steam/Windows IDs are deduplicated. Some sources may be read partially under security restrictions; the bottom bar shows how many sources failed.
- Recommended manual checks: add a `.lnk`, launch it and check its arguments/working folder, mark it as favorite, rename it, pick an image, close/reopen, remove the addition, try a deleted shortcut, shrink then enlarge the window and change the Windows display scale. Also test a game located in a second Steam library on the target PC.

Technical docs: [WPF](https://learn.microsoft.com/dotnet/desktop/wpf/overview/); [single-file self-contained publishing](https://learn.microsoft.com/dotnet/core/deploying/single-file/overview).