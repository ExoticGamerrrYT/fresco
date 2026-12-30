using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;

[assembly: System.Reflection.AssemblyTitle("Fresco")]
[assembly: System.Reflection.AssemblyProduct("Fresco")]
[assembly: System.Reflection.AssemblyDescription("Debloat and configure a fresh Windows install")]
[assembly: System.Reflection.AssemblyVersion("1.2.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.2.0.0")]

namespace Fresco
{
    internal sealed class Options
    {
        public bool DryRun;
        public string ProfilePath;
        public string SelfTestReport;
        public string RenderFile;
        public string RenderPage = "apps";
        public int Width, Height;

        public static Options Parse(string[] args)
        {
            var o = new Options();
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i].ToLowerInvariant();
                string next = i + 1 < args.Length ? args[i + 1] : null;
                switch (a)
                {
                    case "--dry-run": case "--simulate": o.DryRun = true; break;
                    case "--profile": o.ProfilePath = next; i++; break;
                    case "--selftest": o.SelfTestReport = next; i++; break;
                    case "--render": o.RenderFile = next; i++; break;
                    case "--page": o.RenderPage = (next ?? "apps").ToLowerInvariant(); i++; break;
                    case "--size":
                        var parts = (next ?? "").Split('x');
                        if (parts.Length == 2) { int.TryParse(parts[0], out o.Width); int.TryParse(parts[1], out o.Height); }
                        i++;
                        break;
                }
            }
            // Developer modes never change the system.
            if (o.SelfTestReport != null || o.RenderFile != null) o.DryRun = true;
            return o;
        }
    }

    internal static class Program
    {
        public const string Version = "1.2.0";

        [STAThread]
        public static int Main(string[] args)
        {
            var options = Options.Parse(args);
            if (options.SelfTestReport != null) return SelfTest.Run(options.SelfTestReport);

            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            app.DispatcherUnhandledException += (s, e) =>
            {
                MessageBox.Show("Something went wrong:\n\n" + e.Exception.Message, "Fresco", MessageBoxButton.OK, MessageBoxImage.Error);
                e.Handled = true;
            };

            var main = new MainWindow(options);
            var window = main.Create();
            if (options.Width > 0 && options.Height > 0) { window.Width = options.Width; window.Height = options.Height; }
            if (options.RenderFile != null)
            {
                window.ShowActivated = false;
                window.WindowStartupLocation = WindowStartupLocation.Manual;
                window.Left = -10000; // off-screen while rendering
                window.Top = 0;
                main.RenderTo(Path.GetFullPath(options.RenderFile), options.RenderPage);
            }
            return app.Run(window);
        }
    }

    /// <summary>
    /// `Fresco.exe --selftest report.txt`: validates the catalog and reads (never writes) the current
    /// state of every tweak, then runs the whole engine in simulation mode. Used by the build check.
    /// </summary>
    internal static class SelfTest
    {
        public static int Run(string reportPath)
        {
            var sb = new StringBuilder();
            int problems = 0;
            sb.AppendLine("Fresco " + Program.Version + " self-test  " + DateTime.Now.ToString("s"));
            sb.AppendLine(SystemInfo.WindowsVersion() + "  admin=" + SystemInfo.IsAdmin() + "  battery=" + SystemInfo.HasBattery());
            sb.AppendLine();

            var tweaks = TweakCatalog.Build();
            var apps = AppCatalog.Build();

            foreach (var dup in tweaks.GroupBy(t => t.Id).Where(g => g.Count() > 1)) { problems++; sb.AppendLine("DUPLICATE tweak id " + dup.Key); }
            foreach (var dup in apps.GroupBy(a => a.Id).Where(g => g.Count() > 1)) { problems++; sb.AppendLine("DUPLICATE app id " + dup.Key); }
            foreach (var dup in apps.SelectMany(a => a.Packages).GroupBy(p => p.ToLowerInvariant()).Where(g => g.Count() > 1)) { problems++; sb.AppendLine("DUPLICATE package " + dup.Key); }
            foreach (var t in tweaks.Where(t => !TweakCatalog.Categories.Any(c => c[0] == t.Category))) { problems++; sb.AppendLine("UNKNOWN category for " + t.Id); }
            foreach (var a in apps.Where(a => !AppCatalog.Groups.Any(g => g[0] == a.Tag))) { problems++; sb.AppendLine("UNKNOWN group for " + a.Id); }

            var presets = Profiles.Presets(apps, tweaks);
            var desktop = presets.Single(p => p.Name == "Desktop").Tweaks;
            var laptop = presets.Single(p => p.Name == "Laptop").Tweaks;
            if (!desktop.Contains("power.desktop") || desktop.Any(id => id.StartsWith("power.") && id != "power.desktop") ||
                laptop.Contains("power.desktop") || !laptop.Contains("power.balanced") ||
                presets.Any(p => p.Tweaks.Contains("notify.gamebar")))
            {
                problems++;
                sb.AppendLine("Unexpected power or Game Bar preset selection.");
            }
            var vm = new MainViewModel();
            vm.Tweaks.AddRange(tweaks);
            var bar = apps.Single(a => a.Id == "Microsoft.XboxGamingOverlay");
            vm.Apps.Add(bar);
            bar.Installed = bar.IsSelected = true;
            if (vm.EffectiveTweaks.Count != 1 || vm.EffectiveTweaks[0].Id != "notify.gamebar") { problems++; sb.AppendLine("Missing Game Bar fix."); }
            bar.IsSelected = bar.Installed = false;
            if (vm.EffectiveTweaks.Any()) { problems++; sb.AppendLine("Unexpected automatic tweak."); }

            sb.AppendLine("== Tweaks: current state on this PC (read-only) ==");
            foreach (var t in tweaks)
            {
                var state = t.Detect();
                sb.AppendLine(string.Format("{0,-12} {1,-18} {2}", state, t.Id, t.Title));
                foreach (var s in t.Steps)
                {
                    bool? r;
                    try { r = s.Check(); }
                    catch (Exception ex) { r = null; sb.AppendLine("      check error: " + ex.Message); }
                    sb.AppendLine("      " + (r == true ? "[x]" : r == false ? "[ ]" : "[?]") + " " + s.Describe());
                }
            }

            sb.AppendLine();
            sb.AppendLine("== Apps found on this PC ==");
            var installed = SystemInfo.InstalledPackageNames();
            foreach (var a in apps.Where(a => SystemInfo.IsInstalled(a, installed)))
                sb.AppendLine("  " + a.Title + "  (" + string.Join(", ", a.Packages.Where(installed.Contains)) + ")");

            sb.AppendLine();
            sb.AppendLine("== Simulated run of everything ==");
            var ctx = new RunContext(true, (k, s) => sb.AppendLine("  " + k + "  " + s));
            foreach (var t in tweaks.Where(t => t.NeedsImage)) t.ImagePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"Web\Wallpaper\Windows\img0.jpg");
            new Engine(ctx, p => { }).Run(apps, tweaks, true);

            sb.AppendLine();
            sb.AppendLine(problems == 0 ? "RESULT: OK" : "RESULT: " + problems + " problem(s)");
            File.WriteAllText(reportPath, sb.ToString(), Encoding.UTF8);
            return problems == 0 ? 0 : 1;
        }
    }
}
