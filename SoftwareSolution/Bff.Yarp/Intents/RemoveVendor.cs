using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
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

/// <param name="Name">What it was called on their page. See <see cref="ReviewItemAsk"/>.</param>
public record RemoveVendorAsk(Guid VendorId, string? Name = null);

/// <summary>Asks for a vendor to be removed.</summary>
/// <remarks>
/// WHY no early no when our copy of the catalog has items for it: that copy may be behind, and someone
/// may have just retired the last one. Asking costs a moment, and is always right.
/// </remarks>
public static class RemoveVendorEndpoint
{
    public const string Kind = "remove-vendor";

    [Authorize(Policies.ManagesVendors)]
    [WolverinePost("/api/intents/remove-vendor")]
    public static async Task<(IResult, IMartenOp, OutgoingMessages)> Post(
        RemoveVendorAsk ask, [FromHeader(Name = "Idempotency-Key")] string? key, ClaimsPrincipal user,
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

    public static RemoveVendor Command(Guid id, RemoveVendorAsk ask, Guid userId) =>
        new(id, ask.VendorId, userId);

    public static ProblemDetails OnException(Marten.Exceptions.ExistingStreamIdCollisionException _) => Asked.AtTheSameInstant;
}

/// <summary>VendorManagement's answer arrives, and the intent is decided.</summary>
public static class RemoveVendorAnswerHandler
{
    // The same answer can arrive twice at once; trying again finds it already decided.
    public static void Configure(HandlerChain chain) => chain.OnException<ConcurrencyException>().RetryTimes(3);

    public static (Events, OutgoingMessages) Handle(
        VendorRemoveAccepted answer, [WriteAggregate(nameof(VendorRemoveAccepted.RequestId))] Intent? intent, TimeProvider time)
    {
        if (!Waiting(intent)) return ([], []);
        var accepted = new IntentAccepted(intent.Id, null, time.GetUtcNow());
        return ([accepted], [IntentView.Decided(intent.Apply(accepted))]);
    }

    public static (Events, OutgoingMessages) Handle(
        VendorRemoveRejected answer, [WriteAggregate(nameof(VendorRemoveRejected.RequestId))] Intent? intent, TimeProvider time)
    {
        if (!Waiting(intent)) return ([], []);
        var declined = new IntentDeclined(intent.Id, Say(answer), null, time.GetUtcNow());
        return ([declined], [IntentView.Decided(intent.Apply(declined))]);
    }

    // The first answer stands.
    private static bool Waiting([NotNullWhen(true)] Intent? intent) => intent is { Status: IntentStatus.Pending };

    private static string Say(VendorRemoveRejected answer) => answer.Reason switch
    {
        VendorRemovalRejection.HasItems when answer.ItemCount == 1 =>
            "It still has an item in the catalog, or waiting for a manager. Deal with that first.",
        VendorRemovalRejection.HasItems =>
            $"It still has {answer.ItemCount} items in the catalog, or waiting for a manager. Deal with those first.",
        VendorRemovalRejection.CatalogDidNotAnswer =>
            "We couldn't check the catalog, so nothing was removed. You can ask again.",
        VendorRemovalRejection.AlreadyBeingRemoved => "Someone else is already removing it.",
        VendorRemovalRejection.AlreadyRemoved => "It had already been removed.",
        _ => "We don't have that vendor.",
    };
}
