using System.Collections.Immutable;
using System.Globalization;
using Microsoft.Win32;

namespace DeskSteward.DependencySetup;

/// <summary>Reads firewall state from the registry and changes rules with netsh.exe.</summary>
internal sealed class FirewallCli : IFirewall
{
    private const string PolicyKey =
        @"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy";

    private const string NetSh = "netsh.exe";

    private static readonly string[] Profiles = ["DomainProfile", "StandardProfile", "PublicProfile"];

    // Group Policy overrides the local setting; it names the private profile either way.
    private const string GroupPolicyKey = @"SOFTWARE\Policies\Microsoft\WindowsFirewall";
    private static readonly string[] PolicyProfiles =
        ["DomainProfile", "StandardProfile", "PrivateProfile", "PublicProfile"];

    public ImmutableArray<FirewallRule> FindByName(string name)
    {
        using var key = Registry.LocalMachine.OpenSubKey($@"{PolicyKey}\FirewallRules");
        if (key is null)
        {
            return [];
        }

        return
        [
            .. key.GetValueNames()
                .Select(valueName => key.GetValue(valueName))
                .OfType<string>()
                .Select(FirewallRule.Parse)
                .Where(rule => rule.Fields.TryGetValue("Name", out var names)
                    && names.Contains(name, StringComparer.OrdinalIgnoreCase)),
        ];
    }

    public void ReplaceWithInboundBlock(string name, int port)
    {
        // netsh fails when asked to delete a rule that does not exist.
        if (!FindByName(name).IsEmpty)
        {
            SystemCommand.Run(NetSh, "advfirewall", "firewall", "delete", "rule", $"name={name}");
        }

        SystemCommand.Run(
            NetSh,
            "advfirewall", "firewall", "add", "rule",
            $"name={name}",
            "dir=in",
            "action=block",
            "protocol=TCP",
            $"localport={port.ToString(CultureInfo.InvariantCulture)}",
            "profile=any",
            "enable=yes");
    }

    public bool IsEnabledForAllProfiles() =>
        Profiles.All(IsEnabled) && PolicyProfiles.All(profile => !IsDisabledByPolicy(profile));

    private static bool IsDisabledByPolicy(string profile)
    {
        using var key = Registry.LocalMachine.OpenSubKey($@"{GroupPolicyKey}\{profile}");
        return key?.GetValue("EnableFirewall") is 0;
    }

    // A missing value means the Windows default, which is enabled.
    private static bool IsEnabled(string profile)
    {
        using var key = Registry.LocalMachine.OpenSubKey($@"{PolicyKey}\{profile}");
        return key?.GetValue("EnableFirewall") is not 0;
    }
}
