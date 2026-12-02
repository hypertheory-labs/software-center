using CatalogMessages;
using JasperFx;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Marten;
using Wolverine.Runtime.Handlers;

namespace Catalog;

/// <summary>A manager decides. Any manager may, and the first one to get here does.</summary>
public static class ReviewItemHandler
{
    // Two managers at once: the second save fails, and trying again finds the first one's decision.
    // WHY no DCB here, as proposing has: the rule is about one item, so the item's own stream covers it.
    public static void Configure(HandlerChain chain) => chain.OnException<ConcurrencyException>().RetryTimes(3);

    public static (Events, OutgoingMessages) Handle(
        ReviewItem command,
        [WriteAggregate(nameof(ReviewItem.ItemId), Required = false)] CatalogItem? item, // not there? Say so.
        TimeProvider time)
    {
        if (item is null) return No(CatalogRejection.NoSuchItem);

        // This very review decided it: we've been asked again, so same answer.
        if (item.DecidedByRequest == command.RequestId) return ([], [new CatalogRequestAccepted(command.RequestId, item.Id)]);

        if (item.Status is ItemStatus.Approved or ItemStatus.Retired) return No(CatalogRejection.AlreadyApproved);
        if (item.Status == ItemStatus.TurnedDown) return No(CatalogRejection.AlreadyTurnedDown);

        var now = time.GetUtcNow();
        object happened;
        CatalogItem decided;
        if (command.Approve)
        {
            var approved = new ItemApproved(item.Id, command.RequestId, command.ReviewedBy, now);
            (happened, decided) = (approved, item.Apply(approved));
        }
        else
        {
            var turnedDown = new ItemTurnedDown(item.Id, item.VendorId, command.RequestId, command.Reason, command.ReviewedBy, now);
            (happened, decided) = (turnedDown, item.Apply(turnedDown));
        }

        return ([happened],
        [
            new CatalogRequestAccepted(command.RequestId, item.Id), // the manager's answer
            decided.AnswerToProposal()!, // and, at last, the answer to whoever proposed it
            decided.Summary(item.Version + 1),
        ]);

        (Events, OutgoingMessages) No(CatalogRejection reason) => ([], [new CatalogRequestRejected(command.RequestId, reason)]);
    }
}
