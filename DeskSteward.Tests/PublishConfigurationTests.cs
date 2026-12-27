using System.IO;
using System.Text.Json;
using System.Xml.Linq;
using DeskSteward.Views.Shell;

namespace DeskSteward.Tests;

public partial class PublishConfigurationTests
{
    private static readonly XDocument ProjectXml = XDocument.Load(FindCsprojPath());

    private static string FindCsprojPath() =>
        Path.Combine(FindRepoRoot(), "DeskSteward", "DeskSteward.csproj");

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DeskSteward.slnx")))
        {
            dir = dir.Parent;
        }

        if (dir is null)
        {
            throw new InvalidOperationException("Could not locate repository root (DeskSteward.slnx) from the test output directory.");
        }

        return dir.FullName;
    }

    private static string? GetPropertyValue(string propertyName) =>
        ProjectXml.Descendants(propertyName).FirstOrDefault()?.Value;

    private static XElement? FindItem(string itemType, string includePath) =>
        ProjectXml.Descendants(itemType)
            .FirstOrDefault(e => (string?)e.Attribute("Include") == includePath);

    [Theory]
    [InlineData("PublishRuntimeIdentifier", "win-x64")]
    [InlineData("PublishSelfContained", "true")]
    [InlineData("PublishSingleFile", "true")]
    [InlineData("EnableCompressionInSingleFile", "true")]
    [InlineData("IncludeNativeLibrariesForSelfExtract", "true")]
    [InlineData("IncludeAllContentForSelfExtract", "true")]
    [InlineData("PublishTrimmed", "false")]
    [InlineData("PublishReadyToRun", "true")]
    [InlineData("CopyOutputSymbolsToPublishDirectory", "false")]
    public void PublishOnlyProperty_HasExpectedValue(string propertyName, string expectedValue)
    {
        Assert.Equal(expectedValue, GetPropertyValue(propertyName));
    }

    [Fact]
    public void BareRuntimeIdentifier_IsNotSet()
    {
        // A bare RuntimeIdentifier affects `dotnet build` too, not just `dotnet publish`.
        Assert.Null(GetPropertyValue("RuntimeIdentifier"));
    }

    [Fact]
    public void BareSelfContained_IsNotSet()
    {
        // A bare SelfContained affects `dotnet build` too, not just `dotnet publish`.
        Assert.Null(GetPropertyValue("SelfContained"));
    }

    [Theory]
    [InlineData(@"Assets\app.ico")]
    [InlineData(@"Assets\app.png")]
    public void AssetFiles_AreNotPublishedAsLooseContent(string includePath)
    {
        // Loose Content files would be published next to the exe and break the single-exe output.
        Assert.Null(FindItem("Content", includePath));
    }

    [Fact]
    public void AppIcon_IsEmbeddedWithExpectedLogicalName()
    {
        // The icon is read at runtime by LogicalName, so the csproj and AppIconResource must agree.
        var item = FindItem("EmbeddedResource", @"Assets\app.ico");
        Assert.NotNull(item);
        Assert.Equal(AppIconResource.ResourceName, (string?)item.Attribute("LogicalName"));
    }

    [Fact]
    public void ImeBackgroundImage_IsEmbeddedInTheAssembly()
    {
        // The image is read at runtime from the assembly, so the single exe needs no loose file.
        const string resourceName = "DeskSteward.Assets.ime-on-background.png";
        var item = FindItem("EmbeddedResource", @"Assets\ime-on-background.png");
        Assert.NotNull(item);
        Assert.Equal(resourceName, (string?)item.Attribute("LogicalName"));
        Assert.Contains(resourceName, typeof(AppIconResource).Assembly.GetManifestResourceNames());
    }

    [Fact]
    public void JapaneseStrings_AreBuiltAsSatelliteInSubfolder()
    {
        // English is the neutral language; Japanese ships as ja\DeskSteward.resources.dll.
        Assert.Equal("en", GetPropertyValue("NeutralLanguage"));
        Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "ja", "DeskSteward.resources.dll")));
    }

    [Fact]
    public void InstallerPackage_HarvestsPublishSubfolders()
    {
        // The recursive wildcard is what carries subfolders such as ja\ into the MSI.
        XNamespace wix = "http://wixtoolset.org/schemas/v4/wxs";
        var doc = XDocument.Load(Path.Combine(FindRepoRoot(), "WindowsInstaller", "Package.wxs"));

        var files = Assert.Single(doc.Descendants(wix + "Files"));
        Assert.Equal("$(PublishDir)**", files.Attribute("Include")?.Value);
        Assert.Empty(files.Elements(wix + "Exclude"));
    }

    [Theory]
    [InlineData("DeskSteward/DeskSteward.csproj")]
    [InlineData("DeskSteward.Tests/DeskSteward.Tests.csproj")]
    public void TargetFramework_IsNet11Windows(string relativeCsprojPath)
    {
        // Both the app and its test project must target .NET 11 on Windows.
        var doc = XDocument.Load(Path.Combine(FindRepoRoot(), relativeCsprojPath));
        Assert.Equal("net11.0-windows10.0.22000.0", doc.Descendants("TargetFramework").FirstOrDefault()?.Value);
    }

    [Theory]
    [InlineData("System.Management")]
    [InlineData("Microsoft.Extensions.Hosting")]
    [InlineData("Microsoft.Extensions.Http")]
    public void RuntimeCoupledPackage_TargetsDotNet11(string packageId)
    {
        // Runtime-coupled packages must be on the 11.x line to match the .NET 11 runtime.
        var reference = ProjectXml.Descendants("PackageReference")
            .FirstOrDefault(e => (string?)e.Attribute("Include") == packageId);
        Assert.NotNull(reference);
        var version = (string?)reference.Attribute("Version");
        Assert.NotNull(version);
        Assert.StartsWith("11.", version);
    }

    [Fact]
    public void GlobalJson_PinsSdkMajor11()
    {
        // global.json pins the SDK to the 11.x feature band without allowing prereleases.
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(FindRepoRoot(), "global.json")));
        var sdk = json.RootElement.GetProperty("sdk");
        Assert.StartsWith("11.", sdk.GetProperty("version").GetString());
        Assert.Equal("latestFeature", sdk.GetProperty("rollForward").GetString());
        Assert.False(sdk.GetProperty("allowPrerelease").GetBoolean());
    }

    [Fact]
    public void InstallerProject_DoesNotAcceptWixEula()
    {
        // Committing the acceptance would accept the EULA on behalf of everyone who clones the repository.
        var doc = XDocument.Load(Path.Combine(FindRepoRoot(), "WindowsInstaller", "WindowsInstaller.wixproj"));
        Assert.Empty(doc.Descendants("AcceptEula"));
    }

    [Fact]
    public void InstallerPackage_ReplacesInstalledVersionsAndRegistersStartup()
    {
        XNamespace wix = "http://wixtoolset.org/schemas/v4/wxs";
        var doc = XDocument.Load(Path.Combine(FindRepoRoot(), "WindowsInstaller", "Package.wxs"));

        var upgrade = Assert.Single(doc.Descendants(wix + "MajorUpgrade"));
        Assert.Equal("yes", upgrade.Attribute("AllowSameVersionUpgrades")?.Value);

        var feature = Assert.Single(doc.Descendants(wix + "Feature"));
        Assert.Contains(feature.Elements(wix + "ComponentRef"), e => e.Attribute("Id")?.Value == "AutoStartEntry");
    }

    [Fact]
    public void InstallerScript_BuildsTheMsiNonIncrementally()
    {
        // WiX does not track harvested files, so an incremental build packages stale binaries.
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "Build-Installer.ps1"));
        Assert.Contains("--no-incremental", script);
    }

    private static readonly XNamespace Wix = "http://wixtoolset.org/schemas/v4/wxs";

    private static string SetupFile(string name) => Path.Combine(FindRepoRoot(), "WindowsSetup", name);

    private static List<XElement> Chain() =>
        [.. XDocument.Load(SetupFile("Bundle.wxs")).Descendants(Wix + "Chain").Elements()];

    private static string Attribute(XElement element, string name) => element.Attribute(name)?.Value ?? "";

    [System.Text.RegularExpressions.GeneratedRegex("<\\?define (\\w+) = \"([^\"]+)\" \\?>")]
    private static partial System.Text.RegularExpressions.Regex DefineElement();

    [Fact]
    public void SetupBundle_Chain_InstallsDependenciesBeforeTheyAreNeeded()
    {
        Assert.Equal(
            ["DesktopRuntime", "WindowsExporter", "PawnIo", "LibreHardwareMonitorFiles",
                "ConfigureDependencies", "DeskStewardMsi"],
            Chain().Select(e => Attribute(e, "Id")));
    }

    [Fact]
    public void SetupBundle_Packages_KeepDependenciesAndLetTheHelperReportFailures()
    {
        var chain = Chain().ToDictionary(e => Attribute(e, "Id"));
        string[] dependencies = ["DesktopRuntime", "WindowsExporter", "PawnIo", "LibreHardwareMonitorFiles"];

        Assert.All(dependencies, id =>
        {
            Assert.Equal("yes", Attribute(chain[id], "Permanent"));
            Assert.Equal("no", Attribute(chain[id], "Vital"));
        });
        var configure = chain["ConfigureDependencies"];
        Assert.Equal("yes", Attribute(configure, "Permanent"));
        Assert.Equal("yes", Attribute(configure, "Vital"));
        Assert.Null(configure.Attribute("DetectCondition"));
        Assert.Equal("yes", Attribute(chain["DeskStewardMsi"], "Vital"));
        Assert.Null(chain["DeskStewardMsi"].Attribute("Permanent"));
    }

    [Fact]
    public void SetupBundle_Downloads_AreNotEmbeddedAndArePinned()
    {
        var downloaded = Chain().SelectMany(e => e.DescendantsAndSelf())
            .Where(e => e.Attribute("DownloadUrl") is not null)
            .ToList();
        var defines = DefineElement()
            .Matches(File.ReadAllText(SetupFile("Dependencies.wxi")))
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);

        Assert.Equal(4, downloaded.Count);
        Assert.All(downloaded, e => Assert.Equal("no", Attribute(e, "Compressed")));
        foreach (var name in (string[])["DesktopRuntime", "WindowsExporter", "PawnIo", "LibreHardwareMonitor"])
        {
            Assert.StartsWith("https://", defines[$"{name}Url"]);
            Assert.Matches("^[0-9A-F]{64}$", defines[$"{name}Sha256"]);
            Assert.EndsWith($"/{defines[$"{name}File"]}", defines[$"{name}Url"]);
        }
    }

    [Fact]
    public void SetupBundle_ExporterCollectors_MatchWhatTheHelperRequires()
    {
        var collectors = Chain().SelectMany(e => e.Elements(Wix + "MsiProperty"))
            .Single(e => Attribute(e, "Name") == "ENABLED_COLLECTORS");

        Assert.Equal(
            DeskSteward.DependencySetup.Requirements.RequiredCollectors,
            Attribute(collectors, "Value").Split(','));
    }

    [Fact]
    public void SetupBundle_ChangeList_NamesEveryDependencyAndTheDriver()
    {
        var changes = File.ReadAllText(SetupFile("Changes.rtf"));

        Assert.All(
            (string[])[".NET 11 Desktop Runtime", "windows_exporter", "LibreHardwareMonitor", "PawnIO",
                "kernel driver", "proprietary"],
            expected => Assert.Contains(expected, changes));
    }

    [Fact]
    public void SetupBundle_FailurePage_NamesEveryDependency()
    {
        XNamespace wxl = "http://wixtoolset.org/schemas/v4/wxl";
        var text = Attribute(
            XDocument.Load(SetupFile("Setup.wxl")).Descendants(wxl + "String")
                .Single(e => Attribute(e, "Id") == "FailureHyperlinkLogText"),
            "Value");

        Assert.All(
            (string[])[".NET 11 Desktop Runtime", "windows_exporter", "LibreHardwareMonitor", "PawnIO"],
            expected => Assert.Contains(expected, text));
    }

    [Fact]
    public void DependencyScript_InstallsTheExporterWithTheSameSettingsAsTheBundle()
    {
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "tools", "Setup-Dependencies.ps1"));

        Assert.All(
            Chain().SelectMany(e => e.Elements(Wix + "MsiProperty")),
            property => Assert.Contains($"{Attribute(property, "Name")}={Attribute(property, "Value")}", script));
    }

    [Fact]
    public void SetupBundleProject_DoesNotAcceptWixEula() =>
        Assert.Empty(XDocument.Load(SetupFile("WindowsSetup.wixproj")).Descendants("AcceptEula"));
}