using DeskSteward.Models.Hotkeys;

namespace DeskSteward.Tests.Hotkeys;

// Key codes are literals, not references to the implementation, so that mixed-up constant values are not missed.

public sealed class MacroParserTests
{
    // ---- Characters ----

    [Fact]
    public void PlainText_EachCharBecomesUnicodeDownUpPair() =>
        Assert.Equal([CharDown('a'), CharUp('a'), CharDown('b'), CharUp('b')], Strokes("ab"));

    [Fact]
    public void EmptyMacro_ProducesNoSteps() => Assert.Empty(Strokes(string.Empty));

    [Fact]
    public void JapaneseText_UsesUnicodeEvents()
    {
        IReadOnlyList<MacroStroke> strokes = Strokes("あ");

        Assert.Equal(2, strokes.Count);
        Assert.All(strokes, s => Assert.Equal(0, s.VirtualKey));
        Assert.Equal('あ', strokes[0].Character);
    }

    // ---- {key name} ----

    [Theory]
    [InlineData("{ENTER}", (ushort)0x0D)]
    [InlineData("{TAB}", (ushort)0x09)]
    [InlineData("{ESC}", (ushort)0x1B)]
    [InlineData("{ESCAPE}", (ushort)0x1B)]
    [InlineData("{BACKSPACE}", (ushort)0x08)]
    [InlineData("{DELETE}", (ushort)0x2E)]
    [InlineData("{DEL}", (ushort)0x2E)]
    [InlineData("{F1}", (ushort)0x70)]
    [InlineData("{F24}", (ushort)0x87)]
    [InlineData("{PRTSC}", (ushort)0x2C)]
    [InlineData("{PRINTSCREEN}", (ushort)0x2C)]
    public void SpecialKey_ProducesKeyDownUpPairWithMappedVk(string macro, ushort expectedVk) =>
        Assert.Equal([KeyDown(expectedVk), KeyUp(expectedVk)], Strokes(macro));

    [Fact]
    public void BareWin_IsRegularKeyPress_NotAModifier() =>
        Assert.Equal([KeyDown(0x5B), KeyUp(0x5B)], Strokes("{WIN}"));

    [Fact]
    public void UnknownToken_ProducesNoStepsAndDoesNotResetModifiers() =>
        Assert.Equal([KeyDown(0x11), CharDown('a'), CharUp('a'), KeyUp(0x11)], Strokes("{CTRL}{FOOBAR}a"));

    [Fact]
    public void UnclosedBrace_IsEmittedAsLiteralCharacter() =>
        Assert.Equal(Chars("{ENTER"), Strokes("{ENTER"));

    [Fact]
    public void LowercaseToken_IsCaseSensitiveAndNotRecognized() =>
        Assert.Equal([CharDown('a'), CharUp('a')], Strokes("{ctrl}a"));

    // ---- Modifiers ----

    [Fact]
    public void CtrlModifier_WrapsNextCharacter() =>
        Assert.Equal([KeyDown(0x11), CharDown('a'), CharUp('a'), KeyUp(0x11)], Strokes("{CTRL}a"));

    [Fact]
    public void CtrlAltModifiers_NestInDownUpSymmetricOrder() =>
        Assert.Equal(
            [KeyDown(0x11), KeyDown(0x12), KeyDown(0x2E), KeyUp(0x2E), KeyUp(0x12), KeyUp(0x11)],
            Strokes("{CTRL}{ALT}{DELETE}"));

    [Fact]
    public void ModifierAppliesOnlyToNextElement_ThenAutoReleases() =>
        Assert.Equal(
            [KeyDown(0x11), CharDown('a'), CharUp('a'), KeyUp(0x11), CharDown('b'), CharUp('b')],
            Strokes("{CTRL}ab"));

    [Fact]
    public void WinPlusModifier_RequiresTrailingPlusSign() =>
        Assert.Equal([KeyDown(0x5B), CharDown('a'), CharUp('a'), KeyUp(0x5B)], Strokes("{WIN+}a"));

    // ---- Escapes ----

    [Fact]
    public void NewlineEscape_IsEnterAlias() =>
        Assert.Equal(
            [CharDown('a'), CharUp('a'), KeyDown(0x0D), KeyUp(0x0D), CharDown('b'), CharUp('b')],
            Strokes(@"a\nb"));

    [Fact]
    public void TabEscape_IsTabAlias() =>
        Assert.Equal(
            [CharDown('a'), CharUp('a'), KeyDown(0x09), KeyUp(0x09), CharDown('b'), CharUp('b')],
            Strokes(@"a\tb"));

    [Theory]
    [InlineData(@"\\", '\\')]
    [InlineData(@"\{", '{')]
    [InlineData(@"\}", '}')]
    public void EscapedLiteral_ProducesLiteralCharacter(string macro, char expectedChar) =>
        Assert.Equal([CharDown(expectedChar), CharUp(expectedChar)], Strokes(macro));

    [Theory]
    [InlineData(@"\media_play_pause", (ushort)0xB3)]
    [InlineData(@"\media_next", (ushort)0xB0)]
    [InlineData(@"\media_prev", (ushort)0xB1)]
    [InlineData(@"\media_stop", (ushort)0xB2)]
    [InlineData(@"\launch_mail", (ushort)0xB4)]
    [InlineData(@"\launch_app1", (ushort)0xB6)]
    [InlineData(@"\launch_app2", (ushort)0xB7)]
    [InlineData(@"\launch_media", (ushort)0xB5)]
    public void MediaOrLaunchEscape_ProducesKeyDownUpPair(string macro, ushort expectedVk) =>
        Assert.Equal([KeyDown(expectedVk), KeyUp(expectedVk)], Strokes(macro));

    [Fact]
    public void UnrecognizedEscape_EmitsLiteralBackslashThenReprocessesIdentifierAsLiteralChars() =>
        Assert.Equal(Chars(@"\xyz"), Strokes(@"\xyz"));

    [Fact]
    public void TrailingBackslash_IsTreatedAsLiteralCharacter() =>
        Assert.Equal(Chars(@"a\"), Strokes(@"a\"));

    // ---- \rep ----

    [Fact]
    public void Rep_ParsesCountAndStripsPrefix()
    {
        KeyMacro macro = KeyMacro.Parse(@"\rep 3 abc");

        Assert.Equal(3, macro.RepeatCount);
        AssertSegments(macro, ("abc", 0));
    }

    [Theory]
    [InlineData(@"\rep 0 a", 1)]
    [InlineData(@"\rep 1 a", 1)]
    [InlineData(@"\rep 100 a", 100)]
    [InlineData(@"\rep 999 a", 100)]
    public void Rep_CountIsClampedTo1To100(string text, int expectedRepeatCount) =>
        Assert.Equal(expectedRepeatCount, KeyMacro.Parse(text).RepeatCount);

    [Fact]
    public void Rep_WithNoDigits_IsKeptAsLiteralPrefix()
    {
        KeyMacro macro = KeyMacro.Parse(@"\rep abc");

        Assert.Equal(1, macro.RepeatCount);
        Assert.Equal(Chars(@"\rep abc"), Assert.Single(macro.Segments).Strokes);
        Assert.Equal(0, macro.Segments[0].DelayAfterMs);
    }

    [Fact]
    public void Rep_WithOverflowingCount_IsKeptAsLiteralPrefix()
    {
        const string text = @"\rep 999999999999999 x";

        KeyMacro macro = KeyMacro.Parse(text);

        Assert.Equal(1, macro.RepeatCount);
        Assert.Equal(Chars(text), Assert.Single(macro.Segments).Strokes);
        Assert.Equal(0, macro.Segments[0].DelayAfterMs);
    }

    [Fact]
    public void Rep_OnlyWithNothingFollowing_ResultsInEmptySegments()
    {
        KeyMacro macro = KeyMacro.Parse(@"\rep 5 ");

        Assert.Equal(5, macro.RepeatCount);
        Assert.Empty(macro.Segments);
    }

    // ---- \sleep ----

    [Fact]
    public void Sleep_SplitsIntoSegmentsWithClampedDelay()
    {
        KeyMacro macro = KeyMacro.Parse(@"a\sleep 100b");

        Assert.Equal(1, macro.RepeatCount);
        AssertSegments(macro, ("a", 100), ("b", 0));
    }

    [Theory]
    [InlineData(@"a\sleep 0b", 0)]
    [InlineData(@"a\sleep 60000b", 60000)]
    [InlineData(@"a\sleep 999999b", 60000)]
    public void Sleep_DelayIsClampedTo0To60000(string text, int expectedFirstSegmentDelay) =>
        Assert.Equal(expectedFirstSegmentDelay, KeyMacro.Parse(text).Segments[0].DelayAfterMs);

    [Fact]
    public void Sleep_TagIsAlwaysConsumedEvenWithoutValidNumber() =>
        AssertSegments(KeyMacro.Parse(@"a\sleep xb"), ("a", 0), ("xb", 0));

    [Fact]
    public void RepAndSleep_CombineCorrectly()
    {
        KeyMacro macro = KeyMacro.Parse(@"\rep 2 a\sleep 50b");

        Assert.Equal(2, macro.RepeatCount);
        AssertSegments(macro, ("a", 50), ("b", 0));
    }

    [Fact]
    public void NoRepNoSleep_ProducesSingleSegmentWithDefaultRepeatCount()
    {
        KeyMacro macro = KeyMacro.Parse("hello");

        Assert.Equal(1, macro.RepeatCount);
        AssertSegments(macro, ("hello", 0));
    }

    private static MacroStroke KeyDown(ushort vk) => new(vk, '\0', IsKeyUp: false);

    private static MacroStroke KeyUp(ushort vk) => new(vk, '\0', IsKeyUp: true);

    private static MacroStroke CharDown(char character) => new(0, character, IsKeyUp: false);

    private static MacroStroke CharUp(char character) => new(0, character, IsKeyUp: true);

    private static IReadOnlyList<MacroStroke> Chars(string text) =>
        [.. text.SelectMany(c => new[] { CharDown(c), CharUp(c) })];

    private static IReadOnlyList<MacroStroke> Strokes(string text) =>
        [.. KeyMacro.Parse(text).Segments.SelectMany(s => s.Strokes)];

    // For segment text, pass only strings that are parsed entirely as ordinary characters.
    private static void AssertSegments(KeyMacro macro, params (string Text, int DelayAfterMs)[] expected)
    {
        Assert.Equal(expected.Length, macro.Segments.Count);
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.Equal(Chars(expected[i].Text), macro.Segments[i].Strokes);
            Assert.Equal(expected[i].DelayAfterMs, macro.Segments[i].DelayAfterMs);
        }
    }
}
