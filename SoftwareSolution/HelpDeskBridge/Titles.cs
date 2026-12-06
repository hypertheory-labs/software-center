using CatalogMessages;
using Marten;
using JasperFx;
using VendorMessages;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace HelpDeskBridge;

/// <summary>What the help desk is told about one title, in the words of .norn/published/titles.md.</summary>
/// <remarks>Ours, and not shared: the help desk writes its own from the contract.</remarks>
public record SoftwareTitle(Guid Id, int Version, string Title, string Release, string Vendor, bool Supported);

/// <summary>One vendor's name, once we've heard it, and the items of theirs we can tell the help desk about.</summary>
/// <remarks>
/// WHY one document for both: the item and its vendor come on different streams, so either can be first, or both at
/// once. Whichever saves second finds the first already here, and tells the help desk. If they save at the same moment,
/// one of them is told it was too late, and tries again.
/// </remarks>
public record Shelf(Guid Id, string? Vendor, Dictionary<Guid, CatalogItemSummary> Items)
{
    public IEnumerable<SoftwareTitle> Titles() => Vendor is null
        ? []
        : Items.Values.Select(i => new SoftwareTitle(i.Id, i.Version, i.Name, i.Release, Vendor, i.Status == ItemStatus.Approved));
}

public static class ShelfHandler
{
    public static void Configure(HandlerChain chain) => chain
        .OnException<ConcurrencyException>().Or<DocumentAlreadyExistsException>().RetryTimes(3);

    public static async Task<OutgoingMessages> Handle(CatalogItemSummary item, IDocumentSession session)
    {
        // Somebody's idea, or one a manager turned down, is nothing to do with the help desk.
        if (item.Status is not (ItemStatus.Approved or ItemStatus.Retired)) return [];

        var shelf = await session.LoadAsync<Shelf>(item.VendorId);
        if (shelf?.Items.GetValueOrDefault(item.Id) is { } known && known.Version >= item.Version) return [];

        var now = Put(session, shelf, item.VendorId, s => s with { Items = new(s.Items) { [item.Id] = item } });
        return [.. now.Titles().Where(t => t.Id == item.Id)];
    }

    public static async Task<OutgoingMessages> Handle(VendorSummary vendor, IDocumentSession session)
    {
        var shelf = await session.LoadAsync<Shelf>(vendor.Id);
        var now = Put(session, shelf, vendor.Id, s => s with { Vendor = vendor.Name });
        return [.. now.Titles()]; // any that came before it, and again if we've heard it before: the same is the same
    }

    private static Shelf Put(IDocumentSession session, Shelf? shelf, Guid vendorId, Func<Shelf, Shelf> change)
    {
        var now = change(shelf ?? new Shelf(vendorId, null, []));
        if (shelf is null) session.Insert(now); // and if somebody else just did, try again
        else session.Update(now); // and if somebody else changed it since we looked, try again
        return now;
    }
}
