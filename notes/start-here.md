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

Each of these is an issue on this repository, so you can answer there. One line is plenty.

**About how we use the Critter Stack**

- Is the messaging set up the way you'd do it? We had this wrong for a while and nothing told us. ([#7](https://github.com/hypertheory-labs/software-center/issues/7), [#6](https://github.com/hypertheory-labs/software-center/issues/6))
- Should removing a vendor be a Wolverine `Saga`? ([#8](https://github.com/hypertheory-labs/software-center/issues/8))
- Is closing a vendor a good use of DCB? ([#9](https://github.com/hypertheory-labs/software-center/issues/9))
- Is there less code in here somewhere? ([#10](https://github.com/hypertheory-labs/software-center/issues/10))

**About the idea**

- Is one BFF per app, each with its own intents, the right home for them? ([#11](https://github.com/hypertheory-labs/software-center/issues/11))
- Who looks at a request that nobody answered? ([#12](https://github.com/hypertheory-labs/software-center/issues/12))

The smaller things we ran into, with versions and what we saw, are labelled [`critter-stack`](https://github.com/hypertheory-labs/software-center/issues?q=is%3Aissue+is%3Aopen+label%3Acritter-stack). Some may be
bugs, and some are probably us. We'd rather find out here before taking any of them to your repositories.

What we already know isn't right is labelled [`gap`](https://github.com/hypertheory-labs/software-center/issues?q=is%3Aissue+is%3Aopen+label%3Agap).
