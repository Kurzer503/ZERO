using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using ZERO.Models;
using ZERO.Rendering;
using ZERO.Services;
using ZERO.Views;

namespace ZERO;

/// <summary>
/// Startup wiring: loads config, builds AppState, constructs the overlay +
/// Controller windows, starts the three Win32 hook services, builds the tray
/// icon + custom flat right-click menu, and kicks off the one-and-only
/// update check. ShutdownMode is OnExplicitShutdown (see App.xaml) - nothing
/// but the tray menu's Exit item ever calls Shutdown().
///
/// NOTE: WPF + WinForms interop types with the same short name (Application,
/// MenuItem, ContextMenu, ...) exist in both System.Windows and
/// System.Windows.Forms, which this project references simultaneously
/// (UseWindowsForms=true, for ColorDialog). Every WinForms/GDI+ type below is
/// therefore fully-qualified rather than pulled in via a bare
/// "using System.Windows.Forms;" - same reasoning as the Keys/Screen aliases
/// already used in KeybindCaptureWindow.xaml.cs and ReticleOverlayWindow.xaml.cs.
/// </summary>
public partial class App : Application
{
    private AppState? _state;
    private HotkeyService? _hotkeyService;
    private MouseHookService? _mouseHookService;
    private MonitorService? _monitorService;
    private ReticleOverlayWindow? _overlayWindow;
    private ControllerWindow? _controllerWindow;

    private System.Windows.Forms.NotifyIcon? _trayIcon;
    private Window? _trayAnchor; // invisible 1x1 window purely so the WPF ContextMenu below has a visual-tree owner to attach to - NotifyIcon only understands WinForms menus natively
    private System.Windows.Controls.ContextMenu? _trayMenu;
    private System.Windows.Controls.MenuItem? _showHideControllerItem;
    private System.Windows.Controls.MenuItem? _showHideReticleItem;
    private System.Windows.Controls.MenuItem? _alwaysOnTopItem;

    private MediaPlayer? _quackPlayer;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        InstallCrashLogging();
        LogService.Info("ZERO starting up.");

        var config = ConfigService.Load();
        ReadmeService.WriteReadme(config.AppVersion);
        _state = new AppState(config);

        _overlayWindow = new ReticleOverlayWindow();
        _controllerWindow = new ControllerWindow(_state);

        WireLiveReload();

        _overlayWindow.UpdateReticle(
            _state.CurrentBaseDefinition.Id, config.Size, config.Inner, config.Outer,
            ReticleDrawing.HexToColor(config.InnerColor), ReticleDrawing.HexToColor(config.OuterColor), config.Rotation);
        _overlayWindow.SetOpacity(config.Opacity);
        _overlayWindow.SetReticleVisible(config.ReticleVisible);
        _overlayWindow.Show();

        // Controller starts visible too, not just reachable via keybind -
        // otherwise a first launch shows nothing but the reticle dot with no
        // obvious way in until you already know the keybind. The Reticle
        // keybind still toggles it like normal from here on.
        _controllerWindow.ShowController();

        _monitorService = new MonitorService();
        _monitorService.ActiveScreenChanged += screen => Dispatcher.Invoke(() => _overlayWindow.MoveToScreen(screen));
        _monitorService.Start();
        _overlayWindow.MoveToScreen(_monitorService.ActiveScreen);

        var controllerKb = KeybindDefinition.FromConfigString(config.KeybindController)
            ?? KeybindDefinition.Default(System.Windows.Forms.Keys.Tab);
        var reticleKb = KeybindDefinition.FromConfigString(config.KeybindReticle)
            ?? KeybindDefinition.Default(System.Windows.Forms.Keys.R, ctrl: true);

        _hotkeyService = new HotkeyService(controllerKb, reticleKb);
        _state.KeybindsChanged += () =>
        {
            var ctrlKb = KeybindDefinition.FromConfigString(_state.Config.KeybindController);
            var retKb = KeybindDefinition.FromConfigString(_state.Config.KeybindReticle);
            if (ctrlKb != null) _hotkeyService.ControllerKeybind = ctrlKb;
            if (retKb != null) _hotkeyService.ReticleKeybind = retKb;
            UpdateTrayMenuState();
        };
        _hotkeyService.ControllerToggleRequested += () => Dispatcher.Invoke(ToggleController);
        _hotkeyService.ReticleToggleRequested += () => Dispatcher.Invoke(ToggleReticle);
        _hotkeyService.Start();

        _mouseHookService = new MouseHookService();
        _mouseHookService.LeftButtonDown += (_, _) => Dispatcher.Invoke(OnLeftButtonDown);
        _mouseHookService.LeftButtonUp += () => Dispatcher.Invoke(() => _overlayWindow.SetMouseDown(false));
        _mouseHookService.Start();

        CreateTrayIcon();

        _ = RunStartupUpdateCheckAsync(config.AppVersion);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _trayIcon?.Dispose();
        _hotkeyService?.Dispose();
        _mouseHookService?.Dispose();
        _monitorService?.Dispose();
        base.OnExit(e);
    }

    /// <summary>
    /// Makes sure a real crash actually leaves a trace in widget.log rather
    /// than just vanishing (or popping the default Windows "stopped working"
    /// dialog with nothing useful captured). Covers the three places an
    /// exception can escape unnoticed in a WPF app: the UI thread's own
    /// dispatcher loop, any other thread (the low-level keyboard/mouse hook
    /// callbacks run on their own thread, not the UI thread), and a Task
    /// whose exception nobody awaited (e.g. a stray await-less call). None of
    /// these handlers swallow the crash or try to keep the app limping along
    /// in a broken state - they only log first, so if/when this does crash
    /// during testing, widget.log next to the exe will have the real
    /// exception and stack trace instead of nothing.
    /// </summary>
    private static void InstallCrashLogging()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
                LogService.Error("UNHANDLED EXCEPTION - app is about to crash", ex);
            else
                LogService.Error($"UNHANDLED EXCEPTION (non-Exception object): {args.ExceptionObject}");
        };

        Current.DispatcherUnhandledException += (_, args) =>
        {
            LogService.Error("UNHANDLED EXCEPTION on the UI thread", args.Exception);
            // deliberately NOT setting args.Handled = true - swallowing it
            // here would leave the app running in a state nobody's verified
            // is safe; this handler exists purely to guarantee it's logged
            // before Windows does whatever it does with the crash.
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            LogService.Error("Unobserved Task exception (a background await was never awaited/checked)", args.Exception);
            args.SetObserved();
        };
    }

    // ---- live-reload: AppState changes -> the actual overlay window ----

    private void WireLiveReload()
    {
        _state!.ReticleChanged += () =>
        {
            var cfg = _state.Config;
            _overlayWindow!.UpdateReticle(
                _state.CurrentBaseDefinition.Id, cfg.Size, cfg.Inner, cfg.Outer,
                ReticleDrawing.HexToColor(cfg.InnerColor), ReticleDrawing.HexToColor(cfg.OuterColor), cfg.Rotation);
        };
        _state.OpacityChanged += () => _overlayWindow!.SetOpacity(_state.Config.Opacity);
        _state.ReticleVisibleChanged += () =>
        {
            _overlayWindow!.SetReticleVisible(_state.Config.ReticleVisible);
            UpdateTrayMenuState();
        };
        _state.ControllerAlwaysOnTopChanged += UpdateTrayMenuState;
    }

    private void OnLeftButtonDown()
    {
        _overlayWindow!.SetMouseDown(true);
        if (_state!.CurrentBaseDefinition.QuackSound) PlayQuack();
    }

    private void PlayQuack()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Resources", "duck.mp3");
            if (!File.Exists(path)) return;
            _quackPlayer ??= new MediaPlayer();
            _quackPlayer.Open(new Uri(path, UriKind.Absolute));
            _quackPlayer.Position = TimeSpan.Zero;
            _quackPlayer.Play();
        }
        catch (Exception ex)
        {
            LogService.Warn($"Failed to play quack sound: {ex.Message}");
        }
    }

    // ---- Controller / Reticle toggling (shared by hotkeys + tray menu) ----

    private void ToggleController()
    {
        if (_controllerWindow!.IsVisible) _controllerWindow.HideController();
        else _controllerWindow.ShowController();
        UpdateTrayMenuState();
    }

    private void ToggleReticle() => _state!.SetReticleVisible(!_state.Config.ReticleVisible);

    private void OpenKeybindCapture(KeybindCaptureWindow.KeybindTarget target)
    {
        var dlg = new KeybindCaptureWindow(target);
        if (dlg.ShowDialog() == true && dlg.Result != null)
        {
            if (target == KeybindCaptureWindow.KeybindTarget.Controller)
                _state!.SetControllerKeybind(dlg.Result);
            else
                _state!.SetReticleKeybind(dlg.Result);
        }
    }

    // ---- tray icon + custom flat context menu ----
    // NotifyIcon only understands WinForms menus, so the WPF ContextMenu
    // (styled with ZeroContextMenuStyle/ZeroMenuItemStyle from
    // Styles/ContextMenuStyles.xaml) is opened manually, anchored to a tiny
    // invisible WPF window, positioned at the cursor on right-click. This
    // interop pattern is standard but genuinely untested here - it's the one
    // piece of this app most worth checking first on the real machine if the
    // right-click menu misbehaves (doesn't appear, doesn't auto-dismiss, etc).

    private void CreateTrayIcon()
    {
        _trayAnchor = new Window
        {
            Width = 1,
            Height = 1,
            WindowStyle = WindowStyle.None,
            ShowInTaskbar = false,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            Left = -10000,
            Top = -10000,
            ShowActivated = false,
        };
        _trayAnchor.Show();

        _trayMenu = new System.Windows.Controls.ContextMenu
        {
            Style = (Style)this.FindResource("ZeroContextMenuStyle"),
            PlacementTarget = _trayAnchor,
            Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint,
            StaysOpen = false,
        };

        var itemStyle = (Style)this.FindResource("ZeroMenuItemStyle");
        var sepStyle = (Style)this.FindResource("ZeroSeparatorStyle");

        _showHideControllerItem = new System.Windows.Controls.MenuItem { Style = itemStyle };
        _showHideControllerItem.Click += (_, _) => ToggleController();
        _trayMenu.Items.Add(_showHideControllerItem);

        _showHideReticleItem = new System.Windows.Controls.MenuItem { Style = itemStyle };
        _showHideReticleItem.Click += (_, _) => ToggleReticle();
        _trayMenu.Items.Add(_showHideReticleItem);

        _trayMenu.Items.Add(new System.Windows.Controls.Separator { Style = sepStyle });

        var setControllerKeybindItem = new System.Windows.Controls.MenuItem { Header = "Set Controller Keybind…", Style = itemStyle };
        setControllerKeybindItem.Click += (_, _) => OpenKeybindCapture(KeybindCaptureWindow.KeybindTarget.Controller);
        _trayMenu.Items.Add(setControllerKeybindItem);

        var setReticleKeybindItem = new System.Windows.Controls.MenuItem { Header = "Set Reticle Keybind…", Style = itemStyle };
        setReticleKeybindItem.Click += (_, _) => OpenKeybindCapture(KeybindCaptureWindow.KeybindTarget.Reticle);
        _trayMenu.Items.Add(setReticleKeybindItem);

        _trayMenu.Items.Add(new System.Windows.Controls.Separator { Style = sepStyle });

        _alwaysOnTopItem = new System.Windows.Controls.MenuItem { Header = "Keep Controller on Top", IsCheckable = true, Style = itemStyle };
        _alwaysOnTopItem.Click += (_, _) => _state!.SetControllerAlwaysOnTop(_alwaysOnTopItem.IsChecked);
        _trayMenu.Items.Add(_alwaysOnTopItem);

        _trayMenu.Items.Add(new System.Windows.Controls.Separator { Style = sepStyle });

        var exitItem = new System.Windows.Controls.MenuItem { Header = "Exit", Style = itemStyle };
        exitItem.Click += (_, _) => Shutdown();
        _trayMenu.Items.Add(exitItem);

        UpdateTrayMenuState();

        _trayIcon = new System.Windows.Forms.NotifyIcon
        {
            Icon = LoadTrayIcon(),
            Visible = true,
            Text = "ZERO",
        };
        _trayIcon.MouseUp += (_, args) =>
        {
            if (args.Button == System.Windows.Forms.MouseButtons.Right)
            {
                OpenTrayContextMenu();
            }
            else if (args.Button == System.Windows.Forms.MouseButtons.Left)
            {
                ToggleController();
            }
        };

        // The Controller panel itself is the obvious place to try right-
        // clicking for the menu (Exit, keybinds, ...) - it's right there and
        // visible, unlike the tray icon which can be tucked in the overflow
        // tray. Both paths open the exact same menu instance rather than
        // building/maintaining two.
        _controllerWindow!.RightClickRequested += OpenTrayContextMenu;
    }

    private void OpenTrayContextMenu()
    {
        if (_trayMenu == null || _trayAnchor == null) return;
        UpdateTrayMenuState();
        _trayAnchor.Activate(); // gives the popup an active window to dismiss against
        _trayMenu.IsOpen = true;
    }

    private static System.Drawing.Icon LoadTrayIcon()
    {
        // Pulled straight from the running exe (ApplicationIcon embeds
        // Resources/AppIcon.ico into it at build time) rather than reading
        // Resources/AppIcon.ico as a loose file at runtime, since that file
        // is compiled in as a WPF pack Resource, not copied to the output
        // folder the way duck.mp3 is.
        try
        {
            var exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName;
            if (!string.IsNullOrEmpty(exePath))
            {
                var icon = System.Drawing.Icon.ExtractAssociatedIcon(exePath);
                if (icon != null) return icon;
            }
        }
        catch (Exception ex)
        {
            LogService.Warn($"Failed to extract tray icon from the running exe: {ex.Message}");
        }
        return System.Drawing.SystemIcons.Application;
    }

    private void UpdateTrayMenuState()
    {
        if (_showHideControllerItem == null || _showHideReticleItem == null || _alwaysOnTopItem == null || _state == null)
            return;

        bool controllerVisible = _controllerWindow?.IsVisible ?? false;
        _showHideControllerItem.Header = controllerVisible ? "Hide Controller" : "Show Controller";
        _showHideControllerItem.InputGestureText = KeybindDefinition.FromConfigString(_state.Config.KeybindController)?.ToDisplayString() ?? "";

        _showHideReticleItem.Header = _state.Config.ReticleVisible ? "Hide Reticle" : "Show Reticle";
        _showHideReticleItem.InputGestureText = KeybindDefinition.FromConfigString(_state.Config.KeybindReticle)?.ToDisplayString() ?? "";

        _alwaysOnTopItem.IsChecked = _state.Config.ControllerAlwaysOnTop;
    }

    // ---- the one and only update check, plus fully-automatic apply ----
    // Per Dirk: no manual "check for updates" anywhere, and when an update IS
    // found it applies itself with no prompt - the Controller panel just
    // grays out with an "UPDATING" banner (ControllerWindow.ShowUpdatingOverlay)
    // while the new build downloads, then the app closes and the swapped-in
    // build relaunches itself (UpdateService.ApplyUpdateAsync).

    private async Task RunStartupUpdateCheckAsync(string currentVersion)
    {
        await UpdateService.CheckOnceAsync(currentVersion);

        if (UpdateService.LastResult.Status != UpdateStatus.UpdateAvailable) return;

        await Dispatcher.InvokeAsync(() => _controllerWindow!.ShowUpdatingOverlay());
        bool started = await UpdateService.ApplyUpdateAsync();

        if (started)
        {
            await Dispatcher.InvokeAsync(Shutdown);
        }
        else
        {
            // download/apply failed - keep running the current build silently;
            // there's no manual retry UI, so it'll just try again next launch
            await Dispatcher.InvokeAsync(() => _controllerWindow!.HideUpdatingOverlay());
        }
    }
}
