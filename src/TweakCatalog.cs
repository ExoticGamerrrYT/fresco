using System.Collections.Generic;
using Microsoft.Win32;

namespace Fresco
{
    /// <summary>
    /// Every tweak Fresco knows about. Registry values were cross-checked against Win11Debloat,
    /// WinUtil and Winhance (see THIRD_PARTY_NOTICES.md) and against a configured Windows 11 machine.
    /// </summary>
    internal static class TweakCatalog
    {
        private const string Adv = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        private const string Start = @"Software\Microsoft\Windows\CurrentVersion\Start";
        private const string Cdm = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
        private const string WinAI = @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI";
        private const string Copilot = @"Software\Policies\Microsoft\Windows\WindowsCopilot";

        // Power GUIDs (see `powercfg /aliases`)
        internal const string SubVideo = "7516b95f-f776-4464-8c53-06167f40cc99";
        internal const string VideoIdle = "3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e";
        internal const string SubSleep = "238c9fa8-0aad-41ed-83f4-97be242c8f20";
        internal const string StandbyIdle = "29f6c1db-86da-48c5-9fdb-f2b67b1f44da";
        internal const string SubButtons = "4f971e89-eebd-4455-a8de-9e59040e7347";
        private const string LidAction = "5ca83367-6e45-459f-a27b-476b1d01c936";
        internal const string PowerButton = "7648efa3-dd9c-4e3e-b566-50f929386280";
        private const string SleepButton = "96996bc0-ad50-47ec-923b-6f41874dd9eb";
        private const string SubSaver = "de830923-a562-41af-a086-e3a2c6bad2da";
        private const string SaverThreshold = "e69653ca-cf7f-4f05-aa73-cb833fa90ad4";
        private const string SaverBrightness = "13d09884-f74e-474a-a852-b6bde8ad03a8";

        private static RegStep CU(string path, string name, int value) { return new RegStep(RegistryHive.CurrentUser, path, name, value, RegistryValueKind.DWord); }
        private static RegStep CU(string path, string name, string value) { return new RegStep(RegistryHive.CurrentUser, path, name, value, RegistryValueKind.String); }
        private static RegStep LM(string path, string name, int value) { return new RegStep(RegistryHive.LocalMachine, path, name, value, RegistryValueKind.DWord); }
        private static RegStep LM(string path, string name, string value) { return new RegStep(RegistryHive.LocalMachine, path, name, value, RegistryValueKind.String); }

        private static Tweak T(string id, string category, string title, string description, params Step[] steps)
        {
            var t = new Tweak { Id = id, Category = category, Title = title, Description = description, Recommended = true };
            t.Steps.AddRange(steps);
            return t;
        }

        public const string CatAI = "Artificial intelligence";
        public const string CatExplorer = "File Explorer";
        public const string CatStart = "Start menu";
        public const string CatTaskbar = "Taskbar";
        public const string CatLook = "Look & feel";
        public const string CatNotify = "Notifications";
        public const string CatPower = "Power & battery";
        public const string CatSystem = "System & input";

        public static readonly string[][] Categories =
        {
            new[] { CatAI, "\uE945", "Copilot, Recall and the AI features baked into Windows and its apps." },
            new[] { CatExplorer, "\uEC50", "How File Explorer looks and where it opens." },
            new[] { CatStart, "\uE8FC", "A clean Start menu with nothing you did not put there." },
            new[] { CatTaskbar, "\uE90E", "Taskbar layout, buttons and pins." },
            new[] { CatLook, "\uE790", "Theme, wallpapers and the lock screen." },
            new[] { CatNotify, "\uEA8F", "Notification bell and Do Not Disturb." },
            new[] { CatPower, "\uE83F", "Power plan, timeouts, buttons and lid." },
            new[] { CatSystem, "\uE770", "Clipboard, UAC, touchpad and Settings." },
        };

        public static List<Tweak> Build()
        {
            var list = new List<Tweak>();

            // ---------------------------------------------------------------- AI
            list.Add(T("ai.copilot", CatAI, "Turn off Copilot",
                "Disables Windows Copilot by policy and removes its taskbar button, nudges and the \"Ask Copilot\" context menu entry.",
                CU(Copilot, "TurnOffWindowsCopilot", 1),
                LM(Copilot.Replace("Software", "SOFTWARE"), "TurnOffWindowsCopilot", 1),
                CU(Adv, "ShowCopilotButton", 0),
                CU(Adv, "TaskbarCompanion", 0),
                CU(Adv, "CopilotPWAPin", 0),
                CU(Adv, "ShowCopilotNudges", 0),
                LM(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked", "{CB3B0003-8088-4EDE-8769-8B354AB2FF8C}", "")));

            var recall = T("ai.recall", CatAI, "Turn off Recall and Click to Do",
                "Stops Windows from taking snapshots and analysing your screen, hides the Recall pin and removes the Recall feature where it exists.",
                CU(WinAI.Replace("SOFTWARE", "Software"), "DisableAIDataAnalysis", 1),
                CU(WinAI.Replace("SOFTWARE", "Software"), "DisableClickToDo", 1),
                LM(WinAI, "DisableAIDataAnalysis", 1),
                LM(WinAI, "AllowRecallEnablement", 0),
                LM(WinAI, "TurnOffSavingSnapshots", 1),
                LM(WinAI, "DisableClickToDo", 1),
                CU(Adv, "RecallPin", 0),
                new ActionStep("Disable the \"Recall\" optional feature (DISM)", SystemActions.DisableRecallFeature, null, true));
            list.Add(recall);

            list.Add(T("ai.settings", CatAI, "Remove the AI agent and AI pages from Settings",
                "Turns off the AI agent in the Settings search box and hides the \"AI components\" page.",
                LM(WinAI, "DisableSettingsAgent", 1),
                new ActionStep("Settings  hide page \"aicomponents\"", c => SystemActions.HideSettingsPage(c, "aicomponents"),
                    () => SystemActions.SettingsPageHidden("aicomponents"), true)));

            list.Add(T("ai.search", CatAI, "No Bing, web or Copilot results in Search",
                "Windows Search only searches your PC: no web suggestions, Bing answers or Copilot hand-offs.",
                CU(@"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 1),
                CU(@"Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled", 0)));

            list.Add(T("ai.paint", CatAI, "Turn off AI in Paint",
                "Disables Cocreator, Image Creator, generative fill/erase and background removal.",
                LM(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint", "DisableCocreator", 1),
                LM(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint", "DisableGenerativeFill", 1),
                LM(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint", "DisableImageCreator", 1),
                LM(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint", "DisableGenerativeErase", 1),
                LM(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint", "DisableRemoveBackground", 1)));

            list.Add(T("ai.notepad", CatAI, "Turn off AI in Notepad",
                "Removes Copilot rewrite, summarise and other AI features from Notepad.",
                LM(@"SOFTWARE\Policies\WindowsNotepad", "DisableAIFeatures", 1)));

            var edge = T("ai.edge", CatAI, "Turn off Copilot in Microsoft Edge",
                "Removes the Copilot sidebar, page-context sharing and \"Help me write\" from Edge.",
                LM(@"SOFTWARE\Policies\Microsoft\Edge", "HubsSidebarEnabled", 0),
                LM(@"SOFTWARE\Policies\Microsoft\Edge", "CopilotPageContext", 0),
                LM(@"SOFTWARE\Policies\Microsoft\Edge", "CopilotCDPPageContext", 0),
                LM(@"SOFTWARE\Policies\Microsoft\Edge", "ComposeInlineEnabled", 0));
            edge.Note = "Edge will say it is \"managed by your organization\". That is normal for policies.";
            list.Add(edge);

            // ---------------------------------------------------------------- Explorer
            list.Add(T("fe.extensions", CatExplorer, "Show file extensions",
                "Always show .txt, .exe, .jpg... at the end of file names.",
                CU(Adv, "HideFileExt", 0)));

            list.Add(T("fe.hidden", CatExplorer, "Show hidden files",
                "Shows hidden files and folders (like .git or AppData) but keeps protected system files hidden.",
                CU(Adv, "Hidden", 1),
                CU(Adv, "ShowSuperHidden", 0)));

            list.Add(T("fe.home", CatExplorer, "Remove \"Home\" from the sidebar",
                "Hides the Home entry from the File Explorer navigation pane.",
                CU(@"Software\Classes\CLSID\{f874310e-b6b7-47dc-bc84-b9e6b38f5903}", "System.IsPinnedToNameSpaceTree", 0)));

            list.Add(T("fe.gallery", CatExplorer, "Remove \"Gallery\" from the sidebar",
                "Hides the Gallery entry from the File Explorer navigation pane.",
                CU(@"Software\Classes\CLSID\{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}", "System.IsPinnedToNameSpaceTree", 0)));

            list.Add(T("fe.thispc", CatExplorer, "Open File Explorer to \"This PC\"",
                "File Explorer starts on your drives instead of Home.",
                CU(Adv, "LaunchTo", 1)));

            list.Add(T("fe.recent", CatExplorer, "No recent items in File Explorer and jump lists",
                "Stops showing recently opened files in Start, File Explorer and taskbar jump lists.",
                CU(Adv, "Start_TrackDocs", 0)));

            list.Add(T("fe.frequent", CatExplorer, "No recent folders in the sidebar",
                "Stops File Explorer from adding folders you use often to the sidebar (Quick access). Pinned folders stay.",
                CU(@"Software\Microsoft\Windows\CurrentVersion\Explorer", "ShowFrequent", 0)));

            var ctxMenu = T("fe.classicmenu", CatExplorer, "Classic right-click menu",
                "Brings back the full context menu, without the extra \"Show more options\" click.",
                CU(@"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32", "", ""),
                CU(@"Software\Classes\CLSID\{51668040-5e31-4023-bbe3-149163bd80f1}\InprocServer32", "", ""));
            list.Add(ctxMenu);

            // ---------------------------------------------------------------- Start
            var unpinStart = T("start.unpin", CatStart, "Unpin everything from Start",
                "Removes every pinned app from the Start menu, so you can pin only what you use.",
                new ActionStep("Start  unpin every pinned app", SystemActions.UnpinStart, null, false));
            unpinStart.Note = "Placeholder promos that are not real apps may need a manual right-click > Unpin.";
            list.Add(unpinStart);

            list.Add(T("start.settings", CatStart, "Settings icon next to the power button",
                "Adds the Settings shortcut to the folders shown next to the power button.",
                new ActionStep("Start  add \"Settings\" to VisiblePlaces", SystemActions.AddSettingsNextToPower,
                    SystemActions.HasSettingsNextToPower, false)));

            list.Add(T("start.list", CatStart, "Show all apps as a list",
                "The \"All\" section of Start shows a simple alphabetical list instead of categories.",
                CU(Start, "AllAppsViewMode", 2)));

            list.Add(T("start.recent", CatStart, "Remove the Recent section",
                "Hides the Recent (recommended files) section from Start.",
                CU(Start, "ShowRecentSection", 0)));

            list.Add(T("start.mostused", CatStart, "Hide most used apps",
                "Removes the \"Most used\" row from the All apps section.",
                CU(Start, "ShowFrequentList", 0)));

            list.Add(T("start.account", CatStart, "No account notifications",
                "Stops the Microsoft account reminders and badges on the profile button.",
                CU(Adv, "Start_AccountNotifications", 0)));

            var profile = T("start.profile", CatStart, "Hide your name and picture",
                "Hides the account name and profile picture at the bottom of Start.",
                CU(Start, "HideUserInformation", 1));
            profile.Note = "Only on recent Windows 11 builds with the new Start menu.";
            list.Add(profile);

            // ---------------------------------------------------------------- Taskbar
            var unpinBar = T("tb.unpin", CatTaskbar, "Unpin everything from the taskbar",
                "Removes Edge, Store, File Explorer and any other pinned app from the taskbar.",
                new ActionStep("Taskbar  unpin every pinned app", SystemActions.UnpinTaskbar, null, false));
            unpinBar.RestartExplorer = true;
            list.Add(unpinBar);

            var left = T("tb.left", CatTaskbar, "Align the taskbar to the left",
                "Classic left-aligned Start button and icons.", CU(Adv, "TaskbarAl", 0));
            list.Add(left);

            list.Add(T("tb.search", CatTaskbar, "Hide Search",
                "Removes the search box/icon from the taskbar. Press Start and type to search.",
                CU(@"Software\Microsoft\Windows\CurrentVersion\Search", "SearchboxTaskbarMode", 0)));

            list.Add(T("tb.taskview", CatTaskbar, "Hide Task View",
                "Removes the Task View button. Win + Tab still works.",
                CU(Adv, "ShowTaskViewButton", 0)));

            list.Add(T("tb.resume", CatTaskbar, "Hide Resume",
                "Removes the \"Resume\" button that offers to continue apps from your phone.",
                CU(Adv, "IsEnabled", 0)));

            var widgets = T("tb.widgets", CatTaskbar, "Remove Widgets",
                "Turns off the Widgets board, its taskbar button and widgets on the lock screen.",
                CU(Adv, "TaskbarDa", 0),
                LM(@"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0),
                LM(@"SOFTWARE\Policies\Microsoft\Dsh", "DisableWidgetsBoard", 1),
                LM(@"SOFTWARE\Policies\Microsoft\Dsh", "DisableWidgetsOnLockScreen", 1));
            widgets.RestartExplorer = true;
            list.Add(widgets);

            list.Add(T("tb.endtask", CatTaskbar, "\"End task\" on right-click",
                "Adds End task to the right-click menu of taskbar apps.",
                CU(Adv + @"\TaskbarDeveloperSettings", "TaskbarEndTask", 1)));

            list.Add(T("tb.bell", CatTaskbar, "Always show the notification bell",
                "Keeps the bell icon next to the clock, even with no notifications.",
                CU(Adv, "ShowNotificationIcon", 1)));

            var battery = T("tb.battery", CatTaskbar, "Show battery percentage",
                "Shows the remaining battery percentage next to the battery icon.",
                CU(Adv, "IsBatteryPercentageEnabled", 1));
            battery.LaptopOnly = true;
            list.Add(battery);

            // ---------------------------------------------------------------- Look & feel
            var dark = T("look.dark", CatLook, "Dark mode",
                "Dark theme for Windows and for apps.",
                CU(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0),
                CU(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0));
            list.Add(dark);

            Tweak desktopWp = null;
            desktopWp = T("look.wallpaper", CatLook, "Desktop wallpaper",
                "Sets your own image as the desktop background (Fill). A copy is kept in Pictures\\Wallpapers.",
                new ActionStep("Desktop  set wallpaper image", c => SystemActions.SetDesktopWallpaper(c, desktopWp.ImagePath), null, false));
            desktopWp.NeedsImage = true;
            list.Add(desktopWp);

            Tweak lockWp = null;
            lockWp = T("look.lockscreen", CatLook, "Lock screen picture",
                "Sets your own image on the lock screen (instead of Spotlight). A copy is kept in Pictures\\Wallpapers.",
                CU(Cdm, "RotatingLockScreenEnabled", 0),
                new ActionStep("Lock screen  set picture", c => SystemActions.SetLockScreen(c, lockWp.ImagePath), null, false));
            lockWp.NeedsImage = true;
            list.Add(lockWp);

            list.Add(T("look.funfacts", CatLook, "No fun facts or tips on the lock screen",
                "Removes the \"fun facts, tips, tricks and more\" overlay from the lock screen.",
                CU(Cdm, "RotatingLockScreenOverlayEnabled", 0),
                CU(Cdm, "SubscribedContent-338387Enabled", 0)));

            list.Add(T("look.alttab", CatLook, "Alt + Tab shows windows only",
                "Alt + Tab no longer lists browser tabs as separate items.",
                CU(Adv, "MultiTaskingAltTabFilter", 3)));

            // ---------------------------------------------------------------- Notifications
            var dnd = T("notify.dnd", CatNotify, "Do Not Disturb off",
                "Turns Do Not Disturb off and keeps notifications on.",
                CU(@"Software\Microsoft\Windows\CurrentVersion\PushNotifications", "ToastEnabled", 1),
                CU(@"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings", "NOC_GLOBAL_SETTING_TOASTS_ENABLED", 1));
            ((RegStep)dnd.Steps[0]).MissingMeans = 1;
            ((RegStep)dnd.Steps[1]).MissingMeans = 1;
            dnd.Note = "The automatic rules (games, full screen, schedule) are stored privately by Windows: Fresco opens the page so you can untick them.";
            dnd.FollowUp = new FollowUp("Notifications: expand \"Turn on do not disturb automatically\" and untick every rule.", "ms-settings:notifications");
            list.Add(dnd);

            var prompts = T("notify.gamebar", CatNotify, "Silence missing Xbox Game Bar prompts",
                "After removing Game Bar, disable captures and ignore ms-gamebar and ms-gamingoverlay links for this user, including Xbox controller requests.",
                new ActionStep("Disable Game DVR and ignore both Game Bar protocols if Game Bar is absent",
                    SystemActions.SilenceGameBar, SystemActions.GameBarSilenced, false));
            prompts.Recommended = false;
            list.Add(prompts);

            // ---------------------------------------------------------------- Power
            var desktop = T("power.desktop", CatPower, "Desktop: Ultimate Performance",
                "On AC power, turn off the display after 3 hours, never sleep and ignore the power button. Uses more energy.",
                new ActionStep("Activate Fresco Desktop (Ultimate Performance), display 10800 s, sleep never, power button do nothing",
                    SystemActions.SetDesktop, SystemActions.IsDesktop, true));
            list.Add(desktop);
            int laptopStart = list.Count;
            list.Add(T("power.balanced", CatPower, "Balanced power plan and power mode",
                "Balanced plan, and Balanced power mode both plugged in and on battery.",
                new ActionStep("Power  activate the Balanced plan and power mode", SystemActions.SetBalanced, SystemActions.IsBalanced, true)));

            list.Add(T("power.screen", CatPower, "Turn off the screen after 1 h / 30 min",
                "Screen turns off after 1 hour plugged in and 30 minutes on battery.",
                new PowerStep("Turn off display after (seconds)", SubVideo, VideoIdle, 3600, 1800)));

            list.Add(T("power.sleep", CatPower, "Sleep: never / after 2 h",
                "Never sleeps when plugged in, sleeps after 2 hours on battery.",
                new PowerStep("Sleep after (seconds)", SubSleep, StandbyIdle, 0, 7200)));

            list.Add(T("power.buttons", CatPower, "Power button, sleep button and lid = sleep",
                "Pressing power or sleep, or closing the lid, puts the PC to sleep (plugged in and on battery).",
                new PowerStep("Power button action (1 = sleep)", SubButtons, PowerButton, 1, 1),
                new PowerStep("Sleep button action (1 = sleep)", SubButtons, SleepButton, 1, 1),
                new PowerStep("Lid close action (1 = sleep)", SubButtons, LidAction, 1, 1)));

            for (int i = laptopStart; i < list.Count; i++) list[i].LaptopOnly = true;

            var saver = T("power.saver", CatPower, "Energy saver at 30 %",
                "Energy saver turns on automatically when the battery drops to 30 %.",
                new PowerStep("Energy saver threshold (%)", SubSaver, SaverThreshold, null, 30));
            saver.LaptopOnly = true;
            list.Add(saver);

            var dim = T("power.saverdim", CatPower, "Lower brightness with energy saver",
                "Dims the screen while energy saver is on.",
                new PowerStep("Energy saver brightness (%)", SubSaver, SaverBrightness, null, 70));
            dim.LaptopOnly = true;
            list.Add(dim);

            var cabc = T("power.cabc", CatPower, "Never change brightness based on content",
                "Turns off content adaptive brightness (CABC), so the screen doesn't dim on dark content.",
                LM(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "CABCOption", 0));
            cabc.NeedsReboot = true;
            cabc.LaptopOnly = true;
            list.Add(cabc);

            // ---------------------------------------------------------------- System
            var uac = T("sys.uac", CatSystem, "No \"Run as administrator\" prompt",
                "Administrators are no longer asked to confirm elevation (UAC stays on, it just doesn't prompt).",
                LM(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "ConsentPromptBehaviorAdmin", 0),
                LM(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "PromptOnSecureDesktop", 0));
            uac.Note = "Less secure: any program you start can get admin rights without asking.";
            list.Add(uac);

            list.Add(T("sys.clipboard", CatSystem, "Clipboard history",
                "Win + V shows everything you copied recently.",
                CU(@"Software\Microsoft\Clipboard", "EnableClipboardHistory", 1)));

            var touch = T("sys.touchpad", CatSystem, "No touchpad scroll acceleration",
                "Two-finger scrolling moves at a constant speed instead of accelerating.",
                CU(@"Software\Microsoft\Windows\CurrentVersion\PrecisionTouchPad", "BoostedPanningEnabled", 0));
            touch.LaptopOnly = true;
            list.Add(touch);

            list.Add(T("sys.settingshome", CatSystem, "Hide \"Home\" in Settings",
                "Settings opens directly on System instead of the Home page.",
                new ActionStep("Settings  hide page \"home\"", c => SystemActions.HideSettingsPage(c, "home"),
                    () => SystemActions.SettingsPageHidden("home"), true)));

            // Explorer-related tweaks take effect after restarting Explorer.
            foreach (var t in list)
                if (t.Category == CatExplorer || t.Category == CatTaskbar || t.Category == CatStart || t.Id == "look.dark" || t.Id == "ai.copilot")
                    t.RestartExplorer = true;

            return list;
        }
    }
}
