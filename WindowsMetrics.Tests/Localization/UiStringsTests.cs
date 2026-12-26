using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Resources;
using System.Text.RegularExpressions;
using WindowsMetrics.Models.Localization;

namespace WindowsMetrics.Tests.Localization;

public sealed partial class UiStringsTests
{
    private static Dictionary<string, string> Load(CultureInfo culture)
    {
        ResourceSet? set = UiStrings.ResourceManager.GetResourceSet(culture, createIfNotExists: true, tryParents: false);
        Assert.NotNull(set);
        return set.Cast<DictionaryEntry>().ToDictionary(e => (string)e.Key, e => (string)e.Value!);
    }

    private static Dictionary<string, string> Neutral => Load(CultureInfo.InvariantCulture);

    private static Dictionary<string, string> Japanese => Load(CultureInfo.GetCultureInfo("ja"));

    [Fact]
    public void Keys_MatchBetweenLanguages() =>
        Assert.Equal(Neutral.Keys.Order(), Japanese.Keys.Order());

    [Fact]
    public void Keys_MatchTheAccessors() =>
        Assert.Equal(
            Neutral.Keys.Order(),
            typeof(UiStrings).GetProperties(BindingFlags.Public | BindingFlags.Static)
                .Where(p => p.PropertyType == typeof(string))
                .Select(p => p.Name)
                .Order());

    [Fact]
    public void Values_AreNotEmpty() =>
        Assert.All(Neutral.Values.Concat(Japanese.Values), v => Assert.False(string.IsNullOrWhiteSpace(v)));

    [Fact]
    public void Placeholders_MatchBetweenLanguages()
    {
        Dictionary<string, string> japanese = Japanese;
        Assert.All(Neutral, pair => Assert.Equal(Placeholders(pair.Value), Placeholders(japanese[pair.Key])));
    }

    [Fact]
    public void NeutralValues_ContainNoJapanese() =>
        Assert.All(Neutral.Values, v => Assert.DoesNotMatch(JapanesePattern(), v));

    [Theory]
    [InlineData("en-US", "(Untitled)")]
    [InlineData("fr-FR", "(Untitled)")]
    public void Lookup_FallsBackToEnglish(string culture, string expected) =>
        Assert.Equal(expected, UiStrings.ResourceManager.GetString("Tray_Untitled", CultureInfo.GetCultureInfo(culture)));

    [Fact]
    public void Lookup_UsesJapanese() =>
        Assert.Equal(
            Japanese["Tray_Untitled"],
            UiStrings.ResourceManager.GetString("Tray_Untitled", CultureInfo.GetCultureInfo("ja-JP")));

    private static IEnumerable<string> Placeholders(string value) =>
        PlaceholderPattern().Matches(value).Select(m => m.Value).Distinct().Order();

    [GeneratedRegex(@"\{\d+(:[^}]+)?\}")]
    private static partial Regex PlaceholderPattern();

    [GeneratedRegex(@"[\p{IsHiragana}\p{IsKatakana}\p{IsCJKUnifiedIdeographs}\p{IsHalfwidthandFullwidthForms}]")]
    private static partial Regex JapanesePattern();
}
