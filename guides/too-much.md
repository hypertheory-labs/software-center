# Isn't this too much for such a little app?

Yes. It's a list of vendors and a list of software. It could be one app with one database, and a Rails developer would have it working by lunch.

But the size of the app isn't what decides it. **Who has to agree, and can they do it now?** When one part of your app can say yes by itself, at once, keep it simple. Each step away from that buys something, and you can take them one at a time.

## You might...

| You might | When | What you pay |
| --- | --- | --- |
| **Just do it, and answer** | One place decides, at once | While it's down, nobody can |
| **Move the heavy work into a process of its own** | It's working, and not waiting, or it sometimes blows up | One more thing to run, and the answer comes later |
| **Add something that only listens** | You've got an idea, and don't want to touch what works | It's a little behind, and it can only know what's announced |
| **Ask, and wait** | Somebody else decides, and they may be away | A lot more code, and a page that can say "not yet" |
| **Have two services agree** | They belong to different people, who can't release together | What used to be a transaction is a conversation |

## What we did

All but the second, in one small app, because we wanted to show them side by side:

| | Where |
| --- | --- |
| Just do it | The admin makes somebody a manager. One service decides, at once, so there's nothing to wait for |
| Only listen | How long people wait for a manager. Nobody else knows it's there |
| Ask, and wait | Proposing some software. A person decides, perhaps next week |
| Agree | Removing a vendor, which can't have any software left |

The last one is where nearly all the trouble was. In one database it's an `if` and a `delete`. Here the two services have to talk it over, and one of them might not answer.

When we have a new idea, **we'd start it beside the app, and move it in if it earns its place.** That way it's in front of somebody this week, nothing that works has to change, and nobody has to agree first. If it turns out to belong with something else, joining them is the refactoring, and it's the easy direction. Not everyone would agree.

## What would change our minds

- **We don't know if vendors and the catalog should be two services.** One rule makes them agree: a vendor can't go while it still has software. Without that rule, they'd only have to listen to each other. With two more like it, we'd put them together. That's the direction to leave open, because nobody ever gets round to splitting a big one.
- **If nobody looked at the waiting times,** we'd delete that project. Nothing else would change.
- **If another team took over the vendors,** we'd be glad they were apart.

## What's true where you are?

- Last time you had an idea, how many people had to agree before you could show it to anyone?
- Something runs in the background in your API. Is it waiting, or is it working? If it blows up, what goes with it?
- What have you built that only needed to last a month? Is it still there?

---

That's the discussion. The rest is about the small thing that only listens.

## How long do people wait for a manager?

Somebody might wonder. The catalog already tells everyone when an item is proposed, approved or turned down. NATS writes down when each message arrived, and we keep them. So [`Waiting`](../SoftwareSolution/Waiting) reads them from the beginning, and then keeps up. Start the app, and it's a link in the dashboard:

```
How long do people wait for a manager?

Decided: 3. The one in the middle waited a moment, and the longest a moment.
Still waiting: 1. The longest so far is 4 seconds.
```

(That's the demo data, whose managers are very quick.)

It never opens a message. The item and what happened to it are in the subject, so it needs none of our types, and it has no database. This is all it does with one:

[`Announcements.cs`](../SoftwareSolution/Waiting/Announcements.cs)

```csharp
                // catalog.evt.{item}.{what}
                if (message.Subject.Split('.') is [_, _, var item, var what]) waits = waits.Hear(item, what, message.Metadata!.Value.Timestamp);
```

Nothing else had to change for it, and nobody else knows it's there.

## The first one lied

The first version was 26 lines. We started it while NATS was down, and it said that nobody had decided anything and nobody was waiting. It went on saying so after NATS came back, and it looked perfectly healthy.

Something that only listens can't tell "nothing happened" from "I can't hear", unless you make it. So if it hasn't heard from NATS for a few seconds, it has no answer:

[`Announcements.cs`](../SoftwareSolution/Waiting/Announcements.cs)

```csharp
    public Waits? Waits => _latest is { } latest && time.GetUtcNow() - latest.At < TooLong ? latest.Waits : null;
```

That, and reading more than a thousand messages, is most of the difference between 26 lines and about 130.

## Is it waiting, or is it working?

We have nothing like the second row of the table. One of us did, years ago: an app that analysed images. It was heavy work, in the same process as everything else, and sometimes it blew up. Moving it into one of its own fixed almost everything. Doing work like that in the background, in the same process, gets you a quicker answer and then takes the time back from everybody else.

Ours does do something in the background. When a vendor is added, `VendorManagement` asks Accounts Payable for an account, in the process that answers requests. That's nearly all waiting for somebody else, and [the message is saved first](../notes/services.md), so we left it there.

## Where ours is weak

- **If the catalog renamed a subject, `Waiting` would just stop counting.** It would hear from NATS, so it would give an answer, and the answer would be wrong. Nothing would fail to compile.
- **Nobody knows it's there.** That's what makes it cheap, and it's also why nobody would think to tell it. That's all right for an idea that belongs to us. It wouldn't be if another team relied on it.
- **It reads everything each time it starts.** We don't have much. With millions of items, it would have to remember where it got to, and then it would need somewhere to keep that.
- **It only works if you keep your messages.** Many people keep a week of them.

For "how many in the last hour?", on a busy stream, you'd want a library made for it. This is one question about a few items.

## Is this still true?

Checked on 2026-12-04. To check again:

- **Nothing else knows about it:** delete `Waiting`, `Waiting.Tests`, and their lines in `AppHost.cs` and `SoftwareSolution.slnx`. Everything else should build.
- **It says when it can't hear:** stop `nats` in the dashboard, and look at its page a few seconds later.
- **They agree about one thing:** look for `catalog.closing` in [every subject](../notes/services.md#every-subject). It should still be the only conversation between two services.
