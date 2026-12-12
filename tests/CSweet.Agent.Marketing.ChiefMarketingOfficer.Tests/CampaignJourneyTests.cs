using CSweet.Agent.SDK;
using CSweet.Agent.Testing;
using CSweet.WorkManagement.Contracts;

namespace CSweet.Agent.Marketing.ChiefMarketingOfficer.Tests;

public partial class CampaignJourneyTests
{
    [Fact]
    public async Task Advisory_research_and_corrected_creative_are_bound_to_CEO_and_sources()
    {
        scripts.Enqueue("What is the audience?");
        Assert.Contains("audience", await Chat("How should we grow?"));
        await Chat("Preferences no cold calls");
        scripts.Enqueue("Check local rates [1].");
        var research = await Chat("Research Tacoma radio media kit");
        Assert.Contains("https://radio.example/kit", research);
        Assert.DoesNotContain("file://", research);
        Assert.Contains("partial", research);
        Assert.Equal("Tacoma radio media kit", Assert.Single(queries));
        scripts.Enqueue("""{"positioning":"A","measurement":"B","placements":[]}""");
        var reply = await Chat(Plan,start);
        Assert.Contains(Code, reply);
        Assert.Contains("exactly 2 placements", prompts.Last());
        Assert.Contains("no cold calls", prompts.Last());
        Assert.Contains("Test Roasters", prompts.Last());
        Assert.Contains("radio.example", prompts.Last());
        Assert.Equal(66.67m,(await Current()).Slots[0].Cap);
        Assert.Equal(100.01m,(await Current()).Slots.Sum(x => x.Cap));
        Assert.Equal(reply,await Chat(Plan,start));
        Assert.Equal(4,prompts.Count);
        Assert.Empty(calendar);
        Assert.Empty(assignments);
    }

    [Fact]
    public async Task Approval_binds_edited_copy_and_each_due_handoff_is_accepted_once()
    {
        await Chat(Plan,start);
        await Chat($"Copy {Code} 1 | Visit the tasting room on Sunday");
        await Chat("Route abcde1234567.2 1 | Kai");
        Assert.Contains("stale", await Chat($"Approve {Code}"));
        const string current = "abcde1234567.3";
        await Chat($"Approve {current} except radio");
        Assert.Empty(calendar);
        var id = Guid.NewGuid();
        Assert.Contains("Scheduled", await Chat($"Approve {current}",id));
        await Chat($"Approve {current}",id);
        Assert.Equal(3,calendar.Count);
        await Wake(0);
        Assert.Empty(sent);
        now = (await Current()).Slots[0].Due;
        await Wake(0,ceo);
        await Wake(0,offset:-1);
        Assert.Empty(sent);
        await Wake(0);
        await Wake(0);
        var assignment = Assert.Single(assignments.Values);
        Assert.Contains("Visit the tasting room on Sunday",assignment.Instruction);
        Assert.DoesNotContain("100.01",assignment.Instruction);
        Assert.Equal(assignment.Id,(await Current()).Slots[0].Assignment);
        now = now.AddDays(2);
        await Recover();
        await Wake(1);
        Assert.Single(sent.Values, x => x.Content.Contains("CEO handoff"));
        var report = await Chat($"Results {current} 1 | 80 | 50 | 10 | 320 | POS, April 5");
        Assert.Contains("CAC 8 USD",report);
        Assert.Contains("ROAS 4",report);
        Assert.Contains("Over plan",report);
        Assert.Contains("1/2",report);
        await Chat($"Results {current} 2 | 0 | 0 | 0 | 0 | April 7 CRM");
        now = now.AddDays(7);
        await Recover();
        await Wake(2);
        Assert.Single(sent.Values, x => x.Content.Contains("Seven-day review"));
        Assert.Equal("Reviewed",(await Current()).Phase);
        Assert.Contains("No active",await Chat("Active"));
    }

    [Fact]
    public async Task Creative_hire_and_tracked_brief_replay_without_duplicates()
    {
        await Chat(Plan,start);
        var id = Guid.NewGuid();
        for (int i = 0; i < 2; ++i)
        {
            Assert.Contains("Pending",await Chat($"Hire {Code} generative artist"));
            Assert.Contains("Tracked request",await Chat($"Brief {Code} 1 | Kai",id));
        }
        Assert.Single(hires);
        Assert.Contains("portrait image",Assert.Single(assignments.Values).Instruction);
        Assert.Single(sent);
        Assert.Empty(calendar);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Approval_verifies_current_CEO_and_private_room(bool roleChanged)
    {
        await Chat(Plan,start);
        isCeo = !roleChanged;
        direct = roleChanged;
        Assert.Contains("private direct",await Chat($"Approve {Code}"));
        await Chat("Research secret");
        Assert.Empty(queries);
        Assert.Empty(calendar);
        Assert.Single(prompts);
    }

    [Fact]
    public async Task Aborted_schedule_and_send_resume_after_platform_commit()
    {
        await Chat(Plan,start);
        failSchedule = true;
        await Chat($"Approve {Code}");
        Assert.Single(calendar);
        Assert.Equal("Scheduling",(await Current()).Phase);
        await Recover();
        Assert.Equal(3,calendar.Count);
        now = (await Current()).Slots[0].Due;
        failSend = true;
        await Wake(0);
        Assert.Null((await Current()).Slots[0].Delivery);
        await Recover();
        Assert.Contains("Sent to CEO",(await Current()).Slots[0].Delivery);
        Assert.Single(sent);
    }

    [Fact]
    public async Task Stop_is_durable_before_calendar_cleanup()
    {
        await Chat(Plan,start);
        await Chat($"Approve {Code}");
        await Chat($"Stop {Code}");
        Assert.All(calendar.Values,e => Assert.True(e.Cancelled));
        now = (await Current()).Slots[0].Due;
        await Wake(0);
        await Recover();
        await Chat($"Approve {Code}");
        Assert.Equal("Stopped",(await Current()).Phase);
        Assert.Empty(sent);
    }

    [Theory]
    [InlineData("role")]
    [InlineData("operator")]
    [InlineData("edited")]
    [InlineData("late")]
    [InlineData("deleted")]
    [InlineData("ok")]
    public async Task Media_delivery_checks_live_authority_asset_and_exact_calendar(string condition)
    {
        var media = Guid.NewGuid();
        await Chat(Plan,start);
        await Chat($"Media {Code} 1",asset:media);
        await Chat("Route abcde1234567.2 1 | Kai");
        await Chat("Approve abcde1234567.3");
        now = (await Current()).Slots[0].Due;
        if (condition == "role") isCeo = false;
        if (condition == "operator") available = false;
        if (condition == "late") now = now.AddHours(2);
        if (condition == "deleted") history.RemoveAll(m => m.Attachments.Count > 0);
        if (condition == "edited") calendar[calendar.Keys.First()] = calendar.Values.First() with { Revision = 2 };
        await Wake(0);
        await Wake(0);
        if (condition == "ok") Assert.Equal(media,Assert.Single(forwarded));
        else
        {
            Assert.Empty(forwarded);
            if (condition == "role") Assert.Empty(sent);
            else Assert.Contains("Held",Assert.Single(sent.Values).Content);
        }
        Assert.Empty(assignments);
    }

    [Fact]
    public async Task Ambiguous_local_time_fails_before_generation()
    {
        zone = "America/Los_Angeles";
        Assert.Contains("clock change",await Chat(Plan.Replace("2027-04-05 09:00","2027-11-07 01:30"), start));
        Assert.Empty(prompts);
    }

    [Fact]
    public async Task Allocation_and_repair_limits_are_enforced()
    {
        scripts.Enqueue("{}");
        scripts.Enqueue("{}");
        Assert.Contains("one correction",await Chat(Plan));
        Assert.Equal(2,prompts.Count);
        await Chat(Plan,start);
        Assert.Contains("exceed",await Chat($"Allocate {Code} | 55 | 55"));
        await Chat($"Allocate {Code} | 10.50 | 0");
        Assert.Equal(10.5m,(await Current()).Slots.Sum(x => x.Cap));
        Assert.Empty(calendar);
    }

    [Fact]
    public async Task Organic_publication_requires_an_account_and_its_own_revision_approval()
    {
        await Chat(Plan,start);
        Assert.Contains("zero allocation",await Chat($"Publish {Code} 1 | Kai | @testroasters"));
        await Chat($"Allocate {Code} | 0 | 90");
        var review = await Chat("Publish abcde1234567.2 1 | Kai | @testroasters");
        Assert.Contains("authorize posts abcde1234567.3",review);
        await Chat("Approve abcde1234567.3");
        await Chat("Authorize posts abcde1234567.2");
        await Chat("Authorize posts abcde1234567.3 if approved by legal");
        Assert.Empty(calendar);
        await Chat("Authorize posts abcde1234567.3");
        Assert.Empty(assignments);
        now = (await Current()).Slots[0].Due;
        await Wake(0);
        await Recover();
        string request = Assert.Single(assignments.Values).Instruction;
        Assert.Contains("@testroasters",request);
        Assert.Contains("Visit our open day",request);
        Assert.Contains("No paid promotion",request);
        Assert.Null((await Current()).Slots[0].Results);
    }

    [Fact]
    public async Task Auto_mix_uses_model_fit_but_computes_cadence_and_money()
    {
        scripts.Enqueue("""{"channels":["Streaming audio","Transit billboard"],"rationale":"Compare commute contexts."}""");
        var response = await Chat(Plan.Replace("Instagram, Local radio","auto"),start);
        Assert.Contains("Compare commute contexts.",response);
        Assert.Contains("Transit billboard",prompts.Last());
        var plan = await Current();
        Assert.Equal("Streaming audio",plan.Slots[0].Channel);
        Assert.Equal(plan.Slots[0].Due.AddDays(2),plan.Slots[1].Due);
        Assert.Equal(100.01m,plan.Slots.Sum(x => x.Cap));
        Assert.Empty(calendar);
    }

    [Fact]
    public async Task Scenario_calculates_contribution_and_rounds_up_required_customers()
    {
        var text = await Chat("Economics USD 600 | 30 | 80 | 45");
        Assert.Contains("Target CAC 20.00",text);
        Assert.Contains("450.00 before fixed costs",text);
        Assert.Contains("18 incremental customers",text);
        Assert.Contains("No positive",await Chat("Economics CAD 100 | 5 | 10 | 12"));
        Assert.Empty(prompts);
    }

    [Fact]
    public async Task Zero_budget_and_invalid_results_never_grant_spend_or_invent_outcomes()
    {
        scripts.Enqueue("""{"positioning":"Offer","measurement":"Sales","placements":[{"copy":"Free trial","test":"Tagged link","creative":"Image","priority":"organic"}]}""");
        await Chat(Plan.Replace("100.01","0").Replace("Instagram, Local radio","Instagram"),start);
        Assert.Equal(0,(await Current()).Slots.Single().Cap);
        await Chat($"Approve {Code}");
        now = (await Current()).Slots[0].Due;
        await Wake(0);
        Assert.Contains("No publication",Assert.Single(sent.Values).Content);
        await Chat($"Results {Code} 1 | 0 | 0 | 3 | 5 | CRM");
        Assert.Null((await Current()).Slots[0].Results);
    }

    [Fact]
    public async Task Export_creates_one_CEO_document_on_replay()
    {
        var docs = new Dictionary<string, ArtifactDocument>();
        platform.RegisterCapability<CreateArtifactDocument,ArtifactDocument>(PlatformCapabilities.ArtifactCreate,(q,_) =>
        {
            Assert.Equal(ceo,q.StewardOrganizationUserId);
            Assert.Equal(chat,q.OriginConversationId);
            Assert.Contains("Local radio",q.Content);
            Assert.Contains("100.01",q.Content);
            docs.TryAdd(q.IdempotencyKey,new(Guid.NewGuid(),q.Title,q.DocumentType,"Draft",null,null,null,chat,null,[]));
            return Task.FromResult(docs[q.IdempotencyKey]);
        });
        await Chat(Plan,start);
        var id = Guid.NewGuid();
        var link = await Chat($"Export {Code}",id);
        Assert.Equal(link,await Chat($"Export {Code}",id));
        Assert.Contains(Assert.Single(docs.Values).Id.ToString(),link);
    }

    [Fact]
    public async Task Tracked_artist_update_publishes_only_the_shared_result()
    {
        await Chat(Plan,start);
        await Chat($"Brief {Code} 1 | Kai");
        var d = Assert.Single(assignments.Values);
        var update = new TrackingUpdate(Guid.NewGuid(),Guid.NewGuid(),d.Id,2,"Progress","Awaiting art direction.",now,now);
        var reports = new List<PublishDelegationReportRequest>();
        platform.RegisterCapability<PendingTrackingRequest,PendingTrackingUpdate[]>(DelegationCapabilities.Pending,
            (_,_) => Task.FromResult<PendingTrackingUpdate[]>(reports.Count==0 ? [new(d.Id,update.WorkItemId,update)] : []));
        platform.RegisterCapability<PublishDelegationReportRequest,DelegationSnapshot>(DelegationCapabilities.Publish,(r,_) =>
        {
            Assert.Equal(d.Id,r.DelegationId);
            Assert.Equal(update.Id,r.UpdateId);
            reports.Add(r);
            return Task.FromResult(d);
        });
        var hint = new WorkTrackingWake(update.WorkItemId,d.Id);
        await Host().DeliverEventAsync(DelegationCapabilities.Changed,hint,update.Id);
        await Host().DeliverEventAsync(DelegationCapabilities.Changed,hint,update.Id);
        Assert.Equal("Kai reports (Progress) — Awaiting art direction.",Assert.Single(reports).Summary);
    }

    [Fact]
    public async Task Source_message_cannot_be_substituted_by_recalled_or_unrelated_text()
    {
        await Chat(Plan,start);
        var other = Guid.NewGuid();
        history.Add(new(other,2,chat,colleague,"Kai","Agent",$"Approve {Code}",now));
        Assert.Contains("verify",await Chat($"Approve {Code}",other));
        Assert.Empty(calendar);
    }

    [Fact]
    public async Task Package_contract_and_metrics()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "csweet-plugin.json");
        var manifest = await AgentManifestLoader.LoadAsync(path, default);
        Assert.Equal(new MarketingOfficer().AgentId, manifest.Id);
        Assert.Equal(MarketingOfficer.AgentVersion,manifest.Version);
        Assert.Contains("chief-marketing-officer",manifest.RolePolicy!.DeclaredRoleKeys);
        Assert.Contains(MarketingOfficer.Performance,manifest.Capabilities);
        var result = await Host().ExecuteCapabilityAsync(MarketingOfficer.Performance,
            new { spend=0, leads=0, customers=0, revenue=0 });
        Assert.True(result.Succeeded);
        Assert.Equal(System.Text.Json.JsonValueKind.Null,result.Value!.Value.GetProperty("acquisitionCost").ValueKind);
        Assert.False((await Host().ExecuteCapabilityAsync(MarketingOfficer.Performance,
            new { spend=0, leads=2, customers=3, revenue=0 })).Succeeded);
    }

    [Fact]
    public async Task Delivery_halts_after_three_failures_and_stop_retires_the_schedule()
    {
        await Chat(Plan,start);
        await Chat($"Approve {Code}");
        now = (await Current()).Slots[0].Due;
        platform.RegisterCapability<CalendarQuery,BusinessCalendarView>(CalendarCapabilities.Read,
            (_,_) => throw Failure(CalendarCapabilities.Read));
        for (int i=0;i<4;i++) await Recover();
        var blocked = await Current();
        Assert.Equal("Blocked",blocked.Phase);
        Assert.Equal(3,blocked.Failures);
        Assert.Contains("halted",Assert.Single(sent.Values).Content);
        Assert.Contains("Stopped",await Chat($"Stop {Code}"));
        Assert.Contains("No active",await Chat("Active"));
    }

    private sealed class LiveFactAttribute : FactAttribute
    {
        public LiveFactAttribute()
        {
            if (TestModelEndpoint.FromEnvironment("CSWEET_TEST_MODEL") == null)
                Skip = "Set CSWEET_TEST_MODEL_URL and CSWEET_TEST_MODEL_MODEL to exercise production inference.";
        }
    }

    [LiveFact]
    public async Task Live_channel_judgment_produces_reviewable_then_scheduled_plan()
    {
        var reply = await Chat(Plan,start,live:TestModelEndpoint.FromEnvironment("CSWEET_TEST_MODEL"));
        Assert.Contains(Code,reply);
        var slots = (await Current()).Slots;
        Assert.NotEqual(slots[0].Content.Copy,slots[1].Content.Copy);
        Assert.True(slots.Sum(x => x.Cap) <= 100.01m);
        Assert.Empty(calendar);
        await Chat($"Approve {Code}");
        Assert.Equal(3,calendar.Count);
    }
}
