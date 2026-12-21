# Adding tweaks

This guide explains how to add new tweaks (and new removable apps) to Fresco. Most tweaks are a few lines in one file:
[`src/TweakCatalog.cs`](../src/TweakCatalog.cs). The UI, profiles, the "Already set" badges, the review screen, simulation mode and
the self-test all pick a new tweak up automatically.

- [How a tweak is built](#how-a-tweak-is-built)
- [1. Find out what to change](#1-find-out-what-to-change)
- [2. Write the tweak](#2-write-the-tweak)
- [3. Optional flags](#3-optional-flags)
- [4. Test it safely](#4-test-it-safely)
- [5. Finish up](#5-finish-up)
- [Adding a new category](#adding-a-new-category)
- [Adding a removable app](#adding-a-removable-app)
- [C# 5 only](#c-5-only)
- [Checklist](#checklist)

## How a tweak is built

A **tweak** is one card on the Tweaks page. It has an id, a category, a title, a description and a list of **steps**.
A **step** is one atomic change, and every step can do two things:

| Method | What it does | Rules |
|---|---|---|
| `Apply(ctx)` | Makes the change. | Must be safe to run twice (idempotent). Throw an exception on failure; the engine logs it and carries on. |
| `Check()` | Says whether the change is already in place: `true`, `false` or `null` (can't tell). | **Read-only**: it runs at startup on every PC and must never change anything. |
| `Describe()` | One line for the review screen and the log. | Plain English, mention the exact value. |

From the results of `Check()`, the card shows **Already set** (all steps true) or **Partly set** (some true).
In simulation mode the engine never calls `Apply()`; it only logs `would <Describe()>`.

There are three ready-made step types in [`src/Steps.cs`](../src/Steps.cs):

| Step | Use it for | Needs admin |
|---|---|---|
| `RegStep` | Setting one registry value (DWORD, string or binary). Covers most tweaks. | Only for `HKLM` |
| `PowerStep` | A setting of the active power plan, plugged in (AC) and on battery (DC). | Yes |
| `ActionStep` | Anything else: files, processes, shell verbs, merging values, PowerShell. You pass the code as lambdas. | You decide |

Fresco always runs as administrator, so you don't have to worry about permissions when the app runs. The `NeedsAdmin` property is
still there and documents what each step touches.

## 1. Find out what to change

Before writing code, find the exact registry value or command and confirm it works on current Windows 11:

- Read how the well-known tools do it: [Win11Debloat](https://github.com/Raphire/Win11Debloat) (`Regfiles/` folder),
  [WinUtil](https://github.com/ChrisTitusTech/winutil) (`config/tweaks.json`) and [Winhance](https://github.com/memstechtips/Winhance).
  Winhance's licence does not allow copying its code, so only use it to look up values.
- [ElevenForum tutorials](https://www.elevenforum.com/tutorials/) usually list the exact registry value behind each Settings toggle.
- Find the value yourself: on a test PC or VM, take a snapshot of the key, flip the setting in the Settings app, and compare:

  ```powershell
  reg export "HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced" before.reg
  # ...change the setting in Settings...
  reg export "HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced" after.reg
  ```

  Then diff the two files (`Compare-Object (Get-Content before.reg) (Get-Content after.reg)`).
  [Process Monitor](https://learn.microsoft.com/sysinternals/downloads/procmon) with a `RegSetValue` filter works too.
- For power settings, `powercfg /aliases` lists the GUIDs and `powercfg /q` shows the current values.

Prefer **per-user values (`HKCU`)** and documented **policies** (`...\Policies\...`). Avoid values Windows stores in private binary
blobs: they break between builds. If Windows offers no stable switch, use a `FollowUp` (see below) to open the right Settings page instead.

## 2. Write the tweak

Open [`src/TweakCatalog.cs`](../src/TweakCatalog.cs) and add your tweak inside `Build()`, in the section of its category. The order in
the file is the order on screen.

### A registry tweak

```csharp
list.Add(T("tb.seconds", CatTaskbar, "Show seconds on the clock",
    "Shows seconds in the taskbar clock.",
    CU(Adv, "ShowSecondsInSystemClock", 1)));
```

`T(id, category, title, description, steps...)` creates the tweak. The helpers create `RegStep`s:

| Helper | Hive | Value type |
|---|---|---|
| `CU(path, name, 1)` | `HKEY_CURRENT_USER` | DWORD |
| `CU(path, name, "text")` | `HKEY_CURRENT_USER` | String |
| `LM(path, name, 1)` | `HKEY_LOCAL_MACHINE` | DWORD |
| `LM(path, name, "text")` | `HKEY_LOCAL_MACHINE` | String |

Path constants for common keys already exist at the top of the class (`Adv`, `Start`, `Cdm`, `WinAI`, `Copilot`). Add one if you use a
key more than once. Paths have no hive prefix and use a verbatim string: `@"Software\Microsoft\..."`.

A tweak can have as many steps as it needs; all of them are applied in order:

```csharp
list.Add(T("look.transparency", CatLook, "Turn off transparency",
    "Solid taskbar, Start menu and windows.",
    CU(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 0)));
```

**When the value is usually missing.** Many settings don't exist in the registry until someone changes them, and Windows then uses a
default. If your target equals that default, set `MissingMeans` so the card shows "Already set" on a clean PC:

```csharp
var tips = T("start.tips", CatStart, "Show recommendations for tips",
    "Keeps tips, shortcuts and new apps in Start's Recommended section.",
    CU(Adv, "Start_IrisRecommendations", 1));
((RegStep)tips.Steps[0]).MissingMeans = 1;   // Windows treats "missing" as 1 (on)
list.Add(tips);
```

### A power plan tweak

```csharp
list.Add(T("power.hibernate", CatPower, "Hibernate after 3 hours on battery",
    "Saves your session to disk after 3 hours asleep on battery.",
    new PowerStep("Hibernate after (seconds)", SubSleep, "9d7815a6-7ee4-497e-8888-515a05f02364", null, 10800)));
```

`PowerStep(label, subgroupGuid, settingGuid, pluggedIn, onBattery)`: pass `null` for the side you don't want to change. Values are in the
units `powercfg /q` shows (seconds, percent, or an index such as `1` = sleep for button actions). It changes the **active** plan, so
power tweaks run after `power.balanced` if both are selected. Add the GUIDs as constants next to the existing ones.

### A code tweak (`ActionStep`)

When a registry value isn't enough, pass the code as lambdas:

```csharp
// at the top of the file: using System; using System.IO;
string edgeLink = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), "Microsoft Edge.lnk");

list.Add(T("look.noedgelink", CatLook, "Remove the Edge shortcut from the desktop",
    "Deletes the Microsoft Edge shortcut that Windows puts on every desktop.",
    new ActionStep("File  delete " + edgeLink,                    // Describe()
        c => { if (File.Exists(edgeLink)) File.Delete(edgeLink); }, // Apply(ctx)
        () => !File.Exists(edgeLink),                             // Check(): read-only!
        true)));                                                  // needs admin (public desktop)
```

`ActionStep(description, apply, check, needsAdmin)`:

- `apply` receives the `RunContext`. Use `c.Log(LogKind.Info, "  ...")` to write extra lines to the log (indent them with two spaces),
  or `c.Log(LogKind.Warn, ...)` when you skip something on purpose. Throw when something fails.
- `check` may be `null` if there is no way to tell; the card then shows no badge.
- Put anything longer than a few lines in [`src/SystemActions.cs`](../src/SystemActions.cs) as a `public static` method, and call it
  from the lambda. Useful helpers already there:

  | Helper | Does |
  |---|---|
  | `Reg.Read / Reg.Write / Reg.DeleteValue / Reg.KeyExists` | 64-bit registry access (in `Steps.cs`) |
  | `SystemActions.Run(file, args, onLine, timeoutMs)` | Runs a program hidden, passes each output line to `onLine`, returns the exit code |
  | `SystemActions.PowerShell(script, onLine, timeoutMs)` | Runs a Windows PowerShell 5.1 script (encoded, so no quoting issues) |
  | `SystemActions.HideSettingsPage(c, "page")` | Hides a page in the Settings app, keeping pages hidden before |
  | `Native.*` | Win32 calls: `SystemParametersInfo`, `BroadcastSettingChange`, power plan read/write |

  Look at `UnpinStart`, `SetDesktopWallpaper` and `DisableRecallFeature` for complete examples.

**If you need the same kind of step many times**, write a new `Step` subclass in `Steps.cs` instead of repeating lambdas. Override
`Describe()`, `Apply()`, `Check()` and, if needed, `NeedsAdmin`. `RegStep` is a good model.

## 3. Optional flags

`T(...)` returns the `Tweak`, so keep it in a variable when you need to set more. Give the variable a descriptive name: all tweaks
live in one method, so each name can be used only once, and `t` and `list` are already taken.

```csharp
var clock = T("tb.clock", CatTaskbar, "Title", "Description", steps...);
clock.RestartExplorer = true;   // restart Explorer at the end (taskbar, Start, File Explorer changes)
clock.NeedsReboot = true;       // tells the user to restart the PC when done
clock.LaptopOnly = true;        // "Laptop" badge, and left out of the Desktop preset
clock.Note = "Shown in orange on the card: a warning or side effect.";
clock.FollowUp = new FollowUp("What the user still has to do by hand.", "ms-settings:notifications");
list.Add(clock);
```

- Tweaks in the **File Explorer**, **Taskbar** and **Start menu** categories already get `RestartExplorer = true` at the end of `Build()`.
- `FollowUp` adds a button after applying that opens a `ms-settings:` page or any URI. Use it for settings Windows doesn't expose.
- `NeedsImage = true` adds an image picker to the card (see the wallpaper tweaks). The tweak is skipped if no image is chosen; read the
  path from `ImagePath` in your step.

## 4. Test it safely

**Never test changes on a PC you care about.** Fresco has three ways to check a tweak without changing anything:

1. **Build and self-test.** The self-test validates ids and categories, runs every `Check()` (read-only) and runs the whole engine in
   simulation mode:

   ```powershell
   .\build.ps1 -Test
   ```

   Open `dist\selftest.txt` and find your tweak. Each step shows `[x]` (already set), `[ ]` (not set) or `[?]` (can't tell). If the
   state is wrong on a PC where you know the setting, your `Check()` or `MissingMeans` is wrong.

2. **Simulation mode in the app.** Run `dist\Fresco.exe --dry-run`, select your tweak and click **Review & simulate**. The log shows
   exactly what would be written.

3. **Really apply it in a virtual machine** (Hyper-V, VirtualBox or Windows Sandbox) with a fresh Windows 11. Apply only your tweak,
   check the setting changed in the Settings app, then run Fresco again: the card should say **Already set**. Run it a second time to
   confirm it's idempotent.

## 5. Finish up

- Add the tweak to the **What it can do** table in [`README.md`](../README.md).
- If you took the value from another project, credit it in [`THIRD_PARTY_NOTICES.md`](../THIRD_PARTY_NOTICES.md).
- Built-in presets pick it up automatically: **Laptop** includes every tweak, **Desktop** every tweak that is not `LaptopOnly`.
  Saved profiles don't include it until you tick it and save the profile again.

## Adding a new category

1. Add a constant next to the others: `public const string CatPrivacy = "Privacy";`
2. Add it to `Categories` with an icon and a one-line description. The order of that array is the order of the sections:

   ```csharp
   new[] { CatPrivacy, "\uE72E", "Telemetry, ads and activity history." },
   ```

   The icon is a glyph code from **Segoe Fluent Icons** (Windows 11). Microsoft's
   [icon list](https://learn.microsoft.com/windows/apps/design/style/segoe-fluent-icons-font) shows every glyph and its code.
3. If the category changes Explorer, the taskbar or Start, add it to the `RestartExplorer` loop at the end of `Build()`.

The self-test fails with `UNKNOWN category` if a tweak uses a category that isn't in `Categories`.

## Adding a removable app

Apps live in [`src/AppCatalog.cs`](../src/AppCatalog.cs):

```csharp
l.Add(A(GMicrosoft, "Clipchamp", "Video editor.", true, "Clipchamp.Clipchamp"));
```

`A(group, title, description, recommended, packageNames...)`:

- `packageNames` are the exact Appx package **names** (no version or publisher hash). List them with
  `Get-AppxPackage | Select Name` or `Get-AppxProvisionedPackage -Online | Select DisplayName`.
- `recommended` = preselected by **Recommended** and by the presets.
- Set `Risky = true` on the returned entry for apps other things depend on (Store, Xbox services...). They get a **Careful** badge and
  are never preselected.
- The app only shows on PCs where one of its packages is installed (unless the user turns on "Show apps that aren't installed").

The self-test fails if an id or package name is listed twice.

## C# 5 only

Fresco is compiled by the C# compiler that ships with Windows (.NET Framework 4.8), which only understands **C# 5**. Newer syntax fails
to build:

| Don't write (C# 6+) | Write instead |
|---|---|
| `$"Value {x}"` | `"Value " + x` or `string.Format("Value {0}", x)` |
| `obj?.Name` | `obj != null ? obj.Name : null` |
| `nameof(x)` | `"x"` |
| `public string Name => _name;` | `public string Name { get { return _name; } }` |
| `public int X { get; } = 5;` | set it in the constructor |
| `out var x` | declare `x` first |
| `catch (Exception) when (...)` | an `if` inside the `catch` |

`dynamic`, LINQ, lambdas, `async`/`await` and generics all work.

## Checklist

- [ ] Unique, stable id like `category.name` (profiles store ids: **don't rename one later**, or saved profiles lose it).
- [ ] Title is short; description says what the user will notice.
- [ ] `Check()` is read-only, and `MissingMeans` is set where the default already matches.
- [ ] `Apply()` is idempotent and throws on failure.
- [ ] Flags: `RestartExplorer`, `NeedsReboot`, `LaptopOnly`, `Note`, `FollowUp` where they apply.
- [ ] `.\build.ps1 -Test` prints `RESULT: OK` and `dist\selftest.txt` shows the right state.
- [ ] Tested for real in a VM, twice.
- [ ] README table (and credits) updated.
