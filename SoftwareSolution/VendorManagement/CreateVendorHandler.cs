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
    public Guid VendorId { get; set; }

    public void Apply(VendorAdded e) => VendorId = e.VendorId;
}

/// <summary>The rule: one vendor per web domain.</summary>
public static class VendorDecider
{
    /// <returns>The answer, and what happened. Nothing happened if it's a no, or a repeat.</returns>
    public static (VendorCreationResults Answer, VendorAdded? Happened) Decide(
        CreateVendor command, DomainHolder? holder, DateTimeOffset now)
    {
        if (!WebDomain.TryFrom(command.Url, out var domain))
            return (new VendorCreateRejected(command.RequestId, VendorRejection.UrlNotUsable), null);

        // Held by the vendor this very request added: we've been asked again, so same answer.
        if (holder?.VendorId == command.RequestId)
            return (new VendorCreateAccepted(command.RequestId, command.RequestId), null);

        if (holder is not null)
            return (new VendorCreateRejected(command.RequestId, VendorRejection.DomainAlreadyTaken, holder.VendorId), null);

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
        if (happened is null) return (MartenOps.Nothing(), messages);

        messages.Add(new VendorSummary(happened.VendorId, 1, happened.Name, happened.Url, happened.Domain.Value));
        return (MartenOps.StartStream<Vendor>(happened.VendorId, happened), messages);
    }
}
