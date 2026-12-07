using System.Diagnostics;
using System.Runtime.InteropServices;

namespace UVCMirror;

/// <summary>
/// Sleeps until a point in time with sub-millisecond accuracy, without raising the system-wide
/// timer resolution: a high-resolution waitable timer (Windows 10 1803+). Thread.Sleep would
/// round to the 15.6 ms system tick on Windows 11 for a process that has not asked for a finer
/// one - far too coarse to wake just before a 16.7 ms frame is due - and asking for a finer one
/// (timeBeginPeriod) makes the whole machine wake more often, which is the opposite of the point.
/// </summary>
internal sealed class PrecisionWait : IDisposable
{
    private IntPtr _timer;

    private PrecisionWait(IntPtr timer) => _timer = timer;

    /// <summary>Null where high-resolution timers are not available: the caller then simply
    /// does not sleep, which is how it behaved before.</summary>
    public static PrecisionWait? TryCreate()
    {
        try
        {
            IntPtr h = CreateWaitableTimerExW(IntPtr.Zero, null, CREATE_WAITABLE_TIMER_HIGH_RESOLUTION, TIMER_ALL_ACCESS);
            return h == IntPtr.Zero ? null : new PrecisionWait(h);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Sleep until <paramref name="stopwatchTicks"/> (a Stopwatch.GetTimestamp value).
    /// Returns at once if that time has passed.</summary>
    public void Until(long stopwatchTicks)
    {
        long remaining = stopwatchTicks - Stopwatch.GetTimestamp();
        if (remaining <= 0 || _timer == IntPtr.Zero) return;
        // Relative due time, in 100 ns units, negative = relative.
        long due = -(long)(remaining * (10_000_000.0 / Stopwatch.Frequency));
        if (due >= 0) return;
        if (SetWaitableTimer(_timer, ref due, 0, IntPtr.Zero, IntPtr.Zero, false))
            WaitForSingleObject(_timer, 1000);   // never longer than a second, whatever happens
    }

    public void Dispose()
    {
        if (_timer != IntPtr.Zero) { CloseHandle(_timer); _timer = IntPtr.Zero; }
    }

    private const uint CREATE_WAITABLE_TIMER_HIGH_RESOLUTION = 0x00000002;
    private const uint TIMER_ALL_ACCESS = 0x001F0003;

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWaitableTimerExW(IntPtr attributes, string? name, uint flags, uint access);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetWaitableTimer(IntPtr timer, ref long dueTime, int period,
                                                IntPtr completion, IntPtr arg, bool resume);

    [DllImport("kernel32.dll")]
    private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);
}

/// <summary>
/// Windows 11 "efficiency mode" (EcoQoS) for the whole process or one thread: Windows runs it
/// on efficiency cores at a low clock and lets the CPU stay in deeper sleep states. Used while
/// UVCMirror is NOT mirroring - only the tray, and the Display page's cursor check, are running
/// then - and on the cursor-check threads always. Never on the render or audio threads. Does
/// nothing on Windows versions without it.
/// </summary>
internal static class Efficiency
{
    public static void SetProcess(bool eco)
    {
        try
        {
            var s = new POWER_THROTTLING_STATE
            {
                Version = 1,
                ControlMask = PROCESS_POWER_THROTTLING_EXECUTION_SPEED,
                StateMask = eco ? PROCESS_POWER_THROTTLING_EXECUTION_SPEED : 0,
            };
            SetProcessInformation(GetCurrentProcess(), ProcessPowerThrottling, ref s, Marshal.SizeOf<POWER_THROTTLING_STATE>());
        }
        catch { /* older Windows: nothing to do */ }
    }

    public static void SetCurrentThread(bool eco)
    {
        try
        {
            var s = new POWER_THROTTLING_STATE
            {
                Version = 1,
                ControlMask = THREAD_POWER_THROTTLING_EXECUTION_SPEED,
                StateMask = eco ? THREAD_POWER_THROTTLING_EXECUTION_SPEED : 0,
            };
            SetThreadInformation(GetCurrentThread(), ThreadPowerThrottling, ref s, Marshal.SizeOf<POWER_THROTTLING_STATE>());
        }
        catch { }
    }

    private const int ProcessPowerThrottling = 4;
    private const int ThreadPowerThrottling = 3;
    private const uint PROCESS_POWER_THROTTLING_EXECUTION_SPEED = 0x1;
    private const uint THREAD_POWER_THROTTLING_EXECUTION_SPEED = 0x1;

    [StructLayout(LayoutKind.Sequential)]
    private struct POWER_THROTTLING_STATE { public uint Version, ControlMask, StateMask; }

    [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentThread();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessInformation(IntPtr process, int infoClass, ref POWER_THROTTLING_STATE info, int size);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetThreadInformation(IntPtr thread, int infoClass, ref POWER_THROTTLING_STATE info, int size);
}
