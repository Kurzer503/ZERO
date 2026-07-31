using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ZERO.Models;
using ZERO.Rendering;
using ZERO.Services;
using Screen = System.Windows.Forms.Screen;

namespace ZERO.Views;

/// <summary>
/// Style B "Dock Panel" Controller window - full-height, docked flush to the
/// left or right edge of whichever monitor it's currently anchored to,
/// hosting the reticle cycle/editor, opacity, presets, and hotkey settings.
/// Every control here reads/writes through the shared AppState rather than
/// touching ReticleOverlayWindow directly - see AppState's doc comment.
///
/// Docking/dragging: dragging the header detaches the panel into a floating
/// rectangle that follows the cursor; releasing determines the monitor under
/// the cursor and re-docks to that monitor's left or right edge if the
/// cursor was in the outer 20% of that monitor's width, or keeps whatever
/// side it was already docked to if released in the middle 60% (so crossing
/// the centerline alone never flips the side) - confirmed design from Dirk's
/// two follow-up messages on the original "toggle to pick a side" idea.
/// </summary>
public partial class ControllerWindow : Window
{
    private const double DockedWidth = 280;
    private const double FloatingHeight = 480;

    private readonly AppState _state;
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    private bool _dragging;
    private Point _dragOffsetDip;

    // slider ValueChanged fires on every programmatic .Value assignment too,
    // so RefreshEditor() unsubscribes/resubscribes around those assignments
    // to avoid re-entering _state.SetSize/etc. with a value that didn't
    // actually come from the user dragging anything.
    //
    // Starts true (not false): WPF can raise Slider.ValueChanged synchronously
    // from inside InitializeComponent() itself, before a single line of this
    // constructor's own body has run - setting Minimum="0.5" on the Size
    // slider from XAML coerces the still-default Value=0 up to 0.5, which
    // counts as a "change" and fires the handler right then. Without this
    // flag starting true, that handler would call into _state before _state
    // is even assigned (a real crash hit on first launch), and even once
    // that's fixed, it would silently persist the slider's Minimum over
    // whatever was actually loaded from config.json on every single startup.
    private bool _suppressSliderEvents = true;

    public ControllerWindow(AppState state)
    {
        // must be assigned before InitializeComponent() - see the
        // _suppressSliderEvents comment above for why a slider handler can
        // fire mid-parse and dereference _state before this constructor's
        // body would otherwise have reached it.
        _state = state;
        InitializeComponent();

        PreviewSurface.CanvasSizeOverride = null; // scale-to-fit its own 128x128 box

        Topmost = _state.Config.ControllerAlwaysOnTop;

        _state.ReticleChanged += OnReticleChanged;
        _state.PresetsChanged += OnReticleChanged;
        _state.OpacityChanged += OnOpacityChanged;
        _state.ControllerAlwaysOnTopChanged += OnAlwaysOnTopChanged;
        _state.KeybindsChanged += RefreshHotkeys;

        UpdateService.Completed += OnUpdateCheckCompleted;

        CompositionTarget.Rendering += OnRendering;
        Closed += (_, _) =>
        {
            CompositionTarget.Rendering -= OnRendering;
            _state.ReticleChanged -= OnReticleChanged;
            _state.PresetsChanged -= OnReticleChanged;
            _state.OpacityChanged -= OnOpacityChanged;
            _state.ControllerAlwaysOnTopChanged -= OnAlwaysOnTopChanged;
            _state.KeybindsChanged -= RefreshHotkeys;
            UpdateService.Completed -= OnUpdateCheckCompleted;
        };

        Loaded += (_, _) => DockToConfiguredPosition();

        RefreshAll();
        _suppressSliderEvents = false; // real (user-driven) slider input reaches AppState from here on
    }

    /// <summary>Raised on right-click anywhere on the panel background - the
    /// panel itself is the obvious/visible place someone tries first for a
    /// right-click menu, not the tray icon, so App.xaml.cs wires this to open
    /// the exact same menu (Exit, keybinds, Keep Controller on Top, ...) the
    /// tray icon's right-click already opens, rather than building a second
    /// separate menu.</summary>
    public event Action? RightClickRequested;

    private void RootGrid_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        RightClickRequested?.Invoke();
    }

    // ---- public API used by App.xaml.cs ----

    public void ShowController()
    {
        Show();
        Activate();
    }

    public void HideController() => Hide();

    /// <summary>Grays out the panel with an "UPDATING" banner and forces it
    /// visible - called by App.xaml.cs right before ApplyUpdateAsync() starts
    /// downloading, so there's some feedback during the few seconds that
    /// takes even if the Controller happened to be hidden.</summary>
    public void ShowUpdatingOverlay()
    {
        UpdatingOverlay.Visibility = Visibility.Visible;
        ShowController();
    }

    /// <summary>Only used if ApplyUpdateAsync() fails - on success the whole
    /// app closes and relaunches, so this window never gets the chance (or
    /// need) to hide the overlay again.</summary>
    public void HideUpdatingOverlay() => UpdatingOverlay.Visibility = Visibility.Collapsed;

    // ---- live-reload plumbing ----

    private void OnRendering(object? sender, EventArgs e)
    {
        PreviewSurface.TimeMs = _clock.Elapsed.TotalMilliseconds;
        PreviewSurface.InvalidateVisual();
    }

    private void OnReticleChanged() => RefreshEditor();

    private void OnOpacityChanged()
    {
        // deliberately lightweight - only touches the opacity slider/label,
        // never calls RefreshEditor(). This mirrors the exact fix applied to
        // the HTML mockup's "stuck" opacity slider: a full-panel rebuild
        // mid-drag is what caused that bug there. WPF's Slider keeps mouse
        // capture internally regardless of what surrounding controls do, so
        // this isn't strictly required here to avoid a stuck drag the same
        // way - but keeping the update path cheap is still the right call.
        _suppressSliderEvents = true;
        OpacitySlider.Value = _state.Config.Opacity;
        _suppressSliderEvents = false;
        OpacityValueText.Text = $"{_state.Config.Opacity}%";
    }

    private void OnAlwaysOnTopChanged() => Topmost = _state.Config.ControllerAlwaysOnTop;

    private void OnUpdateCheckCompleted(UpdateCheckResult result) => RefreshVersionLine();

    private void RefreshAll()
    {
        RefreshEditor();
        OnOpacityChanged();
        RefreshHotkeys();
        RefreshVersionLine();
    }

    private void RefreshVersionLine()
    {
        var result = UpdateService.LastResult;
        string statusText = result.Status switch
        {
            UpdateStatus.UpToDate => "up to date",
            UpdateStatus.UpdateAvailable => "updating…",
            UpdateStatus.CheckFailed => "update check failed",
            _ => "checking…",
        };
        VersionText.Text = $"v{_state.Config.AppVersion} — {statusText}";
        VersionDot.Fill = result.Status switch
        {
            UpdateStatus.UpdateAvailable => new SolidColorBrush(Color.FromRgb(0xFF, 0xCF, 0x7B)),
            UpdateStatus.CheckFailed => new SolidColorBrush(Color.FromRgb(0xFF, 0x4D, 0x4D)),
            _ => new SolidColorBrush(Color.FromRgb(0x39, 0xFF, 0x14)),
        };
    }

    private void RefreshEditor()
    {
        var cfg = _state.Config;
        var def = _state.CurrentBaseDefinition;
        var ids = _state.CycleIds();
        int idx = ids.IndexOf(cfg.SelectedReticleId);
        if (idx < 0) idx = 0;

        var innerColor = ReticleDrawing.HexToColor(cfg.InnerColor);
        var outerColor = ReticleDrawing.HexToColor(cfg.OuterColor);

        PreviewSurface.ReticleId = def.Id;
        PreviewSurface.Size = cfg.Size;
        PreviewSurface.Inner = cfg.Inner;
        PreviewSurface.Outer = cfg.Outer;
        PreviewSurface.InnerColor = innerColor;
        PreviewSurface.OuterColor = outerColor;
        PreviewSurface.Rotation = cfg.Rotation;

        ReticleNameText.Text = _state.CurrentLabel;
        ReticleIndexText.Text = $"{idx + 1} of {ids.Count}" + (_state.IsCurrentCustom ? " · custom" : "");
        PresetBadgeText.Visibility = _state.IsCurrentCustom ? Visibility.Visible : Visibility.Collapsed;

        string? note = null;
        if (def.InteractivePulse) note = "Click & hold the preview to test the click-pulse glow.";
        else if (def.QuackSound) note = "Click the preview to hear the quack.";
        else if (def.NoColor) note = "Party Dot's color cycles automatically - nothing to pick here.";
        NoteBox.Visibility = note != null ? Visibility.Visible : Visibility.Collapsed;
        NoteText.Text = note ?? "";

        _suppressSliderEvents = true;
        SizeSlider.Value = cfg.Size;
        InnerSlider.Value = cfg.Inner;
        OuterSlider.Value = cfg.Outer;
        _suppressSliderEvents = false;
        SizeValueText.Text = $"{cfg.Size:0.00}×";
        InnerValueText.Text = $"{cfg.Inner:0.00}×";
        OuterValueText.Text = $"{cfg.Outer:0.00}×";

        InnerFieldPanel.IsEnabled = def.HasInner;
        InnerFieldPanel.Opacity = def.HasInner ? 1.0 : 0.35;
        OuterFieldPanel.IsEnabled = def.HasOuter;
        OuterFieldPanel.Opacity = def.HasOuter ? 1.0 : 0.35;

        bool innerColorEnabled = def.HasInner && !def.NoColor;
        bool outerColorEnabled = def.HasOuter && !def.NoColor;
        InnerColorPanel.IsEnabled = innerColorEnabled;
        InnerColorPanel.Opacity = innerColorEnabled ? 1.0 : 0.35;
        OuterColorPanel.IsEnabled = outerColorEnabled;
        OuterColorPanel.Opacity = outerColorEnabled ? 1.0 : 0.35;
        InnerColorSwatch.Background = new SolidColorBrush(innerColor);
        OuterColorSwatch.Background = new SolidColorBrush(outerColor);

        RotateRow.Visibility = def.InteractiveRotate ? Visibility.Visible : Visibility.Collapsed;
        RotationText.Text = $"Rotation: {cfg.Rotation}°";

        RefreshPresetList();
    }

    private void RefreshPresetList()
    {
        PresetListPanel.Children.Clear();

        if (_state.CustomPresets.Count == 0)
        {
            PresetListPanel.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = "No saved presets yet.",
                FontSize = 10,
                FontStyle = FontStyles.Italic,
                Foreground = new SolidColorBrush(Color.FromRgb(0x93, 0x97, 0x9F)),
                Margin = new Thickness(2, 4, 2, 4),
            });
            return;
        }

        string? activeId = _state.IsCurrentCustom
            ? _state.Config.SelectedReticleId.Substring("custom:".Length)
            : null;

        foreach (var kv in _state.CustomPresets)
        {
            var presetId = kv.Key;
            var preset = kv.Value;
            bool active = presetId == activeId;

            var chip = new System.Windows.Controls.Border
            {
                Background = active
                    ? new SolidColorBrush(Color.FromRgb(0x1C, 0x2A, 0x44))
                    : new SolidColorBrush(Color.FromRgb(0x1E, 0x20, 0x25)),
                BorderBrush = active
                    ? new SolidColorBrush(Color.FromRgb(0x5B, 0x9D, 0xFF))
                    : new SolidColorBrush(Color.FromRgb(0x2C, 0x2F, 0x36)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(7, 5, 7, 5),
                Margin = new Thickness(0, 0, 0, 4),
                Cursor = Cursors.Hand,
                Tag = presetId,
            };

            var row = new System.Windows.Controls.Grid();
            row.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = GridLength.Auto });

            var nameText = new System.Windows.Controls.TextBlock
            {
                Text = preset.Name,
                FontSize = 10.5,
                Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xE8, 0xEC)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
            };
            System.Windows.Controls.Grid.SetColumn(nameText, 0);

            var delText = new System.Windows.Controls.TextBlock
            {
                Text = "✕",
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(0x93, 0x97, 0x9F)),
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand,
                Tag = presetId,
            };
            delText.MouseLeftButtonDown += PresetDelete_MouseLeftButtonDown;
            System.Windows.Controls.Grid.SetColumn(delText, 1);

            row.Children.Add(nameText);
            row.Children.Add(delText);
            chip.Child = row;
            chip.MouseLeftButtonDown += PresetChip_MouseLeftButtonDown;

            PresetListPanel.Children.Add(chip);
        }
    }

    private void RefreshHotkeys()
    {
        var ctrlKb = KeybindDefinition.FromConfigString(_state.Config.KeybindController);
        var reticleKb = KeybindDefinition.FromConfigString(_state.Config.KeybindReticle);
        ControllerKeybindText.Text = ctrlKb?.ToDisplayString() ?? "(unset)";
        ReticleKeybindText.Text = reticleKb?.ToDisplayString() ?? "(unset)";
    }

    // ---- reticle cycling / preview interaction ----

    private void PrevButton_Click(object sender, RoutedEventArgs e) => _state.CycleReticle(-1);
    private void NextButton_Click(object sender, RoutedEventArgs e) => _state.CycleReticle(1);

    private void Preview_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        PreviewSurface.MouseDown = true;
        ((UIElement)sender).CaptureMouse();
    }

    private void Preview_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        PreviewSurface.MouseDown = false;
        ((UIElement)sender).ReleaseMouseCapture();
    }

    // ---- sliders ----

    private void SizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressSliderEvents) return;
        SizeValueText.Text = $"{e.NewValue:0.00}×";
        _state.SetSize(e.NewValue);
    }

    private void InnerSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressSliderEvents) return;
        InnerValueText.Text = $"{e.NewValue:0.00}×";
        _state.SetInner(e.NewValue);
    }

    private void OuterSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressSliderEvents) return;
        OuterValueText.Text = $"{e.NewValue:0.00}×";
        _state.SetOuter(e.NewValue);
    }

    private void OpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressSliderEvents) return;
        int pct = (int)Math.Round(e.NewValue);
        OpacityValueText.Text = $"{pct}%";
        _state.SetOpacity(pct);
    }

    // ---- colors / rotation ----

    private void InnerColorSwatch_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var picked = PickColor(_state.Config.InnerColor);
        if (picked != null) _state.SetInnerColor(picked);
    }

    private void OuterColorSwatch_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var picked = PickColor(_state.Config.OuterColor);
        if (picked != null) _state.SetOuterColor(picked);
    }

    private static string? PickColor(string currentHex)
    {
        var current = ReticleDrawing.HexToColor(currentHex);
        using var dlg = new System.Windows.Forms.ColorDialog
        {
            Color = System.Drawing.Color.FromArgb(current.R, current.G, current.B),
            FullOpen = true,
        };
        return dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK
            ? $"#{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}"
            : null;
    }

    private void RotateButton_Click(object sender, RoutedEventArgs e) => _state.Rotate90();

    // ---- presets ----

    private void SavePresetButton_Click(object sender, RoutedEventArgs e)
    {
        _state.SavePreset(PresetNameBox.Text);
        PresetNameBox.Text = "";
    }

    private void PresetChip_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string presetId)
            _state.SelectReticle("custom:" + presetId);
    }

    private void PresetDelete_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true; // stop the click bubbling up to the chip's own load handler
        if (sender is FrameworkElement fe && fe.Tag is string presetId)
            _state.DeletePreset(presetId);
    }

    // ---- hotkeys ----

    private void ChangeControllerKeybind_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new KeybindCaptureWindow(KeybindCaptureWindow.KeybindTarget.Controller) { Owner = this };
        if (dlg.ShowDialog() == true && dlg.Result != null)
            _state.SetControllerKeybind(dlg.Result);
    }

    private void ChangeReticleKeybind_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new KeybindCaptureWindow(KeybindCaptureWindow.KeybindTarget.Reticle) { Owner = this };
        if (dlg.ShowDialog() == true && dlg.Result != null)
            _state.SetReticleKeybind(dlg.Result);
    }

    // ---- drag-to-dock with 20% / 80% dead zone ----

    private void HeaderPanel_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragging = true;
        var cursorDip = CursorToDip();
        _dragOffsetDip = new Point(cursorDip.X - Left, cursorDip.Y - Top);

        // detach into a floating "grabbed" rectangle for the duration of the
        // drag - it re-docks to full monitor height on release
        Height = FloatingHeight;

        HeaderPanel.CaptureMouse();
    }

    private void HeaderPanel_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragging) return;
        var cursorDip = CursorToDip();
        Left = cursorDip.X - _dragOffsetDip.X;
        Top = cursorDip.Y - _dragOffsetDip.Y;
    }

    private void HeaderPanel_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging) return;
        _dragging = false;
        HeaderPanel.ReleaseMouseCapture();

        var cursorPhysical = System.Windows.Forms.Cursor.Position;
        var targetScreen = Screen.FromPoint(cursorPhysical) ?? Screen.PrimaryScreen ?? Screen.AllScreens[0];
        double relX = (cursorPhysical.X - targetScreen.Bounds.Left) / (double)targetScreen.Bounds.Width;

        DockSide side;
        if (relX <= 0.20) side = DockSide.Left;
        else if (relX >= 0.80) side = DockSide.Right;
        else side = _state.Config.ControllerDockSide; // middle 60% - don't flip just from crossing the centerline

        _state.SetDock(side, targetScreen.DeviceName);
        DockToConfiguredPosition();
    }

    /// <summary>Snaps the window to full monitor height along the configured
    /// edge of the configured monitor. Called on load and after every drag
    /// release. NOTE: DPI conversion here mirrors ReticleOverlayWindow's
    /// MoveToScreen - only verified by reading, needs a real multi-monitor,
    /// mixed-DPI Windows machine to confirm.</summary>
    private void DockToConfiguredPosition()
    {
        var screen = FindConfiguredScreen();
        var dpi = VisualTreeHelper.GetDpi(this);
        var bounds = screen.Bounds;

        double dipLeft = bounds.Left / dpi.DpiScaleX;
        double dipTop = bounds.Top / dpi.DpiScaleY;
        double dipWidth = bounds.Width / dpi.DpiScaleX;
        double dipHeight = bounds.Height / dpi.DpiScaleY;

        Width = DockedWidth;
        Height = dipHeight;
        Top = dipTop;
        Left = _state.Config.ControllerDockSide == DockSide.Right
            ? dipLeft + dipWidth - DockedWidth
            : dipLeft;
    }

    private Screen FindConfiguredScreen()
    {
        var name = _state.Config.ControllerDockMonitorDeviceName;
        if (!string.IsNullOrEmpty(name))
        {
            var match = Screen.AllScreens.FirstOrDefault(s => s.DeviceName == name);
            if (match != null) return match;
        }
        return Screen.PrimaryScreen ?? Screen.AllScreens[0];
    }

    private Point CursorToDip()
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        var cursor = System.Windows.Forms.Cursor.Position;
        return new Point(cursor.X / dpi.DpiScaleX, cursor.Y / dpi.DpiScaleY);
    }
}
