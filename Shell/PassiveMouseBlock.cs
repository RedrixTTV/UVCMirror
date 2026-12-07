using Microsoft.Win32;

namespace UVCMirror;

/// <summary>
/// The Display page's "passive" mouse block: while UVCMirror is NOT mirroring, keeps the mouse off
/// the displays picked there - typically a capture card's display that is still switched on, so
/// the cursor cannot get lost on a screen nobody is looking at.
///
/// While mirroring it steps aside completely: the mirror's own cursor_block ("Keep the mouse off
/// the target display") is the only blocking then, exactly as before this page existed.
///
/// Owned by the tray for the app's whole life and driven from the UI thread only: the tray's
/// one-second timer, the engine starting or stopping, a change on the Display page, and a change
/// in the display layout. Each of those costs almost nothing - the settings file is re-read only
/// when its time stamp changes, and the displays are enumerated only when the selection or the
/// layout changes. The blocking itself is the same polling <see cref="CursorBlocker"/> the mirror
/// uses, so it holds up no mouse input anywhere.
/// </summary>
internal sealed class PassiveMouseBlock : IDisposable
{
    /// <summary>The one instance, so the Settings window can apply a change at once.</summary>
    public static PassiveMouseBlock? Current { get; private set; }

    private readonly MirrorEngine _engine;
    private readonly CursorBlocker _blocker = new("PassiveCursorLock");
    private DateTime _cfgStamp = DateTime.MinValue;
    private List<string> _keys = new();
    private List<PixelRect>? _rects;   // null = needs working out again
    private string _lastLog = "";
    private IntPtr _exemptWindow;      // the Settings window: its display is never blocked

    /// <summary>
    /// The display this window is on is never blocked, whatever is picked - the mouse must be
    /// able to reach UVCMirror's own window. Follows the window as it moves (the Settings window
    /// calls Update when it changes display). IntPtr.Zero when the window closes.
    /// </summary>
    public void SetExemptWindow(IntPtr hwnd)
    {
        _exemptWindow = hwnd;
        Update();
    }

    public PassiveMouseBlock(MirrorEngine engine)
    {
        _engine = engine;
        Current = this;
        // A monitor plugged in, removed or rearranged moves the rectangles to block.
        SystemEvents.DisplaySettingsChanged += OnDisplaysChanged;
    }

    private void OnDisplaysChanged(object? sender, EventArgs e)
    {
        _rects = null;
        Update();
    }

    /// <summary>Re-check everything now. UI thread only.</summary>
    public void Update()
    {
        try
        {
            ReloadKeysIfChanged();

            if (_engine.IsRunning || _keys.Count == 0)
            {
                if (_blocker.Active) _blocker.Stop();
                Report(_keys.Count == 0 ? "" : "Display page: mouse block paused while mirroring.");
                return;
            }

            if (_rects is null)
            {
                // Windows' full desktop list, not the mirror's capture list: a display can be on
                // the desktop (and so reachable by the mouse) without DXGI reporting it.
                var displays = DesktopMonitors.Enumerate();
                var blocked = displays.Where(d => _keys.Contains(d.Key, StringComparer.OrdinalIgnoreCase)).ToList();
                // Never every display: the mouse has to be able to go somewhere. The page does
                // not allow it either - this covers a display unplugged since.
                _rects = blocked.Count == 0 || blocked.Count >= displays.Count
                    ? new List<PixelRect>()
                    : blocked.Select(d => new PixelRect(d.Left, d.Top, d.Right, d.Bottom)).ToList();
                if (blocked.Count > 0 && blocked.Count >= displays.Count)
                    Report("Display page: every connected display is picked, so the mouse is not blocked anywhere.");
                else if (_rects.Count > 0)
                    Report("Display page: mouse kept off " + string.Join(", ", blocked.Select(d => d.DisplayName)) + " while not mirroring.");
            }

            var active = _rects;
            var exempt = DesktopMonitors.MonitorOfWindow(_exemptWindow);
            if (exempt is { } here) active = _rects.Where(r => r != here).ToList();

            if (active.Count == 0) { if (_blocker.Active) _blocker.Stop(); return; }
            _blocker.Set(active);
        }
        catch (Exception ex)
        {
            Report("Display page: mouse block failed - " + ex.Message);
        }
    }

    private void ReloadKeysIfChanged()
    {
        DateTime stamp;
        try { stamp = File.GetLastWriteTimeUtc(_engine.ConfigPath); } catch { return; }
        if (stamp == _cfgStamp) return;
        _cfgStamp = stamp;
        if (!MirrorConfig.TryLoad(_engine.ConfigPath, out var cfg)) return;   // mid-write: next tick
        var keys = cfg.PassiveBlockKeys ?? new List<string>();
        if (!keys.SequenceEqual(_keys, StringComparer.OrdinalIgnoreCase))
        {
            _keys = keys.ToList();
            _rects = null;
        }
    }

    /// <summary>Log a state once, not on every tick.</summary>
    private void Report(string line)
    {
        if (line == _lastLog) return;
        _lastLog = line;
        if (line.Length > 0) _engine.Log(line);
    }

    public void Dispose()
    {
        SystemEvents.DisplaySettingsChanged -= OnDisplaysChanged;
        _blocker.Stop();
        if (Current == this) Current = null;
    }
}
