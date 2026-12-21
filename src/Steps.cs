using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;

namespace Fresco
{
    public enum LogKind { Info, Ok, Warn, Error, Dry }

    /// <summary>Shared state while applying. In dry-run mode no step's Apply() is ever called.</summary>
    public sealed class RunContext
    {
        public RunContext(bool dryRun, Action<LogKind, string> log)
        {
            DryRun = dryRun;
            Log = log;
            FollowUps = new List<FollowUp>();
        }

        public bool DryRun { get; private set; }
        public Action<LogKind, string> Log { get; private set; }
        public List<FollowUp> FollowUps { get; private set; }
        public bool RestartExplorer { get; set; }
        public bool RebootRecommended { get; set; }
    }

    /// <summary>One atomic change. Check() must be read-only.</summary>
    public abstract class Step
    {
        public abstract string Describe();
        public abstract void Apply(RunContext ctx);
        /// <summary>true = already in the desired state, false = not, null = cannot tell.</summary>
        public virtual bool? Check() { return null; }
        public virtual bool NeedsAdmin { get { return false; } }
    }

    // ------------------------------------------------------------------ Registry

    public static class Reg
    {
        public static RegistryKey Root(RegistryHive hive)
        {
            return RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
        }

        public static string HiveName(RegistryHive hive)
        {
            return hive == RegistryHive.LocalMachine ? "HKLM" : hive == RegistryHive.CurrentUser ? "HKCU" : hive.ToString();
        }

        public static object Read(RegistryHive hive, string path, string name)
        {
            using (var root = Root(hive))
            using (var key = root.OpenSubKey(path, false))
            {
                return key == null ? null : key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            }
        }

        public static bool KeyExists(RegistryHive hive, string path)
        {
            using (var root = Root(hive))
            using (var key = root.OpenSubKey(path, false))
                return key != null;
        }

        public static void Write(RegistryHive hive, string path, string name, object data, RegistryValueKind kind)
        {
            using (var root = Root(hive))
            using (var key = root.CreateSubKey(path, RegistryKeyPermissionCheck.ReadWriteSubTree))
            {
                if (key == null) throw new InvalidOperationException("Cannot open " + HiveName(hive) + "\\" + path);
                key.SetValue(name ?? "", data, kind);
            }
        }

        public static void DeleteValue(RegistryHive hive, string path, string name)
        {
            using (var root = Root(hive))
            using (var key = root.OpenSubKey(path, true))
            {
                if (key != null) key.DeleteValue(name, false);
            }
        }
    }

    /// <summary>Sets one registry value.</summary>
    public sealed class RegStep : Step
    {
        public RegStep(RegistryHive hive, string path, string name, object data, RegistryValueKind kind)
        {
            Hive = hive; Path = path; Name = name; Data = data; Kind = kind;
        }

        public RegistryHive Hive { get; private set; }
        public string Path { get; private set; }
        public string Name { get; private set; }
        public object Data { get; private set; }
        public RegistryValueKind Kind { get; private set; }
        /// <summary>If the value is missing, treat it as this (Windows' default) when checking.</summary>
        public object MissingMeans { get; set; }

        public override bool NeedsAdmin { get { return Hive == RegistryHive.LocalMachine; } }

        public override string Describe()
        {
            string shown = Kind == RegistryValueKind.Binary ? BitConverter.ToString((byte[])Data).Replace("-", "")
                         : Kind == RegistryValueKind.DWord ? unchecked((uint)(int)Data).ToString()
                         : "\"" + Data + "\"";
            return "Registry  " + Reg.HiveName(Hive) + "\\" + Path + "  [" + (string.IsNullOrEmpty(Name) ? "(Default)" : Name) + "] = " + shown;
        }

        public override void Apply(RunContext ctx) { Reg.Write(Hive, Path, Name, Data, Kind); }

        public override bool? Check()
        {
            object cur = Reg.Read(Hive, Path, Name ?? "");
            if (cur == null) cur = MissingMeans;
            if (cur == null) return false;
            switch (Kind)
            {
                case RegistryValueKind.DWord:
                    return cur is int && (int)cur == (int)Data;
                case RegistryValueKind.Binary:
                    var b = cur as byte[];
                    return b != null && b.SequenceEqual((byte[])Data);
                default:
                    return string.Equals(Convert.ToString(cur), Convert.ToString(Data), StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    /// <summary>Sets a value index of the active power plan, for plugged-in (AC) and battery (DC).</summary>
    public sealed class PowerStep : Step
    {
        private readonly Guid _sub, _setting;
        private readonly uint? _ac, _dc;
        private readonly string _label;

        public PowerStep(string label, string sub, string setting, uint? ac, uint? dc)
        {
            _label = label; _sub = new Guid(sub); _setting = new Guid(setting); _ac = ac; _dc = dc;
        }

        public override bool NeedsAdmin { get { return true; } }

        public override string Describe()
        {
            return "Power plan  " + _label + "  (plugged in: " + (_ac.HasValue ? _ac.Value.ToString() : "-") +
                   ", battery: " + (_dc.HasValue ? _dc.Value.ToString() : "-") + ")";
        }

        public override void Apply(RunContext ctx)
        {
            Guid scheme = Native.GetActivePowerScheme();
            if (_ac.HasValue) Native.WritePowerValue(scheme, _sub, _setting, true, _ac.Value);
            if (_dc.HasValue) Native.WritePowerValue(scheme, _sub, _setting, false, _dc.Value);
            Native.SetActivePowerScheme(scheme); // re-activating makes the new values take effect
        }

        public override bool? Check()
        {
            Guid scheme = Native.GetActivePowerScheme();
            uint v;
            if (_ac.HasValue) { if (!Native.TryReadPowerValue(scheme, _sub, _setting, true, out v)) return null; if (v != _ac.Value) return false; }
            if (_dc.HasValue) { if (!Native.TryReadPowerValue(scheme, _sub, _setting, false, out v)) return null; if (v != _dc.Value) return false; }
            return true;
        }
    }

    /// <summary>A step implemented in code (shell verbs, files, processes...).</summary>
    public sealed class ActionStep : Step
    {
        private readonly string _text;
        private readonly Action<RunContext> _apply;
        private readonly Func<bool?> _check;
        private readonly bool _admin;

        public ActionStep(string text, Action<RunContext> apply, Func<bool?> check, bool admin)
        {
            _text = text; _apply = apply; _check = check; _admin = admin;
        }

        public override bool NeedsAdmin { get { return _admin; } }
        public override string Describe() { return _text; }
        public override void Apply(RunContext ctx) { _apply(ctx); }
        public override bool? Check() { return _check == null ? null : _check(); }
    }
}
