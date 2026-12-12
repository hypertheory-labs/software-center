using System.Text.Json;
using Bff.Yarp.Catalog;
using CatalogMessages;
using JasperFx;
using Marten;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Marten;
using Wolverine.Runtime.Handlers;

namespace Bff.Yarp.Intents;

/// <summary>Reminds us to see whether an intent has been answered.</summary>
public record StillWaiting(Guid IntentId, bool AskedAgain);

/// <summary>How long we wait for an answer before asking again, and then before saying that it's late.</summary>
/// <remarks>Longer than any good answer takes. Removing a vendor can take a minute.</remarks>
public record AnswerPatience(TimeSpan Value)
{
    /// <summary>The command, and a reminder to see what came of it.</summary>
    public OutgoingMessages Ask(Guid intentId, object command, bool again = false)
    {
        OutgoingMessages messages = [command];
        messages.Delay(new StillWaiting(intentId, again), Value);
        return messages;
    }
}

/// <summary>Nobody has answered. Ask once more, and if that doesn't help, say so.</summary>
/// <remarks>
/// WHY asking again is safe: it's the same request, with the same id, so it gets the same answer.
/// WHY late isn't a no: we don't decide. The request may be waiting for a service that's down, and when the
/// answer comes it counts.
/// </remarks>
public static class StillWaitingHandler
{
    // The answer can arrive while we're looking. Trying again finds it.
    public static void Configure(HandlerChain chain) => chain.OnException<ConcurrencyException>().RetryTimes(3);

    // An item has the id of the intent that proposed it, so for any other kind there isn't one.
    public static Task<ListedItem?> LoadAsync(StillWaiting reminder, IQuerySession session, CancellationToken cancellation) =>
        session.LoadAsync<ListedItem>(reminder.IntentId, cancellation);

    public static (Events, OutgoingMessages) Handle(
        StillWaiting reminder,
        [WriteAggregate(nameof(StillWaiting.IntentId))] Intent intent,
        ListedItem? item,
        AnswerPatience patience,
        TimeProvider time,
        ILogger logger)
    {
        if (intent.Status != IntentStatus.Pending || intent.LateSince is not null) return ([], []);

        // Catalog has it, and it's waiting for a manager. That can take days, and nothing's wrong.
        if (item is { Status: ItemStatus.Proposed }) return ([], []);

        if (!reminder.AskedAgain) return ([], patience.Ask(intent.Id, CommandFor(intent), again: true));

        // For whoever looks after this: the command is probably in a dead letter queue, or a service is down.
        logger.LogError("Nobody has answered intent {IntentId} ({Kind}), asked for at {RequestedAt}",
            intent.Id, intent.Kind, intent.RequestedAt);
        var late = new IntentLate(intent.Id, time.GetUtcNow());
        return ([late], [IntentView.Changed(intent.Apply(late))]);
    }

    private static object CommandFor(Intent intent) => intent.Kind switch
    {
        AddVendorEndpoint.Kind => AddVendorEndpoint.Command(intent.Id, Ask<AddVendor>(intent), intent.UserId),
        RemoveVendorEndpoint.Kind => RemoveVendorEndpoint.Command(intent.Id, Ask<RemoveVendorAsk>(intent), intent.UserId),
        ProposeItemEndpoint.Kind => ProposeItemEndpoint.Command(intent.Id, Ask<ProposeItemAsk>(intent), intent.UserId),
        ReviewItemEndpoint.Kind => ReviewItemEndpoint.Command(intent.Id, Ask<ReviewItemAsk>(intent), intent.UserId),
        RetireItemEndpoint.Kind => RetireItemEndpoint.Command(intent.Id, Ask<RetireItemAsk>(intent), intent.UserId),
        ChangeContactEndpoint.Kind => ChangeContactEndpoint.Command(intent.Id, Ask<ChangeContactAsk>(intent), intent.UserId),
        ChangeRoleEndpoint.Kind => ChangeRoleEndpoint.Command(intent.Id, Ask<ChangeRoleAsk>(intent), intent.UserId),
        _ => throw new InvalidOperationException($"We don't know how to ask for {intent.Kind} again."),
    };

    private static T Ask<T>(Intent intent) => JsonSerializer.Deserialize<T>(intent.Ask, JsonSerializerOptions.Web)!;
}
