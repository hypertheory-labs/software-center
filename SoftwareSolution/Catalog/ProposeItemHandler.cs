using CatalogMessages;
using JasperFx;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Marten;
using Wolverine.Runtime.Handlers;

namespace Catalog;

/// <summary>Someone asks for an item. It waits for a manager, and so does the answer.</summary>
public static class ProposeItemHandler
{
    // The same command twice at once: the second save fails, and trying again finds the item.
    public static void Configure(HandlerChain chain) => chain
        .OnException<ConcurrencyException>()
        .Or<Marten.Exceptions.ExistingStreamIdCollisionException>()
        .RetryTimes(3);

    // Required = false, even though it's nullable: otherwise Wolverine drops a command whose item
    // doesn't exist, and for this one that's the usual case.
    public static (Events, OutgoingMessages) Handle(
        ProposeItem command,
        [WriteAggregate(nameof(ProposeItem.RequestId), Required = false)] CatalogItem? item,
        TimeProvider time)
    {
        // Asked again. If it's been decided, the same answer again; if not, it's still coming.
        if (item is not null) return ([], item.AnswerToProposal() is { } answer ? [answer] : []);

        var proposed = new ItemProposed(command.RequestId, command.VendorId, command.Name, command.Release,
            command.Description, command.ProposedBy, time.GetUtcNow());
        return ([proposed], [CatalogItem.Create(proposed).Summary(version: 1)]);
    }
}
