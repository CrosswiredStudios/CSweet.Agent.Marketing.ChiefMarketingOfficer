using System.Text.Json;
using System.Text.RegularExpressions;
using CSweet.Agent.SDK;
using CSweet.WorkManagement.Contracts;

namespace CSweet.Agent.Marketing.ChiefMarketingOfficer;

public sealed partial class MarketingOfficer : CSweetAgentBase
{
    public const string AgentVersion = "0.2.1";
    public const string Performance = "marketing.performance.v1";
    public override string AgentId => "com.csweet.chief-marketing-officer";
    public override string Version => AgentVersion;
    internal Func<DateTimeOffset> Now { get; init; } = () => DateTimeOffset.UtcNow;

    protected override AgentConfigurationBuilder Configure(AgentConfigurationBuilder builder) => builder
        .LlmProvider("llmProviderId", "Reasoning service", required: true)
        .LlmModel("llmModel", "Reasoning model", "llmProviderId", required: true);

    private const string Guide = """
        Tell me about your offer, ideal customer, geography, goal and constraints. We can compare channels and economics before you commit.
        • Preferences <brand, audience, exclusions and measurement rules>
        • Economics USD 600 | 30 | 80 | 45 (spend, target new customers, revenue and variable cost per customer)
        • Research <public search phrase> or Clear research
        • Plan Spring trial | USD 500 | 2027-04-05 09:00 | 2 | Instagram, Local radio | Win 20 new customers in Tacoma. Friendly tone.
        The number after the local start is days between slots. Repeat a channel for a sequence. Zero budget works. Use auto for a recommended channel mix.
        • Team · Hire CODE artist · Hire CODE generative artist · Brief CODE 1 | employee name
        • Show CODE · Copy CODE 1 | new copy · Route CODE 1 | employee name or CEO · Media CODE 1 with one file
        • Publish CODE 1 | operator name | exact account (organic only) · Authorize posts CODE
        • Allocate CODE | cap for slot 1 | cap for slot 2 (one per slot)
        • Export CODE · Approve CODE · Stop CODE · Active
        • Results CODE 1 | spend | leads | new customers | revenue | evidence
        • Report CODE · Analyze CODE
        Use the full code including the revision. Approve schedules preparation only. Authorize posts requests publishing through the chosen operator. No spending.
        """;

    protected override Task<AgentWorkResult> ExecuteCapabilityCoreAsync(AgentCapabilityRequest request,
        AgentRuntimeContext context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request.Capability == "assistant.converse.v1")
            return Task.FromResult(AgentWorkResult.Success(new { message = Guide }));
        if (request.Capability != Performance) return Task.FromResult(AgentWorkResult.Failure("Unsupported marketing capability."));
        try
        {
            var a = request.Arguments;
            if (a.ValueKind == JsonValueKind.Object && a.EnumerateObject().Count() == 4 &&
                a.TryGetProperty("spend", out var spend) && a.TryGetProperty("leads", out var leads) &&
                a.TryGetProperty("customers", out var customers) && a.TryGetProperty("revenue", out var revenue))
            {
                var result = new PerformanceReport(spend.GetDecimal(), leads.GetInt32(), customers.GetInt32(), revenue.GetDecimal());
                result.Validate();
                return Task.FromResult(AgentWorkResult.Success(result));
            }
        }
        catch (Exception ex) when (ex is FormatException or InvalidOperationException or BriefError) { }
        return Task.FromResult(AgentWorkResult.Failure("Provide spend, leads, customers and revenue as valid nonnegative numbers. Customers are a subset of leads."));
    }

    // The shared dispatcher runs before role chat. Only explicitly reviewed marketing commands may delegate.
    public override Task<DelegationIntent> ClassifyDelegationIntentAsync(CommunicationMessageReceivedEvent incoming,
        AgentRuntimeContext context, CancellationToken token) => Task.FromResult(new DelegationIntent("Other", null, null, null, null));

    public override Task<string> SummarizeDelegationUpdateAsync(DelegationSnapshot delegation, TrackingUpdate update,
        AgentRuntimeContext context, CancellationToken token) =>
        Task.FromResult(Clip($"{delegation.RecipientName} reports ({update.Kind}) — {update.Summary}", 3900));

    private sealed record Session(AgentRuntimeContext Context, CommunicationMessageReceivedEvent Turn, Guid Chat, Guid Ceo,
        Guid Self, OrganizationSnapshotResponse Org, CommunicationMessage Source, IReadOnlyList<CommunicationMessage> Messages)
    {
        public PlatformCapabilityClient Platform => Context.Platform;
        public string BookKey => $"cmo.book.{Chat:N}.{Ceo:N}";
    }

    private static string Clip(string value, int max) => value[..Math.Min(value.Length, max)];
    private static string StateKey(string key) => $"cmo.campaign.{key}";

    private static Task<AgentOperatingState<T>> Save<T>(PlatformCapabilityClient platform, string key, T payload,
        long? revision, string mutation, CancellationToken ct)
    {
        if (JsonSerializer.Serialize(payload, JsonSerializerOptions.Web).Length > AgentOperatingStateValidation.MaximumPayloadCharacters)
            throw new BriefError("The campaign exceeds platform storage. Shorten the brief or split it into smaller flights.");
        return platform.WriteOperatingStateAsync(new WriteAgentOperatingStateRequest<T>(key, "cmo." + typeof(T).Name, 1,
            "Active", new Dictionary<string,string>(), [], mutation, [], Guid.Empty, payload, revision,
            AgentOperatingStateKey.Create("cmo.write", new { key, mutation })), ct);
    }

    private static async Task<OrganizationSnapshotResponse?> Authority(AgentRuntimeContext c, Guid chat, Guid ceo,
        Guid self, CancellationToken ct)
    {
        var hub = await c.Platform.Communication.ReadHubAsync(ct);
        var dm = hub.Chats.SingleOrDefault(x => x.Id == chat);
        if (ceo == self || hub.CurrentOrganizationUserId != self || hub.IsReadOnlyPerspective ||
            dm is not { IsDirect: true, IsPrivate: true } || dm.Participants.Count != 2 ||
            !dm.Participants.Any(p => p.OrganizationUserId == self) ||
            !dm.Participants.Any(p => p.OrganizationUserId == ceo && p.EmployeeType == "Human")) return null;
        var org = await c.Platform.ReadOrganizationSnapshotAsync(ct);
        if (!Guid.TryParse(c.BusinessId, out var company) || org.OrganizationId != company) return null;
        var person = org.People.SingleOrDefault(p => p.Id == ceo && p.IsActive && p.EmployeeType == "Human");
        return person?.RoleId is Guid role && org.Roles.Any(r => r.Id == role && r.Name == "CEO") ? org : null;
    }

    public override async Task HandleEventAsync(AgentEventEnvelope message, AgentRuntimeContext c, CancellationToken ct)
    {
        if (message.EventType != CommunicationEvents.MessageReceived)
        {
            await base.HandleEventAsync(message, c, ct);
            return;
        }
        var turn = DeserializePayload<CommunicationMessageReceivedEvent>(message.Data);
        if (turn == null || turn.TurnId == Guid.Empty || !Guid.TryParse(turn.ConversationId, out var chat)) return;
        await using var stream = c.CreateTurnStream(turn.ConversationId, turn.TurnId, turn.Attempt, "Restricted");
        string answer;
        try
        {
            if (!Guid.TryParse(c.Identity?.EmployeeId, out var self) ||
                !Guid.TryParse(turn.Context?.GetValueOrDefault(CommunicationMessageContextKeys.SenderOrganizationUserId), out var ceo) ||
                turn.MessageId == Guid.Empty || await Authority(c, chat, ceo, self, ct) is not { } org)
                throw new BriefError("Campaign decisions require a private direct conversation with the current CEO.");
            var messages = (await c.Platform.Communication.ReadChatAsync(chat, ct)).Messages;
            var source = messages.SingleOrDefault(m => m.ChatId == chat && m.Id == turn.MessageId && m.SenderOrganizationUserId == ceo);
            if (source == null) throw new BriefError("I could not verify the original CEO message. Please resend it here.");
            var session = new Session(c, turn, chat, ceo, self, org, source, messages);
            answer = await Answer(session, ct);
        }
        catch (BriefError e) { answer = e.Message; }
        catch (AgentModelJsonException e) { answer = $"The model could not produce a usable campaign after one correction. {Clip(e.Problem, 350)} Please refine the brief or change the model."; }
        catch (PlatformCapabilityException e)
        {
            answer = $"I couldn't confirm {e.Capability} ({e.Code}). Check my grants and the current record before retrying. Use Show with the campaign code to verify saved work.";
        }
        catch (TimeZoneNotFoundException) { answer = "The administrator needs to correct the business time zone before scheduling."; }
        await stream.CommitAsync(answer, ct);
    }

    private async Task<string> Answer(Session s, CancellationToken ct)
    {
        var text = s.Source.Content.Trim();
        if (text.StartsWith("Campaign studio ·",StringComparison.Ordinal)) return await StudioReply(s,text,ct);
        var parts = text.Split('|', StringSplitOptions.TrimEntries);
        var words = parts[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var cmd = words.FirstOrDefault()?.ToLowerInvariant();
        if (cmd is "help" or "commands") return Guide;
        if (text.Equals("team", StringComparison.OrdinalIgnoreCase))
            return "Use an exact active employee name. Verify account access and suitability before assigning.\n" +
                string.Join("\n", s.Org.People.Where(p => p.IsActive && p.Id != s.Self && p.Id != s.Ceo).Take(80)
                    .Select(p => $"{p.DisplayName} · {p.EmployeeType} · {s.Org.Roles.FirstOrDefault(r => r.Id == p.RoleId)?.Name}"));
        if (text.Equals("active", StringComparison.OrdinalIgnoreCase)) return await Active(s, ct);
        if (cmd == "economics" && parts.Length > 1) return Economics(parts);
        if (cmd == "authorize" && words.Length == 3 && words[1].Equals("posts", StringComparison.OrdinalIgnoreCase) && parts.Length == 1)
            words = ["authorize", words[2]];
        else if (cmd == "authorize") throw new BriefError("Use 'authorize posts CODE' only after reviewing the exact posting instructions.");
        if (cmd is "show" or "approve" or "publish" or "authorize" or "stop" or "copy" or "allocate" or "route" or "media" or "results" or "analyze" or "report" or "export" or "brief" or "hire")
        {
            if (words.Length >= 2 && Regex.IsMatch(words[1], @"^[a-f0-9]{12}(?:\.[0-9]{1,8})?$", RegexOptions.IgnoreCase))
                return await Command(s, cmd, words, parts, ct);
            if (cmd is "authorize" or "publish" or "approve" or "stop" or "hire" or "route" or "media" or "brief" or "results")
                throw new BriefError("Use the campaign code and revision shown on the draft. Send Help for command examples.");
        }

        var current = await s.Platform.ReadOperatingStateAsync<Notebook>(s.BookKey, ct);
        var book = current?.Payload ?? new();
        if (cmd == "preferences" || text.Equals("clear research", StringComparison.OrdinalIgnoreCase))
        {
            bool clear = cmd != "preferences";
            if (!clear && text.Length > 1512) throw new BriefError("Keep preferences within 1500 characters.");
            if (!clear && words.Length == 1) return $"Preferences — {book.Preferences}";
            var next = clear ? book with { Research = null } : book with { Preferences = text[12..].Trim() };
            await Save(s.Platform, s.BookKey, next, current?.Revision, s.Source.Id.ToString("N"), ct);
            return clear ? "Cleared search evidence for future plans." : $"Saved for future plans — {next.Preferences}";
        }
        if (cmd == "research" && text.Length > 9) return await Research(s, text[9..].Trim(), current, ct);
        if (cmd == "plan" && parts.Length > 1) return await Draft(s, parts, book, ct);
        return await Advise(s, book, text, ct);
    }
}

