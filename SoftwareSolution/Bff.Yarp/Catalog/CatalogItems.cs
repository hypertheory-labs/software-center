using Bff.Yarp.Extensions;
using Bff.Yarp.Intents;
using Bff.Yarp.Streaming;
using CatalogMessages;
using JasperFx;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Http;
using Wolverine.Runtime.Handlers;

namespace Bff.Yarp.Catalog;

/// <summary>An item, as far as the BFF has heard.</summary>
/// <remarks>
/// WHY a document, when the vendor list is built from events: the catalog announces the whole item
/// and its version, so there's nothing to build. We keep the newest.
/// </remarks>
public record ListedItem(Guid Id, Guid VendorId, string Name, string Release, string Description, ItemStatus Status);

/// <summary>The catalog announces an item, or that one has changed.</summary>
public static class CatalogItemSummaryHandler
{
    // Its intent can be decided, or found to be late, while we're looking.
    public static void Configure(HandlerChain chain) => chain.OnException<ConcurrencyException>().RetryTimes(3);

    public static async Task<OutgoingMessages> Handle(
        CatalogItemSummary item, IDocumentSession session, CancellationToken cancellation)
    {
        // "Try": if what we have is as new or newer, this does nothing. So "approved" followed by a
        // late "proposed" leaves it approved.
        session.TryUpdateRevision(
            new ListedItem(item.Id, item.VendorId, item.Name, item.Release, item.Description, item.Status), item.Version);

        // Only which one, because it can change again, and not everyone may see it.
        OutgoingMessages messages = [BrowserEvent.ForEveryone("catalog-changed", new CatalogChanged(item.Id, item.Version))];

        // If we'd told whoever proposed it that it was late, it isn't now: it's only waiting for a manager.
        if (item.Status == ItemStatus.Proposed)
        {
            var proposal = await session.Events.FetchForWriting<Intent>(item.Id, cancellation);
            if (proposal.Aggregate is { Status: IntentStatus.Pending, LateSince: not null } intent)
            {
                var notLate = new IntentNotLate(intent.Id);
                proposal.AppendOne(notLate);
                messages.Add(IntentView.Changed(intent.Apply(notLate)));
            }
        }

        return messages;
    }
}

public record CatalogChanged(Guid ItemId, int Version);

public record CatalogItemView(Guid Id, Guid VendorId, string Name, string Release, string Description);

/// <summary>Reading the catalog. It only changes through intents (Intents/CatalogIntents.cs).</summary>
/// <remarks>FOR REAL: paging.</remarks>
public static class CatalogEndpoints
{
    /// <summary>The catalog: what a manager has approved.</summary>
    [Authorize]
    [WolverineGet("/api/catalog")]
    public static Task<IReadOnlyList<CatalogItemView>> Approved(IQuerySession session, CancellationToken cancellation) =>
        With(ItemStatus.Approved, session, cancellation);

    /// <summary>What's waiting for a manager. Other people's requests, which is why only managers see it.</summary>
    [Authorize(Policies.ReviewsItems)]
    [WolverineGet("/api/catalog/proposed")]
    public static Task<IReadOnlyList<CatalogItemView>> Proposed(IQuerySession session, CancellationToken cancellation) =>
        With(ItemStatus.Proposed, session, cancellation);

    private static async Task<IReadOnlyList<CatalogItemView>> With(
        ItemStatus status, IQuerySession session, CancellationToken cancellation)
    {
        var items = await session.Query<ListedItem>().Where(i => i.Status == status).OrderBy(i => i.Name).ToListAsync(cancellation);
        return [.. items.Select(i => new CatalogItemView(i.Id, i.VendorId, i.Name, i.Release, i.Description))];
    }
}
