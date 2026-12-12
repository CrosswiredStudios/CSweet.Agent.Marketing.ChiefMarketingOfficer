namespace CSweet.Agent.Marketing.ChiefMarketingOfficer.Tests;

public partial class CampaignJourneyTests
{
    [Fact]
    public async Task StudioRevisionReturnsPrivateDraftWithoutSchedulingOrDelegation()
    {
        scripts.Enqueue("Come in for a quiet coffee.");
        var result = await Chat("Campaign studio · Revise the line. Keep the brand quiet and welcoming.");
        Assert.Contains("Come in for a quiet coffee.",result);
        Assert.Contains(prompts,p => p.Contains("quiet and welcoming"));
        Assert.Empty(assignments);
        Assert.Empty(calendar);
        Assert.Empty(hires);
    }
}
