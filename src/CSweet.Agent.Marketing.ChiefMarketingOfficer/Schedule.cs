using CSweet.Agent.SDK;
using CSweet.WorkManagement.Contracts;

namespace CSweet.Agent.Marketing.ChiefMarketingOfficer;

public sealed partial class MarketingOfficer
{
    private const string IndexKey = "cmo.active";
    private sealed record Registry(string[] Keys);

    private static async Task Register(PlatformCapabilityClient p, string key, bool active, CancellationToken ct)
    {
        var index = await p.ReadOperatingStateAsync<Registry>(IndexKey, ct);
        string[] keys = index?.Payload.Keys ?? [];
        if (keys.Contains(key) == active) return;
        if (active && keys.Length >= 20)
            throw new BriefError("Twenty campaigns are open. Stop an inactive schedule or wait for a performance review.");
        var next = new Registry(active ? [..keys, key] : keys.Where(k => k != key).ToArray());
        await Save(p, IndexKey, next, index?.Revision, $"{index?.Revision ?? 0}:{key}:{active}", ct);
    }

    private static async Task<string> Active(Session s, CancellationToken ct)
    {
        var index = await s.Platform.ReadOperatingStateAsync<Registry>(IndexKey, ct);
        List<string> items = [];
        foreach (var key in index?.Payload.Keys ?? [])
        {
            var c = (await s.Platform.ReadOperatingStateAsync<Campaign>(StateKey(key), ct))?.Payload;
            if (c != null && c.Ceo == s.Ceo && c.Chat == s.Chat)
                items.Add($"{c.Code} · {c.Title} · {c.Phase} · {c.Slots.Count(x => x.Delivery != null)}/{c.Slots.Length} processed");
        }
        return items.Count == 0 ? "No active schedules in this chat." : string.Join("\n", items);
    }

    private async Task<string> Approve(Session s, AgentOperatingState<Campaign> state, CancellationToken ct)
    {
        var c = state.Payload;
        if (c.Phase is not ("Draft" or "Scheduling")) return c.Describe();
        if (c.Slots[0].Due <= Now())
            throw new BriefError("The first slot has passed. Stop this schedule and submit a plan with a future start.");
        foreach (var x in c.Slots)
        {
            if (x.Recipient != null && Resolve(s, x.Recipient.Name) != x.Recipient)
                throw new BriefError("The assigned employee changed. Review the route before approving.");
            if (x.Asset != null && !Verified(x.Asset, s.Messages, c))
                throw new BriefError("I couldn't verify the approved asset. Reattach the file and review the new revision.");
        }
        // Index before the first calendar mutation. Recovery cannot launch a draft.
        await Register(s.Platform, c.Key, true, ct);
        if (c.Phase == "Draft")
        {
            c = c with { Phase = "Scheduling", Approval = s.Source.Id };
            state = await Save(s.Platform, state.StateKey, c, state.Revision, "approve:" + c.Code, ct);
        }
        var scheduled = await Schedule(s.Platform, s.Self, state, ct);
        return $"Scheduled {c.Slots.Length} handoff(s) including {c.Slots.Count(x => x.Account != null)} organic posting request(s) and a seven-day review for {scheduled.Payload.Code}. " +
            "No purchase or publication confirmed. Use Show to check delivery or Stop with the code to halt future work.";
    }

    private static bool Verified(Media m, IReadOnlyList<CommunicationMessage> messages, Campaign c) =>
        messages.Any(x => x.Id == m.Message && x.ChatId == c.Chat && x.SenderOrganizationUserId == c.Ceo &&
            x.Attachments.Any(a => a.MessageId == m.Message && a.Id == m.Attachment && a.MediaAssetId == m.Asset &&
                                    a.Sha256 == m.Hash && a.FileName == m.Name));

    private static async Task<AgentOperatingState<Campaign>> Schedule(PlatformCapabilityClient p, Guid self,
        AgentOperatingState<Campaign> state, CancellationToken ct)
    {
        // One idempotent calendar effect per slot. Keep the original request stable across crashes.
        var c = state.Payload;
        for (var i = 0; i <= c.Slots.Length; ++i)
        {
            var review = i == c.Slots.Length;
            if (review ? c.ReviewEvent.HasValue : c.Slots[i].CalendarId.HasValue) continue;
            var local = review ? c.ReviewLocal : c.Slots[i].Local;
            var title = review ? "Performance review" : $"Handoff {i+1}";
            var key = $"cmo:calendar:{c.Code}:{i}";
            var created = await p.Calendar.CreateAsync(new(new($"Marketing · {c.Code} · {title}",
                local, local.AddMinutes(5), c.Zone, ReminderMinutes: [0]), key), ct);
            if (created.Id == Guid.Empty || created.OwnerOrganizationUserId != self || created.Cancelled ||
                created.Event.StartLocal != local || created.Event.TimeZoneId != c.Zone)
                throw new BriefError("A calendar entry no longer matches the approved plan. Stop the schedule and check Calendar.");
            c = review ? c with { ReviewEvent = created.Id, ReviewRevision = created.Revision, Phase = "Scheduled" }
                : c.Replace(i, c.Slots[i] with { CalendarId = created.Id, CalendarRevision = created.Revision });
            state = await Save(p, state.StateKey, c, state.Revision, key, ct);
        }
        return state;
    }

    private static async Task<string> Stop(Session s, AgentOperatingState<Campaign> state, CancellationToken ct)
    {
        var c = state.Payload;
        if (c.Phase != "Stopped")
        {
            c = c with { Phase = "Stopped" };
            await Save(s.Platform, state.StateKey, c, state.Revision, $"stop:{c.Code}", ct);
        }
        await Register(s.Platform, c.Key, false, ct);
        int errors = 0;
        var remaining = c.Slots.Where(x => x.Delivery == null).Select(x => (x.CalendarId, x.CalendarRevision, x.Due))
            .Append((c.ReviewEvent, c.ReviewRevision, c.ReviewDue));
        foreach (var (id, rev, due) in remaining)
        {
            if (id == null || rev == null) continue;
            try
            {
                var view = await s.Platform.Calendar.ReadAsync(new(due.AddDays(-1), due.AddDays(1)), ct);
                var occ = view.Occurrences.FirstOrDefault(x => x.EventId == id && !x.Series.Cancelled);
                if (occ == null) continue;
                if (occ.Series.OwnerOrganizationUserId != s.Self || occ.Series.Revision != rev) { errors++; continue; }
                await s.Platform.Calendar.CancelAsync(new(id.Value, rev.Value), ct);
            }
            catch (PlatformCapabilityException) { errors++; }
        }
        return $"Stopped future handoffs for {c.Code}. Check with recipients about any work already sent." +
            (errors > 0 ? $" Check Calendar for {errors} unconfirmed cancellation(s)." : "");
    }

    public override Task HandleCalendarReminderAsync(CalendarReminderDueEvent reminder, AgentRuntimeContext context, CancellationToken ct)
    {
        if (!Guid.TryParse(context.Identity?.EmployeeId, out var self) || reminder.RecipientOrganizationUserId != self ||
            reminder.EventId == Guid.Empty || reminder.Start > Now()) return Task.CompletedTask;
        return Reconcile(context, self, reminder, ct);
    }

    public override Task HandleAttentionReviewAsync(AgentAttentionReviewContext review, AgentRuntimeContext context, CancellationToken ct) =>
        Guid.TryParse(context.Identity?.EmployeeId, out var self) ? Reconcile(context, self, null, ct) : Task.CompletedTask;

    private async Task Reconcile(AgentRuntimeContext context, Guid self, CalendarReminderDueEvent? wake, CancellationToken ct)
    {
        var p = context.Platform;
        var index = await p.ReadOperatingStateAsync<Registry>(IndexKey, ct);
        foreach (var key in index?.Payload.Keys ?? [])
        {
            var state = await p.ReadOperatingStateAsync<Campaign>(StateKey(key), ct);
            if (state == null) continue;
            var c = state.Payload;
            if (c.Phase is "Stopped" or "Reviewed")
            {
                await Register(p, key, false, ct);
                continue;
            }
            if (c.Approval == null || c.Phase is not ("Scheduling" or "Scheduled")) continue;
            if (wake != null && !c.Slots.Any(x => x.CalendarId == wake.EventId && x.Due == wake.Start) &&
                !(c.ReviewEvent == wake.EventId && c.ReviewDue == wake.Start)) continue;
            if (c.Phase == "Scheduled" && c.Slots.All(x => x.Delivery != null || x.Due > Now()) && c.ReviewDue > Now()) continue;
            try
            {
                var org = await Authority(context, c.Chat, c.Ceo, self, ct);
                if (org == null) continue;
                if (c.Phase == "Scheduling") state = await Schedule(p, self, state, ct);
                for (int i = 0; i < c.Slots.Length; ++i)
                {
                    var slot = state.Payload.Slots[i];
                    if (slot.Delivery != null || slot.Due > Now() || wake != null && slot.CalendarId != wake.EventId) continue;
                    state = await Deliver(p, self, org, state, i, ct);
                }
                c = state.Payload;
                if (c.ReviewDue > Now() || c.Reviewed || c.Slots.Any(x => x.Delivery == null)) continue;
                if (await Live(p, self, c.ReviewEvent, c.ReviewRevision, c.ReviewDue, ct))
                    await p.Communication.SendMessageAsync(c.Chat,
                        $"Seven-day review · {c.Code} · {c.Title}\n{c.Report()}\nCheck sales attribution, costs and margin before scaling. Use 'analyze {c.Code}' for recommendations.",
                        $"cmo:review:{key}", ct);
                await Save(p, state.StateKey, c with { Phase = "Reviewed", Reviewed = true }, state.Revision, "review:" + key, ct);
                await Register(p, key, false, ct);
            }
            catch (Exception ex) when (ex is PlatformCapabilityException or BriefError)
            {
                // A saved effect may already exist. Read again, retain its identity, bound retry attempts.
                await RecordFailure(context, self, key, ex, ct);
            }
        }
    }

    private static async Task RecordFailure(AgentRuntimeContext ctx, Guid self, string key, Exception error, CancellationToken ct)
    {
        var p = ctx.Platform;
        var latest = await p.ReadOperatingStateAsync<Campaign>(StateKey(key), ct);
        if (latest?.Payload is not { Phase: "Scheduling" or "Scheduled" } c) return;
        bool block = c.Failures >= 2 || error is BriefError || PlatformCapabilityResult.IsContractViolation(error);
        var updated = c with { Failures = c.Failures + 1, Phase = block ? "Blocked" : c.Phase };
        await Save(p, latest.StateKey, updated, latest.Revision, $"failure:{latest.Revision}", ct);
        if (block && await Authority(ctx, c.Chat, c.Ceo, self, ct) != null)
            await p.Communication.SendMessageAsync(c.Chat,
                $"Campaign {c.Code} halted. Verify calendar, grants, attachment access and prior receipts before stopping or replacing this schedule. No further automatic attempts.",
                $"cmo:blocked:{key}", ct);
    }

    private static async Task<bool> Live(PlatformCapabilityClient p, Guid self, Guid? id, long? revision,
        DateTimeOffset due, CancellationToken ct)
    {
        var view = await p.Calendar.ReadAsync(new(due.AddDays(-1), due.AddDays(1)), ct);
        return view.ActorId == self && view.Occurrences.Any(x => x.EventId == id && x.Start == due &&
            x.Series.Id == id && !x.Series.Cancelled && x.Series.Revision == revision && x.Series.OwnerOrganizationUserId == self);
    }

    private async Task<AgentOperatingState<Campaign>> Deliver(PlatformCapabilityClient p, Guid self,
        OrganizationSnapshotResponse org, AgentOperatingState<Campaign> state, int i, CancellationToken ct)
    {
        var c = state.Payload;
        var x = c.Slots[i];
        var key = $"cmo:launch:{c.Code}:{i}";
        string? hold = null;
        if (!await Live(p, self, x.CalendarId, x.CalendarRevision, x.Due, ct)) hold = "Calendar cancelled, changed or unavailable";
        else if (Now() - x.Due > TimeSpan.FromHours(1)) hold = "Missed the approved launch window";
        else if (x.Recipient is { } r && !org.People.Any(a => a.Id == r.Id && a.IsActive && a.DisplayName == r.Name &&
            a.EmployeeType == r.Type && a.AgentInstallationId == r.Installation && (a.EmployeeType == "Human" || a.AgentInstallationId.HasValue))) hold = "Operator changed or inactive";
        else if (x.Asset != null && !Verified(x.Asset, (await p.Communication.ReadChatAsync(c.Chat, ct)).Messages, c))
            hold = "Original media unavailable";
        Dispatch receipt;
        if (hold != null)
        {
            receipt = new($"Held — {hold}. Review prior receipts before rescheduling.", null);
            await p.Communication.SendMessageAsync(c.Chat, $"{c.Code} · slot {i+1}. {receipt.Message}", key + ":hold", ct);
        }
        else if (x.Recipient == null)
        {
            var note = $"CEO handoff · {c.Code} · slot {i+1}\n{c.Launch(i)}";
            var result = x.Asset == null ? await p.Communication.SendMessageAsync(c.Chat, note, key, ct)
                : await p.Communication.SendMessageAsync(c.Chat, note, new Guid[] { x.Asset.Asset }, key, ct);
            receipt = new($"Sent to CEO for manual action · {result.Id}", null);
        }
        else
        {
            receipt = await Assign(p, c, x.Recipient, c.Launch(i), key, "Return placement evidence or a blocker.", x.Asset, ct);
            await p.Communication.SendMessageAsync(c.Chat, $"{c.Code} · slot {i+1}. {receipt.Message}", key + ":receipt", ct);
        }
        var next = c.Replace(i, x with { Delivery = receipt.Message, Assignment = receipt.Assignment, Held = hold != null });
        return await Save(p, state.StateKey, next, state.Revision, key, ct);
    }
}
