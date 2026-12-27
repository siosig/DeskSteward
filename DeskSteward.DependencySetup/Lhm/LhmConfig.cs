using System.Globalization;
using System.Xml.Linq;

namespace DeskSteward.DependencySetup;

/// <summary>The LibreHardwareMonitor settings DeskSteward depends on.</summary>
internal static class LhmConfig
{
    private const string RootName = "configuration";
    private const string SectionName = "appSettings";
    private const string EntryName = "add";

    private static readonly string Port = Requirements.LhmPort.ToString(CultureInfo.InvariantCulture);

    // A null value means the key is absent.
    private static readonly (string Key, string Fix, Func<string?, bool> IsMet)[] RequiredKeys =
    [
        ("runWebServerMenuItem", "true", value => value == "true"),
        ("listenerPort", Port, value => value is null || value == Port),
        ("listenerIp", "?", value => value is null or "?" or "+"),
        ("authenticationEnabled", "false", value => value != "true"),
    ];

    public static bool Meets(XDocument? config) =>
        config is not null
        && RequiredKeys.All(required => required.IsMet((string?)Find(config, required.Key)?.Attribute("value")));

    public static XDocument WithRequired(XDocument? config)
    {
        var result = config is null ? new XDocument(new XElement(RootName)) : new XDocument(config);
        var section = GetOrAddSection(result);
        foreach (var (key, fix, isMet) in RequiredKeys)
        {
            var entry = Find(result, key);
            // A new file states every required value explicitly.
            if (config is null || !isMet((string?)entry?.Attribute("value")))
            {
                Set(section, entry, key, fix);
            }
        }

        // User preferences: set only when the file is created.
        if (config is null)
        {
            Set(section, null, "startMinMenuItem", "true");
            Set(section, null, "minCloseMenuItem", "true");
        }

        return result;
    }

    private static XElement? Find(XDocument config, string key) =>
        config.Element(RootName)?.Elements(SectionName).Elements(EntryName)
            .FirstOrDefault(entry => (string?)entry.Attribute("key") == key);

    private static XElement GetOrAddSection(XDocument config)
    {
        var root = config.Element(RootName);
        if (root is null)
        {
            root = new XElement(RootName);
            config.Add(root);
        }

        var section = root.Element(SectionName);
        if (section is null)
        {
            section = new XElement(SectionName);
            root.Add(section);
        }

        return section;
    }

    private static void Set(XElement section, XElement? entry, string key, string value)
    {
        if (entry is null)
        {
            section.Add(new XElement(EntryName, new XAttribute("key", key), new XAttribute("value", value)));
        }
        else
        {
            entry.SetAttributeValue("value", value);
        }
    }
}
