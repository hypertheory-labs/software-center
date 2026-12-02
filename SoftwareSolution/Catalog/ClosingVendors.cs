using CatalogMessages;
using JasperFx.Events;
using JasperFx.Events.Aggregation;
using JasperFx.Events.Tags;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Marten;
using Wolverine.Persistence.EventSourcing;
using Wolverine.Runtime.Handlers;

namespace Catalog;

/// <summary>Tags everything that decides whether a vendor may have new items.</summary>
public record OfVendor(Guid Value)
{
    public static EventTagQuery Query(Guid vendorId) => EventTagQuery.For(new OfVendor(vendorId));
}

public record VendorClosed(Guid VendorId, Guid RemovalId, DateTimeOffset ClosedAt);

public record VendorReopened(Guid VendorId, Guid RemovalId, DateTimeOffset ReopenedAt);

/// <summary>One vendor's items, as far as closing it goes. Built from every event tagged with the vendor.</summary>
/// <remarks>
/// WHY a consistency boundary (DCB): "no active items" and "no new ones" are about many items, each
/// with its own stream. If someone proposes one while we're closing, whichever saves second is made
/// to look again. Inside one service, that's all it takes. It can't reach the vendor itself, which is
/// VendorManagement's, and that's why removing one is a saga.
/// </remarks>
[BoundaryAggregate]
public partial class VendorItems
{
    public HashSet<Guid> Active { get; set; } = [];
    public Guid? ClosedFor { get; set; }
    public HashSet<Guid> CalledOff { get; set; } = [];

    public void Apply(ItemProposed e) => Active.Add(e.ItemId);
    public void Apply(ItemTurnedDown e) => Active.Remove(e.ItemId);
    public void Apply(ItemRetired e) => Active.Remove(e.ItemId);
    public void Apply(VendorClosed e) => ClosedFor = e.RemovalId;

    public void Apply(VendorReopened e)
    {
        CalledOff.Add(e.RemovalId);
        // Only if it's still closed for that one: another removal may have started since.
        if (ClosedFor == e.RemovalId) ClosedFor = null;
    }
}

public static class CloseVendorHandler
{
    // Someone proposed an item while we were looking. Look again.
    public static void Configure(HandlerChain chain) => chain.OnException<DcbConcurrencyException>().RetryTimes(5);

    public static EventTagQuery Load(CloseVendor command) => OfVendor.Query(command.VendorId);

    public static (IMartenOp, OutgoingMessages) Handle(CloseVendor command, [DcbModel] VendorItems? items, TimeProvider time)
    {
        // Called off before it got here. Whoever asked isn't waiting any more.
        if (items?.CalledOff.Contains(command.RemovalId) == true) return (MartenOps.Nothing(), []);

        var closed = new VendorIsClosed(command.RemovalId, command.VendorId);
        if (items?.ClosedFor == command.RemovalId) return (MartenOps.Nothing(), [closed]); // asked again

        if (items?.Active.Count > 0)
            return (MartenOps.Nothing(), [new VendorHasItems(command.RemovalId, command.VendorId, items.Active.Count)]);

        return (
            MartenOps.StartStream(Guid.CreateVersion7(), new VendorClosed(command.VendorId, command.RemovalId, time.GetUtcNow())),
            [closed]);
    }
}

public static class ReopenVendorHandler
{
    public static void Configure(HandlerChain chain) => chain.OnException<DcbConcurrencyException>().RetryTimes(5);

    public static EventTagQuery Load(ReopenVendor command) => OfVendor.Query(command.VendorId);

    // Even if it isn't closed: the CloseVendor may still be on its way.
    public static IMartenOp Handle(ReopenVendor command, [DcbModel] VendorItems? items, TimeProvider time) =>
        items?.CalledOff.Contains(command.RemovalId) == true
            ? MartenOps.Nothing()
            : MartenOps.StartStream(Guid.CreateVersion7(),
                new VendorReopened(command.VendorId, command.RemovalId, time.GetUtcNow()));
}
