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
| Make somebody a manager | Yes | Decided at once, but the admin needs to see later what they asked for. It says which version of them you were looking at, so an old one can't undo a newer one |

## Where intents live

Each app has its own BFF, with its own intents and its own copies of what it needs to show. Who may ask, the early no, and
how a no is worded all belong to the app. Two apps that ask for the same thing send the same command, and the service
that decides doesn't care who asked.

**Not one orchestrator with every intent in it.** It would know every command of every service, and change with every new
feature. That's an enterprise service bus. The BFF doesn't orchestrate: it remembers what was asked, asks again, and says
what came of it. When services have to agree (removing a vendor), the one that owns the decision runs the conversation.

If people need one list of what they've asked for in every app, that can be a service that **listens**. Each BFF
announces what was asked and what came of it, and the list is a copy, like any other. Two questions keep it honest:

- If it's down, can everything still be asked for and decided?
- Can someone add a new kind of intent without changing it?

If either answer is no, it has become the bus.

**It doesn't put things in order, either.** When two requests affect each other, the order belongs to whoever owns what they
both change. If nobody does, that's the missing service.

## What we'd tell someone starting

- **Nobody else's service joins your transaction.** Inside a service, transactions are still great.
- **The same request gets the same answer.** Whoever asks makes the id, so asking again is always safe.
- **No reply means "it might have arrived"**, never "it failed".
- **Don't wait for somebody else's system to do your own job.** Do yours, then go on asking for theirs, and
  say what isn't ready yet.
- **Waiting needs a limit, and the limit isn't a no.** Ask again, then say it's late. Only the one who decides can
  say no.
- **A copy can be old.** Know what being old can hurt. Ours may say no early, and never yes, except for one: what
  you can do. That can be taken away, so for a moment it can say yes when it shouldn't.
- **Can it change after you send it?** If not, send all of it. If so, say which version it is.
- **Undoing is a message too**, and may arrive first.

## What we're not sure about

- **One list of everything you've asked for, across apps.** See above. We like it, and haven't built it.
- **What's reusable.** An earlier experiment (not in this repository) tried libraries, probably too soon. Wait until the repetition shows
  what really varies. So far: three answer handlers in `Bff.Yarp/Intents` that are nearly the same.
- **Who looks at a late intent.** The person is told, and there's an error in the log. Somebody then has to look:
  dead letters, perhaps in CritterWatch. Nothing here helps them yet.
- **Remembering every no** (`VendorRefused`, `VendorRemovalRefused`, `ProposalRefused`, `ApprovalRefused`) is right, but a lot of code for something
  rare. A class version could leave it out.
