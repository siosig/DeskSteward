using WindowsMetrics.Models.Hotkeys;

namespace WindowsMetrics.Tests.Hotkeys;

/// <summary>
/// Unit tests for CommandCatalog.
/// There are 108 commands plus 10 additional ones (230 to 239) that have an execution path, and 23 commands that have none;
/// these tests detect mismatches between their registration and their display.
/// </summary>
public sealed class CommandCatalogTests
{
    // IDs of the 23 commands that have no execution path
    // (7 not registered in dispatch: 21,68,69,71,72,73,82 + 16 not handled by the dispatch target:
    // 62,92,93,50-57,89,91,103,106,107).
    private static readonly int[] ExcludedIds =
    [
        21, 50, 51, 52, 53, 54, 55, 56, 57, 62, 68, 69, 71, 72, 73, 82, 89, 91, 92, 93, 103, 106, 107,
    ];

    [Fact]
    public void AllContainsExactly118Entries() => Assert.Equal(118, CommandCatalog.All.Count);

    [Fact]
    public void AllHasNoDuplicateIds()
    {
        int distinctCount = CommandCatalog.All.Select(e => e.Id).Distinct().Count();
        Assert.Equal(CommandCatalog.All.Count, distinctCount);
    }

    [Fact]
    public void ExcludedIdsAreNotInAll()
    {
        // Also confirms that the exclusion list itself has 23 entries (detects transcription mistakes).
        Assert.Equal(23, ExcludedIds.Length);

        foreach (int id in ExcludedIds)
        {
            Assert.DoesNotContain(CommandCatalog.All, e => e.Id == id);
        }
    }

    [Fact]
    public void LabelForExcludedIdReturnsUnimplementedMarker()
    {
        Assert.Equal("(未実装: 71)", CommandCatalog.LabelFor(71));

        // Confirms that all 23 excluded entries show the unimplemented label and IsImplemented is false.
        foreach (int id in ExcludedIds)
        {
            Assert.Equal($"(未実装: {id})", CommandCatalog.LabelFor(id));
            Assert.False(CommandCatalog.IsImplemented(id));
        }
    }

    [Theory]
    [InlineData(200)] // [WindowsMetrics] Toggle indicator
    [InlineData(13)]  // Volume: +5%
    [InlineData(7)]   // Window: maximize
    [InlineData(0)]   // Open the CD tray. Also confirms that there is no collision with the default value (Id==0)
                      // of the readonly record struct (implemented with ById.TryGetValue).
    public void IsImplementedReturnsTrueForKnownIds(int id) => Assert.True(CommandCatalog.IsImplemented(id));

    // Consistency with the number of entries per category.
    // Additional verification to detect category mix-ups (entries transcribed into another category).
    [Theory]
    [InlineData("電源", 8)]
    [InlineData("音量", 7)]
    [InlineData("メディア", 8)]
    [InlineData("ウィンドウ", 24)]
    [InlineData("画面端配置", 8)]
    [InlineData("マウス", 9)]
    [InlineData("プロセス", 8)]
    [InlineData("テキスト・マクロ", 5)]
    [InlineData("ディスプレイ", 2)]
    [InlineData("システム", 21)]
    [InlineData("仮想デスクトップ", 8)]
    [InlineData("WindowsMetrics 拡張", 10)]
    public void CategoryCountsMatchCatalogSummary(string category, int expectedCount)
    {
        int actualCount = CommandCatalog.All.Count(e => e.Category == category);
        Assert.Equal(expectedCount, actualCount);
    }

    [Fact]
    public void EveryEntryBelongsToAKnownCategory()
    {
        HashSet<string> knownCategories =
        [
            "電源", "音量", "メディア", "ウィンドウ", "画面端配置", "マウス",
            "プロセス", "テキスト・マクロ", "ディスプレイ", "システム",
            "仮想デスクトップ", "WindowsMetrics 拡張",
        ];

        Assert.All(CommandCatalog.All, e => Assert.Contains(e.Category, knownCategories));
    }
}
