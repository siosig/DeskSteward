namespace DeskSteward.DependencySetup;

internal static class MessageDialog
{
    public static void Show(string title, string text, bool isError) =>
        _ = NativeMethods.MessageBoxW(
            0,
            text,
            title,
            // Without these the box can open behind the Setup window, which then appears to hang.
            (isError ? NativeMethods.MessageBoxIconError : NativeMethods.MessageBoxIconWarning)
            | NativeMethods.MessageBoxSetForeground | NativeMethods.MessageBoxTopmost);
}
