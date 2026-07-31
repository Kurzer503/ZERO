using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using ZERO.Models;
using Keys = System.Windows.Forms.Keys;

namespace ZERO.Views;

/// <summary>
/// Modal keybind-capture dialog, shared by both "Set Controller Keybind…"
/// and "Set Reticle Keybind…" (parameterized by Target) - same shared-
/// component approach as the mockup's single modal handling both targets.
/// </summary>
public partial class KeybindCaptureWindow : Window
{
    public enum KeybindTarget { Controller, Reticle }

    public KeybindTarget Target { get; }
    public KeybindDefinition? Result { get; private set; }

    private KeybindDefinition? _captured;

    public KeybindCaptureWindow(KeybindTarget target)
    {
        InitializeComponent();
        Target = target;

        if (target == KeybindTarget.Controller)
        {
            TitleText.Text = "Set Controller Keybind";
            SubText.Text = "Press a key or combination to show/hide the Controller panel (e.g. Ctrl+Shift+X), then Save.";
        }
        else
        {
            TitleText.Text = "Set Reticle Keybind";
            SubText.Text = "Press a key or combination to show/hide the Reticle overlay (e.g. Ctrl+R), then Save.";
        }

        PreviewKeyDown += OnPreviewKeyDown;
        Loaded += (_, _) => Keyboard.Focus(this);
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        e.Handled = true;

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            // modifier alone isn't a complete combo yet - just reflect current held state
            UpdatePreview(BuildFromCurrentState(Keys.None));
            return;
        }

        var vk = KeyInterop.VirtualKeyFromKey(key);
        var winFormsKey = (Keys)vk;
        var kb = BuildFromCurrentState(winFormsKey);
        _captured = kb;
        UpdatePreview(kb);
    }

    private KeybindDefinition BuildFromCurrentState(Keys mainKey) => new()
    {
        Key = mainKey,
        Ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control),
        Alt = Keyboard.Modifiers.HasFlag(ModifierKeys.Alt),
        Shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift),
        Win = Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin),
    };

    private void UpdatePreview(KeybindDefinition kb)
    {
        CaptureLabel.Text = kb.IsSet ? kb.ToDisplayString() : "Press keys…";
        CaptureLabel.Foreground = kb.IsSet
            ? System.Windows.Media.Brushes.White
            : System.Windows.Media.Brushes.Gray;
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (_captured is { IsSet: true })
        {
            Result = _captured;
            DialogResult = true;
        }
        Close();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
