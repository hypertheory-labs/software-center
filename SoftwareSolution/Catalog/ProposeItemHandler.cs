using CatalogMessages;
using JasperFx.Events;
using JasperFx.Events.Tags;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Marten;
using Wolverine.Persistence.EventSourcing;
using Wolverine.Runtime.Handlers;

namespace Catalog;

/// <summary>Someone asks for an item. It waits for a manager, and so does the answer.</summary>
public static class ProposeItemHandler
{
    // Something else happened to this vendor's items, or the same command arrived twice at once.
    // Either way, look again.
    public static void Configure(HandlerChain chain) => chain
        .OnException<DcbConcurrencyException>()
        .Or<Marten.Exceptions.ExistingStreamIdCollisionException>()
        .RetryTimes(5);

    public static EventTagQuery Load(ProposeItem command) => OfVendor.Query(command.VendorId);

    // Required = false, even though it's nullable: otherwise Wolverine drops a command whose item
    // doesn't exist, and for this one that's the usual case.
    public static (IMartenOp, OutgoingMessages) Handle(
        ProposeItem command,
        [ReadAggregate(nameof(ProposeItem.RequestId), Required = false)] CatalogItem? item,
        [DcbModel] VendorItems? vendor,
        TimeProvider time)
    {
        // Asked again. If it's been decided, the same answer again; if not, it's still coming.
        if (item is not null) return (MartenOps.Nothing(), item.AnswerToProposal() is { } answer ? [answer] : []);

        if (vendor?.ClosedFor is not null)
        {
            var refused = new ProposalRefused(
                command.RequestId, command.VendorId, CatalogRejection.VendorClosed, time.GetUtcNow());
            return (
                MartenOps.StartStream<CatalogItem>(command.RequestId, refused),
                [CatalogItem.Create(refused).AnswerToProposal()!]);
        }

        var proposed = new ItemProposed(command.RequestId, command.VendorId, command.Name, command.Release,
            command.Description, command.ProposedBy, time.GetUtcNow());
        return (
            MartenOps.StartStream<CatalogItem>(command.RequestId, proposed),
            [CatalogItem.Create(proposed).Summary(version: 1)]);
    }
}
