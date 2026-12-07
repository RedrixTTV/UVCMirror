using System.Runtime.InteropServices;

namespace UVCMirror;

/// <summary>
/// Every display that is part of the Windows desktop, from Windows' own monitor list
/// (EnumDisplayMonitors) - for the Display page's mouse block.
///
/// The mirror's display list comes from DXGI, because it needs displays it can capture from
/// and present to. DXGI only reports outputs that a graphics adapter exposes to it, and some
/// displays are on the desktop without being one of those: an EDID passthrough or emulator,
/// a USB / DisplayLink adapter, a virtual display driver. The mouse can still end up on every
/// one of them, so blocking needs the full desktop list, not the capture list.
///
/// Names and keys are worked out the same way as the mirror's (CCD friendly name and device
/// path, see <see cref="MirrorEngine.MakeKey"/>), so a display picked here has the same
/// identity it has everywhere else in the app.
/// </summary>
internal static class DesktopMonitors
{
    public static List<DisplayInfo> Enumerate()
    {
        var found = new List<(string Gdi, RECT Rc, bool Primary)>();
        MonitorEnumProc proc = (IntPtr hMon, IntPtr hdc, ref RECT rc, IntPtr data) =>
        {
            var mi = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
            if (GetMonitorInfo(hMon, ref mi))
                found.Add((mi.szDevice, mi.rcMonitor, (mi.dwFlags & MONITORINFOF_PRIMARY) != 0));
            return true;
        };
        try
        {
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, proc, IntPtr.Zero);
        }
        catch { return new List<DisplayInfo>(); }
        GC.KeepAlive(proc);

        Dictionary<string, MonitorMeta> meta;
        try { meta = MonitorNames.GetMonitorMeta(); }
        catch { meta = new Dictionary<string, MonitorMeta>(StringComparer.OrdinalIgnoreCase); }

        var result = new List<DisplayInfo>();
        // Left to right, then top to bottom: the order they sit in, not the order Windows lists them.
        foreach (var m in found.OrderBy(f => f.Rc.Left).ThenBy(f => f.Rc.Top))
        {
            meta.TryGetValue(m.Gdi, out var mm);
            string friendly = mm.Friendly ?? "";
            result.Add(new DisplayInfo
            {
                Index = result.Count,
                Name = m.Gdi,
                Friendly = friendly,
                Key = MirrorEngine.MakeKey(mm.DevicePath ?? "", friendly, m.Gdi),
                Resolution = $"{m.Rc.Right - m.Rc.Left}x{m.Rc.Bottom - m.Rc.Top}",
                Adapter = AdapterOf(m.Gdi),
                Primary = m.Primary,
                Left = m.Rc.Left, Top = m.Rc.Top, Right = m.Rc.Right, Bottom = m.Rc.Bottom,
            });
        }
        return result;
    }

    /// <summary>The desktop rectangle of the display a window is on (most of it), or null.</summary>
    public static PixelRect? MonitorOfWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return null;
        IntPtr hMon = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONULL);
        if (hMon == IntPtr.Zero) return null;
        var mi = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
        if (!GetMonitorInfo(hMon, ref mi)) return null;
        return new PixelRect(mi.rcMonitor.Left, mi.rcMonitor.Top, mi.rcMonitor.Right, mi.rcMonitor.Bottom);
    }

    /// <summary>The graphics adapter driving a GDI display, e.g. "Intel(R) UHD Graphics 770".</summary>
    private static string AdapterOf(string gdi)
    {
        try
        {
            var dd = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
            for (uint i = 0; EnumDisplayDevices(null, i, ref dd, 0); i++)
            {
                if (string.Equals(dd.DeviceName, gdi, StringComparison.OrdinalIgnoreCase)) return dd.DeviceString;
                dd = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
            }
        }
        catch { }
        return "";
    }

    // -- P/Invoke ---------------------------------------------------------
    private const uint MONITORINFOF_PRIMARY = 1;
    private const uint MONITOR_DEFAULTTONULL = 0;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MONITORINFOEX
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DISPLAY_DEVICE
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public uint StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, ref RECT rect, IntPtr data);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetMonitorInfoW")]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX info);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "EnumDisplayDevicesW")]
    private static extern bool EnumDisplayDevices(string? device, uint devNum, ref DISPLAY_DEVICE dd, uint flags);
}
