using System.Globalization;
using System.Runtime.CompilerServices;

namespace WindowsMetrics.Tests.Support;

/// <summary>Pins the UI culture so that expected Japanese texts do not depend on the OS language.</summary>
internal static class TestCulture
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        var culture = CultureInfo.GetCultureInfo("ja-JP");
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }
}
