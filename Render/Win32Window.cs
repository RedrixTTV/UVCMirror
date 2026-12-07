using System.Runtime.InteropServices;

namespace UVCMirror;

/// <summary>
/// Minimal Win32 window (no WinForms/WPF): borderless, topmost and covering one display
/// exactly, which is the only shape either remaining output mode needs. Provides the HWND for
/// the DXGI swap chain and pumps the message loop.
/// </summary>
public sealed class Win32Window
{
    public IntPtr Hwnd { get; private set; }
    public bool Running { get; private set; } = true;

    // Window class WndProc: registered ONCE per process, with the function pointer pointing at a
    // STATIC delegate that is rooted in a static field for the whole process lifetime, so the GC
    // can never collect it. Two previously latent crash causes are gone with it (fix in v1.3.1):
    //  (1) the delegate used to be an INSTANCE field, so window and delegate formed a
    //      self-referential, collectable cycle; if it was collected mid-DispatchMessage (the JIT
    //      keeps "this" alive no longer than needed), Windows called a dead delegate and the CLR
    //      FailFast-ed with "callback on a garbage collected delegate" - a hard process death with
    //      NO log line.
    //  (2) RegisterClassEx was retried for every window and silently failed from the second one on
    //      (the class already exists), so ALL windows shared the FIRST window's delegate; once that
    //      instance ended after a reinit, the class pointer dangled for every later window.
    // Solution: one process-wide static WndProc that dispatches by HWND to the right window
    // instance (an unknown HWND goes to DefWindowProc, so nothing is ever called on something dead).
    private static readonly WndProcDelegate s_wndProc = StaticWndProc;
    private static readonly object s_lock = new();
    private static readonly Dictionary<IntPtr, Win32Window> s_windows = new();
    private static bool s_classRegistered;
    private const string ClassName = "UVCMirrorWindowClass";

    // -- Cursor lock (cursor_block) --------------------------------------
    // Keeps the cursor out of the target display's rectangle, so it cannot be lost into a
    // capture card. The same blocker the Display page uses when not mirroring.
    private readonly CursorBlocker _blocker = new("MirrorCursorLock");

    public Win32Window(string title, int x, int y, int width, int height, bool noRedirection = false)
    {
        // Register the class only ONCE per process (static WndProc, see the field comment above).
        lock (s_lock)
        {
            if (!s_classRegistered)
            {
                var wc = new WNDCLASSEX
                {
                    cbSize = Marshal.SizeOf<WNDCLASSEX>(),
                    style = 0x0002 | 0x0001, // CS_HREDRAW | CS_VREDRAW
                    lpfnWndProc = Marshal.GetFunctionPointerForDelegate(s_wndProc),
                    hInstance = GetModuleHandle(null),
                    hCursor = LoadCursor(IntPtr.Zero, 32512), // IDC_ARROW
                    hbrBackground = IntPtr.Zero,
                    lpszClassName = ClassName,
                };
                RegisterClassEx(ref wc);
                s_classRegistered = true;
            }
        }

        // WS_POPUP: no border, no caption, nothing to subtract from the target display, so the
        // window covers the output exactly.
        uint style = 0x80000000; // WS_POPUP
        // WS_EX_NOACTIVATE is the important one. Without it, creating and showing a topmost
        // window ACTIVATES it - so starting the mirror, or rebuilding it after a reinit, takes
        // focus away from whatever is running on the source display. A full-screen game losing
        // focus is not a small event: it can drop out of its own full-screen presentation path,
        // or minimise outright. That alone looks exactly like "harsh frame drops when the
        // mirror is on". The cost is that the window can no longer take keyboard focus, so the
        // Escape key below never reaches it - stopping is done from the tray icon instead.
        uint exStyle = 0x00000008u   // WS_EX_TOPMOST
                     | 0x08000000u; // WS_EX_NOACTIVATE
        // WS_EX_NOREDIRECTIONBITMAP (opt-in): dwm.exe allocates no window-sized redirection
        // surface for this window. Everything it shows comes through the flip-model swap chain,
        // which never uses that surface, so it is memory held for nothing - but the documented
        // pairing for the flag is DirectComposition rather than a plain window swap chain, so
        // it stays a setting rather than the default.
        if (noRedirection) exStyle |= 0x00200000u;

        Hwnd = CreateWindowEx(
            exStyle, ClassName, title, style,
            x, y, width, height,
            IntPtr.Zero, IntPtr.Zero, GetModuleHandle(null), IntPtr.Zero);
        if (Hwnd != IntPtr.Zero) { lock (s_lock) s_windows[Hwnd] = this; }

        // No show/hide animation. By default Windows fades a new top-level window in and out,
        // which is dwm.exe compositing extra frames on the GPU driving the capture card every
        // time the mirror starts, stops or recovers - and a visible fade on the stream. Set
        // before the window is shown, so the very first appearance is instant too. Best effort:
        // if it is refused, the window simply animates as before.
        if (Hwnd != IntPtr.Zero)
        {
            int on = 1;
            try { DwmSetWindowAttribute(Hwnd, 3 /*DWMWA_TRANSITIONS_FORCEDISABLED*/, ref on, sizeof(int)); }
            catch { }
        }

        ShowWindow(Hwnd, 4 /*SW_SHOWNOACTIVATE*/);
        UpdateWindow(Hwnd);
    }

    /// <summary>Process all pending messages without blocking.</summary>
    public void PumpMessages()
    {
        while (PeekMessage(out var msg, IntPtr.Zero, 0, 0, 1 /*PM_REMOVE*/))
        {
            if (msg.message == 0x0012 /*WM_QUIT*/) { Running = false; break; }
            TranslateMessage(ref msg);
            DispatchMessage(ref msg);
        }
    }

    /// <summary>
    /// Destroy the window explicitly. Needed for the reinit BETWEEN render sessions: the render
    /// thread does NOT end there (it rebuilds the chain), so the old HWND would otherwise stay on
    /// the target display as a topmost ghost window while the new one opens behind it.
    /// Must run on the creating thread (= the render thread).
    /// </summary>
    public void Destroy()
    {
        DisableCursorBlock();
        var h = Hwnd;
        Hwnd = IntPtr.Zero;
        if (h != IntPtr.Zero)
        {
            lock (s_lock) s_windows.Remove(h);
            DestroyWindow(h); // synchronous -> WM_DESTROY -> PostQuitMessage(0)
        }
        // Drain the WM_QUIT posted by WM_DESTROY (and any remaining messages) on this thread,
        // otherwise it would end the fresh session immediately at the next PumpMessages.
        while (PeekMessage(out _, IntPtr.Zero, 0, 0, 1 /*PM_REMOVE*/)) { }
        Running = false;
    }

    /// <summary>Keep the cursor out of the rectangle (l,t,r,b in screen coordinates).
    /// See <see cref="CursorBlocker"/> for how - and why it polls rather than hooks.</summary>
    public void EnableCursorBlock(int l, int t, int r, int b)
        => _blocker.Set(new[] { new PixelRect(l, t, r, b) });

    public void DisableCursorBlock() => _blocker.Stop();

    // Process-wide dispatcher: finds the instance for the HWND and passes the message on. An
    // unknown HWND (e.g. a leftover message after Destroy) goes to DefWindowProc, never to something dead.
    private static IntPtr StaticWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        Win32Window? self;
        lock (s_lock) s_windows.TryGetValue(hWnd, out self);
        return self != null
            ? self.InstanceWndProc(hWnd, msg, wParam, lParam)
            : DefWindowProc(hWnd, msg, wParam, lParam);
    }

    private IntPtr InstanceWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        switch (msg)
        {
            case 0x0010: // WM_CLOSE
                Running = false;
                DestroyWindow(hWnd);
                return IntPtr.Zero;
            case 0x0002: // WM_DESTROY
                Running = false;
                lock (s_lock) s_windows.Remove(hWnd);
                DisableCursorBlock();
                PostQuitMessage(0);
                return IntPtr.Zero;
        }
        return DefWindowProc(hWnd, msg, wParam, lParam);
    }

    // -- P/Invoke ---------------------------------------------------------
    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);


    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);



    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEX
    {
        public int cbSize;
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        [MarshalAs(UnmanagedType.LPWStr)] public string? lpszMenuName;
        [MarshalAs(UnmanagedType.LPWStr)] public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int pt_x;
        public int pt_y;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern ushort RegisterClassEx(ref WNDCLASSEX lpwcx);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateWindowEx(uint dwExStyle, string lpClassName, string lpWindowName, uint dwStyle, int X, int Y, int nWidth, int nHeight, IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] private static extern bool UpdateWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern void PostQuitMessage(int nExitCode);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool PeekMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);
    [DllImport("user32.dll")] private static extern bool TranslateMessage(ref MSG lpMsg);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr DispatchMessage(ref MSG lpMsg);
    [DllImport("user32.dll")] private static extern IntPtr LoadCursor(IntPtr hInstance, int lpCursorName);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? lpModuleName);
}
