# Guide

What we think so far, so we don't lose the plot. Speculative: change it when something we build
disagrees with it. How it works is in `services.md`.

The rules, with their reasons, are in [the intent pattern](../.norn/published/intent.md), which we publish for other
apps. This page is about the Software Center: which of its requests are intents, and why.

## Two ideas, and you can have one without the other

- **Live updates.** The server says what changed and the page looks again. Works with ordinary requests.
- **Intents.** The page says "here's what you asked for", and later "here's what came of it", with a
  reason if it's a no. The asking is kept, so it survives a reload, an outage, or a weekend.

Much of why the app feels alive is the first. The honest outcomes and apologies are the second, and
that's the part that looks like it would work in other apps.

## Where the line is

**Start with an intent, and have a reason not to.** This is newer than the rest of this page, and it's the claim we're
trying to disprove. We used to start with an ordinary request, and look for a reason to use an intent. Then making
somebody a manager became one, and nothing got worse: it doesn't feel any slower, the admin can see later what they asked
for, and if People is down they can still ask.

What an intent is for, and it's usually at least one of these:

1. Someone else decides, and they might be away: a person, or another service.
2. The answer could outlive the page.
3. The person needs to see later what they asked for, and what came of it.

Reasons not to, so far:

- **Nobody asked.** It follows from something else.
- **Nobody will ever want to know you asked.** Reading anything, or signing in and out.

What would disprove it: a change where an intent costs more than it gives. Perhaps the person shouldn't have to wait at
all, or it's a record that nobody should keep about anybody.

| | Intent? | Why |
| --- | --- | --- |
| Propose an item | Yes | A person decides, maybe days later |
| Remove a vendor | Yes | Two services have to agree |
| Add a vendor | Yes | Another service decides, usually at once. A good first example |
| Review an item | Yes | Decided at once, but another manager may have been first |
| Retire an item | Yes | One service, at once. That used to be a reason not to |
| Make somebody a manager | Yes | Decided at once, and the admin can see later what they asked for. It says which version of them you were looking at, so an old one can't undo a newer one |
| Change a vendor's contact | Yes | One service, at once, but it's another service. It says which version of the contact you were looking at |
| Open an account with Accounts Payable | No | Nobody asked for it. It follows from adding a vendor |
| Look at anything | No | Nobody will want to know you asked |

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

- **Whether to start with an intent.** One change's worth of evidence so far (making somebody a manager). The help desk
  will be the next.
- **One list of everything you've asked for, across apps.** See above. We like it, and haven't built it.
- **What's reusable.** An earlier experiment (not in this repository) tried libraries, probably too soon. Wait until the repetition shows
  what really varies. So far: three answer handlers in `Bff.Yarp/Intents` that are nearly the same.
- **Who looks at a late intent.** The person is told, and there's an error in the log. Somebody then has to look:
  dead letters, perhaps in CritterWatch. Nothing here helps them yet.
- **Remembering every no** (`VendorRefused`, `VendorRemovalRefused`, `ProposalRefused`, `ApprovalRefused`) is right, but a lot of code for something
  rare. A class version could leave it out.
