using System.Globalization;
using DeskSteward.Models.Localization;

namespace DeskSteward.Tests.Localization;

public sealed class UiCultureTests
{
    [Theory]
    [InlineData("ja-JP", "終了", "設定", "日")]
    [InlineData("en-US", "Exit", "Settings", "Su")]
    [InlineData("fr-FR", "Exit", "Settings", "Su")]
    public void Strings_FollowTheUiCulture_AndFallBackToEnglish(string culture, string exit, string settings, string sunday)
    {
        CultureInfo original = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            string[] days = UiStrings.Calendar_DayLabels.Split(',');

            Assert.Equal(exit, UiStrings.Tray_Exit);
            Assert.Equal(settings, UiStrings.Tray_Settings);
            Assert.Equal(7, days.Length);
            Assert.Equal(sunday, days[0]);
        }
        finally
        {
            CultureInfo.CurrentUICulture = original;
        }
    }
}
