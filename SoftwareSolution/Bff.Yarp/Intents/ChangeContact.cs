using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using System.Text.Json;
using Bff.Yarp.Extensions;
using JasperFx;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VendorMessages;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Http;
using Wolverine.Marten;
using Wolverine.Runtime.Handlers;

namespace Bff.Yarp.Intents;

/// <summary>What someone sends to change who to talk to at a vendor.</summary>
/// <param name="Version">
/// Which version of the contact they were looking at, from GET /api/vendors/{id}/contact. An old request can't undo a
/// newer one.
/// </param>
/// <param name="Name">The vendor's name on their page, so "what you've asked for" can say which. Nothing is decided by it.</param>
public record ChangeContactAsk(Guid VendorId, PointOfContact Poc, int Version, string? Name = null);

/// <summary>The "change-contact" intent: POST /api/intents/change-contact.</summary>
/// <remarks>
/// WHY an intent, when VendorManagement decides at once: it's another service, so it's asked, not told
/// (plans/2026-12-12-worsted.md).
/// WHY no early no for somebody else's vendor: we don't know who added it. Only VendorManagement does.
/// FOR NOW the intent keeps the new contact for good, as adding a vendor does (#41).
/// </remarks>
public static class ChangeContactEndpoint
{
    public const string Kind = "change-contact";

    [Authorize(Policies.ChangesContacts)]
    [WolverinePost("/api/intents/change-contact")]
    public static async Task<(IResult, IMartenOp, OutgoingMessages)> Post(
        ChangeContactAsk ask, [FromHeader(Name = "Idempotency-Key")] string? key, ClaimsPrincipal user,
        IDocumentSession session, AnswerPatience patience, TimeProvider time, CancellationToken cancellation)
    {
        var asked = await Asked.Check(key, Kind, ask, user, session, cancellation);
        if (asked.Answer is not null) return (asked.Answer, MartenOps.Nothing(), []);

        var requested = new IntentRequested(asked.Id, asked.UserId, Kind, asked.Json, time.GetUtcNow());
        return (
            Results.Created($"/api/intents/{asked.Id}", IntentView.Of(Intent.Create(requested))),
            MartenOps.StartStream<Intent>(asked.Id, requested),
            patience.Ask(asked.Id, Command(asked.Id, ask, asked.UserId)));
    }

    public static ChangeContact Command(Guid id, ChangeContactAsk ask, Guid userId) =>
        new(id, ask.VendorId, ask.Poc, ask.Version, userId);

    public static ProblemDetails OnException(Marten.Exceptions.ExistingStreamIdCollisionException _) => Asked.AtTheSameInstant;
}

/// <summary>VendorManagement's answer arrives, and the intent is decided.</summary>
public static class ChangeContactAnswerHandler
{
    // The same answer can arrive twice at once; trying again finds it already decided.
    public static void Configure(HandlerChain chain) => chain.OnException<ConcurrencyException>().RetryTimes(3);

    public static (Events, OutgoingMessages) Handle(
        ContactChangeAccepted answer, [WriteAggregate(nameof(ContactChangeAccepted.RequestId))] Intent? intent, TimeProvider time)
    {
        if (!Waiting(intent)) return ([], []);
        var accepted = new IntentAccepted(intent.Id, null, time.GetUtcNow());
        return ([accepted], [IntentView.Decided(intent.Apply(accepted))]);
    }

    public static (Events, OutgoingMessages) Handle(
        ContactChangeRejected answer, [WriteAggregate(nameof(ContactChangeRejected.RequestId))] Intent? intent, TimeProvider time)
    {
        if (!Waiting(intent)) return ([], []);
        var declined = new IntentDeclined(intent.Id, Say(answer, intent), null, time.GetUtcNow());
        return ([declined], [IntentView.Decided(intent.Apply(declined))]);
    }

    // The first answer stands.
    private static bool Waiting([NotNullWhen(true)] Intent? intent) => intent is { Status: IntentStatus.Pending };

    private static string Say(ContactChangeRejected answer, Intent intent)
    {
        var vendor = JsonSerializer.Deserialize<ChangeContactAsk>(intent.Ask, JsonSerializerOptions.Web)!.Name ?? "That vendor";
        return answer.Reason switch
        {
            ContactChangeRejection.ChangedSinceYouLooked => "Its contact was changed while you were editing. Look again.",
            ContactChangeRejection.NotYours => $"Only whoever added {vendor} can change its contact.",
            _ => "We don't have that vendor.",
        };
    }
}
