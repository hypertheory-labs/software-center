using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using Bff.Yarp.Extensions;
using Bff.Yarp.Vendors;
using CatalogMessages;
using JasperFx;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Http;
using Wolverine.Marten;
using Wolverine.Runtime.Handlers;

namespace Bff.Yarp.Intents;

/// <summary>What someone sends to have an item put in the catalog.</summary>
public record ProposeItemAsk(Guid VendorId, string Name, string Release, string? Description);

/// <summary>What a manager sends to decide about one.</summary>
/// <param name="Reason">Needed for a no. Whoever proposed it will read it.</param>
/// <param name="Name">
/// What it was called on their page, so "what you've asked for" can say which, even when it's gone. Only
/// they see it, and nothing is decided by it.
/// </param>
public record ReviewItemAsk(Guid ItemId, bool Approve, string? Reason, string? Name = null);

/// <summary>Asks for an item. This one waits for a person, so it can be pending for days.</summary>
public static class ProposeItemEndpoint
{
    public const string Kind = "propose-item";

    [Authorize(Policies.ProposesItems)]
    [WolverinePost("/api/intents/propose-item")]
    public static async Task<(IResult, IMartenOp, OutgoingMessages)> Post(
        ProposeItemAsk ask, [FromHeader(Name = "Idempotency-Key")] string? key, ClaimsPrincipal user,
        IDocumentSession session, AnswerPatience patience, TimeProvider time, CancellationToken cancellation)
    {
        var asked = await Asked.Check(key, Kind, ask, user, session, cancellation);
        if (asked.Answer is not null) return (asked.Answer, MartenOps.Nothing(), []);

        if (string.IsNullOrWhiteSpace(ask.Name)) return Invalid("name", "An item needs a name.");
        if (string.IsNullOrWhiteSpace(ask.Release)) return Invalid("release", "Which release of it?");
        // They can only have picked a vendor from our list, so a vendor that isn't there is a mistake.
        var vendors = await session.LoadAsync<VendorList>(VendorList.TheOne, cancellation) ?? VendorList.Empty;
        if (vendors.Vendors.All(v => v.Id != ask.VendorId)) return Invalid("vendorId", "We don't have that vendor.");

        var requested = new IntentRequested(asked.Id, asked.UserId, Kind, asked.Json, time.GetUtcNow());
        return (
            Results.Created($"/api/intents/{asked.Id}", IntentView.Of(Intent.Create(requested))),
            MartenOps.StartStream<Intent>(asked.Id, requested),
            patience.Ask(asked.Id, Command(asked.Id, ask, asked.UserId)));
    }

    public static ProposeItem Command(Guid id, ProposeItemAsk ask, Guid userId) =>
        new(id, ask.VendorId, ask.Name, ask.Release, ask.Description ?? "", userId);

    public static ProblemDetails OnException(Marten.Exceptions.ExistingStreamIdCollisionException _) => Asked.AtTheSameInstant;

    private static (IResult, IMartenOp, OutgoingMessages) Invalid(string field, string message) =>
        (Asked.Invalid(field, message), MartenOps.Nothing(), []);
}

/// <summary>A manager's decision is an intent too: another manager may have got there first.</summary>
public static class ReviewItemEndpoint
{
    public const string Kind = "review-item";

    [Authorize(Policies.ReviewsItems)]
    [WolverinePost("/api/intents/review-item")]
    public static async Task<(IResult, IMartenOp, OutgoingMessages)> Post(
        ReviewItemAsk ask, [FromHeader(Name = "Idempotency-Key")] string? key, ClaimsPrincipal user,
        IDocumentSession session, AnswerPatience patience, TimeProvider time, CancellationToken cancellation)
    {
        var asked = await Asked.Check(key, Kind, ask, user, session, cancellation);
        if (asked.Answer is not null) return (asked.Answer, MartenOps.Nothing(), []);

        if (!ask.Approve && string.IsNullOrWhiteSpace(ask.Reason))
            return (Asked.Invalid("reason", "Tell them why not."), MartenOps.Nothing(), []);

        var requested = new IntentRequested(asked.Id, asked.UserId, Kind, asked.Json, time.GetUtcNow());
        return (
            Results.Created($"/api/intents/{asked.Id}", IntentView.Of(Intent.Create(requested))),
            MartenOps.StartStream<Intent>(asked.Id, requested),
            patience.Ask(asked.Id, Command(asked.Id, ask, asked.UserId)));
    }

    public static ReviewItem Command(Guid id, ReviewItemAsk ask, Guid userId) =>
        new(id, ask.ItemId, ask.Approve, ask.Reason, userId);

    public static ProblemDetails OnException(Marten.Exceptions.ExistingStreamIdCollisionException _) => Asked.AtTheSameInstant;
}

public record RetireItemAsk(Guid ItemId, string? Name = null);

public static class RetireItemEndpoint
{
    public const string Kind = "retire-item";

    [Authorize(Policies.ReviewsItems)]
    [WolverinePost("/api/intents/retire-item")]
    public static async Task<(IResult, IMartenOp, OutgoingMessages)> Post(
        RetireItemAsk ask, [FromHeader(Name = "Idempotency-Key")] string? key, ClaimsPrincipal user,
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

    public static RetireItem Command(Guid id, RetireItemAsk ask, Guid userId) =>
        new(id, ask.ItemId, userId);

    public static ProblemDetails OnException(Marten.Exceptions.ExistingStreamIdCollisionException _) => Asked.AtTheSameInstant;
}

/// <summary>The catalog's answer arrives, whichever of those it was, and the intent is decided.</summary>
public static class CatalogAnswerHandler
{
    // The same answer can arrive twice at once; trying again finds it already decided.
    public static void Configure(HandlerChain chain) => chain.OnException<ConcurrencyException>().RetryTimes(3);

    public static (Events, OutgoingMessages) Handle(
        CatalogRequestAccepted answer, [WriteAggregate(nameof(CatalogRequestAccepted.RequestId))] Intent? intent, TimeProvider time)
    {
        if (!Waiting(intent)) return ([], []);
        // Only proposing an item makes one.
        var made = intent.Kind == ProposeItemEndpoint.Kind ? answer.ItemId : (Guid?)null;
        var accepted = new IntentAccepted(intent.Id, made, time.GetUtcNow());
        return ([accepted], [IntentView.Decided(intent.Apply(accepted))]);
    }

    public static (Events, OutgoingMessages) Handle(
        CatalogRequestRejected answer, [WriteAggregate(nameof(CatalogRequestRejected.RequestId))] Intent? intent, TimeProvider time)
    {
        if (!Waiting(intent)) return ([], []);
        var declined = new IntentDeclined(intent.Id, Say(answer), null, time.GetUtcNow());
        return ([declined], [IntentView.Decided(intent.Apply(declined))]);
    }

    // The first answer stands.
    private static bool Waiting([NotNullWhen(true)] Intent? intent) => intent is { Status: IntentStatus.Pending };

    private static string Say(CatalogRequestRejected answer) => answer.Reason switch
    {
        CatalogRejection.TurnedDown when !string.IsNullOrWhiteSpace(answer.Words) => $"A manager turned it down: {answer.Words}",
        CatalogRejection.TurnedDown => "A manager turned it down.",
        CatalogRejection.VendorClosed => "That vendor is being removed, so it can't have new items.",
        CatalogRejection.AlreadyApproved => "It had already been approved.",
        CatalogRejection.AlreadyTurnedDown => "It had already been turned down.",
        CatalogRejection.VendorCannotBePaidYet =>
            "We can't pay that vendor yet. The item is still waiting, so you can approve it when we can.",
        CatalogRejection.NotApproved => "It isn't in the catalog.",
        CatalogRejection.AlreadyRetired => "It had already been retired.",
        _ => "We don't have that item.",
    };
}
