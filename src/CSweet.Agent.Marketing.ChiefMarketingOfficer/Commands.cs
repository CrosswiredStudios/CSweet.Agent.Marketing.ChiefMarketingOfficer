using CSweet.Agent.SDK;
using CSweet.WorkManagement.Contracts;

namespace CSweet.Agent.Marketing.ChiefMarketingOfficer;

public sealed partial class MarketingOfficer
{
    private static Operator Resolve(Session s, string name)
    {
        var matches = s.Org.People.Where(x => x.IsActive && x.Id != s.Self && x.Id != s.Ceo &&
            x.DisplayName.Equals(name, StringComparison.OrdinalIgnoreCase) &&
            (x.EmployeeType == "Human" || x.EmployeeType == "Agent" && x.AgentInstallationId.HasValue)).ToList();
        if (matches.Count != 1) throw new BriefError("I need one distinct active employee. Send Team for names.");
        var p = matches[0];
        return new(p.Id, p.DisplayName, p.EmployeeType, p.AgentInstallationId);
    }

    private static Media Attachment(CommunicationMessage message)
    {
        if (message.Attachments.Count != 1 || message.Attachments[0] is not { MediaAssetId: Guid id } file ||
            id == Guid.Empty || file.MessageId != message.Id || file.Id == Guid.Empty || file.Sha256.Length != 64 ||
            !file.Sha256.All(Uri.IsHexDigit) || file.FileName.Length is 0 or > 255 || file.FileName.Any(char.IsControl) ||
            file.ContentType is not ("image/png" or "image/jpeg" or "image/webp" or "video/mp4" or "video/webm" or "audio/mpeg" or "audio/wav"))
            throw new BriefError("Attach one accessible PNG, JPEG, WebP, MP4, WebM, MP3 or WAV file with the media command.");
        return new(message.Id, file.Id, id, file.Sha256, file.FileName);
    }

    private async Task<string> Command(Session s, string cmd, string[] words, string[] parts, CancellationToken ct)
    {
        var key = StateKey(words[1].Split('.')[0].ToLowerInvariant());
        var state = await s.Platform.ReadOperatingStateAsync<Campaign>(key, ct);
        if (state == null || state.Payload.Chat != s.Chat || state.Payload.Ceo != s.Ceo)
            throw new BriefError("I can't find that campaign in this CEO conversation.");
        var c = state.Payload;
        if (cmd == "show") return c.Describe();
        if (!words[1].Equals(c.Code, StringComparison.OrdinalIgnoreCase))
            throw new BriefError($"That revision is stale. Read 'show {c.Code}' before deciding.");
        var turn = s.Source.Id.ToString("N");
        bool simple = words.Length == 2 && parts.Length == 1;
        if (simple && cmd is "approve" or "authorize")
        {
            if ((cmd == "authorize") != c.RequestsPublication)
                throw new BriefError($"Review 'show {c.Code}' and use the exact approval phrase for this revision.");
            return await Approve(s, state, ct);
        }
        if (simple && cmd == "stop") return await Stop(s, state, ct);
        if (simple && cmd == "report") return c.Report();
        if (simple && cmd == "analyze")
            return c.Slots.All(x => x.Results == null) ? c.Report() :
                c.Report() + "\n\n" + await Advise(s, c.Context, $"Recommend the next test for this campaign.\n{c.Describe()}\n{c.Report()}", ct);
        if (simple && cmd == "export")
        {
            var artifact = await s.Platform.Artifacts.CreateAsync(new($"Marketing campaign {c.Title} · {c.Code}",
                c.Describe() + "\n\n" + c.Report(), "Report", $"cmo:book:{turn}",
                OriginConversationId: s.Chat, StewardOrganizationUserId: s.Ceo), ct);
            return $"[Open the campaign book](/organizations/{s.Context.BusinessId}/documents?artifact={artifact.Id})";
        }
        if (cmd == "hire" && parts.Length == 1 && c.Phase == "Draft")
        {
            var type = string.Join(' ', words.Skip(2)).ToLowerInvariant();
            if (type is not ("artist" or "generative artist"))
                throw new BriefError("Choose artist or generative artist for a staffing recommendation.");
            var receipt = await s.Platform.UpsertHiringRecommendationAsync(new($"Campaign {type}",
                $"Prepare {string.Join(", ", c.Slots.Select(x => x.Channel).Distinct())} assets for {c.Title}. " +
                $"Require usage rights, accessibility and provenance. Preferred specialty: {type}.",
                null, [], null, $"cmo:hire:{c.Key}:{type.Replace(' ', '-')}")
                { RoleKey = "artist" }, ct);
            return $"Staffing recommendation {receipt.Id} · {receipt.Status}. Review candidates in Hiring. Once staffed, use 'brief {c.Code} 1 | employee name'.";
        }
        if (cmd == "allocate" && c.Phase == "Draft" && words.Length == 2 && parts.Length == c.Slots.Length + 1)
        {
            var slots = c.Slots.ToArray();
            for (int n = 0; n < slots.Length; ++n)
            {
                if (!Briefing.Amount(parts[n+1], out var cap) || (cap > 0 && (slots[n].Content.Priority == "organic" || slots[n].Account != null)))
                    throw new BriefError("Use nonnegative caps in slot order. Organic and publishing slots must remain zero.");
                slots[n] = slots[n] with { Cap = cap };
            }
            if (slots.Sum(x => x.Cap) > c.Budget) throw new BriefError("These allocations exceed the campaign ceiling.");
            return await Revise(c with { Slots = slots });
        }
        if (words.Length != 3 || !Briefing.Count(words[2], out var number) || number < 1 || number > c.Slots.Length)
            throw new BriefError("Check the command and slot number. Send Help for exact formats.");
        var i = number - 1;
        var x = c.Slots[i];
        if (cmd == "results" && parts.Length == 6 && c.Approval.HasValue && x.Delivery != null && !x.Held)
        {
            if (!Briefing.Amount(parts[1], out var spend) || !Briefing.Count(parts[2], out var leads) ||
                !Briefing.Count(parts[3], out var customers) || !Briefing.Amount(parts[4], out var revenue) ||
                parts[5].Length is < 3 or > 500)
                throw new BriefError($"Use 'results {c.Code} {number} | spend | leads | customers | revenue | dated source or receipt'.");
            var report = new PerformanceReport(spend, leads, customers, revenue);
            report.Validate();
            var updated = c.Replace(i, x with { Results = report, Proof = parts[5] });
            await Save(s.Platform, key, updated, state.Revision, turn, ct);
            return updated.Report();
        }
        if (c.Phase != "Draft")
            throw new BriefError("Approved campaigns are frozen. Results require a delivered slot. To change a schedule, stop future deliveries and create a fresh plan.");
        if (cmd == "brief" && parts.Length == 2)
        {
            var artist = Resolve(s, parts[1]);
            var receipt = await Assign(s.Platform, c, artist, c.Art(i), $"cmo:art:{c.Code}:{i}:{artist.Id:N}",
                "Return campaign media for CEO review.", null, ct);
            return $"{receipt.Message} Use 'media {c.Code} {number}' with a rights-cleared file. Generated files can be restricted to their original chat. For private generation, request the same brief in your artist chat for direct review.";
        }
        if (cmd == "copy" && parts.Length == 2 && parts[1].Length is > 0 and <= 1200)
            return await Revise(c.Replace(i, x with { Content = x.Content with { Copy = parts[1] } }));
        if (cmd == "publish" && parts.Length == 3)
        {
            if (x.Cap != 0 || parts[2].Length is < 2 or > 120 || parts[2].Any(char.IsControl))
                throw new BriefError("Use an unpaid slot with zero allocation and one specific account handle or identifier.");
            return await Revise(c.Replace(i, x with { Recipient = Resolve(s, parts[1]), Account = parts[2] }));
        }
        if (cmd == "route" && parts.Length == 2)
        {
            var recipient = parts[1].Equals("CEO", StringComparison.OrdinalIgnoreCase) ? null : Resolve(s, parts[1]);
            return await Revise(c.Replace(i, x with { Recipient = recipient, Account = null }));
        }
        if (cmd == "media" && parts.Length == 1)
            return await Revise(c.Replace(i, x with { Asset = Attachment(s.Source) }));
        throw new BriefError("Check the slot and command format. Copy must be 1–1200 characters. Send Help for examples.");

        async Task<string> Revise(Campaign changed)
        {
            var updated = changed with { Edition = c.Edition + 1 };
            await Save(s.Platform, key, updated, state.Revision, turn, ct);
            return updated.Describe();
        }
    }

    private sealed record Dispatch(string Message, Guid? Assignment);

    private static async Task<Dispatch> Assign(PlatformCapabilityClient platform, Campaign c, Operator recipient,
        string instruction, string key, string outcome, Media? asset, CancellationToken ct)
    {
        if (asset != null || recipient.Type == "Human")
        {
            // Deliver media and copy together. A second delegation would start another recipient turn.
            var room = await platform.Communication.CreateChatAsync(new(null, "Private direct conversation.", true,
                true, [recipient.Id]), ct);
            if (!room.IsDirect || !room.IsPrivate || room.Participants.Count != 2 ||
                !room.Participants.Any(p => p.OrganizationUserId == recipient.Id))
                throw new BriefError("Could not confirm the recipient's direct conversation.");
            var message = asset == null
                ? await platform.Communication.SendMessageAsync(room.Id, instruction, key, ct)
                : await platform.Communication.SendMessageAsync(room.Id, instruction, new Guid[] { asset.Asset }, key, ct);
            return new($"Delivered privately to {recipient.Name} (message {message.Id}). Confirm the outcome separately.", null);
        }

        // The broker requires the exact instruction to occur in a retained source message.
        var source = await platform.Communication.SendMessageAsync(c.Chat, instruction, key + ":source", ct);
        if (source.ChatId != c.Chat || source.Id == Guid.Empty || !source.Content.Contains(instruction, StringComparison.Ordinal))
            throw new BriefError("Could not verify the retained brief. Review the source conversation.");
        var assignment = await platform.Delegation.DelegateWithTrackingAsync(new(recipient.Id, instruction,
            outcome, c.Chat, source.Id, key), ct);
        return new($"Tracked request to {recipient.Name} · {assignment.Status} · {assignment.Id}.", assignment.Id);
    }
}
