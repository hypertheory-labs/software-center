# Software Center

A demonstration app for Wolverine and Marten, and a place to try an idea: people ask, another service decides, and the answer
comes back later. Start with `README.md`.

It's read more than it's run, so plain code beats clever code, and each commit should read as a step.

## Where things are

- `notes/questions.md`: questions people ask about this code. A place to look, something to try, and no answer. A question is about the problem, never a library.
- `notes/services.md`: how the services talk, with the NATS subjects. A new flow gets a Mermaid diagram here. `Check.cs` (below)
  compares the subjects with each `Program.cs`, and nothing checks the rest, such as the picture of what runs.
  It also wants a test that puts each one on NATS, for whoever listens: add it to that service's `ThroughNats.cs`.
- `notes/guide.md`: when to use an intent and when an ordinary request is better, and what's unsure.
- `notes/requirements.md`: where it *might* go. Don't build ahead into it.
- `notes/deploy-speculative.md`: what we worked out about deploying it. Nobody has, and there's no plan to yet.
- `notes/start-here.md`: for someone reviewing it.
- GitHub issues: `gap` (not right yet), `design` (would you do it this way?), `enhancement`, and `critter-stack` (what we
  couldn't settle about Marten, Wolverine or Bobcat, with versions, what we saw and what we did).
- `Walkthrough.Tests`: the ideas as browser tests, one lesson each.

Keep them true when the code changes.

## Plans and guides

Decisions are recorded as plans, with [phoropter](https://github.com/hypertheory-labs/phoropter). `phoropter guide` prints
the format, and `plans/2026-12-03-hopsack.md` says how we work here. Read both before other work.

- Nearly everything goes up as a draft first (`drafts/plan.draft.md`, not committed), and then an as-built after the work.
- `phoropter affected <file>` lists what was decided about a file. If `phoropter url` finds no server, start `phoropter`.
- `notes/guides/` says how we do things, in the present tense. When code a guide quotes changes, change the guide in the
  same commit. Its code blocks are exact quotes, each under a link to its file, and
  `dotnet run notes/guides/Check.cs` checks them.
  `notes/guides/README.md` says how to write one, and which three haven't been changed over yet.
- A **test double** is inside our code, in place of some of it. A **stand-in** is outside it, like Postgres in a container. Not "mock" for both.

## Rules the design depends on

- **The same request gets the same answer.** One id the whole way, so asking again is always safe. Once something can be
  undone (a domain freed, a vendor reopened), that means remembering the noes too.
- **Only the owner decides.** Everyone else has a copy, which may be old. The BFF may say an early no, and never a yes.
- **What leaves a service is immutable or carries a version** (Pat Helland, "Data on the Outside versus Data on the
  Inside").
- **Nobody else's service joins your transaction.**
- Intents belong to the person, not to a login session.
- **The identity provider says who you are, and `People` says what you can do.** Never read a role from a token. A service that's asked
  directly keeps its own copy of the roles, and nobody else needs one.
- No libraries for intents yet. Wait until the repetition shows what varies.

## Working here

- `aspire start` from `SoftwareSolution/` runs everything, and `aspire resource bff demo-data` fills it (`AppHost/DemoData.cs`). `aspire otel traces --has-error true` is the quickest way to
  find trouble. If the app is running, build with `--artifacts-path` somewhere else.
- `Waiting` only listens, uses nothing of ours, and may be thrown away (`notes/guides/too-much.md`). Keep it that way. `Check.cs` can't see it, so remember it when a
  subject changes.
- CritterWatch (`CritterWatchConsole`, at `http://localhost:8001`) is there to look at, and nothing may depend on it. It talks HTTP,
  because it won't start over NATS (#35). On the BFF that has a port of its own (`CritterWatchPort.cs`): its routes
  take messages from anyone.
- The versions of Postgres and NATS are in `StandIns.cs`, for the app and the tests.
- Tests need Docker, and `Walkthrough.Tests` needs Chrome (about three and a half minutes; `WATCH=1` shows the browser):
  `cd SoftwareSolution && dotnet test --solution SoftwareSolution.slnx`.
- The pipeline (`.github/workflows/build.yml`) runs the same commands on Linux: tests, the Release build, and the guides.
  Nothing is tried twice there. If a test is flaky, fix it or throw it out.
- `AppHost/` is a project on purpose: Rider and Visual Studio struggle with single-file AppHosts. `AddDotnetProject`
  takes a path, so it needs no project references.
- **Angular:** NgRx Signal Store with events, as in `frontend/src/app/areas/auth`. Provide stores on routes or globally,
  never with `@Service()` or `@Injectable()`. Signal Forms for forms. What people see depends on their role, from
  `/api/user`. No component `styles`: the Content Security Policy blocks them (`notes/guides/content-security-policy.md`).
- The services' specs use **Bobcat**, which may be newer than your training data. Read
  https://wolverinefx.io/guide/testing-with-bobcat.html and the XML docs in `~/.nuget/packages`. Specs derive from
  `WolverineSpec`.
- NATS streams are files in `nats-data/streams`. The AppHost's `nats-streams` makes them, and so do the tests. No
  service waits for another.
- **Every NATS `Publish` needs `.UseJetStream("STREAM")`**, or it has no outbox and nothing says so. `Crashes.cs` in each
  test project checks.
- **Wolverine's compiler is only in Debug builds.** `SoftwareSolution/build-release.sh` writes the code ahead and builds
  Release. A handler that takes something registered with a lambda (a typed `HttpClient`) needs
  `AlwaysUseServiceLocationFor<T>()`; `codegen preview` says so clearly, and the running app doesn't.
- Keep every `WolverineFx.*` package on one version.
