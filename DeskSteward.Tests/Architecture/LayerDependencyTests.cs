using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace DeskSteward.Tests.Architecture;

public sealed class LayerDependencyTests
{
    private const string Win32 = @"Microsoft\.Win32\b";
    private const string Wpf = @"System\.Windows\b";

    private static string Layers(params string[] names) => $@"DeskSteward\.(?:{string.Join('|', names)})\b";

    // using System.Windows; is allowed only in Models, for Point, so fully qualified type names are forbidden.
    private static readonly Dictionary<string, string[]> Forbidden = new()
    {
        ["Models"] = [Layers("Services", "Infrastructure", "ViewModels", "Views", "Composition"), @"System\.Windows\.", Win32],
        ["Services"] = [Layers("Infrastructure", "ViewModels", "Views", "Composition"), Wpf, Win32, @"System\.Management\b"],
        ["Infrastructure"] = [Layers("ViewModels", "Views", "Composition")],
        ["ViewModels"] = [Layers("Infrastructure", "Views", "Composition"), Wpf, Win32],
        ["Views"] = [Layers("Infrastructure", "Composition"), @"DeskSteward\.Services\b(?!\.Abstractions)", Win32],
    };

    public static TheoryData<string> LayerNames => [.. Forbidden.Keys];

    [Theory]
    [MemberData(nameof(LayerNames))]
    public void Sources_InLayer_DoNotUseForbiddenNamespaces(string layer)
    {
        var root = ProjectRoot();
        var files = Directory.GetFiles(Path.Combine(root, layer), "*.cs", SearchOption.AllDirectories).ToList();
        if (layer == "Views") files.Add(Path.Combine(root, "MainWindow.xaml.cs"));
        var pattern = new Regex(string.Join('|', Forbidden[layer]));

        var violations = files
            .SelectMany(file => File.ReadLines(file).Select((line, index) => (file, line, number: index + 1)))
            .Where(x => !x.line.TrimStart().StartsWith("//", StringComparison.Ordinal) && pattern.IsMatch(x.line))
            .Select(x => $"{Path.GetRelativePath(root, x.file)}:{x.number}: {x.line.Trim()}");

        Assert.NotEmpty(files);
        Assert.Empty(violations);
    }

    [Theory]
    [InlineData("Models", @"\bFeatureLog\b|\bSerilog\b")]
    [InlineData("Models", OsAccess)]
    [InlineData("Services", OsAccess)]
    public void Sources_InLayer_DoNotReachTheOsOrTheLogDirectly(string layer, string forbidden) =>
        Assert.Empty(Matches(Path.Combine(ProjectRoot(), layer), forbidden));

    [Fact]
    public void Sources_DoNotUseDllImport() => Assert.Empty(Matches(ProjectRoot(), @"\[DllImport\b"));

    // The terms are assembled so that this file does not contain them.
    [Fact]
    public void Sources_CarryNoThirdPartyLicenseText()
    {
        var terms = string.Join('|', "GNU General " + "Public License", "Lasto" + "vicka");
        var tests = Path.GetFullPath(Path.Combine(ProjectRoot(), "..", "DeskSteward.Tests"));

        Assert.Empty(Matches(ProjectRoot(), terms));
        Assert.Empty(Matches(tests, terms));
    }

    private const string OsAccess =
        @"\bLibraryImport\b|\bNativeMethods\b|\bRegistry\b|\bEnvironment\.TickCount|\bDateTime\.(?:Utc)?Now\b";

    private static List<string> Matches(string directory, string pattern)
    {
        var files = Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .ToList();
        Assert.NotEmpty(files);
        return [.. files
            .SelectMany(file => File.ReadLines(file).Select((line, index) => (file, line, number: index + 1)))
            .Where(x => !x.line.TrimStart().StartsWith("//", StringComparison.Ordinal) && Regex.IsMatch(x.line, pattern))
            .Select(x => $"{Path.GetRelativePath(directory, x.file)}:{x.number}: {x.line.Trim()}")];
    }

    private static string ProjectRoot([CallerFilePath] string testFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(testFile)!, "..", "..", "DeskSteward"));
}
