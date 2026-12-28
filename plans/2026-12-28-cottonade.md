---
base: 726689a
---

# The auth view retires: the auth doc and the guides hold what it said

Phoropter's housekeeping round of 2026-12-28 (its broadcloth) found that this repository's auth view
had come due: it was put off "until the next work in software-center", and surah was that work. Since
the view was taken, brocatelle made `docs/auth.md`, which walks a request from the login button to a
service checking its token, grounded passage by passage. Phoropter's samite settled what a view is
for: you'd want an alarm on it, and explanation goes in a doc. This view is explanation, and its own
"What it's for" said so: "It's mostly what the two guides already say, arranged by decision instead of
by question, so it may never graduate. The guides are the graduated form."

## Decision: The auth view is deleted, and the auth doc and the guides are where its claims live
- where: `snapshots/auth.md`
- where: `docs/auth.md › When something's wrong, where to start`
- where: `guides/passing-on-who-you-are.md › What this doesn't do`
- quote: `**Messages aren't checked.**`

**Because (Claude, from phoropter's samite and broadcloth):** each thing the view claimed is said, and
grounded, in product now. The browser never holds a token, the BFF replaces the token's role with
People's, a service checks the token itself, and one token opens every service: `docs/auth.md`,
sections 1 to 4. A message says who asked and nothing checks it: the passing-on guide. Where to start
when something's wrong, which was the view's reason to exist: the doc's last section, by symptom. The
view was also behind its code (a symbol that no longer resolves, two `notes/` paths, and no reach into
`Auth.cs`, `Yarp.cs`, the guard or logout), so retaking it would mean writing the doc a second time.

## Decline: Moving what the view said into the doc
**Because (Claude):** nothing it said is missing from the doc and the guides together, and the doc's
order, a request from start to finish, is the one a reader follows; the view's, by decision, was for
whoever already knew which decision they were looking for, and the plans are that.

## Guess: Nobody looking into an auth defect reaches for the view
**Disproved if:** the help-desk trial, or the next auth defect here, starts from `snapshots/auth.md` at
an old commit, or asks where it went.
