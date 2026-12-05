# Help desk

Another team's app, where people say what's wrong with the software they have. The root `CLAUDE.md` says what holds for
both apps.

- **All it knows about the Software Center is [`contracts/help-desk.md`](../contracts/help-desk.md).** No projects, files or
  types from `SoftwareSolution/`. Reading their code to see how *they* do something (Aspire, type loading, sign-in) is
  fine. Reading it to learn what they *send* isn't: if the contract doesn't say, ask. Where the contract is too thin is worth
  knowing, and it's changed with a plan.
- What it's for: in a three-day class, students are given the Software Center and build a help desk. Theirs may be nothing
  like this one. This is "how we'd really do it, mostly", with more services than we'd make for real.
- It has its own solution and its own AppHost. Run alone, the stand-in for the Software Center is three buttons on `nats`
  (`AppHost/SoftwareCenter.cs`). They send plain JSON with no Wolverine header, on purpose.
- **Polecat, on SQL Server 2025**, where the Software Center uses Marten on Postgres. On an arm64 Mac it runs under
  emulation, which Microsoft doesn't support but which works. If it ever misbehaves, the fallback is Postgres. The image tag
  and NATS's version are in `StandIns.cs`.
- A title is reference data: one document, and only a newer `version` replaces it. `Title` is `IRevisioned`, so the
  database refuses an older one (`Issues/Titles.cs`). Don't load, compare and save: two at once lose.
- Whatever arrives on a subject is told what type it is, with `DefaultIncomingMessage<T>()`. The sender's type name is theirs.
- Wolverine's compiler is only referenced in Debug (#40). `build-release.sh` writes the code ahead. Keep every
  `WolverineFx.*` package on one version.
- If the Software Center's app is running too, stop ours with `aspire stop --apphost AppHost/AppHost.csproj` from here, or
  `aspire stop` may pick theirs.
