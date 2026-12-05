# Help desk

Another team's app, where people say what's wrong with the software they have. The root `CLAUDE.md` says what holds for
both apps.

- **All it knows about the Software Center is [`contracts/help-desk.md`](../contracts/help-desk.md).** No projects, files or
  types from `SoftwareSolution/`. If the contract doesn't say something, ask, and don't look in their code to find out.
  Where the contract is too thin is worth knowing, and it's changed with a plan.
- It has its own solution and its own AppHost. Run alone, it has a stand-in for the Software Center that puts titles on
  `software-center.titles` (`plans/2026-12-05-tulle.md`).
- **Polecat, on SQL Server 2025**, where the Software Center uses Marten on Postgres. On Jeff's Mac it runs under
  emulation, which Microsoft doesn't support but which worked (`WolverineFx.Polecat` 6.67.0). If it ever misbehaves, the
  fallback is Postgres. Wolverine's compiler is a package of its own, and only referenced in Debug (#40).
- Keep every `WolverineFx.*` package on one version.
- Nothing is built yet.
