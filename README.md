<p align="center">
  <img src="assets/fresco.png" width="72" alt="Fresco logo">
</p>

<h1 align="center">Fresco</h1>

<p align="center">
  Debloat and configure a fresh Windows 11 install in one go.<br>
  One small portable <code>.exe</code>. Nothing to install, nothing left behind.
</p>

<p align="center">
  <img src="docs/tweaks.png" width="860" alt="Fresco - tweaks page">
</p>

## Why

After formatting a PC you always end up clicking through the same 40 settings and uninstalling the same apps.
Fresco does it in a minute, and lets you keep a different selection per machine (for example a desktop and a laptop).

- **Portable.** A single ~200 KB `Fresco.exe` built on the .NET Framework that ships with Windows 10/11. No runtime, no installer.
- **Leaves no trace.** No settings files, logs, temp folders or registry keys of its own. The only files it ever writes are the ones you ask for: saved profiles (next to the exe) and wallpaper copies (in `Pictures\Wallpapers`).
- **You choose.** Every app and every tweak is a checkbox. Profiles remember your choices.
- **Shows what is already set.** Fresco reads the current state (read-only) and marks tweaks as *Already set*.
- **Simulation mode.** See exactly which registry values, power settings and packages would change, without touching anything.
- **Safe by default.** Optional system restore point before applying, a review screen, and a full log.

## Usage

1. Download `Fresco.exe` from the latest release.
2. Run it and accept the Windows administrator prompt. Fresco always runs as administrator, because removing apps and machine-wide settings need it.
3. Pick a profile or tick what you want on the **Apps** and **Tweaks** pages.
4. Click **Review & apply**, check the summary, and apply.
5. Some changes need Explorer to restart (Fresco does it) or a sign-out / reboot.

> Windows SmartScreen may warn the first time because the exe is not code-signed. Choose *More info → Run anyway*.

### Profiles

Two presets are built in: **Desktop** uses a dedicated Ultimate Performance plan. **Laptop** keeps Balanced and the battery settings.
Click **Save current selection** to store your own as `profiles\<name>.json` next to `Fresco.exe`.
On start, Fresco loads your first saved profile, or the preset that matches the PC (battery = laptop).

```json
{
  "name": "Uni laptop",
  "apps": ["Microsoft.BingNews", "Clipchamp.Clipchamp", "MSTeams"],
  "tweaks": ["fe.extensions", "tb.left", "power.saver"],
  "desktopWallpaper": "wallpapers\\desktop.jpg",
  "lockScreenWallpaper": "wallpapers\\lockscreen.jpg"
}
```

### Wallpapers

Put `desktop.jpg` and `lockscreen.jpg` (or `.png`) in a `wallpapers` folder next to `Fresco.exe` and they are picked up automatically,
or choose images from the tweak cards. Paths inside the Fresco folder are saved relative, so the whole folder can live on a USB stick.

### Command line

| Option | What it does |
| --- | --- |
| `--dry-run` | Start locked in simulation mode. |
| `--profile <file.json>` | Load a profile on start. |
| `--selftest <report.txt>` | Validate the catalog, read the current state of every tweak and simulate a full run. Read-only. |
| `--render <file.png> [--page apps\|tweaks\|review] [--size 1280x820]` | Render a screenshot of the UI (simulation mode). |

## What it can do

### Apps

Removes preinstalled Store (AppX) packages for all users and deprovisions them so new accounts don't get them either
(`Remove-AppxPackage -AllUsers` + `Remove-AppxProvisionedPackage`). OneDrive is removed with its own uninstaller.
Only apps found on the PC are listed (toggle *Show apps that aren't installed* to see the rest).

Groups: Microsoft extras (Bing apps, Tips, Clipchamp, To Do...), AI & Copilot, Communication & Office (Teams, Outlook, OneNote, Phone Link, OneDrive),
Gaming & media, Built-in tools (Calculator, Photos, Store... never preselected), third-party promos (Spotify, TikTok, Candy Crush...) and manufacturer software (HP, Lenovo, Dell, ASUS, Acer, MSI, Samsung, LG).
Microsoft Edge is intentionally not offered.

### Tweaks

| Area | Tweaks |
| --- | --- |
| **Artificial intelligence** | Turn off Copilot (policy, taskbar button, nudges, "Ask Copilot" menu) · Recall and Click to Do · AI agent and AI page in Settings · Bing/web/Copilot results in Search · AI in Paint · AI in Notepad · Copilot in Edge |
| **File Explorer** | Show file extensions · Show hidden files (not protected system files) · Remove Home and Gallery from the sidebar · Open to This PC · No recent items in Explorer and jump lists · No recent folders in the sidebar · Classic right-click menu |
| **Start menu** | Unpin everything · Settings icon next to the power button · All apps as a list · Remove the Recent section · Hide most used apps · No account notifications · Hide name and picture |
| **Taskbar** | Unpin everything · Align left · Hide Search · Hide Task View · Hide Resume · Remove Widgets · End task on right-click · Always show the notification bell · Battery percentage |
| **Look & feel** | Dark mode · Desktop wallpaper · Lock screen picture · No fun facts/tips on the lock screen · Alt + Tab without browser tabs |
| **Notifications** | Removing Game Bar automatically disables captures and silences ms-gamebar and ms-gamingoverlay links for the current user. Select this fix separately if Game Bar is already gone. Do Not Disturb off (plus a shortcut to untick the automatic rules, which Windows stores privately) |
| **Power & battery** | Desktop uses Ultimate Performance, display off after 3 h, no idle sleep and no power button action on AC. Laptop uses Balanced plan and power mode · Screen off 1 h / 30 min · Sleep never / 2 h · Power button, sleep button and lid = sleep · Energy saver at 30 % · Lower brightness with energy saver · No content adaptive brightness |
| **System & input** | No UAC prompt for administrators · Clipboard history · No touchpad scroll acceleration · Hide Home in Settings |

Every tweak lists its exact changes in simulation mode, and in [`src/TweakCatalog.cs`](src/TweakCatalog.cs).

Want more? [docs/ADDING_TWEAKS.md](docs/ADDING_TWEAKS.md) explains how to add your own tweaks and apps, step by step.

## Build from source

No SDK or tooling to install: the build uses `csc.exe` from `C:\Windows\Microsoft.NET\Framework64\v4.0.30319`.

```powershell
.\build.ps1          # -> dist\Fresco.exe
.\build.ps1 -Test    # also runs the read-only self-test -> dist\selftest.txt
```

or double-click `build.cmd`. Everything stays inside the project folder (`dist\` is git-ignored).

Pushing a tag like `v1.0.0` runs the GitHub Actions workflow in `.github/workflows/release.yml`, which builds the exe,
runs the self-test and attaches `Fresco.exe` and `Fresco.zip` to a GitHub release. The zip also contains the
`profiles` and `wallpapers` folders if you commit them, so a fresh PC only needs that one download.

### Project layout

```
src/
  Program.cs          entry point, command line, self-test
  MainWindow.cs       window wiring, review / apply flow, profiles
  MainViewModel.cs    UI state
  Models.cs           Tweak, AppEntry, Group
  Steps.cs            registry / power / custom steps (each with a read-only Check)
  SystemActions.cs    unpinning, wallpapers, power plan, Explorer restart...
  Engine.cs           applies a selection (or simulates it)
  TweakCatalog.cs     every tweak and its exact registry values
  AppCatalog.cs       removable apps
  Profiles.cs         JSON profiles
  ui/*.xaml           the interface (loaded at runtime, no XAML compiler needed)
assets/               icon and manifest
tools/make-icon.ps1   regenerates the logo (assets/fresco.ico and fresco.png)
docs/                 README screenshots and ADDING_TWEAKS.md (how to add tweaks and apps)
```

## Credits

Fresco is written from scratch, but the knowledge behind it comes from these projects. Thank you:

- [**Win11Debloat**](https://github.com/Raphire/Win11Debloat) by Raphire: app list, recommended defaults, removal approach and registry values for Copilot, Recall, Bing search and lock screen tips.
- [**WinUtil**](https://github.com/ChrisTitusTech/winutil) by Chris Titus Tech: registry values for End task, classic context menu, Home/Gallery, file extensions, hidden files and more.
- [**Winhance**](https://github.com/memstechtips/Winhance) by Marco du Plessis: Start menu, taskbar, notification, power-plan GUIDs, Alt + Tab and AI package names.
- [ElevenForum](https://www.elevenforum.com/) tutorials for battery percentage, Resume, CABC and touchpad values.

See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

## Disclaimer

Fresco changes system settings and removes apps. It is a personal tool: use it on your own machines, read the review screen, and keep the restore point option on.
Removed apps can usually be reinstalled from the Microsoft Store.

## License

[MIT](LICENSE)
