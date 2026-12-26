using System.IO;
using System.Text.RegularExpressions;

namespace DeskSteward.Tests.Architecture;

/// <summary>Keeps the naming and language rules of the repository.</summary>
public sealed partial class RepositoryConventionTests
{
    private const string LegacyName = "Windows" + "Metrics";

    // Tools look for this exact text at the start of a line in CLAUDE.md, so it cannot be translated.
    private const string AegisMarker = "aegis: 導入済み";

    private static readonly HashSet<string> ExcludedDirectories =
    [
        with(StringComparer.OrdinalIgnoreCase),
        ".git", ".vs", ".vscode", ".claude", ".specify", ".serena", ".aegis",
        ".idea", ".gemini", "tmp", "ref", "external",
        "bin", "obj", "artifacts", "publish", "TestResults", "specs", "report",
    ];

    // Compatibility with the previous version, its tests, and the notes on switching from it.
    private static readonly HashSet<string> LegacyNameAllowed =
    [
        "DeskSteward/Infrastructure/Legacy/LegacyNames.cs",
        "DeskSteward.Tests/Legacy/LegacyDataImporterTests.cs",
        "DeskSteward.Tests/Architecture/RepositoryConventionTests.cs",
        "tools/Migrate-KurokoSettings.ps1",
        "README.md", "README.ja.md",
        "docs/spec.md", "docs/spec.ja.md", "docs/plan.md", "docs/plan.ja.md",
    ];

    [Fact]
    public void FileNamesAndContents_HaveNoLegacyName()
    {
        var violations = new List<string>();
        foreach (string path in Files().Where(p => !LegacyNameAllowed.Contains(p)))
        {
            if (path.Contains(LegacyName, StringComparison.OrdinalIgnoreCase)) violations.Add($"{path}:0: {path}");
            if (Path.GetExtension(path) is ".ico" or ".png") continue;
            violations.AddRange(MatchingLines(path, Read(path), l => l.Contains(LegacyName, StringComparison.OrdinalIgnoreCase)));
        }

        AssertNone(violations);
    }

    [Fact]
    public void Comments_ContainNoJapanese() => AssertNone(
        Files().SelectMany(path => StripLiterals(path, Read(path)) is { } text
            ? MatchingLines(path, text, Japanese().IsMatch)
            : []));

    [Fact]
    public void Markdown_ContainsNoJapanese() => AssertNone(
        Files()
            .Where(p => p.EndsWith(".md", StringComparison.OrdinalIgnoreCase)
                && !p.EndsWith(".ja.md", StringComparison.OrdinalIgnoreCase))
            .SelectMany(path =>
            {
                string text = InlineCode().Replace(WithoutCodeBlocks(Read(path)), KeepNewLines);
                if (path == "CLAUDE.md") text = text.Replace(AegisMarker, "", StringComparison.Ordinal);
                return MatchingLines(path, text, Japanese().IsMatch);
            }));

    [Theory]
    [InlineData("README")]
    [InlineData("docs/spec")]
    [InlineData("docs/plan")]
    public void TranslatedMarkdown_HasMatchingHeadings(string name)
    {
        string english = WithoutCodeBlocks(Read(name + ".md"));
        string japanese = WithoutCodeBlocks(Read(name + ".ja.md"));

        Assert.Equal(HeadingLevels(english), HeadingLevels(japanese));
    }

    [Theory]
    [InlineData("a.cs", "// あ", true)]
    [InlineData("a.cs", "/* don't\n あ */", true)]
    [InlineData("a.cs", "var x = \"あ\";", false)]
    [InlineData("a.cs", "var x = @\"\\\"; // あ", true)]
    [InlineData("a.cs", "var x = \"\"\"\nあ \"い\"\n\"\"\";", false)]
    [InlineData("a.cs", "// Falls back to \"あ\".", false)]
    [InlineData("a.ps1", "<# あ #>", true)]
    [InlineData("a.ps1", "$x = 'あ' # b", false)]
    [InlineData("a.winget", "# don't あ it's", true)]
    [InlineData("a.winget", "key: 'あ'", false)]
    [InlineData("a.xaml", "<T Text=\"あ\"/>", false)]
    [InlineData("a.xaml", "<!-- あ -->", true)]
    public void StripLiterals_KeepsOnlyJapaneseInComments(string path, string source, bool expected) =>
        Assert.Equal(expected, Japanese().IsMatch(StripLiterals(path, source)!));

    // Null means that the file type is not checked.
    private static string? StripLiterals(string path, string text) => Path.GetExtension(path) switch
    {
        ".cs" => StripStrings(CSharpToken(), text),
        ".ps1" => StripStrings(PowerShellToken(), text),
        ".xaml" or ".csproj" or ".wixproj" or ".wxs" or ".props" or ".slnx" => XmlAttributeValue().Replace(text, KeepNewLines),
        ".winget" or ".editorconfig" or ".gitignore" or ".ignore" => StripStrings(HashCommentToken(), text),
        _ => null,
    };

    // Comments and strings are matched in one pass so that a quote inside a comment does not start a string.
    // A quoted value inside a comment is removed too: a comment may name a Japanese value.
    private static string StripStrings(Regex token, string text) => token.Replace(text, match =>
        match.Groups["comment"].Success ? DoubleQuotedText().Replace(match.Value, "") : KeepNewLines(match));

    private static string KeepNewLines(Match match) => new('\n', match.Value.Count(c => c == '\n'));

    private static string WithoutCodeBlocks(string text) => CodeBlock().Replace(text, KeepNewLines);

    private static List<string> HeadingLevels(string text) =>
        [.. text.Split('\n').Select(l => Heading().Match(l)).Where(m => m.Success).Select(m => m.Groups[1].Value)];

    private static IEnumerable<string> MatchingLines(string path, string text, Func<string, bool> isMatch) =>
        text.Split('\n')
            .Select((line, index) => (line, number: index + 1))
            .Where(x => isMatch(x.line))
            .Select(x => $"{path}:{x.number}: {x.line.Trim()}");

    private static void AssertNone(IEnumerable<string> violations)
    {
        string text = string.Join(Environment.NewLine, violations);
        Assert.True(text.Length == 0, text);
    }

    private static string Read(string path) => File.ReadAllText(Path.Combine(Root, path));

    private static List<string> Files()
    {
        var files = new List<string>();
        var pending = new Stack<string>([Root]);
        while (pending.TryPop(out string? directory))
        {
            files.AddRange(Directory.GetFiles(directory).Select(f => Path.GetRelativePath(Root, f).Replace('\\', '/')));
            foreach (string child in Directory.GetDirectories(directory))
            {
                if (!ExcludedDirectories.Contains(Path.GetFileName(child))) pending.Push(child);
            }
        }

        Assert.Contains("DeskSteward/App.xaml.cs", files);
        return files;
    }

    private static string Root { get; } = FindRoot();

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "DeskSteward.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException("DeskSteward.slnx was not found above the test output directory.");
    }

    [GeneratedRegex(@"[\p{IsHiragana}\p{IsKatakana}\p{IsCJKUnifiedIdeographs}]")]
    private static partial Regex Japanese();

    [GeneratedRegex("""(?<comment>//[^\n]*|/\*[\s\S]*?\*/)|(?<q>"{3,})[\s\S]*?\k<q>|(?:@\$?|\$@)"(?:[^"]|"")*"|"(?:\\.|[^"\\\n])*"|'(?:\\.|[^'\\\n])+'""")]
    private static partial Regex CSharpToken();

    [GeneratedRegex("""(?<comment><#[\s\S]*?#>|#[^\n]*)|@'\r?\n[\s\S]*?\n'@|@"\r?\n[\s\S]*?\n"@|"(?:`[\s\S]|""|[^"`])*"|'(?:''|[^'])*'""")]
    private static partial Regex PowerShellToken();

    [GeneratedRegex("""=\s*(?:"[^"]*"|'[^']*')""")]
    private static partial Regex XmlAttributeValue();

    [GeneratedRegex("""
        (?<comment>#[^\n]*)|"[^"\n]*"|'[^'\n]*'
        """)]
    private static partial Regex HashCommentToken();

    [GeneratedRegex("""
        "[^"\n]*"
        """)]
    private static partial Regex DoubleQuotedText();

    [GeneratedRegex(@"^[ \t]*(?<fence>`{3,}|~{3,})[^\n]*\n[\s\S]*?^[ \t]*\k<fence>[ \t]*\r?$", RegexOptions.Multiline)]
    private static partial Regex CodeBlock();

    [GeneratedRegex(@"(?<ticks>`+)[^\n]+?\k<ticks>")]
    private static partial Regex InlineCode();

    [GeneratedRegex(@"^(#{2,3}) ")]
    private static partial Regex Heading();
}
