using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace Fresco
{
    /// <summary>A saved selection, e.g. "Desktop" or "Uni laptop". Stored as JSON next to Fresco.exe.</summary>
    [DataContract]
    public sealed class Profile
    {
        [DataMember(Name = "name", Order = 0)] public string Name { get; set; }
        [DataMember(Name = "apps", Order = 1)] public List<string> Apps { get; set; }
        [DataMember(Name = "tweaks", Order = 2)] public List<string> Tweaks { get; set; }
        [DataMember(Name = "desktopWallpaper", Order = 3, EmitDefaultValue = false)] public string DesktopWallpaper { get; set; }
        [DataMember(Name = "lockScreenWallpaper", Order = 4, EmitDefaultValue = false)] public string LockScreenWallpaper { get; set; }

        /// <summary>Not serialized: where it came from (null for built-in presets).</summary>
        public string FilePath { get; set; }
        public bool BuiltIn { get { return FilePath == null; } }
        public string Badge { get { return BuiltIn ? "preset" : ""; } }
        public override string ToString() { return BuiltIn ? Name + "  (preset)" : Name; }
    }

    internal static class Profiles
    {
        public static string AppDir { get { return AppDomain.CurrentDomain.BaseDirectory; } }
        public static string Folder { get { return Path.Combine(AppDir, "profiles"); } }

        public static Profile Read(string path)
        {
            using (var fs = File.OpenRead(path))
            {
                var p = (Profile)new DataContractJsonSerializer(typeof(Profile)).ReadObject(fs);
                p.FilePath = path;
                if (string.IsNullOrWhiteSpace(p.Name)) p.Name = Path.GetFileNameWithoutExtension(path);
                if (p.Apps == null) p.Apps = new List<string>();
                if (p.Tweaks == null) p.Tweaks = new List<string>();
                return p;
            }
        }

        public static void Write(Profile p, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var ms = new MemoryStream())
            {
                using (var writer = JsonReaderWriterFactory.CreateJsonWriter(ms, Encoding.UTF8, false, true, "  "))
                    new DataContractJsonSerializer(typeof(Profile)).WriteObject(writer, p);
                File.WriteAllBytes(path, ms.ToArray());
            }
            p.FilePath = path;
        }

        /// <summary>Profiles saved in the "profiles" folder next to the exe (if it exists).</summary>
        public static List<Profile> LoadUserProfiles(Action<string> onError)
        {
            var list = new List<Profile>();
            if (!Directory.Exists(Folder)) return list;
            foreach (var f in Directory.GetFiles(Folder, "*.json").OrderBy(f => f))
            {
                try { list.Add(Read(f)); }
                catch (Exception ex) { onError(Path.GetFileName(f) + ": " + ex.Message); }
            }
            return list;
        }

        public static List<Profile> Presets(IEnumerable<AppEntry> apps, IEnumerable<Tweak> tweaks)
        {
            var recommendedApps = apps.Where(a => a.Recommended && !a.Risky).Select(a => a.Id).ToList();
            return new List<Profile>
            {
                new Profile { Name = "Desktop", Apps = recommendedApps, Tweaks = tweaks.Where(t => !t.LaptopOnly && t.Id != "notify.gamebar").Select(t => t.Id).ToList() },
                new Profile { Name = "Laptop", Apps = recommendedApps, Tweaks = tweaks.Where(t => t.Id != "power.desktop" && t.Id != "notify.gamebar").Select(t => t.Id).ToList() },
            };
        }

        /// <summary>Paths inside the app folder are stored relative so the folder can move between PCs.</summary>
        public static string ToStored(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string full = Path.GetFullPath(path);
            string root = Path.GetFullPath(AppDir);
            return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? full.Substring(root.Length).TrimStart('\\') : full;
        }

        public static string FromStored(string stored)
        {
            if (string.IsNullOrEmpty(stored)) return null;
            return Path.IsPathRooted(stored) ? stored : Path.Combine(AppDir, stored);
        }

        public static string SafeFileName(string name)
        {
            var bad = Path.GetInvalidFileNameChars();
            var s = new string(name.Select(c => bad.Contains(c) ? '-' : c).ToArray()).Trim();
            return s.Length == 0 ? "profile" : s;
        }
    }
}
