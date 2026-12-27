using DeskSteward.DependencySetup;

namespace DeskSteward.Tests.DependencySetup;

public sealed class FirewallRuleTests
{
    private const string Matching = "v2.33|Action=Block|Active=TRUE|Dir=In|Protocol=6|LPort=8085|Name=x|";

    [Fact]
    public void BlocksInboundTcp_UnrestrictedBlockRule_ReturnsTrue() =>
        Assert.True(FirewallRule.Parse(Matching).BlocksInboundTcp(8085));

    [Theory]
    [InlineData("v2.33|Action=Block|Active=FALSE|Dir=In|Protocol=6|LPort=8085|Name=x|")]
    [InlineData("v2.33|Action=Allow|Active=TRUE|Dir=In|Protocol=6|LPort=8085|Name=x|")]
    [InlineData("v2.33|Action=Block|Active=TRUE|Dir=In|Protocol=6|LPort=9182|Name=x|")]
    [InlineData(Matching + "Profile=Private|")]
    [InlineData(Matching + "RA4=LocalSubnet|")]
    public void BlocksInboundTcp_DisabledAllowOtherPortOrNarrowed_ReturnsFalse(string value) =>
        Assert.False(FirewallRule.Parse(value).BlocksInboundTcp(8085));
}
