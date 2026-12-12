using JasperFx;
using VendorMessages;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Marten;
using Wolverine.Runtime.Handlers;

namespace VendorManagement;

/// <summary>Changing who to talk to at a vendor. Only whoever added it can (plans/2026-12-12-worsted.md).</summary>
/// <remarks>
/// WHY "have we answered this one?" comes before the version: Mary saves, it works, and the answer is lost. The BFF
/// asks again with the version she was looking at, which is now old. Checked first, the version would tell her
/// somebody changed it, and it was her.
///
/// WHY only the yeses are remembered: each no stays true. A vendor that's gone stays gone, who added it never changes,
/// and a version that's old stays old. So asking again gets the same no anyway. That holds while nothing here can be
/// undone; once something can, its noes have to be remembered too.
///
/// WHY no check of their role, when Contacts.Get has one: a role can be given back, so a no for it could change, and
/// would have to be remembered. Commands on NATS are believed, as they are for adding and removing (#26), and the BFF
/// asks only people in the software center.
/// </remarks>
public static class ChangeContactHandler
{
    // Two changes at once, from one version: the second save fails, and trying again finds the contact changed.
    public static void Configure(HandlerChain chain) => chain.OnException<ConcurrencyException>().RetryTimes(3);

    public static (Events, OutgoingMessages) Handle(
        ChangeContact command,
        [WriteAggregate(nameof(ChangeContact.VendorId), Required = false)] Vendor? vendor,
        TimeProvider time)
    {
        var request = command.RequestId;

        // Asked again: the same yes, even if the contact has moved on, or the vendor has gone, since.
        if (vendor is not null && vendor.ContactChanges.Contains(request))
            return ([], [new ContactChangeAccepted(request, vendor.Id)]);

        if (vendor is not { RemovedBy: null }) return No(request, ContactChangeRejection.NoSuchVendor);
        if (vendor.AddedBy != command.ChangedBy) return No(request, ContactChangeRejection.NotYours);
        if (vendor.ContactVersion != command.ContactVersion) return No(request, ContactChangeRejection.ChangedSinceYouLooked);

        return (
            [new ContactChanged(vendor.Id, request, command.Poc, command.ChangedBy, time.GetUtcNow())],
            [new ContactChangeAccepted(request, vendor.Id)]);
    }

    private static (Events, OutgoingMessages) No(Guid request, ContactChangeRejection reason) =>
        ([], [new ContactChangeRejected(request, reason)]);
}
