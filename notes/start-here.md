# Start here, if you've come to review this

Thank you. We're learning as we go, so wherever something looks odd, it's quite likely that we're doing it wrong, and
that's what we'd most like to hear. "You wouldn't do it like that" is a great answer, even about the whole idea.

## With ten minutes

1. Get it running ([README](../README.md)), and stop `vendors` in the dashboard.
2. Add a vendor as Mary. It's recorded, and waiting for an answer.
3. Start `vendors` again. The page changes by itself.

Then read the first diagram in [services.md](services.md). Most of the rest follows from it.

## With an hour, in this order

All in `SoftwareSolution`.

| Read | For |
| --- | --- |
| `Bff.Yarp/Intents/AddVendor.cs` | An intent from start to finish: asking, and the answer |
| `VendorManagement/CreateVendorHandler.cs` | Who decides, and how the same request gets the same answer |
| `VendorManagement/RemovingVendors.cs` and `Catalog/ClosingVendors.cs` | Two services that have to agree, with no transaction over both |
| `Bff.Yarp/Intents/Unanswered.cs` | What happens when nobody answers |
| `VendorManagement/PayingVendors.cs` | Calling somebody else's HTTP API |
| `VendorManagement/Program.cs` | The Wolverine, Marten and NATS setup. The other two are much the same |
| `VendorManagement.Tests` and `Catalog.Tests` | Bobcat, as we've understood it |

## What we'd most like to know

**About how we use the Critter Stack**

1. **Is the messaging set up the way you'd do it?** A durable inbox and outbox in the services, and
   `ProcessInline()` with no inbox in the BFF. We had this wrong for a while and nothing told us.
   ([Question 6](critter-stack-questions.md#6-a-durable-outbox-that-isnt-without-a-word))
2. **Should removing a vendor be a Wolverine `Saga`?** We put it in the vendor's own events, with a scheduled message
   as the timeout.
3. **Is Catalog a good use of DCB?** "No active items, and no new ones" is decided over every event tagged with the
   vendor.
4. **Is there less code in here somewhere?** The answer handlers in `Bff.Yarp/Intents` are nearly the same, and we remember
   every no as an event, so that an old request delivered again can't turn into a yes.

**About the idea**

5. **Is one BFF per app, each with its own intents, the right home for them?** We think so, and that one orchestrator for
   all of them would be a service bus. ([guide.md](guide.md#where-intents-live))
6. **Is the line in the right place?** [guide.md](guide.md) says when we'd use an intent, and when an ordinary request
   is better.
7. **Who looks at a request that's late?** We tell the person and log an error, and then there's nothing to help whoever
   goes looking.

The smaller things we ran into, with versions and what we saw, are in
[critter-stack-questions.md](critter-stack-questions.md). Some may be bugs, and some are probably us.

## What we know isn't right yet

- `/bff/logout` is a GET.
- There's no auth on NATS.
- Live updates only work with one BFF.
- Nothing tells Accounts Payable that a vendor was removed.
- The pages are plain, and the frontend has no unit tests.
- Retiring an item is an intent, and probably shouldn't be.
