using System.Windows;
using System.Windows.Media;
using WindowsMetrics.Services.Abstractions;

namespace WindowsMetrics.Views.Shell;

public sealed class AppFontService(Application application) : IAppFontService
{
    public IReadOnlyList<string> GetInstalledFamilies() =>
        Fonts.SystemFontFamilies.Select(f => f.Source).OrderBy(n => n).ToList();

    public void Apply(string familyName, double size)
    {
        application.Resources["AppFontFamily"] = new FontFamily(familyName);
        application.Resources["AppFontSize"] = size;
        application.Resources["AppFontSizeSmall"] = Math.Max(6.0, size - 2);
    }
}
