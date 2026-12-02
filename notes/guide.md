# Guide

What we think so far, so we don't lose the plot. Speculative: change it when something we build
disagrees with it. How it works is in `services.md`.

## Two ideas, and you can have one without the other

- **Live updates.** The server says what changed and the page looks again. Works with ordinary requests.
- **Intents.** The page says "here's what you asked for", and later "here's what came of it", with a
  reason if it's a no. The asking is kept, so it survives a reload, an outage, or a weekend.

Much of why the app feels alive is the first. The honest outcomes and apologies are the second, and
that's the part that looks like it would work in other apps.

## Where the line is

Use an intent if any of these is true, and an ordinary request if none are:

1. Someone else decides, and they might be away: a person, or another service.
2. The answer could outlive the page.
3. The person needs to see later what they asked for, and what came of it.

| | Intent? | Why |
| --- | --- | --- |
| Propose an item | Yes | A person decides, maybe days later |
| Remove a vendor | Yes | Two services have to agree |
| Add a vendor | Yes, gently | Another service decides, usually at once. A good first example |
| Open an account with Accounts Payable | No | Nobody asked for it. It follows from adding a vendor |
| Review an item | Borderline | Decided at once, but another manager may have been first |
| Retire an item | Probably not | One service, at once, nobody to wait for. It is one today |
| Change a vendor's contact | No | Same. Not built |

## What we'd tell someone starting

- **Nobody else's service joins your transaction.** Inside a service, transactions are still great.
- **The same request gets the same answer.** Whoever asks makes the id, so asking again is always safe.
- **No reply means "it might have arrived"**, never "it failed".
- **Don't wait for somebody else's system to do your own job.** Do yours, then go on asking for theirs, and
  say what isn't ready yet.
- **Waiting needs a limit, and the limit isn't a no.** Ask again, then say it's late. Only the one who decides can
  say no.
- **A copy can be old.** Know what being old can hurt. Ours may say no early, and never yes.
- **Can it change after you send it?** If not, send all of it. If so, send its version.
- **Undoing is a message too**, and may arrive first.

## What we're not sure about

- **The BFF is two things.** One is a BFF: sign-in, cookies, the event stream, forwarding. The other
  remembers what people asked for and what came of it, and is more of an orchestrator. One process for
  now. Keep the line between the folders clear, in case it becomes two.
- **What's reusable.** `/intents/` tried libraries, probably too soon. Wait until the repetition shows
  what really varies. So far: three answer handlers in `Bff.Yarp/Intents` that are nearly the same.
- **Who looks at a late intent.** The person is told, and there's an error in the log. Somebody then has to look:
  dead letters, perhaps in CritterWatch. Nothing here helps them yet.
- **Remembering every no** (`VendorRefused`, `ProposalRefused`) is right, but a lot of code for something
  rare. A class version could leave it out.
