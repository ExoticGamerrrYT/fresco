using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;

namespace Fresco
{
    /// <summary>
    /// Applies a selection. Order: restore point, app removal, tweaks, Explorer restart.
    /// With DryRun = true it only describes what it would do: nothing on the system is touched.
    /// </summary>
    internal sealed class Engine
    {
        private readonly RunContext _ctx;
        private readonly Action<double> _progress;

        public Engine(RunContext ctx, Action<double> progress)
        {
            _ctx = ctx;
            _progress = progress;
        }

        private void Log(LogKind k, string s) { _ctx.Log(k, s); }

        public int Errors { get; private set; }

        public void Run(IList<AppEntry> apps, IList<Tweak> tweaks, bool restorePoint)
        {
            int total = (restorePoint ? 1 : 0) + (apps.Count > 0 ? 1 : 0) + tweaks.Count + 1;
            int done = 0;
            Action tick = () => { done++; _progress(Math.Min(1.0, (double)done / total)); };

            if (_ctx.DryRun) Log(LogKind.Dry, "SIMULATION: nothing will be changed on this PC.");

            if (restorePoint) { CreateRestorePoint(); tick(); }
            if (apps.Count > 0) { RemoveApps(apps); tick(); }

            foreach (var t in tweaks)
            {
                ApplyTweak(t);
                tick();
            }

            if (_ctx.RestartExplorer)
            {
                Log(LogKind.Info, "Restarting Explorer so the changes show up...");
                if (!_ctx.DryRun)
                {
                    try
                    {
                        Native.BroadcastSettingChange("ImmersiveColorSet");
                        Native.BroadcastSettingChange("Policy");
                        SystemActions.RestartExplorer(_ctx);
                    }
                    catch (Exception ex) { Log(LogKind.Warn, "Could not restart Explorer: " + ex.Message); }
                }
            }
            tick();
            Log(Errors == 0 ? LogKind.Ok : LogKind.Warn, Errors == 0 ? "All done." : "Finished with " + Errors + " problem(s). See the log above.");
        }

        private void ApplyTweak(Tweak t)
        {
            if (!t.IsReady)
            {
                Log(LogKind.Warn, "Skipped \"" + t.Title + "\": no image chosen.");
                return;
            }
            Log(LogKind.Info, t.Title);
            bool failed = false;
            foreach (var s in t.Steps)
            {
                if (_ctx.DryRun) { Log(LogKind.Dry, "  would " + s.Describe()); continue; }
                try
                {
                    s.Apply(_ctx);
                    Log(LogKind.Ok, "  " + s.Describe());
                }
                catch (Exception ex)
                {
                    failed = true;
                    Errors++;
                    Log(LogKind.Error, "  failed: " + s.Describe() + "  (" + ex.Message + ")");
                }
            }
            if (t.RestartExplorer) _ctx.RestartExplorer = true;
            if (t.NeedsReboot && !failed) _ctx.RebootRecommended = true;
            if (t.FollowUp != null) _ctx.FollowUps.Add(t.FollowUp);
        }

        private void CreateRestorePoint()
        {
            Log(LogKind.Info, "Creating a system restore point");
            if (_ctx.DryRun) { Log(LogKind.Dry, "  would run Checkpoint-Computer -Description 'Fresco'"); return; }
            var output = new StringBuilder();
            int rc = SystemActions.PowerShell(
                "try { Checkpoint-Computer -Description 'Before Fresco' -RestorePointType MODIFY_SETTINGS -ErrorAction Stop; 'OK' } catch { 'ERR ' + $_.Exception.Message }",
                l => output.AppendLine(l), 300000);
            string text = output.ToString().Trim();
            if (rc == 0 && text.StartsWith("OK")) Log(LogKind.Ok, "  restore point requested (Windows skips it if one was made in the last 24 hours).");
            else Log(LogKind.Warn, "  no restore point (" + text.Replace("ERR ", "") + "). Is System Protection enabled? Continuing.");
        }

        private void RemoveApps(IList<AppEntry> apps)
        {
            var appx = apps.Where(a => a.Kind == RemovalKind.Appx).SelectMany(a => a.Packages).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            Log(LogKind.Info, "Removing " + apps.Count + " app(s)");

            if (appx.Count > 0)
            {
                if (_ctx.DryRun)
                {
                    foreach (var p in appx) Log(LogKind.Dry, "  would remove package " + p + " (all users + provisioned)");
                }
                else
                {
                    // Same approach as Win11Debloat: remove for all users, then deprovision so new users don't get it.
                    string script =
                        "$names=@(" + string.Join(",", appx.Select(SystemActions.PsQuote)) + ")\n" +
                        "$prov=@(Get-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue)\n" +
                        "foreach($n in $names){\n" +
                        "  $pk=@(Get-AppxPackage -AllUsers -Name $n -ErrorAction SilentlyContinue)\n" +
                        "  $pv=@($prov | Where-Object { $_.DisplayName -eq $n })\n" +
                        "  if($pk.Count -eq 0 -and $pv.Count -eq 0){ \"SKIP|$n|not installed\"; continue }\n" +
                        "  foreach($p in $pk){ try { Remove-AppxPackage -Package $p.PackageFullName -AllUsers -ErrorAction Stop; \"OK|$n|removed\" } catch { \"ERR|$n|$($_.Exception.Message)\" } }\n" +
                        "  foreach($p in $pv){ try { $null=Remove-AppxProvisionedPackage -Online -AllUsers -PackageName $p.PackageName -ErrorAction Stop; \"OK|$n|deprovisioned\" } catch {\n" +
                        // Removing the app for all users can already deprovision it, and then this step fails with
                        // "path not found". Only report an error if the package is still there (or we can't tell).
                        "    $msg=$_.Exception.Message\n" +
                        "    try { $left=@(Get-AppxProvisionedPackage -Online -ErrorAction Stop | Where-Object { $_.PackageName -eq $p.PackageName }).Count } catch { $left=1 }\n" +
                        "    if($left -eq 0){ \"OK|$n|deprovisioned\" } else { \"ERR|$n|$msg\" }\n" +
                        "  } }\n" +
                        "}";
                    try
                    {
                        SystemActions.PowerShell(script, OnAppLine, 30 * 60 * 1000);
                    }
                    catch (Exception ex) { Errors++; Log(LogKind.Error, "  app removal failed: " + ex.Message); }
                }
            }

            if (apps.Any(a => a.Kind == RemovalKind.OneDrive)) RemoveOneDrive();
        }

        private void OnAppLine(string line)
        {
            var parts = line.Split(new[] { '|' }, 3);
            if (parts.Length < 3) { Log(LogKind.Info, "  " + line.Trim()); return; }
            switch (parts[0])
            {
                case "OK": Log(LogKind.Ok, "  " + parts[1] + ": " + parts[2]); break;
                case "SKIP": Log(LogKind.Info, "  " + parts[1] + ": " + parts[2]); break;
                default: Errors++; Log(LogKind.Error, "  " + parts[1] + ": " + parts[2].Trim()); break;
            }
        }

        private void RemoveOneDrive()
        {
            string cmd = SystemInfo.OneDriveUninstallString();
            if (cmd == null) { Log(LogKind.Info, "  OneDrive: not installed"); return; }
            if (_ctx.DryRun) { Log(LogKind.Dry, "  would stop OneDrive and run: " + cmd); return; }
            try
            {
                foreach (var p in System.Diagnostics.Process.GetProcessesByName("OneDrive")) { try { p.Kill(); } catch { } }
                Thread.Sleep(1000);
                int rc = SystemActions.Run(Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe", "/c \"" + cmd + "\"", null, 10 * 60 * 1000);
                if (rc == 0) Log(LogKind.Ok, "  OneDrive: uninstalled");
                else { Errors++; Log(LogKind.Error, "  OneDrive: uninstaller exited with code " + rc); }
            }
            catch (Exception ex) { Errors++; Log(LogKind.Error, "  OneDrive: " + ex.Message); }
        }
    }
}
