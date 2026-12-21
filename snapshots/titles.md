---
at: 00cb478
---

# What we promise the help desk about titles, and the code that keeps each promise

**View (Claude, from published/titles.md, the bridge that sends it, and the plans behind them, taken when the help desk adopted our copy with phoropter; not yet read by Jeff):**
`published/titles.md` is a wire contract, ours, and the only thing we promise the help desk:
one message per title on `software-center.titles.{id}`, the latest kept, in the shape it
shows. Each of its four rules is kept by one place in `HelpDeskBridge`: only approved or
retired titles are sent, a retired one is the same message with `supported` false, a version
no newer than the one we last sent isn't sent at all, so `version` only goes up, and the
stream keeps the latest per title. The help desk holds a
copy at `00cb478`, adopted with phoropter, and its view says it relies on exactly the
version and retirement rules; changing either is a release they'd have to retake against.

Read this before changing `published/titles.md` or the bridge, or when the help desk says
a copy is too thin.

How sure we are: the rules are matched to code below by reading, and `HelpDeskBridge.Tests`
sends titles through NATS. The code wasn't built here (this machine has the .NET 10 SDK).

Evidence wanted: the help desk's view, retaken, still relying on only these rules. Our
footer still asks consumers for a `.gaps.md` beside their copy, which phoropter would list
as another copy; the help desk keeps gaps in its view instead, and the footer should say so.

What it's for: our half of the two facing views on `titles.md`. The help desk's half is
theirs:

- `published/titles.md`
    quote: `` | `software-center.titles.{id}` | `SOFTWARE-CENTER-TITLES` | The latest for each title | ``
    The promise, in one row.
- `SoftwareSolution/HelpDeskBridge/Titles.cs`
    quote: `if (item.Status is not (ItemStatus.Approved or ItemStatus.Retired)) return [];`
    Only what's approved, or retired.
- `SoftwareSolution/HelpDeskBridge/Titles.cs`
    quote: `if (shelf?.Items.GetValueOrDefault(item.Id) is { } known && known.Version >= item.Version) return [];`
    `version` only goes up: anything no newer than what we sent is skipped.
- `SoftwareSolution/HelpDeskBridge/Titles.cs`
    quote: `: Items.Values.Select(i => new SoftwareTitle(i.Id, i.Version, i.Name, i.Release, Vendor, i.Status == ItemStatus.Approved));`
    A retired title is the same message, with `supported` false.
- `SoftwareSolution/HelpDeskBridge/Program.cs`
    quote: `opts.PublishMessagesToNatsSubject<SoftwareTitle>(t => $"software-center.titles.{t.Id}")`
    The subject, per title.
- `plans/2026-12-05-gingham.as-built.md › The item and its vendor racing is most of the work`
    Why the bridge keeps a shelf at all.
- `https://github.com/hypertheory-labs/help-desk/blob/cb0b2685a1cf76ad7b26665b9d4cf0a64115a280/snapshots/software-center.md`
    The help desk's view of its copy, at the commit that took it.
