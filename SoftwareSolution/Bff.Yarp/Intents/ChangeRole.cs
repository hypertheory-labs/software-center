using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using System.Text.Json;
using Bff.Yarp.Extensions;
using JasperFx;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleMessages;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Http;
using Wolverine.Marten;
using Wolverine.Runtime.Handlers;

namespace Bff.Yarp.Intents;

/// <summary>What the admin sends to make somebody something else.</summary>
/// <param name="Role">"Newcomer", "Member" or "Manager".</param>
/// <param name="Version">Which version of them the admin was looking at, from the list. An old request can't undo a newer one.</param>
/// <param name="Name">
/// What they're called on the admin's page, so "what you've asked for" can say who. Only the admin sees it, and nothing is
/// decided by it.
/// </param>
public record ChangeRoleAsk(Guid PersonId, string Role, int Version, string? Name = null);

/// <summary>The "change-role" intent: POST /api/intents/change-role.</summary>
/// <remarks>
/// WHY an intent, when People decides at once: the admin should see later what they asked for, and what came of it
/// (plans/2026-12-05-muslin.md). It's pending for as long as People takes to answer.
/// </remarks>
public static class ChangeRoleEndpoint
{
    public const string Kind = "change-role";

    [Authorize(Policies.ChangesRoles)]
    [WolverinePost("/api/intents/change-role")]
    public static async Task<(IResult, IMartenOp, OutgoingMessages)> Post(
        ChangeRoleAsk ask, [FromHeader(Name = "Idempotency-Key")] string? key, ClaimsPrincipal user,
        IDocumentSession session, AnswerPatience patience, TimeProvider time, CancellationToken cancellation)
    {
        var asked = await Asked.Check(key, Kind, ask, user, session, cancellation);
        if (asked.Answer is not null) return (asked.Answer, MartenOps.Nothing(), []);

        if (!Enum.TryParse<Role>(ask.Role, out var role) || !Enum.IsDefined(role))
            return (Asked.Invalid("role", "That isn't something anybody can be."), MartenOps.Nothing(), []);

        var requested = new IntentRequested(asked.Id, asked.UserId, Kind, asked.Json, time.GetUtcNow());
        return (
            Results.Created($"/api/intents/{asked.Id}", IntentView.Of(Intent.Create(requested))),
            MartenOps.StartStream<Intent>(asked.Id, requested),
            patience.Ask(asked.Id, Command(asked.Id, ask, asked.UserId)));
    }

    public static ChangeRole Command(Guid id, ChangeRoleAsk ask, Guid userId) =>
        new(id, ask.PersonId, Enum.Parse<Role>(ask.Role), ask.Version, userId);

    public static ProblemDetails OnException(Marten.Exceptions.ExistingStreamIdCollisionException _) => Asked.AtTheSameInstant;
}

/// <summary>People's answer arrives, and the intent is decided.</summary>
public static class ChangeRoleAnswerHandler
{
    // The same answer can arrive twice at once; trying again finds it already decided.
    public static void Configure(HandlerChain chain) => chain.OnException<ConcurrencyException>().RetryTimes(3);

    public static (Events, OutgoingMessages) Handle(
        RoleChangeAccepted answer, [WriteAggregate(nameof(RoleChangeAccepted.RequestId))] Intent? intent, TimeProvider time)
    {
        if (!Waiting(intent)) return ([], []);
        var accepted = new IntentAccepted(intent.Id, null, time.GetUtcNow());
        return ([accepted], [IntentView.Decided(intent.Apply(accepted))]);
    }

    public static (Events, OutgoingMessages) Handle(
        RoleChangeRejected answer, [WriteAggregate(nameof(RoleChangeRejected.RequestId))] Intent? intent, TimeProvider time)
    {
        if (!Waiting(intent)) return ([], []);
        var declined = new IntentDeclined(intent.Id, Say(answer, intent), null, time.GetUtcNow());
        return ([declined], [IntentView.Decided(intent.Apply(declined))]);
    }

    // The first answer stands.
    private static bool Waiting([NotNullWhen(true)] Intent? intent) => intent is { Status: IntentStatus.Pending };

    private static string Say(RoleChangeRejected answer, Intent intent)
    {
        var who = JsonSerializer.Deserialize<ChangeRoleAsk>(intent.Ask, JsonSerializerOptions.Web)!.Name ?? "They";
        return answer.Reason switch
        {
            RoleRejection.ChangedSinceYouLooked => $"{who} has changed since you looked. Look again.",
            RoleRejection.OneAdmin => "There's one admin, and that can't be changed here.",
            RoleRejection.NotTheAdmin => "Only the admin can change what somebody is.",
            _ => "We don't know who that is.",
        };
    }
}
