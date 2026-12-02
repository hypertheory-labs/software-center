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

/// <summary>What a manager sends to have a vendor added.</summary>
public record AddVendor(string Name, string Url, PointOfContact Poc);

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
        if (!WebDomain.TryFrom(ask.Url, out _))
            return Only(Invalid("url", "That isn't a web address. It should look like https://example.com."));

        var userId = user.Id();
        var json = JsonSerializer.Serialize(ask, JsonSerializerOptions.Web);

        // NOT DONE: two copies of one request at the same instant. Both find nothing here, the
        // second fails to save (a 500), and sending it again gets the 200 below.
        if (await session.LoadAsync<Intent>(id, cancellation) is { } existing)
            return Only(existing.UserId == userId && existing.Kind == Kind && existing.Ask == json
                ? Results.Ok(IntentView.Of(existing))
                : Results.Problem("Something else was already asked for with this Idempotency-Key.", statusCode: 409));

        var requested = new IntentRequested(id, userId, Kind, json, time.GetUtcNow());
        return (
            Results.Created($"/api/intents/{id}", IntentView.Of(Intent.Create(requested))),
            // Saved together: there's never an intent nobody was told about, or the reverse.
            MartenOps.StartStream<Intent>(id, requested),
            [new CreateVendor(id, ask.Name, ask.Url, ask.Poc, userId)]);
    }

    private static (IResult, IMartenOp, OutgoingMessages) Only(IResult result) => (result, MartenOps.Nothing(), []);

    private static IResult Invalid(string field, string message) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });
}

/// <summary>VendorManagement's answer arrives, and the intent is decided.</summary>
public static class AddVendorAnswerHandler
{
    // The same answer can arrive twice at once; trying again finds it already decided.
    public static void Configure(HandlerChain chain) => chain.OnException<ConcurrencyException>().RetryTimes(3);

    public static Events Handle(
        VendorCreateAccepted answer, [WriteAggregate(nameof(VendorCreateAccepted.RequestId))] Intent? intent, TimeProvider time) =>
        Waiting(intent) ? [new IntentAccepted(answer.RequestId, answer.VendorId, time.GetUtcNow())] : [];

    public static Events Handle(
        VendorCreateRejected answer, [WriteAggregate(nameof(VendorCreateRejected.RequestId))] Intent? intent, TimeProvider time) =>
        Waiting(intent) ? [new IntentDeclined(answer.RequestId, Say(answer, intent!), answer.ExistingVendorId, time.GetUtcNow())] : [];

    // The first answer stands. An intent we don't have was someone else's request, not ours.
    private static bool Waiting(Intent? intent) => intent is { Status: IntentStatus.Pending };

    private static string Say(VendorCreateRejected answer, Intent intent)
    {
        var url = JsonSerializer.Deserialize<AddVendor>(intent.Ask, JsonSerializerOptions.Web)!.Url;
        return answer.Reason switch
        {
            VendorRejection.DomainAlreadyTaken when WebDomain.TryFrom(url, out var domain) =>
                $"There's already a vendor at {domain.Value}.",
            _ => $"We can't add a vendor with the address {url}.",
        };
    }
}
