using CatalogMessages;
using JasperFx;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Marten;
using Wolverine.Runtime.Handlers;

namespace Catalog;

/// <summary>A manager takes an item out of the catalog.</summary>
public static class RetireItemHandler
{
    // Two managers at once: the second save fails, and trying again finds it retired.
    public static void Configure(HandlerChain chain) => chain.OnException<ConcurrencyException>().RetryTimes(3);

    public static (Events, OutgoingMessages) Handle(
        RetireItem command,
        [WriteAggregate(nameof(RetireItem.ItemId), Required = false)] CatalogItem? item,
        TimeProvider time)
    {
        var yes = new CatalogRequestAccepted(command.RequestId, command.ItemId);
        switch (item?.Status)
        {
            case ItemStatus.Approved:
                var retired = new ItemRetired(item.Id, item.VendorId, command.RequestId, command.RetiredBy, time.GetUtcNow());
                return ([retired], [yes, item.Apply(retired).Summary(item.Version + 1)]);
            case ItemStatus.Retired when item.RetiredByRequest == command.RequestId: // asked again
                return ([], [yes]);
            case ItemStatus.Retired:
                return No(CatalogRejection.AlreadyRetired);
            case null:
                return No(CatalogRejection.NoSuchItem);
            default:
                return No(CatalogRejection.NotApproved);
        }

        (Events, OutgoingMessages) No(CatalogRejection reason) => ([], [new CatalogRequestRejected(command.RequestId, reason)]);
    }
}
