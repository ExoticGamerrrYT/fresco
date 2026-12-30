using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Fresco
{
    /// <summary>Win32 interop used by Fresco. Everything here is part of Windows itself.</summary>
    internal static class Native
    {
        public const uint SPI_SETDESKWALLPAPER = 0x0014;
        public const uint SPIF_UPDATEINIFILE = 0x01;
        public const uint SPIF_SENDCHANGE = 0x02;
        private const uint WM_SETTINGCHANGE = 0x001A;
        private const uint SMTO_ABORTIFHUNG = 0x0002;
        private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xffff);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern bool SystemParametersInfo(uint action, uint param, string vparam, uint winIni);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, UIntPtr wParam, string lParam,
            uint flags, uint timeout, out UIntPtr result);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int LoadString(IntPtr instance, uint id, StringBuilder buffer, int max);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr LoadLibraryEx(string file, IntPtr reserved, uint flags);

        [DllImport("kernel32.dll")]
        private static extern bool FreeLibrary(IntPtr module);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr mem);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("shell32.dll")]
        internal static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);

        // ---- Power management (powrprof.dll) ----

        [DllImport("powrprof.dll")]
        private static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);

        [DllImport("powrprof.dll")]
        private static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadDCValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint value);

        [DllImport("powrprof.dll")]
        private static extern uint PowerWriteACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, uint value);

        [DllImport("powrprof.dll")]
        private static extern uint PowerWriteDCValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, uint value);

        [DllImport("powrprof.dll", EntryPoint = "PowerSetActiveOverlayScheme")]
        private static extern uint PowerSetActiveOverlaySchemeNative(ref Guid overlay);

        /// <summary>Loads a localized string from shell32.dll (e.g. the "Unpin from Start" verb).</summary>
        public static string ShellString(uint id)
        {
            IntPtr module = LoadLibraryEx("shell32.dll", IntPtr.Zero, 0x00000002 /* LOAD_LIBRARY_AS_DATAFILE */);
            if (module == IntPtr.Zero) return null;
            try
            {
                var sb = new StringBuilder(512);
                int len = LoadString(module, id, sb, sb.Capacity);
                return len > 0 ? sb.ToString() : null;
            }
            finally { FreeLibrary(module); }
        }

        /// <summary>Tells running apps (Explorer, Settings...) that a setting changed.</summary>
        public static void BroadcastSettingChange(string area)
        {
            UIntPtr result;
            SendMessageTimeout(HWND_BROADCAST, WM_SETTINGCHANGE, UIntPtr.Zero, area, SMTO_ABORTIFHUNG, 2000, out result);
        }

        /// <summary>Dark title bar + rounded corners on Windows 11.</summary>
        public static void StyleWindow(IntPtr hwnd)
        {
            int on = 1;
            DwmSetWindowAttribute(hwnd, 20 /* DWMWA_USE_IMMERSIVE_DARK_MODE */, ref on, 4);
            int round = 2;
            DwmSetWindowAttribute(hwnd, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref round, 4);
            // Let Windows draw the 1px border so it follows the rounded corners (COLORREF = 0x00BBGGRR, #2B2B31).
            int border = 0x00312B2B;
            DwmSetWindowAttribute(hwnd, 34 /* DWMWA_BORDER_COLOR */, ref border, 4);
        }

        public static Guid GetActivePowerScheme()
        {
            IntPtr ptr;
            if (PowerGetActiveScheme(IntPtr.Zero, out ptr) != 0) throw new InvalidOperationException("Could not read the active power plan.");
            try { return (Guid)Marshal.PtrToStructure(ptr, typeof(Guid)); }
            finally { LocalFree(ptr); }
        }

        public static void SetActivePowerScheme(Guid scheme)
        {
            uint rc = PowerSetActiveScheme(IntPtr.Zero, ref scheme);
            if (rc != 0) throw new InvalidOperationException("PowerSetActiveScheme failed (error " + rc + ").");
        }

        public static bool TryReadPowerValue(Guid scheme, Guid sub, Guid setting, bool ac, out uint value)
        {
            uint rc = ac
                ? PowerReadACValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, out value)
                : PowerReadDCValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, out value);
            return rc == 0;
        }

        public static void WritePowerValue(Guid scheme, Guid sub, Guid setting, bool ac, uint value)
        {
            uint rc = ac
                ? PowerWriteACValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, value)
                : PowerWriteDCValueIndex(IntPtr.Zero, ref scheme, ref sub, ref setting, value);
            if (rc != 0) throw new InvalidOperationException("Writing power setting failed (error " + rc + ").");
        }

        /// <summary>Sets the Windows 11 "Power mode" overlay. Not exported on every build, so failures are ignored.</summary>
        public static bool TrySetPowerOverlay(Guid overlay)
        {
            try { return PowerSetActiveOverlaySchemeNative(ref overlay) == 0; }
            catch (EntryPointNotFoundException) { return false; }
        }
    }
}
