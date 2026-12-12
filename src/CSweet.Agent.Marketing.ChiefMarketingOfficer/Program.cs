using CSweet.Agent.Marketing.ChiefMarketingOfficer;
using CSweet.Agent.SDK;
using Microsoft.Extensions.Hosting;

if (args.Contains("--self-test", StringComparer.Ordinal))
{
    var manifest = await AgentManifestLoader.LoadAsync(Path.Combine(AppContext.BaseDirectory, "csweet-plugin.json"), default);
    var agent = new MarketingOfficer();
    var result = await new AgentTestRuntime().ExecuteCapabilityAsync(agent, MarketingOfficer.Performance,
        new { spend = 250, leads = 100, customers = 10, revenue = 1250 });
    if (agent.AgentId != manifest.Id || manifest.Version != agent.Version || !result.Succeeded)
        throw new InvalidOperationException("The marketing agent failed its package check.");
    Console.WriteLine(result.Value);
    return;
}

var builder = Host.CreateApplicationBuilder(args);
builder.AddCSweetAgent<MarketingOfficer>();
await builder.Build().RunAsync();
