using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace Fresco
{
    /// <summary>Implementations of the steps that are more than a registry value.</summary>
    internal static class SystemActions
    {
        // ------------------------------------------------------------ processes

        public static int Run(string file, string args, Action<string> onLine, int timeoutMs)
        {
            var psi = new ProcessStartInfo(file, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            using (var p = new Process { StartInfo = psi })
            {
                DataReceivedEventHandler h = (s, e) => { if (e.Data != null && onLine != null && e.Data.Trim().Length > 0) onLine(e.Data); };
                p.OutputDataReceived += h;
                p.ErrorDataReceived += h;
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                if (!p.WaitForExit(timeoutMs))
                {
                    try { p.Kill(); } catch { }
                    throw new TimeoutException(Path.GetFileName(file) + " did not finish in time.");
                }
                p.WaitForExit();
                return p.ExitCode;
            }
        }

        /// <summary>Runs a script in the Windows PowerShell 5.1 that ships with Windows.</summary>
        public static int PowerShell(string script, Action<string> onLine, int timeoutMs)
        {
            string full = "$ProgressPreference='SilentlyContinue'; [Console]::OutputEncoding=[Text.Encoding]::UTF8\n" + script;
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(full));
            string exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\powershell.exe");
            return Run(exe, "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + encoded, onLine, timeoutMs);
        }

        public static string PsQuote(string s) { return "'" + s.Replace("'", "''") + "'"; }

        // ------------------------------------------------------------ explorer

        public static void RestartExplorer(RunContext ctx)
        {
            int session = Process.GetCurrentProcess().SessionId;
            foreach (var p in Process.GetProcessesByName("explorer").Where(p => p.SessionId == session))
            {
                try { p.Kill(); p.WaitForExit(5000); } catch { }
            }
            // Windows restarts the shell on its own (as the normal user). Only start it if it did not.
            for (int i = 0; i < 20; i++)
            {
                Thread.Sleep(250);
                if (Process.GetProcessesByName("explorer").Any(p => p.SessionId == session)) return;
            }
            Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"));
        }

        // ------------------------------------------------------------ pins

        private static string Clean(string verb) { return verb == null ? null : verb.Replace("&", "").Trim(); }

        /// <summary>Unpins every app using the shell's own "Unpin from ..." verb, in any language.</summary>
        public static void UnpinAll(RunContext ctx, uint verbId, string[] fallbacks, string where)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string localized = Clean(Native.ShellString(verbId));
            if (!string.IsNullOrEmpty(localized)) names.Add(localized);
            foreach (var f in fallbacks) names.Add(f);

            int count = 0;
            Exception failure = null;
            var t = new Thread(() =>
            {
                try
                {
                    Type shellType = Type.GetTypeFromProgID("Shell.Application");
                    dynamic shell = Activator.CreateInstance(shellType);
                    dynamic folder = shell.NameSpace("shell:::{4234d49b-0245-4df3-b780-3893943456e1}"); // Applications
                    foreach (dynamic item in folder.Items())
                    {
                        foreach (dynamic verb in item.Verbs())
                        {
                            string n = Clean((string)verb.Name);
                            if (n != null && names.Contains(n))
                            {
                                try { verb.DoIt(); count++; ctx.Log(LogKind.Info, "  unpinned " + (string)item.Name); }
                                catch { }
                                break;
                            }
                        }
                    }
                }
                catch (Exception ex) { failure = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join(TimeSpan.FromMinutes(2));
            if (failure != null) throw failure;
            ctx.Log(LogKind.Info, "  " + count + " item(s) unpinned from " + where + ".");
        }

        public static void UnpinStart(RunContext ctx)
        {
            UnpinAll(ctx, 51394, new[] { "Unpin from Start", "Desanclar de Inicio" }, "Start");
        }

        public static void UnpinTaskbar(RunContext ctx)
        {
            UnpinAll(ctx, 5387, new[] { "Unpin from taskbar", "Desanclar de la barra de tareas" }, "the taskbar");
            // Leftover pinned shortcuts and the cached pin list.
            string pinned = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
            if (Directory.Exists(pinned))
                foreach (var f in Directory.GetFiles(pinned, "*.lnk")) { try { File.Delete(f); } catch { } }
            const string band = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband";
            Reg.DeleteValue(RegistryHive.CurrentUser, band, "Favorites");
            Reg.DeleteValue(RegistryHive.CurrentUser, band, "FavoritesResolve");
            ctx.RestartExplorer = true;
        }

        // ------------------------------------------------------------ list-style values

        private static readonly Guid SettingsPlace = new Guid("52730886-51AA-4243-9F7B-2776584659D4");
        private const string StartKey = @"Software\Microsoft\Windows\CurrentVersion\Start";

        private static List<Guid> ReadPlaces()
        {
            var list = new List<Guid>();
            var raw = Reg.Read(RegistryHive.CurrentUser, StartKey, "VisiblePlaces") as byte[];
            if (raw != null)
                for (int i = 0; i + 16 <= raw.Length; i += 16)
                {
                    var b = new byte[16];
                    Array.Copy(raw, i, b, 0, 16);
                    list.Add(new Guid(b));
                }
            return list;
        }

        public static bool? HasSettingsNextToPower() { return ReadPlaces().Contains(SettingsPlace); }

        /// <summary>Adds Settings to the folders next to the power button, keeping any others.</summary>
        public static void AddSettingsNextToPower(RunContext ctx)
        {
            var places = ReadPlaces();
            if (places.Contains(SettingsPlace)) return;
            places.Add(SettingsPlace);
            Reg.Write(RegistryHive.CurrentUser, StartKey, "VisiblePlaces", places.SelectMany(g => g.ToByteArray()).ToArray(), RegistryValueKind.Binary);
        }

        private const string ExplorerPolicy = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer";

        public static bool? SettingsPageHidden(string page)
        {
            var cur = Reg.Read(RegistryHive.LocalMachine, ExplorerPolicy, "SettingsPageVisibility") as string;
            if (string.IsNullOrEmpty(cur) || !cur.StartsWith("hide:", StringComparison.OrdinalIgnoreCase)) return false;
            return cur.Substring(5).Split(';').Any(p => p.Trim().Equals(page, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Adds a page to "hide:a;b" in SettingsPageVisibility without dropping existing ones.</summary>
        public static void HideSettingsPage(RunContext ctx, string page)
        {
            var cur = Reg.Read(RegistryHive.LocalMachine, ExplorerPolicy, "SettingsPageVisibility") as string;
            var pages = new List<string>();
            if (!string.IsNullOrEmpty(cur))
            {
                if (!cur.StartsWith("hide:", StringComparison.OrdinalIgnoreCase))
                {
                    ctx.Log(LogKind.Warn, "  SettingsPageVisibility uses '" + cur + "'; left untouched.");
                    return;
                }
                pages.AddRange(cur.Substring(5).Split(';').Select(p => p.Trim()).Where(p => p.Length > 0));
            }
            if (pages.Any(p => p.Equals(page, StringComparison.OrdinalIgnoreCase))) return;
            pages.Add(page);
            Reg.Write(RegistryHive.LocalMachine, ExplorerPolicy, "SettingsPageVisibility", "hide:" + string.Join(";", pages), RegistryValueKind.String);
        }

        // ------------------------------------------------------------ power

        public static readonly Guid BalancedPlan = new Guid("381b4222-f694-41f0-9685-ff5bb260df2e");
        private const string SchemesKey = @"SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes";
        private const string BalancedOverlay = "00000000-0000-0000-0000-000000000000";

        public static bool? IsBalanced()
        {
            if (Native.GetActivePowerScheme() != BalancedPlan) return false;
            foreach (var n in new[] { "ActiveOverlayAcPowerScheme", "ActiveOverlayDcPowerScheme" })
            {
                var v = Reg.Read(RegistryHive.LocalMachine, SchemesKey, n) as string;
                if (!string.IsNullOrEmpty(v) && !v.Equals(BalancedOverlay, StringComparison.OrdinalIgnoreCase)) return false;
            }
            return true;
        }

        public static void SetBalanced(RunContext ctx)
        {
            Native.SetActivePowerScheme(BalancedPlan);
            // Windows 11 "Power mode" (plugged in and on battery) = Balanced.
            Reg.Write(RegistryHive.LocalMachine, SchemesKey, "ActiveOverlayAcPowerScheme", BalancedOverlay, RegistryValueKind.String);
            Reg.Write(RegistryHive.LocalMachine, SchemesKey, "ActiveOverlayDcPowerScheme", BalancedOverlay, RegistryValueKind.String);
            Native.TrySetPowerOverlay(Guid.Empty);
        }

        // ------------------------------------------------------------ wallpapers

        /// <summary>Copies the image into Pictures\Wallpapers so it survives if the original is deleted.</summary>
        private static string Keep(string source, string baseName)
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Wallpapers");
            Directory.CreateDirectory(dir);
            string target = Path.Combine(dir, baseName + Path.GetExtension(source).ToLowerInvariant());
            if (!string.Equals(Path.GetFullPath(source), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase))
                File.Copy(source, target, true);
            return target;
        }

        public static void SetDesktopWallpaper(RunContext ctx, string image)
        {
            string path = Keep(image, "fresco-desktop");
            Reg.Write(RegistryHive.CurrentUser, @"Control Panel\Desktop", "WallpaperStyle", "10", RegistryValueKind.String); // Fill
            Reg.Write(RegistryHive.CurrentUser, @"Control Panel\Desktop", "TileWallpaper", "0", RegistryValueKind.String);
            Reg.Write(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Wallpapers", "BackgroundType", 0, RegistryValueKind.DWord);
            if (!Native.SystemParametersInfo(Native.SPI_SETDESKWALLPAPER, 0, path, Native.SPIF_UPDATEINIFILE | Native.SPIF_SENDCHANGE))
                throw new InvalidOperationException("Windows refused the desktop wallpaper.");
            ctx.Log(LogKind.Info, "  desktop wallpaper: " + path);
        }

        public static void SetLockScreen(RunContext ctx, string image)
        {
            string path = Keep(image, "fresco-lockscreen");
            // Preferred: the same API the Settings app uses (keeps the setting editable).
            string script =
                "$ErrorActionPreference='Stop'\n" +
                "Add-Type -AssemblyName System.Runtime.WindowsRuntime\n" +
                "$m=[System.WindowsRuntimeSystemExtensions].GetMethods()|?{$_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1}\n" +
                "$op=($m|?{$_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1'})[0]\n" +
                "$ac=($m|?{$_.GetParameters()[0].ParameterType.Name -eq 'IAsyncAction'})[0]\n" +
                "$null=[Windows.Storage.StorageFile,Windows.Storage,ContentType=WindowsRuntime]\n" +
                "$null=[Windows.System.UserProfile.LockScreen,Windows.System.UserProfile,ContentType=WindowsRuntime]\n" +
                "$t=$op.MakeGenericMethod([Windows.Storage.StorageFile]).Invoke($null,@([Windows.Storage.StorageFile]::GetFileFromPathAsync(" + PsQuote(path) + ")))\n" +
                "$t.Wait(); $f=$t.Result\n" +
                "$t2=$ac.Invoke($null,@([Windows.System.UserProfile.LockScreen]::SetImageFileAsync($f))); $t2.Wait()\n" +
                "'FRESCO_OK'";
            bool ok = false;
            var output = new StringBuilder();
            try
            {
                PowerShell(script, l => { output.AppendLine(l); if (l.Contains("FRESCO_OK")) ok = true; }, 60000);
            }
            catch (Exception ex) { output.AppendLine(ex.Message); }

            if (!ok)
            {
                // Fallback: the PersonalizationCSP policy (works on Home too, but locks the setting).
                ctx.Log(LogKind.Warn, "  lock screen API failed, using the policy fallback. " + output.ToString().Trim());
                const string csp = @"SOFTWARE\Microsoft\Windows\CurrentVersion\PersonalizationCSP";
                Reg.Write(RegistryHive.LocalMachine, csp, "LockScreenImagePath", path, RegistryValueKind.String);
                Reg.Write(RegistryHive.LocalMachine, csp, "LockScreenImageUrl", path, RegistryValueKind.String);
                Reg.Write(RegistryHive.LocalMachine, csp, "LockScreenImageStatus", 1, RegistryValueKind.DWord);
            }
            ctx.Log(LogKind.Info, "  lock screen: " + path);
        }

        // ------------------------------------------------------------ misc

        public static void DisableRecallFeature(RunContext ctx)
        {
            string dism = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "dism.exe");
            int rc = Run(dism, "/Online /Disable-Feature /FeatureName:Recall /NoRestart /Quiet", null, 300000);
            if (rc == 0 || rc == 3010) { ctx.Log(LogKind.Info, "  Recall optional feature disabled."); if (rc == 3010) ctx.RebootRecommended = true; }
            else ctx.Log(LogKind.Info, "  Recall optional feature not present on this PC (nothing to do).");
        }
    }
}
