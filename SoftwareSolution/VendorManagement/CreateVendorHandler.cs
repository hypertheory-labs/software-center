using JasperFx.Events;
using JasperFx.Events.Aggregation;
using JasperFx.Events.Tags;
using VendorMessages;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Marten;
using Wolverine.Persistence.EventSourcing;
using Wolverine.Runtime.Handlers;

namespace VendorManagement;

/// <summary>Who has a web domain, if anyone. Built from whichever events are tagged with it.</summary>
[BoundaryAggregate]
public partial class DomainHolder
{
    /// <summary>Null if nobody has it now. Someone may have had it.</summary>
    public Guid? VendorId { get; set; }

    // What we've already answered, so we can answer the same again: yes to these, and no to those.
    public HashSet<Guid> Added { get; set; } = [];
    public Dictionary<Guid, Guid> Refused { get; set; } = [];

    public void Apply(VendorAdded e)
    {
        VendorId = e.VendorId;
        Added.Add(e.VendorId);
    }

    public void Apply(VendorRefused e) => Refused[e.RequestId] = e.ExistingVendorId;

    public void Apply(VendorRemoved e) => VendorId = null;
}

/// <summary>The rule: one vendor per web domain.</summary>
public static class VendorDecider
{
    /// <returns>The answer, and what happened: a VendorAdded, a VendorRefused, or nothing if it's a repeat.</returns>
    public static (VendorCreationResults Answer, object? Happened) Decide(
        CreateVendor command, DomainHolder? holder, DateTimeOffset now)
    {
        if (!WebDomain.TryFrom(command.Url, out var domain))
            return (new VendorCreateRejected(command.RequestId, VendorRejection.UrlNotUsable), null);

        // We've been asked this very request before, so same answer, even if things have changed since.
        if (holder?.Added.Contains(command.RequestId) == true)
            return (new VendorCreateAccepted(command.RequestId, command.RequestId), null);
        if (holder?.Refused.TryGetValue(command.RequestId, out var then) == true)
            return (new VendorCreateRejected(command.RequestId, VendorRejection.DomainAlreadyTaken, then), null);

        if (holder?.VendorId is { } taken)
            return (
                new VendorCreateRejected(command.RequestId, VendorRejection.DomainAlreadyTaken, taken),
                new VendorRefused(command.RequestId, domain, taken, now));

        return (
            new VendorCreateAccepted(command.RequestId, command.RequestId),
            new VendorAdded(command.RequestId, command.Name, command.Url, domain, command.Poc, command.AddedBy, now));
    }
}

public static class CreateVendorHandler
{
    // Two people can add the same domain at once, and both see nobody holding it. The second
    // save fails, and trying again finds the first one's vendor.
    public static void Configure(HandlerChain chain) => chain.OnException<DcbConcurrencyException>().RetryTimes(3);

    // A URL with no domain can't be held by anyone; "" matches nothing, and Decide says no.
    public static EventTagQuery Load(CreateVendor command) =>
        EventTagQuery.For(WebDomain.TryFrom(command.Url, out var domain) ? domain : new WebDomain(""));

    public static (IMartenOp, OutgoingMessages) Handle(
        CreateVendor command, [DcbModel] DomainHolder? holder, TimeProvider time)
    {
        var (answer, happened) = VendorDecider.Decide(command, holder, time.GetUtcNow());

        var messages = new OutgoingMessages();
        messages.Add(answer switch
        {
            VendorCreateAccepted accepted => accepted,
            VendorCreateRejected rejected => (object)rejected,
        });
        switch (happened)
        {
            case VendorAdded added:
                messages.Add(new VendorSummary(added.VendorId, 1, added.Name, added.Url, added.Domain.Value));
                // Afterwards: their being down is no reason for us to say no.
                messages.Add(new OpenPayablesAccount(added.VendorId, added.Name));
                return (MartenOps.StartStream<Vendor>(added.VendorId, added), messages);
            case VendorRefused refused:
                // There's no vendor for this to be about, so it's on a stream of its own, found by its domain.
                return (MartenOps.StartStream(Guid.CreateVersion7(), refused), messages);
            default:
                return (MartenOps.Nothing(), messages);
        }
    }
}
