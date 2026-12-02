using System.Diagnostics.CodeAnalysis;
using System.Security.Claims;
using System.Text.Json;
using Bff.Yarp.Extensions;
using Bff.Yarp.Vendors;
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

/// <summary>What a manager sends to have a vendor added.</summary>
/// <param name="ListVersion">
/// The version of the vendor list they were looking at. It never decides anything: the same
/// domain is a no either way. It's for telling them why ("that was added while you were
/// filling this in", or "it's on your list").
/// </param>
public record AddVendor(string Name, string Url, PointOfContact Poc, int? ListVersion = null);

/// <summary>The "add-vendor" intent: POST /api/intents/add-vendor.</summary>
/// <remarks>
/// WHY 201: the intent is a resource, and it was created. Whether there will be a vendor is
/// for VendorManagement to say, later, and the intent's status is where to look.
/// WHY the browser makes the id (Idempotency-Key): if the answer gets lost, it can send the
/// same thing again without asking for two vendors.
/// </remarks>
public static class AddVendorEndpoint
{
    public const string Kind = "add-vendor";

    [Authorize(Policies.ManagesVendors)]
    [WolverinePost("/api/intents/add-vendor")]
    public static async Task<(IResult, IMartenOp, OutgoingMessages)> Post(
        AddVendor ask,
        [FromHeader(Name = "Idempotency-Key")] string? key,
        ClaimsPrincipal user,
        IDocumentSession session,
        TimeProvider time,
        CancellationToken cancellation)
    {
        // Not worth recording: nobody could say yes to these, so the form should have caught them.
        if (!Guid.TryParse(key, out var id) || id == Guid.Empty)
            return Only(Results.Problem("This request needs an Idempotency-Key header, with a UUID in it.", statusCode: 400));
        if (string.IsNullOrWhiteSpace(ask.Name))
            return Only(Invalid("name", "A vendor needs a name."));
        if (!WebDomain.TryFrom(ask.Url, out var domain))
            return Only(Invalid("url", "That isn't a web address. It should look like https://example.com."));

        var userId = user.Id();
        var json = JsonSerializer.Serialize(ask, JsonSerializerOptions.Web);

        if (await session.LoadAsync<Intent>(id, cancellation) is { } existing)
            return Only(existing.UserId == userId && existing.Kind == Kind && existing.Ask == json
                ? Results.Ok(IntentView.Of(existing))
                : Results.Problem("Something else was already asked for with this Idempotency-Key.", statusCode: 422));

        var now = time.GetUtcNow();
        var requested = new IntentRequested(id, userId, Kind, json, now);

        // If it's on our list it exists, so we can say no without asking. We can't say yes:
        // our list may be behind, so only VendorManagement knows.
        var list = await session.LoadAsync<VendorList>(VendorList.TheOne, cancellation) ?? VendorList.Empty;
        if (list.At(domain) is { } taken)
        {
            var declined = new IntentDeclined(id, AlreadyListed(taken, ask), taken.Id, now);
            var intent = Intent.Create(requested).Apply(declined);
            return (
                Results.Created($"/api/intents/{id}", IntentView.Of(intent)),
                MartenOps.StartStream<Intent>(id, requested, declined),
                [IntentView.Decided(intent)]); // this tab knows; their others don't
        }

        return (
            Results.Created($"/api/intents/{id}", IntentView.Of(Intent.Create(requested))),
            // Saved together: there's never an intent nobody was told about, or the reverse.
            MartenOps.StartStream<Intent>(id, requested),
            [new CreateVendor(id, ask.Name, ask.Url, ask.Poc, userId)]);
    }

    // Two copies at the same instant: both found nothing above, and this one lost. Sending it
    // again gets the 200. (409 for this and 422 for a reused key is what Wolverine's
    // [DeduplicatedWithResponse] does. We don't need that: it would repeat the first response,
    // "pending", and the intent can say what's happened since.)
    public static ProblemDetails OnException(Marten.Exceptions.ExistingStreamIdCollisionException _) => new()
    {
        Status = 409,
        Detail = "This is already being handled. Send it again to see how it's going.",
    };

    private static string AlreadyListed(ListedVendor taken, AddVendor ask) => ask.ListVersion < taken.Since
        ? $"{taken.Name} was added at {taken.Domain} while you were filling this in."
        : $"There's already a vendor at {taken.Domain}: {taken.Name}.";

    private static (IResult, IMartenOp, OutgoingMessages) Only(IResult result) => (result, MartenOps.Nothing(), []);

    private static IResult Invalid(string field, string message) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });
}

/// <summary>VendorManagement's answer arrives, and the intent is decided.</summary>
public static class AddVendorAnswerHandler
{
    // The same answer can arrive twice at once; trying again finds it already decided.
    public static void Configure(HandlerChain chain) => chain.OnException<ConcurrencyException>().RetryTimes(3);

    public static (Events, OutgoingMessages) Handle(
        VendorCreateAccepted answer, [WriteAggregate(nameof(VendorCreateAccepted.RequestId))] Intent? intent, TimeProvider time)
    {
        if (!Waiting(intent)) return ([], []);
        var accepted = new IntentAccepted(intent.Id, answer.VendorId, time.GetUtcNow());
        return ([accepted], [IntentView.Decided(intent.Apply(accepted))]);
    }

    public static (Events, OutgoingMessages) Handle(
        VendorCreateRejected answer, [WriteAggregate(nameof(VendorCreateRejected.RequestId))] Intent? intent, TimeProvider time)
    {
        if (!Waiting(intent)) return ([], []);
        var declined = new IntentDeclined(intent.Id, Say(answer, intent), answer.ExistingVendorId, time.GetUtcNow());
        return ([declined], [IntentView.Decided(intent.Apply(declined))]);
    }

    // The first answer stands. An intent we don't have was someone else's request, not ours.
    private static bool Waiting([NotNullWhen(true)] Intent? intent) => intent is { Status: IntentStatus.Pending };

    private static string Say(VendorCreateRejected answer, Intent intent)
    {
        var url = JsonSerializer.Deserialize<AddVendor>(intent.Ask, JsonSerializerOptions.Web)!.Url;
        return answer.Reason switch
        {
            // It wasn't on our list when they asked, or we'd have said no ourselves.
            VendorRejection.DomainAlreadyTaken when WebDomain.TryFrom(url, out var domain) =>
                $"Another vendor was added at {domain.Value} just before yours.",
            _ => $"We can't add a vendor with the address {url}.",
        };
    }
}
