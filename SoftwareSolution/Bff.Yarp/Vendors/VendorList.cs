using Bff.Yarp.Streaming;
using JasperFx;
using JasperFx.Core;
using JasperFx.Events;
using Marten;
using VendorMessages;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace Bff.Yarp.Vendors;

/// <summary>We heard about a vendor we didn't have.</summary>
public record VendorListed(Guid VendorId, string Name, string Url, string Domain, bool CanBePaid = false);

/// <summary>We heard that a vendor we have can now be paid.</summary>
public record VendorBecamePayable(Guid VendorId);

/// <summary>We heard that a vendor is gone. We may not have heard of it yet.</summary>
public record VendorUnlisted(Guid VendorId);

/// <param name="Since">The version of the list this vendor first appeared in.</param>
public record ListedVendor(Guid Id, string Name, string Url, string Domain, int Since, bool CanBePaid = false);

/// <summary>The vendors, as far as the BFF has heard. Built from its events.</summary>
/// <remarks>
/// WHY the BFF has its own: it's what people here are looking at, so "which version were you
/// looking at?" has an answer. It can be behind VendorManagement, never ahead. So a vendor that's
/// here was there a moment ago, and one that isn't might be.
/// FOR REAL: one document holds the whole list. Fine for hundreds, not for hundreds of thousands.
/// </remarks>
public partial record VendorList
{
    /// <summary>There's one list, so one stream.</summary>
    public static readonly Guid TheOne = new("b3c1f6de-2a54-4d0b-8a53-0e6c7f1d9a20");

    public static readonly VendorList Empty = new() { Id = TheOne };

    public Guid Id { get; init; }

    /// <summary>Goes up by one each time a vendor is added, removed, or can now be paid. Version 0 is the empty list.</summary>
    public int Version { get; init; }

    public IReadOnlyList<ListedVendor> Vendors { get; init; } = [];

    /// <summary>Removed, so never to be listed, even if its announcement is still on its way.</summary>
    public IReadOnlyList<Guid> Gone { get; init; } = [];

    public ListedVendor? At(WebDomain domain) => Vendors.FirstOrDefault(v => v.Domain == domain.Value);

    public static VendorList Create(IEvent<VendorListed> e) => Empty.Apply(e);
    public static VendorList Create(VendorUnlisted e) => Empty.Apply(e);

    public VendorList Apply(IEvent<VendorListed> e) => this with
    {
        Vendors = [.. Vendors, new ListedVendor(e.Data.VendorId, e.Data.Name, e.Data.Url, e.Data.Domain, (int)e.Version, e.Data.CanBePaid)],
    };

    public VendorList Apply(VendorBecamePayable e) => this with
    {
        Vendors = [.. Vendors.Select(v => v.Id == e.VendorId ? v with { CanBePaid = true } : v)],
    };

    public VendorList Apply(VendorUnlisted e) => this with
    {
        Vendors = [.. Vendors.Where(v => v.Id != e.VendorId)],
        Gone = [.. Gone, e.VendorId],
    };
}

/// <summary>VendorManagement announces a vendor, or that one can be paid, or is gone, and our list follows.</summary>
public static class VendorListHandler
{
    // Two announcements at once: the second save fails, and trying again puts it after the
    // first. (The other exception is the same thing, when it's the list's very first vendor.)
    public static void Configure(HandlerChain chain) => chain
        .OnException<ConcurrencyException>()
        .Or<Marten.Exceptions.ExistingStreamIdCollisionException>()
        .RetryWithCooldown(50.Milliseconds(), 100.Milliseconds(), 250.Milliseconds(), 500.Milliseconds(), 1.Seconds());

    public static async Task<OutgoingMessages> Handle(VendorSummary vendor, IDocumentSession session, CancellationToken cancellation)
    {
        var list = await session.Events.FetchForWriting<VendorList>(VendorList.TheOne, cancellation);
        // NATS may deliver these twice, or out of order, or after the news that it's gone.
        if (list.Aggregate?.Gone.Contains(vendor.Id) == true) return [];
        var listed = list.Aggregate?.Vendors.FirstOrDefault(v => v.Id == vendor.Id);
        if (listed is null)
            return Changed(list, new VendorListed(vendor.Id, vendor.Name, vendor.Url, vendor.Domain, vendor.CanBePaid));

        // WHY no version to compare: this is all that can change so far, and it never changes back.
        return vendor.CanBePaid && !listed.CanBePaid ? Changed(list, new VendorBecamePayable(vendor.Id)) : [];
    }

    public static async Task<OutgoingMessages> Handle(VendorGone vendor, IDocumentSession session, CancellationToken cancellation)
    {
        var list = await session.Events.FetchForWriting<VendorList>(VendorList.TheOne, cancellation);
        return list.Aggregate?.Gone.Contains(vendor.Id) == true ? [] : Changed(list, new VendorUnlisted(vendor.Id));
    }

    private static OutgoingMessages Changed(IEventStream<VendorList> list, object happened)
    {
        list.AppendOne(happened);
        // Only the version: the list will change again, so a copy of it would go stale.
        // (CurrentVersion already counts the event we just appended.)
        return [BrowserEvent.ForEveryone("vendors-changed", new VendorsChanged(list.CurrentVersion ?? 1))];
    }
}

/// <param name="Version">
/// The list is now at least this. Less than the one you have? Ignore it: these can arrive out of order.
/// </param>
public record VendorsChanged(long Version);
