# Software Center

A demonstration app for Wolverine and Marten, and a place to try an idea: people ask, another service decides, and the
answer comes back later. It's in `SoftwareSolution/`, whose own `CLAUDE.md` says the rest. Start with `README.md`.

- The help desk is another team's app, in [`hypertheory-labs/help-desk`](https://github.com/hypertheory-labs/help-desk).
  All either knows about the other is what it publishes: ours is `published/titles.md`, and theirs is
  [`issues.md`](https://github.com/hypertheory-labs/help-desk/blob/8de555ad6d615d4b62b886224845e53185699905/published/issues.md). It began here, and the tag `help-desk-left-here` is where it left.
- GitHub issues: `gap` (not right yet), `design` (would you do it this way?), `enhancement`, and `critter-stack` (what we
  couldn't settle about Marten, Wolverine, Bobcat or Polecat, with versions, what we saw and what we did).

It's read more than it's run, so plain code beats clever code, and each commit should read as a step.

## Plans

Decisions are recorded as plans, with [phoropter](https://github.com/hypertheory-labs/phoropter). `phoropter guide` prints
the format, and `plans/2026-12-03-hopsack.md` says how we work here. Read both before other work.

- Nearly everything goes up as a draft first (`drafts/plan.draft.md`, not committed), and then an as-built after the work.
- A commit doing a plan's work ends with a `Plan: plans/<file>.md` trailer. A name in the subject isn't enough:
  `phoropter hello` reads the trailer to tell planned work from unplanned.
- `phoropter affected <file>` lists what was decided about a file. If `phoropter url` finds no server, start `phoropter`.
- A **test double** is inside our code, in place of some of it. A **stand-in** is outside it, like Postgres in a container. Not "mock" for both.

## Rules the design depends on

- **The same request gets the same answer.** One id the whole way, so asking again is always safe. Once something can be
  undone (a domain freed, a vendor reopened), that means remembering the noes too.
- **Only the owner decides.** Everyone else has a copy, which may be old.
- **What leaves a service is immutable or carries a version** (Pat Helland, "Data on the Outside versus Data on the
  Inside").
- **Nobody else's service joins your transaction.**
- **Changing what's in `published/` is a plan of its own.** Others have adopted it, so it's a contract.
