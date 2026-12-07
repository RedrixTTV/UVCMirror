using System.Diagnostics;
using System.Runtime.InteropServices;

namespace UVCMirror;

/// <summary>
/// Writes dwm.exe's memory to the log: RAM, and GPU memory (dedicated and shared) as Task
/// Manager counts it, from the same "GPU Process Memory" counters. UVCMirror's own GPU memory is
/// logged beside it. This is how to tell, from the log alone, whether dwm.exe gives memory back
/// when mirroring stops or restarts:
///   - it drops back after "2 s after the session released everything": Windows was holding the
///     mirror's buffers while it ran, and let them go - normal;
///   - it does not drop back, or keeps climbing with the mirror stopped: something outside the
///     app (typically the graphics driver) is not releasing it.
///
/// Every sample runs on a thread-pool thread, never on the render thread: reading the counters
/// takes a few milliseconds, which is nothing every few minutes but would be a visible hitch inside
/// the frame loop. At most one sample runs at a time.
/// </summary>
internal static class DwmMemory
{
    private static int _busy;

    public static void LogNow(Action<string> log, string when)
        => Task.Run(() => Sample(log, when));

    /// <summary>Two seconds after a session's teardown, once Windows has had time to let go.</summary>
    public static void LogAfterRelease(Action<string> log)
        => Task.Run(async () =>
        {
            await Task.Delay(2000).ConfigureAwait(false);
            Sample(log, "2 s after the session released everything");
        });

    private static void Sample(Action<string> log, string when)
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;
        try
        {
            int session = Process.GetCurrentProcess().SessionId;
            var all = Process.GetProcessesByName("dwm");
            try
            {
                var dwm = all.FirstOrDefault(p => p.SessionId == session);
                if (dwm is null) return;
                long ram = -1;
                try { ram = dwm.PrivateMemorySize64; } catch { }
                var (ded, shr) = GpuMemory(dwm.Id);
                var (myDed, myShr) = GpuMemory(Environment.ProcessId);
                log($"dwm.exe memory ({when}): RAM {Mb(ram)}, GPU dedicated {Mb(ded)}, "
                  + $"GPU shared {Mb(shr)}.  UVCMirror's own GPU memory: dedicated {Mb(myDed)}, "
                  + $"shared {Mb(myShr)}.");
            }
            finally
            {
                foreach (var p in all) p.Dispose();
            }
        }
        catch { /* a diagnostic: never worth an error */ }
        finally
        {
            Volatile.Write(ref _busy, 0);
        }
    }

    private static string Mb(long bytes) => bytes < 0 ? "n/a" : $"{bytes / 1048576.0:0} MB";

    private static (long Dedicated, long Shared) GpuMemory(int pid)
        => (SumForPid(@"\GPU Process Memory(*)\Dedicated Usage", pid),
            SumForPid(@"\GPU Process Memory(*)\Shared Usage", pid));

    /// <summary>
    /// One counter across all its instances, summed for one process. Instances are named
    /// "pid_1234_luid_..._phys_0", one per GPU the process has memory on, so a process using
    /// two GPUs (the mirror on the iGPU, dwm.exe on both) is summed across them. -1 when the
    /// counters are not available (Windows older than 1709, or the counters disabled).
    /// </summary>
    private static long SumForPid(string path, int pid)
    {
        if (PdhOpenQuery(null, IntPtr.Zero, out var query) != 0) return -1;
        try
        {
            if (PdhAddEnglishCounter(query, path, IntPtr.Zero, out var counter) != 0) return -1;
            if (PdhCollectQueryData(query) != 0) return -1;

            uint size = 0;
            uint st = PdhGetFormattedCounterArray(counter, PdhFmtLarge, ref size, out _, IntPtr.Zero);
            if (st != PdhMoreData || size == 0) return -1;
            IntPtr buf = Marshal.AllocHGlobal((int)size);
            try
            {
                if (PdhGetFormattedCounterArray(counter, PdhFmtLarge, ref size, out uint count, buf) != 0)
                    return -1;
                // PDH_FMT_COUNTERVALUE_ITEM_W on x64: name pointer (8), then the value struct:
                // status (4) + padding (4) + the 8-byte union. 24 bytes per item.
                const int ItemSize = 24, StatusOffset = 8, ValueOffset = 16;
                string tag = $"pid_{pid}_";
                long sum = 0;
                for (int i = 0; i < count; i++)
                {
                    IntPtr item = buf + i * ItemSize;
                    string? name = Marshal.PtrToStringUni(Marshal.ReadIntPtr(item));
                    if (name is null || !name.StartsWith(tag, StringComparison.OrdinalIgnoreCase)) continue;
                    uint status = (uint)Marshal.ReadInt32(item + StatusOffset);
                    if (status is 0 or 1) // PDH_CSTATUS_VALID_DATA / NEW_DATA
                        sum += Marshal.ReadInt64(item + ValueOffset);
                }
                return sum;
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }
        catch
        {
            return -1;
        }
        finally
        {
            PdhCloseQuery(query);
        }
    }

    private const uint PdhFmtLarge = 0x00000400;
    private const uint PdhMoreData = 0x800007D2;

    [DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhOpenQueryW")]
    private static extern uint PdhOpenQuery(string? dataSource, IntPtr userData, out IntPtr query);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhAddEnglishCounterW")]
    private static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr userData, out IntPtr counter);

    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr query);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhGetFormattedCounterArrayW")]
    private static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint bufferSize,
                                                           out uint itemCount, IntPtr itemBuffer);

    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query);
}
