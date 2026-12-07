using System.Runtime.InteropServices;

namespace UVCMirror;

/// <summary>
/// Keeps the mouse cursor off one or more screen rectangles - the mirror's target display
/// while mirroring (cursor_block), or the displays picked on the Display page while not.
///
/// This used to be a WH_MOUSE_LL hook, and that was expensive in a way that does not show up
/// in this process's own CPU time. A low-level mouse hook is GLOBAL: Windows marshals every
/// mouse event, from every application, into this process, waits for the callback to return,
/// and only then lets the event continue to whoever it was for. A 1000 Hz gaming mouse
/// therefore meant a thousand cross-process round trips a second, each one holding up the
/// input of the game being mirrored.
///
/// Polling the cursor position instead costs one syscall per tick on a dedicated below-normal,
/// efficiency-mode thread - 100 a second only while the cursor is right next to or on a blocked
/// display, as few as 10 a second while it is far away, hidden or confined by a game - and
/// blocks nothing system-wide. The trade
/// is that the cursor can stray onto a blocked display for up to one tick before it is pushed
/// back out, rather than being stopped at the boundary.
/// </summary>
internal sealed class CursorBlocker : IDisposable
{
    private readonly string _threadName;

    // Replaced whole, never modified in place: the blocking thread reads whichever array is
    // current without a lock, and an array reference swap is atomic.
    private volatile PixelRect[] _rects = Array.Empty<PixelRect>();
    private Thread? _thread;
    private ManualResetEventSlim? _stop;

    public CursorBlocker(string threadName) => _threadName = threadName;

    public bool Active => _thread != null;

    /// <summary>Block these rectangles (screen coordinates, right/bottom exclusive). An empty
    /// list stops blocking.</summary>
    public void Set(IReadOnlyList<PixelRect> rects)
    {
        var arr = rects.Where(r => !r.IsEmpty).ToArray();
        if (arr.Length == 0) { Stop(); return; }
        _rects = arr;
        if (_thread != null) return;

        _stop = new ManualResetEventSlim(false, 0);
        _thread = new Thread(Loop)
        {
            IsBackground = true,
            Name = _threadName,
            // Below normal on purpose: keeping the mouse off a display must never be worth
            // taking a time slice from the game. If the system is saturated the cursor just
            // takes a little longer to be pushed back.
            Priority = ThreadPriority.BelowNormal,
        };
        _thread.Start();
    }

    public void Stop()
    {
        var t = _thread;
        _thread = null;
        if (t != null)
        {
            try { _stop?.Set(); } catch { }
            if (Thread.CurrentThread != t) t.Join(1000);
        }
        try { _stop?.Dispose(); } catch { }
        _stop = null;
        _rects = Array.Empty<PixelRect>();
    }

    public void Dispose() => Stop();

    private void Loop()
    {
        var stop = _stop;
        if (stop is null) return;

        // Efficiency cores and a low clock are plenty for a cursor check; it never needs a
        // performance core's time slice next to a game.
        Efficiency.SetCurrentThread(true);

        POINT last = default;
        bool stuck = false;   // the last push did not get the cursor out: stop fighting
        int waitMs = FastPollMs;

        // Wait rather than sleep, so stopping is immediate instead of up to a tick late.
        while (!stop.Wait(waitMs))
        {
            var rects = _rects;
            if (rects.Length == 0) { waitMs = SlowPollMs; continue; }

            // Most of the time a game is running, the cursor cannot reach a blocked display at
            // all: the game has hidden it, or confined it to its own window. Looking a hundred
            // times a second then is a hundred pointless wake-ups a second on the CPU the game
            // is using. Look ten times a second instead until it can reach one again.
            if (!Probe(rects, out POINT p)) { waitMs = SlowPollMs; continue; }

            int hit = IndexContaining(rects, p);
            if (hit < 0)
            {
                stuck = false;
                last = p;
                // How soon could it get there? Far from every blocked display, there is no
                // need to look a hundred times a second: the next look is timed to how long
                // even a fast flick (12 px per ms) needs to cover the distance.
                waitMs = Math.Clamp(DistanceTo(rects, p) / FlickPxPerMs, FastPollMs, SlowPollMs);
                continue;
            }
            waitMs = FastPollMs;

            // Inside a blocked display. Only act when the cursor has actually MOVED since the
            // last look: a poll that acts on position alone would re-push a stationary cursor
            // a hundred times a second, and every SetCursorPos injects a mouse event into the
            // system - a synthetic input storm that games above all have to process.
            if (stuck && p.X == last.X && p.Y == last.Y) continue;
            last = p;

            if (!TryPushOut(p, rects[hit], rects, out POINT target)) { stuck = true; continue; }
            SetCursorPos(target.X, target.Y);

            // Did it take? If Windows put the cursor straight back - which it does when the
            // destination is not on any display - repeating the attempt forever is exactly the
            // storm described above.
            if (GetCursorPos(out POINT after) && IndexContaining(rects, after) >= 0)
            {
                stuck = true;
                last = after;
            }
        }
    }

    /// <summary>Pixels to the nearest blocked display (0 = touching).</summary>
    private static int DistanceTo(PixelRect[] rects, POINT p)
    {
        int best = int.MaxValue;
        foreach (var r in rects)
        {
            int dx = Math.Max(Math.Max(r.L - p.X, 0), p.X - (r.R - 1));
            int dy = Math.Max(Math.Max(r.T - p.Y, 0), p.Y - (r.B - 1));
            best = Math.Min(best, Math.Max(dx, dy));
        }
        return best;
    }

    private static int IndexContaining(PixelRect[] rects, POINT p)
    {
        for (int i = 0; i < rects.Length; i++)
        {
            var r = rects[i];
            if (p.X >= r.L && p.X < r.R && p.Y >= r.T && p.Y < r.B) return i;
        }
        return -1;
    }

    /// <summary>
    /// Where to put the cursor: first the nearest edge of the display it is on, as long as that
    /// point is on a real display AND not on another blocked one (two blocked displays side by
    /// side must not hand the cursor back and forth). Failing every edge - a blocked display
    /// boxed in by other blocked ones - the nearest point on any display that is not blocked.
    /// </summary>
    private static bool TryPushOut(POINT p, PixelRect cur, PixelRect[] all, out POINT target)
    {
        int l = cur.L, t = cur.T, r = cur.R, b = cur.B;
        // How far inside each edge the cursor is. Plain scalars and no array: this runs on a
        // timer while the cursor is over a blocked display.
        int dL = p.X - l, dR = r - p.X, dT = p.Y - t, dB = b - p.Y;

        for (int pass = 0; pass < 4; pass++)
        {
            int min = int.MaxValue, pick = -1;
            if (dL >= 0 && dL < min) { min = dL; pick = 0; }
            if (dR >= 0 && dR < min) { min = dR; pick = 1; }
            if (dT >= 0 && dT < min) { min = dT; pick = 2; }
            if (dB >= 0 && dB < min) { min = dB; pick = 3; }
            if (pick < 0) break;

            POINT c;
            switch (pick)
            {
                case 0:  c = new POINT { X = l - 1, Y = p.Y };   dL = -1; break;
                case 1:  c = new POINT { X = r,     Y = p.Y };   dR = -1; break;
                case 2:  c = new POINT { X = p.X,   Y = t - 1 }; dT = -1; break;
                default: c = new POINT { X = p.X,   Y = b };     dB = -1; break;
            }

            // MONITOR_DEFAULTTONULL (0): null means that point is not on any display at all.
            if (MonitorFromPoint(c, 0) != IntPtr.Zero && IndexContaining(all, c) < 0)
            {
                target = c;
                return true;
            }
        }

        return NearestFreePoint(p, all, out target);
    }

    /// <summary>The closest point on any display that is not blocked. Only reached when no edge
    /// works, so enumerating the monitors here costs nothing in the common case.</summary>
    private static bool NearestFreePoint(POINT p, PixelRect[] blocked, out POINT target)
    {
        var monitors = new List<RECT>();
        MonitorEnumProc proc = (IntPtr hMon, IntPtr hdc, ref RECT rc, IntPtr data) => { monitors.Add(rc); return true; };
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, proc, IntPtr.Zero);
        GC.KeepAlive(proc);

        long best = long.MaxValue;
        target = default;
        foreach (var m in monitors)
        {
            var centre = new POINT { X = (m.Left + m.Right) / 2, Y = (m.Top + m.Bottom) / 2 };
            if (IndexContaining(blocked, centre) >= 0) continue;   // a blocked display
            var c = new POINT
            {
                X = Math.Clamp(p.X, m.Left, m.Right - 1),
                Y = Math.Clamp(p.Y, m.Top, m.Bottom - 1),
            };
            long dx = c.X - p.X, dy = c.Y - p.Y, d = dx * dx + dy * dy;
            if (d < best) { best = d; target = c; }
        }
        return best != long.MaxValue;
    }

    /// <summary>
    /// The cursor's position, or false when it cannot get onto ANY blocked display: hidden (a
    /// game holding the mouse), or confined by ClipCursor to a rectangle that touches none of
    /// them. One call gives both visibility and position. Any doubt - a call that fails -
    /// answers true, so the fast checks are never skipped by mistake.
    /// </summary>
    private static bool Probe(PixelRect[] rects, out POINT p)
    {
        var ci = new CURSORINFO { cbSize = Marshal.SizeOf<CURSORINFO>() };
        if (GetCursorInfo(ref ci))
        {
            if ((ci.flags & CURSOR_SHOWING) == 0) { p = default; return false; }
            p = ci.pt;
        }
        else if (!GetCursorPos(out p)) return false;

        if (GetClipCursor(out RECT c))
        {
            foreach (var r in rects)
                if (!(c.Right <= r.L || c.Left >= r.R || c.Bottom <= r.T || c.Top >= r.B)) return true;
            return false;
        }
        return true;
    }

    // -- P/Invoke ---------------------------------------------------------
    private const int FastPollMs = 10, SlowPollMs = 100, FlickPxPerMs = 12;
    private const int CURSOR_SHOWING = 0x1;

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct CURSORINFO { public int cbSize; public int flags; public IntPtr hCursor; public POINT pt; }

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, ref RECT rect, IntPtr data);

    [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] private static extern bool GetClipCursor(out RECT rect);
    [DllImport("user32.dll")] private static extern bool GetCursorInfo(ref CURSORINFO info);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(POINT pt, uint flags);
    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);
}
