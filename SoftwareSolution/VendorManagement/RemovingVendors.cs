using CatalogMessages;
using JasperFx;
using VendorMessages;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Marten;
using Wolverine.Runtime.Handlers;

namespace VendorManagement;

/// <summary>Reminds us to stop waiting for Catalog.</summary>
public record RemovalTookTooLong(Guid VendorId, Guid RemovalId);

/// <summary>How long we wait for Catalog before giving up on a removal.</summary>
public record RemovalPatience(TimeSpan Value);

/// <summary>Removing a vendor: a saga, because no transaction covers us and Catalog.</summary>
/// <remarks>
/// We ask Catalog to close the vendor to new items, which it does only if there are no active ones.
/// Then one of three things happens, and the first to be saved counts:
///
///   it's closed          the vendor is removed
///   it has items         no
///   nothing, for a while no, and we tell Catalog to undo it, in case it did close it or still will
///
/// WHY no Wolverine Saga class: "being removed" is a fact about the vendor, so it's in the vendor's
/// own events. A saga document would be a second copy of it.
/// </remarks>
public static class RemoveVendorHandler
{
    // Two of these messages at once, for one vendor: the second save fails, and trying again finds
    // what the first one did.
    public static void Configure(HandlerChain chain) => chain.OnException<ConcurrencyException>().RetryTimes(5);

    public static (Events, OutgoingMessages) Handle(
        RemoveVendor command,
        [WriteAggregate(nameof(RemoveVendor.VendorId), Required = false)] Vendor? vendor,
        RemovalPatience patience,
        TimeProvider time)
    {
        var removal = command.RequestId;
        if (vendor is null) return ([], [new VendorRemoveRejected(removal, VendorRemovalRejection.NoSuchVendor)]);

        // Asked again: the same answer, or it's still coming.
        if (vendor.RemovedBy == removal) return ([], [new VendorRemoveAccepted(removal, vendor.Id)]);
        if (vendor.Refused.TryGetValue(removal, out var refused)) return ([], [refused]);
        if (vendor.Removing == removal) return ([], []);

        if (vendor.RemovedBy is not null)
            return ([], [new VendorRemoveRejected(removal, VendorRemovalRejection.AlreadyRemoved)]);
        if (vendor.Removing is not null)
            return Refuse(vendor, removal, VendorRemovalRejection.AlreadyBeingRemoved, time);

        OutgoingMessages messages = [new CloseVendor(removal, vendor.Id)];
        messages.Delay(new RemovalTookTooLong(vendor.Id, removal), patience.Value);
        return ([new VendorRemovalStarted(vendor.Id, removal, command.RemovedBy, time.GetUtcNow())], messages);
    }

    public static (Events, OutgoingMessages) Handle(
        VendorIsClosed answer, [WriteAggregate(nameof(VendorIsClosed.VendorId))] Vendor vendor, TimeProvider time)
    {
        if (vendor.Removing == answer.RemovalId)
            return (
                [new VendorRemoved(vendor.Id, new WebDomain(vendor.Domain), answer.RemovalId, time.GetUtcNow())],
                [new VendorRemoveAccepted(answer.RemovalId, vendor.Id), new VendorGone(vendor.Id, vendor.Version + 1)]);

        // Heard twice, or we'd stopped waiting. If we'd stopped, it mustn't stay closed.
        return ([], vendor.RemovedBy == answer.RemovalId ? [] : [new ReopenVendor(answer.RemovalId, vendor.Id)]);
    }

    public static (Events, OutgoingMessages) Handle(
        VendorHasItems answer, [WriteAggregate(nameof(VendorHasItems.VendorId))] Vendor vendor, TimeProvider time) =>
        vendor.Removing == answer.RemovalId
            ? Refuse(vendor, answer.RemovalId, VendorRemovalRejection.HasItems, time, answer.Count)
            : ([], []);

    public static (Events, OutgoingMessages) Handle(
        RemovalTookTooLong reminder, [WriteAggregate(nameof(RemovalTookTooLong.VendorId))] Vendor vendor, TimeProvider time)
    {
        if (vendor.Removing != reminder.RemovalId) return ([], []); // it was decided in time

        var (events, messages) = Refuse(vendor, reminder.RemovalId, VendorRemovalRejection.CatalogDidNotAnswer, time);
        messages.Add(new ReopenVendor(reminder.RemovalId, vendor.Id));
        return (events, messages);
    }

    private static (Events, OutgoingMessages) Refuse(
        Vendor vendor, Guid removal, VendorRemovalRejection reason, TimeProvider time, int items = 0) => (
        [new VendorRemovalRefused(vendor.Id, removal, reason, items, time.GetUtcNow())],
        [new VendorRemoveRejected(removal, reason, items)]);
}
