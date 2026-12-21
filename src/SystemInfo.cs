using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Principal;
using Microsoft.Win32;

namespace Fresco
{
    /// <summary>Read-only queries about the current machine.</summary>
    internal static class SystemInfo
    {
        public static bool IsAdmin()
        {
            using (var id = WindowsIdentity.GetCurrent())
                return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }

        public static string WindowsVersion()
        {
            const string cv = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
            var name = Reg.Read(RegistryHive.LocalMachine, cv, "DisplayVersion") as string;
            var build = Reg.Read(RegistryHive.LocalMachine, cv, "CurrentBuild") as string;
            var ubr = Reg.Read(RegistryHive.LocalMachine, cv, "UBR");
            int b;
            string product = int.TryParse(build, out b) && b >= 22000 ? "Windows 11" : "Windows 10";
            return product + (name != null ? " " + name : "") + " (build " + build + (ubr != null ? "." + ubr : "") + ")";
        }

        /// <summary>True when the machine has a battery (laptop/tablet).</summary>
        public static bool HasBattery()
        {
            try { return System.Windows.Forms.SystemInformation.PowerStatus.BatteryChargeStatus != System.Windows.Forms.BatteryChargeStatus.NoSystemBattery; }
            catch { return false; }
        }

        /// <summary>
        /// Names of the AppX packages installed for the current user or provisioned for new users.
        /// Reads the package repository in the registry instead of starting PowerShell, so it is instant.
        /// </summary>
        public static HashSet<string> InstalledPackageNames()
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            AddFamilyNames(names, RegistryHive.CurrentUser,
                @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages");
            AddFamilyNames(names, RegistryHive.LocalMachine,
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Appx\AppxAllUserStore\Applications");
            return names;
        }

        private static void AddFamilyNames(HashSet<string> names, RegistryHive hive, string path)
        {
            try
            {
                using (var root = Reg.Root(hive))
                using (var key = root.OpenSubKey(path, false))
                {
                    if (key == null) return;
                    foreach (var full in key.GetSubKeyNames())
                    {
                        int us = full.IndexOf('_'); // Name_Version_Arch_ResourceId_PublisherId
                        names.Add(us > 0 ? full.Substring(0, us) : full);
                    }
                }
            }
            catch { }
        }

        public static string OneDriveUninstallString()
        {
            const string path = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\OneDriveSetup.exe";
            var s = Reg.Read(RegistryHive.CurrentUser, path, "UninstallString") as string;
            if (string.IsNullOrEmpty(s)) s = Reg.Read(RegistryHive.LocalMachine, path.Replace("Software", "SOFTWARE"), "UninstallString") as string;
            return s;
        }

        public static bool IsInstalled(AppEntry app, HashSet<string> packages)
        {
            if (app.Kind == RemovalKind.OneDrive) return OneDriveUninstallString() != null;
            return app.Packages.Any(packages.Contains);
        }
    }
}
