using System.Collections.Generic;
using System.Linq;

namespace Fresco
{
    /// <summary>
    /// Removable apps. The package list and the "recommended" defaults follow Win11Debloat's
    /// Config/Apps.json; Copilot/AI package names come from Winhance's catalog.
    /// </summary>
    internal static class AppCatalog
    {
        public const string GMicrosoft = "Microsoft extras";
        public const string GAI = "AI & Copilot";
        public const string GComms = "Communication & Office";
        public const string GGaming = "Gaming & media";
        public const string GTools = "Built-in tools";
        public const string GPromo = "Preinstalled third-party apps";
        public const string GOem = "Manufacturer software";

        public static readonly string[][] Groups =
        {
            new[] { GMicrosoft, "\uE71D", "Bing apps, tips, demos and other things most people never open." },
            new[] { GAI, "\uE945", "Copilot apps and AI hubs." },
            new[] { GComms, "\uE8BD", "Teams, Outlook, OneNote, Phone Link and OneDrive." },
            new[] { GGaming, "\uE7FC", "Xbox apps, Game Bar and media players." },
            new[] { GTools, "\uE90F", "Useful inbox apps. Only remove them if you have a replacement." },
            new[] { GPromo, "\uE719", "Games and apps Windows installs as promotions." },
            new[] { GOem, "\uE7F8", "Utilities from your PC's manufacturer." },
        };

        private static AppEntry A(string group, string name, string description, bool recommended, params string[] packages)
        {
            return new AppEntry
            {
                Id = packages[0],
                Title = name,
                Description = description,
                Recommended = recommended,
                Packages = packages,
                Kind = RemovalKind.Appx,
                Tag = group
            };
        }

        public static List<AppEntry> Build()
        {
            var l = new List<AppEntry>();

            // Microsoft extras (recommended)
            l.Add(A(GMicrosoft, "Microsoft News", "Bing news feed.", true, "Microsoft.BingNews"));
            l.Add(A(GMicrosoft, "MSN Weather", "Bing weather app.", true, "Microsoft.BingWeather"));
            l.Add(A(GMicrosoft, "MSN Money", "Bing finance app.", true, "Microsoft.BingFinance"));
            l.Add(A(GMicrosoft, "MSN Sports", "Bing sports app.", true, "Microsoft.BingSports"));
            l.Add(A(GMicrosoft, "MSN Travel, Food, Health", "Old Bing lifestyle apps.", true, "Microsoft.BingTravel", "Microsoft.BingFoodAndDrink", "Microsoft.BingHealthAndFitness"));
            l.Add(A(GMicrosoft, "Translator", "Bing Translator.", true, "Microsoft.BingTranslator"));
            l.Add(A(GMicrosoft, "Tips", "Windows tips and getting started.", true, "Microsoft.Getstarted"));
            l.Add(A(GMicrosoft, "Feedback Hub", "Send feedback to Microsoft.", true, "Microsoft.WindowsFeedbackHub"));
            l.Add(A(GMicrosoft, "Maps", "Windows Maps.", true, "Microsoft.WindowsMaps"));
            l.Add(A(GMicrosoft, "Clipchamp", "Video editor.", true, "Clipchamp.Clipchamp"));
            l.Add(A(GMicrosoft, "Solitaire Collection", "Card games with ads.", true, "Microsoft.MicrosoftSolitaireCollection"));
            l.Add(A(GMicrosoft, "Microsoft To Do", "Task lists.", true, "Microsoft.Todos"));
            l.Add(A(GMicrosoft, "Sticky Notes", "Desktop notes.", true, "Microsoft.MicrosoftStickyNotes"));
            l.Add(A(GMicrosoft, "Sound Recorder", "Simple audio recorder.", true, "Microsoft.WindowsSoundRecorder"));
            l.Add(A(GMicrosoft, "Clock", "Alarms, timers and focus sessions.", true, "Microsoft.WindowsAlarms"));
            l.Add(A(GMicrosoft, "Power Automate", "Desktop automation.", true, "Microsoft.PowerAutomateDesktop"));
            l.Add(A(GMicrosoft, "Family Safety", "Parental controls.", true, "MicrosoftCorporationII.MicrosoftFamily"));
            l.Add(A(GMicrosoft, "Quick Assist", "Remote help tool.", true, "MicrosoftCorporationII.QuickAssist"));
            l.Add(A(GMicrosoft, "Dev Home", "Developer dashboard (retired).", true, "Microsoft.Windows.DevHome"));
            l.Add(A(GMicrosoft, "PC Manager", "Microsoft PC Manager.", true, "Microsoft.PCManager", "Microsoft.MicrosoftPCManager"));
            l.Add(A(GMicrosoft, "Microsoft Journal", "Ink notebook.", true, "Microsoft.MicrosoftJournal"));
            l.Add(A(GMicrosoft, "Power BI", "Business dashboards.", true, "Microsoft.MicrosoftPowerBIForWindows"));
            l.Add(A(GMicrosoft, "3D apps", "3D Builder, 3D Viewer, Print 3D, Mixed Reality Portal.", true,
                "Microsoft.3DBuilder", "Microsoft.Microsoft3DViewer", "Microsoft.Print3D", "Microsoft.MixedReality.Portal"));
            l.Add(A(GMicrosoft, "Legacy apps", "Cortana, Messaging, Mobile Plans, Network Speed Test, Sway.", true,
                "Microsoft.549981C3F5F10", "Microsoft.Messaging", "Microsoft.OneConnect", "Microsoft.NetworkSpeedTest", "Microsoft.Office.Sway"));
            l.Add(A(GMicrosoft, "Mail, Calendar and People", "The old Mail and Calendar apps.", false, "microsoft.windowscommunicationsapps", "Microsoft.People"));
            l.Add(A(GMicrosoft, "Movies & TV", "Old video player.", true, "Microsoft.ZuneVideo"));
            l.Add(A(GMicrosoft, "Get Help", "Microsoft support app.", false, "Microsoft.GetHelp"));

            // AI & Copilot
            l.Add(A(GAI, "Copilot", "The Copilot app.", true, "Microsoft.Copilot", "Microsoft.Windows.Ai.Copilot.Provider"));
            l.Add(A(GAI, "Microsoft 365 Copilot", "The Office hub, rebranded as Microsoft 365 Copilot.", true, "Microsoft.MicrosoftOfficeHub"));
            l.Add(A(GAI, "AI Hub", "Showcase of AI apps from the Store.", true, "Microsoft.Windows.AIHub"));
            l.Add(A(GAI, "Bing Search", "Bing search integration app.", false, "Microsoft.BingSearch"));

            // Communication & Office
            l.Add(A(GComms, "Microsoft Teams", "Teams (personal and work).", true, "MSTeams", "MicrosoftTeams"));
            l.Add(A(GComms, "Outlook (new)", "The new Outlook for Windows.", false, "Microsoft.OutlookForWindows"));
            l.Add(A(GComms, "OneNote", "OneNote for Windows 10.", true, "Microsoft.Office.OneNote"));
            l.Add(A(GComms, "Skype", "Skype (discontinued).", true, "Microsoft.SkypeApp"));
            l.Add(A(GComms, "Phone Link", "Connect your Android phone or iPhone.", false, "Microsoft.YourPhone"));
            l.Add(A(GComms, "Cross Device Experience", "Phone integration behind Start and Resume.", false, "MicrosoftWindows.CrossDevice"));
            l.Add(A(GComms, "Windows App / Remote Desktop", "Windows 365 and Remote Desktop clients.", false, "MicrosoftCorporationII.Windows365", "Microsoft.RemoteDesktop"));
            l.Add(A(GComms, "Microsoft 365 Companions", "People, Files and Calendar companions.", false, "Microsoft.M365Companions"));
            var oneDrive = A(GComms, "OneDrive", "Cloud sync client. Uses its own uninstaller.", false, "Microsoft.OneDrive");
            oneDrive.Kind = RemovalKind.OneDrive;
            l.Add(oneDrive);

            // Gaming & media
            l.Add(A(GGaming, "Xbox app", "Xbox app and console companion.", false, "Microsoft.GamingApp", "Microsoft.XboxApp"));
            l.Add(A(GGaming, "Game Bar", "Win + G overlay, captures and performance widgets. Removal also silences missing Game Bar prompts for this user.", false, "Microsoft.XboxGamingOverlay", "Microsoft.XboxGameOverlay"));
            var xboxCore = A(GGaming, "Xbox services", "Sign-in, speech and in-game services some games need.", false,
                "Microsoft.XboxIdentityProvider", "Microsoft.Xbox.TCUI", "Microsoft.XboxSpeechToTextOverlay");
            xboxCore.Risky = true;
            l.Add(xboxCore);
            l.Add(A(GGaming, "Media Player", "The modern Media Player (Groove).", false, "Microsoft.ZuneMusic"));

            // Built-in tools (never selected by default)
            l.Add(A(GTools, "Calculator", "Windows Calculator.", false, "Microsoft.WindowsCalculator"));
            l.Add(A(GTools, "Camera", "Windows Camera.", false, "Microsoft.WindowsCamera"));
            l.Add(A(GTools, "Photos", "Photos app.", false, "Microsoft.Windows.Photos"));
            l.Add(A(GTools, "Snipping Tool", "Screenshots and screen recording.", false, "Microsoft.ScreenSketch"));
            l.Add(A(GTools, "Paint", "Paint.", false, "Microsoft.Paint", "Microsoft.MSPaint"));
            l.Add(A(GTools, "Notepad", "Notepad (the new Store version).", false, "Microsoft.WindowsNotepad"));
            l.Add(A(GTools, "Whiteboard", "Microsoft Whiteboard.", false, "Microsoft.Whiteboard"));
            l.Add(A(GTools, "Widgets", "The Widgets board (also see the Widgets tweak).", false, "MicrosoftWindows.Client.WebExperience", "Microsoft.WidgetsPlatformRuntime"));
            l.Add(A(GTools, "Start Experiences", "Phone Link panel in Start.", false, "Microsoft.StartExperiencesApp"));
            var store = A(GTools, "Microsoft Store", "Hard to get back. Many apps update through it.", false, "Microsoft.WindowsStore");
            store.Risky = true;
            l.Add(store);
            var terminal = A(GTools, "Windows Terminal", "The default console host on Windows 11.", false, "Microsoft.WindowsTerminal");
            terminal.Risky = true;
            l.Add(terminal);

            // Third-party promos (recommended)
            var promos = new[]
            {
                new[] { "Spotify", "SpotifyAB.SpotifyMusic" }, new[] { "Netflix", "4DF9E0F8.Netflix" },
                new[] { "Disney+", "Disney.37853FC22B2CE" }, new[] { "Prime Video", "AmazonVideo.PrimeVideo" },
                new[] { "Amazon", "Amazon.com.Amazon" }, new[] { "TikTok", "BytedancePte.Ltd.TikTok" },
                new[] { "Instagram", "Facebook.Instagram" }, new[] { "Facebook", "FACEBOOK.FACEBOOK" },
                new[] { "LinkedIn", "LinkedInforWindows" }, new[] { "Hulu", "HULULLC.HULUPLUS" },
                new[] { "Candy Crush games", "king.com.CandyCrushSaga", "king.com.CandyCrushSodaSaga", "king.com.BubbleWitch3Saga" },
                new[] { "Other promo games", "Asphalt8Airborne", "CaesarsSlotsFreeCasino", "COOKINGFEVER", "DisneyMagicKingdoms", "FarmVille2CountryEscape", "HiddenCity", "MarchofEmpires", "flaregamesGmbH.RoyalRevolt" },
                new[] { "Other promo apps", "ACGMediaPlayer", "ActiproSoftwareLLC", "AdobeSystemsIncorporated.AdobePhotoshopExpress", "AutodeskSketchBook", "CyberLinkMediaSuiteEssentials", "DrawboardPDF", "Duolingo-LearnLanguagesforFree", "Flipboard", "iHeartRadio", "NYTCrossword", "OneCalendar", "PandoraMediaInc", "PhototasticCollage", "PicsArt-PhotoStudio", "PolarrPhotoEditorAcademicEdition", "Sidia.LiveWallpaper", "SlingTV", "TuneInRadio", "WinZipUniversal" },
            };
            foreach (var p in promos)
                l.Add(A(GPromo, p[0], p.Length > 2 ? string.Join(", ", p.Skip(1).Select(Friendly)) : "Promotional app.", true, p.Skip(1).ToArray()));

            // OEM (never selected by default)
            l.Add(A(GOem, "HP apps", "myHP, HP Support Assistant, HP AI Companion and other HP utilities.", false,
                "AD2F1837.myHP", "AD2F1837.HPSupportAssistant", "AD2F1837.HPAIExperienceCenter", "AD2F1837.HPJumpStarts", "AD2F1837.HPPCHardwareDiagnosticsWindows",
                "AD2F1837.HPPowerManager", "AD2F1837.HPPrivacySettings", "AD2F1837.HPQuickDrop", "AD2F1837.HPSystemInformation", "AD2F1837.HPWelcome",
                "AD2F1837.HPEasyClean", "AD2F1837.HPQuickTouch", "AD2F1837.HPRegistration", "AD2F1837.HPWorkWell", "AD2F1837.HPDesktopSupportUtilities",
                "AD2F1837.HPPrinterControl", "AD2F1837.HPSureShieldAI", "AD2F1837.HPFileViewer", "AD2F1837.HPConnectedMusic", "AD2F1837.HPConnectedPhotopoweredbySnapfish"));
            l.Add(A(GOem, "OMEN Gaming Hub", "HP OMEN control center.", false, "AD2F1837.OMENCommandCenter"));
            l.Add(A(GOem, "Lenovo apps", "Lenovo Vantage and companion.", false, "E046963F.LenovoCompanion", "LenovoCompanyLimited.LenovoVantageService"));
            l.Add(A(GOem, "Dell apps", "SupportAssist, Digital Delivery, Mobile Connect.", false, "DellInc.DellSupportAssistforPCs", "DellInc.DellDigitalDelivery", "DellInc.DellMobileConnect"));
            l.Add(A(GOem, "ASUS apps", "MyASUS, GlideX, ScreenPad.", false, "B9ECED6F.ASUSPCAssistant", "B9ECED6F.Glidex", "B9ECED6F.ScreenPadMaster"));
            l.Add(A(GOem, "Acer apps", "Care Center and registration.", false, "AcerIncorporated.AcerCareCenterS", "AcerIncorporated.AcerRegistration"));
            l.Add(A(GOem, "MSI apps", "MSI Center.", false, "9426MICRO-STARINTERNATION.MSICenter", "9426MICRO-STARINTERNATION.BusinessCenter"));
            l.Add(A(GOem, "Samsung apps", "Samsung Notes, Quick Share, Gallery and others.", false,
                "SAMSUNGELECTRONICSCoLtd.SamsungQuickShare", "SAMSUNGELECTRONICSCO.LTD.PCGallery", "SAMSUNGELECTRONICSCoLtd.SamsungFlux", "SAMSUNGELECTRONICSCoLtd.SamsungNotes",
                "SAMSUNGELECTRONICSCO.LTD.SamsungStudio", "SAMSUNGELECTRONICSCO.LTD.SamsungScreenRecording", "SAMSUNGELECTRONICSCO.LTD.Bixby", "SAMSUNGELECTRONICSCO.LTD.SamsungWelcome",
                "SAMSUNGELECTRONICSCO.LTD.SmartThingsWindows", "SAMSUNGELECTRONICSCoLtd.MultiControl", "SAMSUNGELECTRONICSCoLtd.SecondScreen", "SAMSUNGELECTRONICSCO.LTD.PENUP"));
            l.Add(A(GOem, "LG Monitor app", "LG monitor control.", false, "LGElectronics.LGMonitorApp"));

            return l;
        }

        private static string Friendly(string package)
        {
            int dot = package.LastIndexOf('.');
            return dot >= 0 ? package.Substring(dot + 1) : package;
        }
    }
}
