using System.Windows;
using System.Windows.Input;
using WindowsMetrics.Models.Input;
using WindowsMetrics.Models.Localization;
using WindowsMetrics.ViewModels.Settings;
// Both WPF and WinForms are referenced.
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MessageBox = System.Windows.MessageBox;

namespace WindowsMetrics.Views.Settings;

public partial class HotkeyDialog : Window
{
    private readonly HotkeyEditViewModel _viewModel;

    public HotkeyDialog(HotkeyEditViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        MaxHeight = SystemParameters.WorkArea.Height;
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.TryAccept(out string? error))
        {
            DialogResult = true;
            return;
        }
        MessageBox.Show(this, error, UiStrings.Settings_Title);
    }

    private void Shortcut_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        Key key = e.Key switch
        {
            Key.System => e.SystemKey,
            Key.ImeProcessed => e.ImeProcessedKey,
            _ => e.Key,
        };

        // Tab and Esc keep their usual meaning in the dialog.
        if (key is Key.Tab or Key.Escape)
        {
            return;
        }

        e.Handled = true;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
            or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin)
        {
            return;
        }

        _viewModel.RecordShortcut(KeyInterop.VirtualKeyFromKey(key), HeldModifiers());
    }

    private static int HeldModifiers()
    {
        ModifierKeys held = Keyboard.Modifiers;
        int modifiers = 0;
        if (held.HasFlag(ModifierKeys.Control))
        {
            modifiers |= ModifierFlags.Control;
        }
        if (held.HasFlag(ModifierKeys.Alt))
        {
            modifiers |= ModifierFlags.Alt;
        }
        if (held.HasFlag(ModifierKeys.Shift))
        {
            modifiers |= ModifierFlags.Shift;
        }

        // Keyboard.Modifiers does not report the Windows key reliably.
        if (Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin))
        {
            modifiers |= ModifierFlags.Win;
        }
        return modifiers;
    }
}
