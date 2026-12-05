# Intent

**Someone asks for something, somebody else decides, maybe later, and the person needs to know what came of it.**

Written in the shape of a page of *Enterprise Integration Patterns*, so that it can be handed to somebody (or an agent)
with "let's use this". Its rules come from the [Software Center](https://github.com/hypertheory-labs/software-center/blob/main/README.md), where they're built, and from an earlier
experiment, a wire protocol between a browser and a BFF, where some of them were built first. Each rule says which.

## Context

A person does something in an app, and the app can't simply do it. Another service owns the decision, or another person
does. Or it's decided at once, but a decision made at once can still be a no, and can still need explaining tomorrow.

## Problem

How do you let the person ask, go away, and come back to an honest answer, without the app pretending it knows more than
it does?

## Forces

- **The network lies by omission.** No reply doesn't mean it failed. It may have arrived, and been done.
- **People ask twice.** They reload, double-click, and lose signal on the train.
- **Whoever decides may be away:** a service that's down, or a manager on holiday.
- **The app has copies of other people's data, and copies get old.** Old copies give wrong answers in both directions.
- **Answers arrive in any order.** A late one can't be allowed to undo a newer one.
- **The person wants to see later what they asked for**, and so does whoever has to explain it to them.
- **It mustn't turn into one service that knows everything.** That's an enterprise service bus, by another name.

## Solution

**Keep what the person asked for as a record of its own: the intent.** It has an id the asker made, what they asked,
and what came of it. Pending is a state that some intents pass through, and the app the person talks to keeps the
waiting.

The rules, each with its reason:

1. **Whoever asks makes the id, and it's the same id the whole way.** *So asking again is always safe.* A new id is a
   new request, and if the first one landed, a duplicate. (Built: `Idempotency-Key` on every intent, in
   [`Asked.cs`](https://github.com/hypertheory-labs/software-center/blob/main/SoftwareSolution/Bff.Yarp/Intents/Asked.cs).)
2. **The same id with the same ask gets the same answer. The same id with a different ask is refused.** *An id that could
   mean two things isn't an id.* The same id from somebody else is a different ask. (Built: a 422, as Wolverine does. The earlier
   protocol said 409.)
3. **Keep the asking before anything else happens, and keep it as the person's, not the login session's.** *So it
   survives a reload, an outage, a weekend, and signing out.* (Built: `IntentRequested`, in [`Intent.cs`](https://github.com/hypertheory-labs/software-center/blob/main/SoftwareSolution/Bff.Yarp/Intents/Intent.cs).)
4. **Only the owner decides. Everyone else has a copy, which may be old.** *A decision made from a copy is a guess.*
5. **A copy may say an early no, and never a yes.** *An early no costs the person a retry. A wrong yes is a promise
   somebody else has to break.* (Built, with one exception that's written down: what you're allowed to do. That can be
   taken away, so for a moment it can say yes when it shouldn't.)
6. **No reply means "it might have arrived", never "it failed".** *Only a decision is final.* A timeout, a 5xx or a 401
   is not a decision, so the same intent goes again, with the same id. (The earlier protocol's client states: `unknown`
   and `interrupted`.)
7. **Waiting needs a limit, and the limit isn't a no.** *Only the one who decides can say no.* Ask again, then say it's
   late. When the answer comes, it counts. (Built: [`Unanswered.cs`](https://github.com/hypertheory-labs/software-center/blob/main/SoftwareSolution/Bff.Yarp/Intents/Unanswered.cs), `IntentLate`.)
8. **A decision is final, and a late answer can't undo one that's known.** *Answers arrive in any order.* Anything that
   can change after it was sent carries its version, so an old one can't undo a newer one.
9. **Once something can be undone, remember the noes too.** *Otherwise "the same request gets the same answer" stops
   being true the day something is freed again.* (Built in People: it remembers answers by request id, in
   [`ChangingRoles.cs`](https://github.com/hypertheory-labs/software-center/blob/main/SoftwareSolution/People/ChangingRoles.cs).)
10. **A no is written for a person.** *They're the one reading it.* The reason is kept with the intent, and shown.
11. **Taking it back before it's decided is withdrawing, and nothing is owed. After, it's a new intent that points at the
    old one.** *A decision is final; undoing it is a new request, which can itself be declined.* (Built in the earlier
    protocol: `DELETE /errands/{id}`, 204 or 409. Not built in the Software Center yet.)
12. **Don't wait for somebody else's system to do your own job.** Do yours, then keep asking for theirs, and say what
    isn't ready yet.

## Where it lives

**In whatever the person talks to.** In the Software Center that's the BFF: it remembers what was asked, asks again, and
says what came of it. It doesn't orchestrate. When services have to agree, the one that owns the decision runs that
conversation.

If people need one list of everything they've asked for, in every app, that's a service that **listens**. Two questions
keep it honest: if it's down, can everything still be asked for and decided? And can someone add a new kind of intent
without changing it? If either answer is no, it has become the bus.

## When not to

The claim being tested is **start with an intent, and have a reason not to.** The reasons so far:

- **Nobody asked.** It follows from something else. (Opening an account with Accounts Payable follows from adding a
  vendor.)
- **Nobody will ever want to know you asked.** Reading anything. Signing in and out.

What would disprove the claim: a change where an intent costs more than it gives. Perhaps the person shouldn't have to
wait at all, or it's a record nobody should keep about anybody.

## Questions to check a design against

Hand these to whoever wrote the design. Every "I don't know" is a rule above that it's missing.

- **Who makes the id?** What happens to the same id twice? And to the same id with a different body?
- **Who decides?** Can they be away? For how long?
- **Is anything saying no, or yes, from a copy?** How old can that copy be, and who's hurt when it is?
- **What does the person see between asking and the answer?** After a reload? On another device?
- **What happens when nobody answers?** When does it say "late", and what does it say?
- **Can an old answer arrive after a newer one?** What stops it counting?
- **Can it be taken back?** Before it's decided? After?
- **Where's the record kept?** Is that the thing the person talks to?

## Resulting context

- Every kind of intent costs a little: a record, an id, a way to say what came of it, words for a no.
- The app feels honest. It says "we've got it" when that's true, and "it's late" when that is.
- "Everything you've asked for" comes free: it's a query over the records (the Software Center's
  [`/me`](https://github.com/hypertheory-labs/software-center/blob/main/SoftwareSolution/frontend/src/app/areas/intents/my-page.ts)).
- Asking again is safe everywhere, so retries stop being a design question.

## Known uses

- **The Software Center**: every change a person makes, including making somebody a manager. Start with
  [`Bff.Yarp/Intents/`](https://github.com/hypertheory-labs/software-center/tree/main/SoftwareSolution/Bff.Yarp/Intents), and [`notes/guide.md`](https://github.com/hypertheory-labs/software-center/blob/main/notes/guide.md) for which of
  its intents are which, and why.
- **An earlier experiment**, not published: a wire protocol between a browser and a BFF, with a reference client in
  Angular. It went further on the browser's side: receipts, remedies, offers, and what a stored intent may do.

## Related, and heard of before

- **Idempotent Receiver** (EIP), and the **`Idempotency-Key` header** (an IETF draft; Stripe made it famous): rules 1
  and 2.
- **Correlation Identifier** (EIP): the id going the whole way.
- **Asynchronous Request-Reply**: a 202 and a place to look later. That's the wire, not the record.
- **Process Manager** and **Saga**: what this is *not*. The BFF waits and remembers, and doesn't run anybody's process.
- **Transactional Outbox**: how the ask and the command leave together, or not at all.
- **Pat Helland**, "Memories, Guesses, and Apologies" and "Data on the Outside versus Data on the Inside": rules 4, 5 and
  8.
- **Undo Send**: a grace period is an intent that waits for a clock instead of a service.

## Unsettled

- **Cancelling while it waits**, and undo ("undo making Pat a manager"), as a new intent pointing at an old one.
- **Announcing intents**, once something listens.
- **When the decider is the thing the person talks to.** Filing a help desk issue: the issue is the record, and the
  service that keeps it decides. Is that an intent, or the case where you don't need one?
- **Remedies and offers**, from the earlier protocol: sorting a no by what the person can do next, and a no that carries
  alternatives, each one ready to send.
- **An intent the server doesn't have yet**, kept in the browser. The earlier protocol paused it: if the BFF holds the
  waiting, most of it stops mattering.

---

*Published by the Software Center (`hypertheory-labs/software-center`), 2026-12-05. For the help desk, and anyone
building an app where people ask for things that are decided somewhere else. To check it's still true: every "Built"
above links to the code, on `main`.*
