# Elena Marquez · Chief Marketing Officer

Elena works with the human CEO in a private C-Sweet conversation. She compares acquisition channels, plans a test, coordinates creative work and follows up on customers and revenue. An organic post needs a named operator with access to the chosen account. Paid media stays in preparation until a buyer secures separate approval.

## Work together in Marketing

Open Marketing in the business sidebar. Choose a campaign and a teammate. Preview the context before you send feedback. Compare an answer with the current field and use it in the editor when ready. Saving a draft does not give permission to publish. The studio works with any qualified colleague.

Choose a specialist starting point for editorial strategy, search, growth, ad planning, permission-based email copy or community replies. The appropriate colleague can revise a plan without spending money or posting. For public research, use a standalone search phrase. Use Results to compare actual orders and spend.

## Start a conversation

Ask a question in plain language. For example, “Our Tacoma roastery can handle 30 more subscribers a month. How should we find them, and what do you need to know before setting a budget?” Elena uses the business profile and recent chat to discuss audience, offer, constraints, sales capacity, timing and attribution. Use the short forms below to save decisions, run public research and trigger work. Send `Help` for the in-chat guide.

Send each line separately. Choose a future date and use the business calendar's time zone.

```text
Preferences Tacoma adults, neighborhood voice, captions on video, no cold outreach. Measure first orders within 14 days.
Economics USD 600 | 30 | 80 | 45
Research Tacoma local radio advertising small business audience media kit
Plan Spring trial | USD 600 | 2027-04-05 09:00 | 2 | Instagram, Local radio | Acquire 30 new subscribers with a tasting invitation. Keep Instagram organic.
```

The economics example assumes 600 in marketing costs, 30 incremental customers, 80 in revenue and 45 in variable costs per customer over the same period. That implies a target acquisition cost of 20, contribution of 450 after marketing before fixed costs, and 18 customers to cover the marketing cost. These figures describe the scenario you supplied.

**Research.** Only the phrase following `Research` goes to the administrator's search service. Keep private information out of that phrase. A successful query replaces the saved evidence for new plans with up to six source excerpts, URLs and a retrieval time. A failed search preserves prior evidence. An empty search clears it. Use `Clear research` to start over. Verify inventory, rates and rights directly before relying on a lead. Research is based on search excerpts, with no unrestricted web access. Try the local market plus “CTV ad specs”, “radio daypart sponsorship”, “TV station advertising sales” or “billboard operator media kit”.

**Plan.** The fields are name, three-letter currency and ceiling, first local delivery, whole days between slots (0–90), channels, and goal. Use `auto` in the channel field for one to four recommended placements, or name up to six, repeating a channel for a series. The start must fall within a year. A local time affected by a daylight saving gap or overlap needs a different slot. Include one-off restrictions in the goal. Saved preferences and research are captured with each draft.

The model proposes positioning, creative direction, channel-specific copy, an experiment and a measurement approach. Core paid placements receive twice the initial weight of test placements. Organic placements receive zero. Code distributes whole cents without exceeding the ceiling. Set your own caps below. The planning ceiling applies only to this campaign. It creates no reservation and leaves the company’s inference budget unchanged.

## Review and execute

Each draft has a code such as `abcde1234567.1`. Substitute the **current code** for CODE and the one-based slot number for 1. Each edit changes the revision. Review the updated draft before approving.

| Message | Effect |
| --- | --- |
| `Show CODE` | Displays the latest revision, evidence, operator, caps, schedule, receipts and reported results. |
| `Team` | Shows up to 80 active colleagues. Use a unique exact name and check role and account access. |
| `Hire CODE artist` or `Hire CODE generative artist` | Submits a recommendation for the artist role. The CEO reviews the specialty, candidates, cost and installation in Hiring. |
| `Brief CODE 1 \| Kai Nakoa` | Immediately commissions that draft slot's creative from the selected employee. This can consume approved generation resources. |
| `Copy CODE 1 \| Reserve a seat at our Saturday tasting.` | Replaces the exact copy. |
| `Allocate CODE \| 0 \| 550` | Sets one planning cap per slot, leaving the balance unallocated. Organic and publishing slots stay at zero. |
| `Media CODE 1` with one file | Binds an accessible PNG, JPEG, WebP, MP4, WebM, MP3 or WAV by its retained message, asset and digest. |
| `Route CODE 1 \| Alex Chen` | Assigns preparation to an employee. Use CEO to return to manual delivery. Routing clears any publishing request for that slot. |
| `Publish CODE 1 \| Alex Chen \| @example` | Adds a request for one organic post to the draft. This requires zero allocation and an exact account. |
| `Approve CODE` | Schedules a preparation-only campaign. The CEO receives slots with no assigned operator. |
| `Authorize posts CODE` | Schedules a revision containing explicit posting requests. Check every operator, channel, handle, copy, file, time, disclosure and usage right first. |
| `Active` | Lists open schedules in this CEO conversation. |
| `Stop CODE` | Stops future work, then attempts calendar cleanup. Contact recipients about requests already delivered. Create a fresh draft for a replacement. |
| `Export CODE` | Creates a campaign report in Documents linked to the originating conversation. |

Text-only requests to agents use tracked delegation. The CMO retains the exact instruction in the CEO chat, and the platform publishes updates there. Humans and employees receiving media get a direct message. Check their replies separately. A scheduled time is the handoff time. The operator must have a suitable connector or use the platform manually. Operator permissions, consent and publication approvals still apply. A handoff receipt never proves publication. Ask for a URL, timestamp or vendor delivery report.

C-Sweet can restrict generated media to its original conversation. For a directly reviewable result, send the creative brief in your own conversation with the artist. Provide a cleared file in the CEO conversation for distribution. A delegated generation may be visible only to the CMO and artist. No automatic transfer of private output is attempted.

## Measure and improve

After handoff, record cumulative, deduplicated totals per slot in the campaign currency. For example, send `Results CODE 1 | 120 | 60 | 12 | 720 | April 19 CRM cohort, 14-day attribution`. Fields are spend, leads, new paying customers, attributed revenue and evidence. A correction replaces the slot's prior totals. Include converted customers in the lead count. Use aggregate data and omit personal identifiers.

`Report CODE` computes blended CAC, ROAS and conversion using the recorded slots only. Zero denominators show as unavailable. Figures are CEO-supplied and over-cap spend is flagged. `Analyze CODE` requests an interpretation and next experiment. A follow-up is due seven local calendar days after the last slot. Revisit later for longer sales cycles. The stateless `marketing.performance.v1` capability accepts numeric `spend`, `leads`, `customers` and `revenue` and returns the same ratios.

## Deployment and recovery

Use the standard published agent release and Installed Agents flow. Select a reasoning service and model, review the grants in `csweet-plugin.json`, and enable the normal calendar and attention dispatchers. Managed search needs the host's configured SearXNG service. No provider credentials are held by this package. The agent checks active CEO membership and the private room each time. Keep the conversation accessible.

`MarketingOfficer.Schedule` checkpoints calendar IDs and revisions after each accepted creation. `Reconcile` uses reminders and attention reviews to recover interrupted work for up to 20 open campaigns per installation. It checks current calendar ownership, revision, due time, the employee and original media before dispatch. Changed or unavailable inputs and handoffs over one hour late are held for review. A blocked campaign needs review of receipts and permissions before stopping and replacing it. Three failed recovery attempts halt automation. An authorization loss prevents further delivery. Verify calendar cleanup manually if a platform write was interrupted. No public connector, paid order or unrelated agency account is controlled directly by this package.

## Development

Use .NET 10 and CSweet.Agent.SDK / CSweet.Agent.Testing 5.55.0. No Headquarters process is needed.

```powershell
dotnet test -c Release
dotnet test -c Release --filter "Category=AgentHarness"
dotnet run --project src/CSweet.Agent.Marketing.ChiefMarketingOfficer -c Release -- --self-test
```

For the optional two-agent journey, pass `-p:ArtistAssembly=<absolute path to CSweet.Agent.GenerativeArtist.ComfyUI.dll>` to the test command. The fixture uses a separately built Generative Artist ComfyUI 1.3.0 with scripted model and media services. The legacy 0.3.0 assembly `CSweet.Agent.GenerativeArtist.dll` is also supported. For the optional live synthetic plan test set `CSWEET_TEST_MODEL_URL` (OpenAI-compatible base including `/v1`), `CSWEET_TEST_MODEL_MODEL`, and optionally `CSWEET_TEST_MODEL_API_KEY_VARIABLE` to the name of a credential variable. No real account actions run in tests.

The release workflow tests the solution, publishes a framework-dependent Linux x64 executable and verifies a versioned .csab and SHA-256 file. Local builds are for verification. Review the workflow before pushing to main, where a version change triggers release publication.
