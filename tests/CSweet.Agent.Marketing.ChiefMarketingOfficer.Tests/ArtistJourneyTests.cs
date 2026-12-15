#if ARTIST_JOURNEY
using System.Text.Json;
#if ARTIST_COMFYUI
using CSweet.Agent.GenerativeArtist.ComfyUI;
#else
using CSweet.Agent.GenerativeArtist;
#endif
using CSweet.Agent.SDK;
using CSweet.Agent.Testing;
using CSweet.WorkManagement.Contracts;

namespace CSweet.Agent.Marketing.ChiefMarketingOfficer.Tests;

public partial class CampaignJourneyTests
{
    // Optional compatibility test against a separately built package. No agent is installed.
    [Fact]
    [Trait("Category", "AgentHarness")]
    public async Task Actual_marketing_brief_reaches_artist_once_across_restart()
    {
        await Chat(Plan,start);
        await Chat($"Brief {Code} 1 | Kai");
        var delegation = Assert.Single(assignments.Values);
        var runtime = new AgentTestRuntime();
        Guid provider = Guid.NewGuid(), operation = Guid.NewGuid(), message = Guid.NewGuid();
        var source = new CommunicationMessage(message,1,directRoom,self,"Elena","Agent",delegation.Instruction,now);
        var jobs = new List<MediaJob>();
        runtime.RegisterCapability<JsonElement,object>(DelegationCapabilities.Create, (_,_) => throw new InvalidOperationException());
        runtime.RegisterCapability<ReadDelegationRequest,DelegationSnapshot[]>(DelegationCapabilities.Read,
            (_,_) => Task.FromResult(new[] { delegation }));
        runtime.RegisterCapability<DelegationResponseRequest,DelegationSnapshot>(DelegationCapabilities.Respond,(r,_) =>
        {
            Assert.Equal(delegation.Id,r.DelegationId);
            delegation = delegation with { Status = "Active", ExecutionMessageId = message, Revision = delegation.Revision + 1 };
            return Task.FromResult(delegation);
        });
        runtime.RegisterCapability<JsonElement,CommunicationMessages>(CommunicationCapabilities.ChatRead,
            (_,_) => Task.FromResult(new CommunicationMessages([source])));
        runtime.RegisterCapability<JsonElement,JsonElement>(PlatformCapabilities.LlmChatStream,(q,_) =>
        {
            var system = q.GetProperty("messages")[0].GetProperty("text").GetString()!;
            var classify = system.Contains("Classify the current outer request", StringComparison.Ordinal);
            if (!classify) Assert.Contains("portrait image of two coffee cups",q.GetProperty("messages")[1].GetProperty("text").GetString());
            var text = classify ? """{"kind":"Other"}""" :
                """{"action":"image","prompt":"Two coffee cups in a portrait composition","negativePrompt":"","reply":"","technique":""}""";
            return Task.FromResult(JsonSerializer.SerializeToElement(new { text, role="assistant" }));
        });
        runtime.RegisterCapability<ReadMediaJobRequest,MediaJob[]>(PlatformCapabilities.MediaJobRead,(_,_) => Task.FromResult(jobs.ToArray()));
        runtime.RegisterCapability<ReadMediaProviderCatalogRequest,MediaProviderSummary[]>(PlatformCapabilities.MediaProviderCatalogRead,
            (q,_) => Task.FromResult(new MediaProviderSummary[] {
                new(provider,"test","1",[q.OperationTypeKeys!.Single()],JsonSerializer.SerializeToElement(new Dictionary<string,object> { ["media.production.v1"] = new {} }),true)
                    { Operations = [new(operation,"test",q.OperationTypeKeys!.Single(),true)] } }));
        runtime.RegisterCapability<RequestMediaJobRequest,MediaJob>(PlatformCapabilities.MediaJobRequest,(q,_) =>
        {
            Assert.Equal(delegation.Id,q.Origin?.DelegationId);
            Assert.Equal(directRoom,q.Origin?.ConversationId);
            Assert.Equal("media.image.generate.v1",q.OperationTypeKey);
            var job = new MediaJob(Guid.NewGuid(),Guid.Empty,null,provider,q.OperationTypeKey,"Queued",[],null,null,1,now,now) { Origin = q.Origin };
            jobs.Add(job);
            return Task.FromResult(job);
        });

        async Task<AgentTestHost> Artist()
        {
            var host = new AgentTestHost(new GenerativeArtistAgent(),runtime,
                new(colleague.ToString(),"Kai",null,"Artist",null,[],null,null,null),org.ToString(),installation.ToString());
            var result = await host.ApplyConfigurationAsync(new(installation,"1.0",new Dictionary<string,JsonElement>
            {
                ["llmProviderId"] = JsonSerializer.SerializeToElement(provider),
                ["llmModel"] = JsonSerializer.SerializeToElement("scripted")
            },[],1,"fixture"));
            Assert.True(result.Succeeded,result.Error);
            return host;
        }
        var first = await Artist();
        await first.DeliverEventAsync(DelegationCapabilities.Received,new DelegationWake(delegation.Id));
        Assert.Equal("Active",delegation.Status);
        var input = new CommunicationMessageReceivedEvent(provider,directRoom.ToString(),self.ToString(),
            delegation.Instruction,null,Guid.NewGuid(),1,message);
        var sent = await first.DeliverEventAsync(CommunicationEvents.MessageReceived,input,message);
        Assert.True(sent.Succeeded,sent.Error);
        var accepted = Assert.Single(jobs);
        var replay = await (await Artist()).DeliverEventAsync(CommunicationEvents.MessageReceived,input,message);
        Assert.True(replay.Succeeded,replay.Error);
        Assert.Equal(accepted.Id,Assert.Single(jobs).Id);
    }
}
#endif
