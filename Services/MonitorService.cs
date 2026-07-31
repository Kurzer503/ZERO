using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ZERO.Services;

/// <summary>
/// Tracks which monitor is "active" (where the Reticle overlay and Controller
/// panel should live) using the foreground-window method Dirk picked over
/// mouse-cursor tracking (see v0.0.1 handoff's open question - now resolved):
/// whichever monitor the current foreground/focused window is on is the
/// active one. Uses SetWinEventHook(EVENT_SYSTEM_FOREGROUND) rather than
/// polling, so it reacts the instant the user alt-tabs into (or clicks) a
/// different window.
///
/// Deliberately ignores foreground-window changes where the new foreground
/// window belongs to ZERO's own process - opening the Controller (or the
/// keybind-capture modal) must never "steal" the active monitor away from
/// whatever game the user was actually centered on.
/// </summary>
public sealed class MonitorService : IDisposable
{
    private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    private const uint WINEVENT_OUTOFCONTEXT = 0x0000;

    private delegate void WinEventDelegate(nint hWinEventHook, uint eventType, nint hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

    [DllImport("user32.dll")]
    private static extern nint SetWinEventHook(uint eventMin, uint eventMax, nint hmodWinEventProc, WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool UnhookWinEvent(nint hWinEventHook);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    private nint _hookHandle;
    private readonly WinEventDelegate _proc;
    private readonly uint _ownProcessId = (uint)Environment.ProcessId;

    public Screen ActiveScreen { get; private set; } = Screen.PrimaryScreen ?? Screen.AllScreens[0];

    public event Action<Screen>? ActiveScreenChanged;

    public MonitorService()
    {
        _proc = OnForegroundChanged;
    }

    public void Start()
    {
        if (_hookHandle != nint.Zero) return;
        _hookHandle = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, nint.Zero, _proc, 0, 0, WINEVENT_OUTOFCONTEXT);
        if (_hookHandle == nint.Zero)
        {
            LogService.Error("MonitorService: SetWinEventHook failed - active-monitor tracking will stay on the primary monitor only.");
        }
        else
        {
            LogService.Info("MonitorService: foreground-window hook installed.");
        }

        // seed with whatever's foreground right now
        UpdateFromForegroundWindow(GetForegroundWindow());
    }

    private void OnForegroundChanged(nint hWinEventHook, uint eventType, nint hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
    {
        UpdateFromForegroundWindow(hwnd);
    }

    private void UpdateFromForegroundWindow(nint hwnd)
    {
        if (hwnd == nint.Zero) return;

        GetWindowThreadProcessId(hwnd, out var ownerPid);
        if (ownerPid == _ownProcessId)
        {
            // ignore - the Controller/keybind-capture window becoming
            // foreground should not move the "active" monitor
            return;
        }

        try
        {
            var screen = Screen.FromHandle(hwnd);
            if (!ScreensEqual(screen, ActiveScreen))
            {
                ActiveScreen = screen;
                ActiveScreenChanged?.Invoke(screen);
            }
        }
        catch (Exception ex)
        {
            LogService.Warn($"MonitorService: failed to resolve screen for foreground window: {ex.Message}");
        }
    }

    private static bool ScreensEqual(Screen a, Screen b) => a.DeviceName == b.DeviceName;

    public void Dispose()
    {
        if (_hookHandle != nint.Zero)
        {
            UnhookWinEvent(_hookHandle);
            _hookHandle = nint.Zero;
        }
    }
}
