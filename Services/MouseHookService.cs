using System.Runtime.InteropServices;

namespace ZERO.Services;

/// <summary>
/// Global low-level mouse hook (WH_MOUSE_LL) used purely to detect "the user
/// clicked" anywhere on screen - drives Hit Marker's click-pulse glow and
/// Bass's Folly's quack. Explicitly NOT reading game memory or trying to
/// determine "did that shot hit" - Dirk ruled that out as cheat-adjacent and
/// out of scope early in this project's design (see handoff). This only ever
/// answers "is the left mouse button currently held," nothing more.
/// </summary>
public sealed class MouseHookService : IDisposable
{
    private const int WH_MOUSE_LL = 14;
    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_LBUTTONUP = 0x0202;

    private delegate nint LowLevelMouseProc(int nCode, nint wParam, nint lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, nint hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(nint hhk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint CallNextHookEx(nint hhk, int nCode, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int x; public int y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSLLHOOKSTRUCT
    {
        public POINT pt;
        public uint mouseData;
        public uint flags;
        public uint time;
        public nint dwExtraInfo;
    }

    private nint _hookHandle;
    private readonly LowLevelMouseProc _proc;

    public bool IsLeftButtonDown { get; private set; }

    /// <summary>Screen-space coordinates of the click, so callers (the overlay
    /// window) can ignore clicks that land inside the Controller panel rather
    /// than treating everything as "firing."</summary>
    public event Action<int, int>? LeftButtonDown;
    public event Action? LeftButtonUp;

    public MouseHookService()
    {
        _proc = HookCallback;
    }

    public void Start()
    {
        if (_hookHandle != nint.Zero) return;
        // hMod = NULL - see the matching comment in HotkeyService.Start();
        // same reasoning (same-process hook procedure + avoids the IL3002
        // single-file-publish GetHINSTANCE pitfall).
        _hookHandle = SetWindowsHookEx(WH_MOUSE_LL, _proc, nint.Zero, 0);
        if (_hookHandle == nint.Zero)
        {
            LogService.Error($"MouseHookService: SetWindowsHookEx failed (Win32 error {Marshal.GetLastWin32Error()}).");
        }
        else
        {
            LogService.Info("MouseHookService: mouse hook installed.");
        }
    }

    private nint HookCallback(int nCode, nint wParam, nint lParam)
    {
        if (nCode >= 0)
        {
            if (wParam == WM_LBUTTONDOWN)
            {
                var data = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                IsLeftButtonDown = true;
                LeftButtonDown?.Invoke(data.pt.x, data.pt.y);
            }
            else if (wParam == WM_LBUTTONUP)
            {
                IsLeftButtonDown = false;
                LeftButtonUp?.Invoke();
            }
        }
        return CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_hookHandle != nint.Zero)
        {
            UnhookWindowsHookEx(_hookHandle);
            _hookHandle = nint.Zero;
        }
    }
}
