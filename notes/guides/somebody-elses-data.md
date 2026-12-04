# Somebody else has the data we need. Do we ask, or keep a copy?

There are several good answers, and we use two of them in the same app.

| You might | When | What you pay |
| --- | --- | --- |
| **Ask every time** | It has to be right this minute, or it's private, and you can do without it while they're down | You're as slow as they are, and down when they are |
| **Keep a copy**, and be told when it changes | You need it even while they're down, and being a little old does no harm | Code to keep it up to date, and a day when it's wrong |
| **Ask, and remember the answer for a while** | Being old is fine, and you can say how old | Nobody tells you when it stops being true |
| **Share the database** | It's really one team and one release | Neither of you can change a table alone |

## What we did

**We ask for a vendor's contact.** It's somebody's phone number, so the fewer copies the better, and if you can't see it for ten minutes, you wait.

**We keep a copy of which vendors can be paid.** Catalog needs to know before a manager can approve an item, and approving shouldn't stop because
another service has.

We didn't choose "copies" or "calls" for the app. We chose for each thing we needed to know.

## What would change our minds

- **If a vendor could stop being payable.** Here it never does, so an old copy can only say "not yet" when it could have said yes. The item goes on waiting, and somebody tries
  again. If it could stop, an old copy could say *yes*, and we'd owe money to somebody we can't pay. Then we'd ask, or let Accounts Payable have the last word.
  (We do have a copy that goes both ways: [who can do what](sign-in.md#what-can-i-do). A yes that's a moment too late does no harm there.)
- **If people needed the contact to do their work**, all day, whether VendorManagement was up or not. We'd have to think again about a copy, and about who may see it.

## What's true where you are?

- When the copy is wrong, who's hurt, and can it be put right afterwards?
- Can the people who own the data tell you when it changes? If they can't, you can't have the second row. You could have the third.
- How often are they really down? Ask whoever gets the phone call.

---

That's the discussion. The rest is how ours works.

## The copy

VendorManagement announces a vendor when it's added, and again when it can be paid. Catalog listens for the second, and keeps the one thing it
needs, which is the id:

[`PayableVendors.cs`](../../SoftwareSolution/Catalog/PayableVendors.cs)

```csharp
public record PayableVendor(Guid Id);

public static class PayableVendorHandler
{
    // Heard twice, it's stored twice, and it's the same thing.
    public static IMartenOp Handle(VendorSummary vendor) =>
        vendor.CanBePaid ? MartenOps.Store(new PayableVendor(vendor.Id)) : MartenOps.Nothing();
}
```

It has no name or address in it, because those would be more to keep up to date, and Catalog doesn't use them.

A service that's new has to catch up. So the first time Catalog listens, it asks for everything from the start:

[`Program.cs`](../../SoftwareSolution/Catalog/Program.cs)

```csharp
    opts.ListenToNatsSubject("vendors.evt.*.payable")
        .UseJetStream("VENDORS", "catalog-payable-vendors")
        .DeliverFrom(ConsumerConfigDeliverPolicy.All);
```

When a manager approves something, it's one more document to read from Catalog's own database:

[`ReviewItemHandler.cs`](../../SoftwareSolution/Catalog/ReviewItemHandler.cs)

```csharp
        // Proposing costs nothing. Approving is when we'd owe somebody money.
        if (command.Approve && payable is null)
```

A vendor that's been removed stays in the copy, and that does no harm. A vendor can't be removed while it has an item waiting for approval, so nobody will ask.

## The question

Asking is an ordinary HTTP request, forwarded by the BFF with the person's token. [How does a service know who's asking?](passing-on-who-you-are.md) has the code.

## What this doesn't do

- **It doesn't say how old the copy is.** Nothing here needs to know. The BFF's list of vendors does, so that one has a version
  ([`VendorList.cs`](../../SoftwareSolution/Bff.Yarp/Vendors/VendorList.cs)).
- **It doesn't notice if the news stops coming.** Vendors would go on being "not yet", and somebody would have to wonder why.
- **It doesn't rebuild a copy that's lost.** NATS remembers how far Catalog got. If Catalog's database were lost and NATS weren't, somebody would have to tell NATS to start
  again. We haven't tried it.
- **There's no page for the contact yet** ([#21](https://github.com/hypertheory-labs/software-center/issues/21)). You can ask for it at `/api/vendors/{id}/contact`.

## Is this still true?

Checked on 2026-12-04. To check again:

- **An old copy only says "not yet":** the lesson `A_no_can_turn_into_a_yes`, in [`Lessons.cs`](../../SoftwareSolution/Walkthrough.Tests/Lessons.cs).
- **Asking fails when they're down, and approving doesn't:** stop `vendors` in the Aspire dashboard. Approve an item that's waiting, and it works. Then ask for a contact,
  and you get a 504.
