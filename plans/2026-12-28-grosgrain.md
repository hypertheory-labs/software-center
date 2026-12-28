---
base: 0c1ddd3
---

# Every package to its latest: Wolverine 7, Marten 10, and the rest

The NuGet packages have fallen behind. Most are patches, but the Critter Stack has a new major
version of everything at once: Wolverine 6.67 to 7.4, Marten 9.64 to 10.7, CritterWatch 1.5 to 2.2,
and Bobcat 1.2 to 1.5. NATS.Net, which only `Waiting` uses directly, is 2.8 to 3.4. Jeff wants them
current before we look at what's new in Wolverine. The Angular packages wait.

What the migration guides say, checked against our code before deciding: every Marten query is
already async; our revisioned documents are written with `TryUpdateRevision`, not `Store`; the
projections are inline snapshots, so async projections parking a failure doesn't touch us; each
service already loads pre-built code in Production; and the metrics registration, `Wolverine*`, still
matches the meter's new name. The guides' rolling-upgrade steps are for deployments, and nobody has
deployed this.

## Decision: Two steps, the small updates first, then the Critter Stack together
- where: `SoftwareSolution/Catalog/Catalog.csproj`
- quote: `<PackageReference Include="WolverineFx.Marten" Version="6.67.0" />`
- where: `SoftwareSolution/dotnet-tools.json`
- quote: `"version": "1.2.6",`

**Because (Claude, not asked):** the patch and minor updates (Aspire, OpenTelemetry, ASP.NET,
Alba, WireMock, Playwright, xunit) go first in a commit of their own, so if the big step breaks
something, they aren't suspects. Wolverine 7 needs Marten 10, CritterWatch 2 needs Wolverine 7, and
Bobcat's Wolverine packages are Wolverine's, so those can't land one at a time: they're one commit,
with the code they make us change. NATS.Net 3 goes with them, since Wolverine 7's NATS transport is
built on it. Every `WolverineFx.*` package stays on one version, as `SoftwareSolution/CLAUDE.md`
says.

## Decision: Wolverine's and Marten's new defaults are taken
- where: `SoftwareSolution/Bff.Yarp/Program.cs`

**Because (Claude, unanswered, so its lean):** this repository is read to learn how these
libraries are used now, so it should show their defaults, not last year's. Over HTTP that means
stricter answers: a value that doesn't parse is a 400, an unreadable body a 422, a concurrency
failure a 409. Whatever the tests find, we fix in our code.

## Decline: `RestoreV6Defaults()` and `RestoreV9Defaults()`
**Because (Claude):** they would keep the answers the frontend and the tests know today, which is
less work, but they'd make every reader wonder which of the defaults they see are real.

## Decision: The user's name doesn't ride along on messages
- where: `guides/passing-on-who-you-are.md › What this doesn't do`
- quote: `**Messages aren't checked.**`
- where: `SoftwareSolution/Catalog/Program.cs`
- quote: `opts.ApplicationAssembly = typeof(CatalogItem).Assembly;`

**Because (Claude, unanswered, so its lean):** Wolverine 7 turns on `EnableRelayOfUserName`, which
puts the signed-in user's name in a `user-name` header on every message, and its guide says to turn
it off if that's personal data. Here, who asked is in the message itself, and the passing-on guide
says nothing checks it. A second, unchecked "who" in a header is one somebody would come to trust,
and it's a copy of a name in every stream that no owner keeps. Every service that uses Wolverine
turns it off.

## Decision: CritterWatch stays read-only
- where: `SoftwareSolution/CLAUDE.md › Working here`
- quote: `CritterWatch (`

**Because (Jeff):** CritterWatch 2 licenses every action that changes state, and leaves reading
free. Jeff has a license, "but this is demo code, and shouldn't rely on that." So the console is for
looking, as it was, and nothing here may need it to replay, acknowledge or change anything.

## Decline: Newer Postgres and NATS servers
- where: `SoftwareSolution/StandIns.cs`
- quote: `public const string Postgres = "18.6";`

**Because (Claude, not asked):** the stand-ins' versions "should be whatever production has", and
that's a different question from our packages. Marten 10 needs Postgres 15 or later, and 18.6 is.

**Until:** someone decides what production runs, or a package needs a newer server.

## Decision: Once it's done, the `critter-stack` issues are checked against the new versions

**Because (Jeff):** all eleven open ones were filed against Wolverine 6, and some may be fixed now.
The Bobcat guide says a message to a stubbed broker was "recorded as scheduled rather than sent"
through Wolverine 7.1.1, which sounds like #1, and Wolverine 7 changed how aggregates load, where #3
lives. Each issue gets a comment saying what we tried and what we saw on the new versions. Closing
one is Jeff's call.

## Guess: The upgrade changes little of our code
**Disproved if:** beyond the project files, more than a handful of files have to change for the
build and the tests to pass.

## Guess: `Waiting` doesn't notice NATS.Net 3
**Disproved if:** `Waiting` needs a code change or its tests fail. Its main change is how core
subscriptions overflow, and `Waiting` reads JetStream with an ordered consumer.
