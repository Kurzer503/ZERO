using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Screen = System.Windows.Forms.Screen;

namespace ZERO.Views;

/// <summary>
/// The full-screen, per-monitor, click-through, always-topmost window that
/// draws the live reticle. Re-positioned onto whichever monitor
/// MonitorService says is active; content redrawn continuously via
/// CompositionTarget.Rendering so slider/color changes in the Controller
/// (and Party Dot's animation, and Hit Marker's click-pulse) all show up
/// live with no explicit "reload" step - confirmed behavior from the
/// Controller+editor mockup, see v0.0.1 handoff.
/// </summary>
public partial class ReticleOverlayWindow : Window
{
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_LAYERED = 0x00080000;
    private const int WS_EX_TOOLWINDOW = 0x00000080; // keeps it out of Alt-Tab

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(nint hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(nint hWnd, int nIndex, int dwNewLong);

    private readonly Stopwatch _clock = Stopwatch.StartNew();

    public ReticleOverlayWindow()
    {
        InitializeComponent();
        // fixed real-world size regardless of monitor resolution - see
        // ReticleSurface's CanvasSizeOverride doc comment
        Surface.CanvasSizeOverride = ReticleSurface.ReferenceCanvasSize;
        CompositionTarget.Rendering += OnRendering;
        Closed += (_, _) => CompositionTarget.Rendering -= OnRendering;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var hwnd = new WindowInteropHelper(this).Handle;
        int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
        SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_TOOLWINDOW);
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        Surface.TimeMs = _clock.Elapsed.TotalMilliseconds;
        Surface.InvalidateVisual();
    }

    /// <summary>Repositions this window to fully cover the given screen,
    /// converting the screen's physical-pixel bounds into WPF device-
    /// independent units using this window's own DPI scale. NOTE: only
    /// verified by reading, never run on real Windows/real DPI settings from
    /// this sandbox - if the overlay is misaligned on a scaled-DPI monitor,
    /// start here.</summary>
    public void MoveToScreen(Screen screen)
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        var bounds = screen.Bounds;
        Left = bounds.Left / dpi.DpiScaleX;
        Top = bounds.Top / dpi.DpiScaleY;
        Width = bounds.Width / dpi.DpiScaleX;
        Height = bounds.Height / dpi.DpiScaleY;
    }

    public void UpdateReticle(string reticleId, double size, double inner, double outer, Color innerColor, Color outerColor, int rotation)
    {
        Surface.ReticleId = reticleId;
        Surface.Size = size;
        Surface.Inner = inner;
        Surface.Outer = outer;
        Surface.InnerColor = innerColor;
        Surface.OuterColor = outerColor;
        Surface.Rotation = rotation;
    }

    public void SetOpacity(int opacityPercent) => Opacity = Math.Clamp(opacityPercent, 10, 100) / 100.0;

    public void SetReticleVisible(bool visible) => Surface.ReticleVisible = visible;

    public void SetMouseDown(bool down) => Surface.MouseDown = down;
}
