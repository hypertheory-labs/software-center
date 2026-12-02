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
public record VendorListed(Guid VendorId, string Name, string Url, string Domain);

/// <param name="Since">The version of the list this vendor first appeared in.</param>
public record ListedVendor(Guid Id, string Name, string Url, string Domain, int Since);

/// <summary>The vendors, as far as the BFF has heard. Built from its events.</summary>
/// <remarks>
/// WHY the BFF has its own: it's what people here are looking at, so "which version were you
/// looking at?" has an answer. It can be behind VendorManagement, never ahead. Vendors are
/// only ever added, so a vendor that's here exists, but one that isn't might.
/// FOR REAL: one document holds the whole list. Fine for hundreds, not for hundreds of thousands.
/// </remarks>
public partial record VendorList
{
    /// <summary>There's one list, so one stream.</summary>
    public static readonly Guid TheOne = new("b3c1f6de-2a54-4d0b-8a53-0e6c7f1d9a20");

    public static readonly VendorList Empty = new() { Id = TheOne };

    public Guid Id { get; init; }

    /// <summary>Goes up by one with each vendor. Version 0 is the empty list.</summary>
    public int Version { get; init; }

    public IReadOnlyList<ListedVendor> Vendors { get; init; } = [];

    public ListedVendor? At(WebDomain domain) => Vendors.FirstOrDefault(v => v.Domain == domain.Value);

    public static VendorList Create(IEvent<VendorListed> e) => Empty.Apply(e);

    public VendorList Apply(IEvent<VendorListed> e) => this with
    {
        Vendors = [.. Vendors, new ListedVendor(e.Data.VendorId, e.Data.Name, e.Data.Url, e.Data.Domain, (int)e.Version)],
    };
}

/// <summary>VendorManagement announces a vendor, and it goes on our list.</summary>
public static class VendorSummaryHandler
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
        // NATS may deliver it twice.
        if (list.Aggregate?.Vendors.Any(v => v.Id == vendor.Id) == true) return [];
        list.AppendOne(new VendorListed(vendor.Id, vendor.Name, vendor.Url, vendor.Domain));

        // Only the version: the list will change again, so a copy of it would go stale.
        // (CurrentVersion already counts the event we just appended.)
        return [BrowserEvent.ForEveryone("vendors-changed", new VendorsChanged(list.CurrentVersion ?? 1))];
    }
}

/// <param name="Version">
/// The list is now at least this. Less than the one you have? Ignore it: these can arrive out of order.
/// </param>
public record VendorsChanged(long Version);
