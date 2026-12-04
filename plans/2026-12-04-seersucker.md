---
base: ee409d6
---

# Questions to ask about this code

In class there's a simple version of an idea, and rarely time to show where it's going. This app can be the place to go and look.
The risk is that it becomes the answer key: people build something rough, then see the tidy one, and feel worse at this than when they
came in.

So the way in is a page of questions, in words somebody might really say. Each has a place to look, something to argue about, and no answer.
If nobody in the room asks one, whoever's teaching can. Then the guides and the app get finished enough that every question has somewhere to point.

## Decision: A page of questions, sorted by complaint
- where (new): `notes/questions.md`

**Because (Claude, then Jeff):** a class changes direction when somebody objects, so a page in lesson order would be wrong by the first
afternoon. Jeff: "even if nobody asks those questions in column one, I could *prompt them* with those questions."

Jeff again, on asking a class "any questions?" and getting none: often "it is the QUESTIONS that they should be learning".

It starts with the one that works on any code: **what questions should I be asking about this?**

The questions are about the problem, and never about a library. A class might not use Wolverine, Marten or event sourcing at all.

And they aren't review questions. Jeff doesn't like those: if you know the answers, you got your money's worth. These are "valuable because you don't know the answers".

## Decision: Each one has a place to look, something to try, and no answer

**Because (Jeff and Claude):** the point is to practise choosing. If our answer is right there, people read it and nod. "What we did" is a link, to a
guide, a plan or a `WHY` comment, for comparing with afterwards. Some have no good answer, and say so.

### Services

**1. "Why not just call the other service?"**
Look at `VendorManagement/Contacts.cs`, then `Catalog/PayableVendors.cs`. One is asked every time. The other is a copy.
*Try:* swap them. What goes wrong with each?

**2. "But the copy will be wrong."**
Look at `Bff.Yarp/Vendors/VendorList.cs`, and the lesson `Your_list_was_old_and_thats_ok`.
*Try:* who is hurt when it's old, and how badly? Now think of a list where that answer would be different.

**3. "What if it crashes between saving and telling everyone?"**
Look at `VendorManagement/CreateVendorHandler.cs`. It saves nothing and sends nothing. Who does? CritterWatch shows the code that's written around it.
*Try:* do it by hand, sending first. Then saving first. What does somebody see after a crash, each way?

**4. "Their system was down. Can't we just try again?"**
Look at `VendorManagement/PayingVendors.cs`.
*Try:* what if the first try worked, and only the reply was lost? Which failures should never be tried again? Who finds out about those?
(We don't do that last one well: #17.)

**5. "How do you undo it, if there's no transaction?"**
Look at `VendorManagement/RemovingVendors.cs`. In CritterWatch, step through a vendor that's been removed.
*Try:* what if the "never mind" arrives before the thing it's undoing?

**6. "Isn't this an awful lot of code to add a row?"**
Look at `Bff.Yarp/Intents/AddVendor.cs`.
*Try:* sometimes, yes. Which requests in this app didn't need all this? (We think there's at least one.)

### The page

**7. "That's the most complicated way to add one to a number I've ever seen."**
It is, for a number. Search the frontend for `logoutSucceeded`.
*Try:* do it with method calls. Who has to know about whom? And who should be listening, and isn't?

**8. "When is a plain signal enough?"**
Look at `#model` in `vendors/widgets/add-vendor.ts`. It's a half-filled form, and no store knows about it.
*Try:* what would have to change before it belonged in one? Then: which of our six stores didn't need events?

**9. "If the server can push, why not push the new list?"**
Look at `live/live-events.ts`. An intent is sent whole. The vendor list only sends a number.
*Try:* why the difference? What happens if two of them arrive in the wrong order?

**10. "The button's hidden, so they can't do it. Right?"**
Look at `auth/signed-in-guard.ts`, then `Bff.Yarp/Extensions/Policies.cs`.
*Try:* sign in as Alice, and ask for a vendor without the button.

**11. "`switchMap`, `mergeMap`, `exhaustMap`... does it matter?"**
We have one of each: `catalog/catalog-store.ts`, `intents/intents-store.ts` and `live/live-store.ts`.
*Try:* swap any two. What breaks? Would you have noticed by clicking around?

All eleven go in **(Jeff)**. 7 is Jeff's, nearly word for word. 1, 2 and 3 come from how Jeff says the class goes. The rest were my guesses, and Jeff kept them.

## Decision: The discussion comes first, and then what we did
- where: `notes/guides/passing-on-who-you-are.md`
- quote: `## What else you could do`
- where: `plans/2026-12-03-hopsack.md › TDRs`

**Because (Jeff):** "there are multiple answers to this question. What I chose here wasn't arbitrary, but it might not be right for you (or even here!)"
Our guides do have the other choices in them, at the very bottom. They'd move to the top.

Jeff tried something like this in an earlier class: for each decision, a page for every approach with its advantages and disadvantages, and a plan
that said which one we took and why. It didn't go over well. **(Claude, then Jeff):** Claude guessed at three reasons, and Jeff said they're "pretty right":

- **The answer was the first line.** "We are taking the Aspire approach" ends the discussion before it starts.
- **Advantages and disadvantages don't belong to anybody.** "Fast, but you write all the SQL" is true, and doesn't help me choose. "Your DBAs own the
  schema, and they'll want to read the queries" does.
- **There was a lot of it**, and it came before anyone had the problem.

**(Jeff):** and it was being made up during the class. It "needed to be somewhere I could 'point at'", and because it was made in front of everyone, Jeff felt obliged to go
through every approach, "which made things more confusing, not less". So:

- It's written before the class, and has an address.
- It's for saying one thing and moving on: "here is the question that is being answered here, and here is my answer. There are others. Go look at this if you want to see some possibilities."
- It fits on about a screen. If somebody has to be walked through it, it's too long.

What I'd keep is its best idea, the box that says **"a classroom decision"**: why this was right for us, and why it may not be for you. So a discussion has five short parts:

1. **The question**, as somebody would say it.
2. **You might choose...**: one row for each approach, with *when* you'd choose it and *what you'd pay*.
3. **What we did**, and what was true about us that made it right.
4. **What would change our minds.** If nothing would, it wasn't a choice.
5. **What's true where you are?** Two or three things to find out before you choose.

Then the guide goes on as now, with the code. It's still a guide and not a TDR: it says how things are and gets edited, and the plans keep the record.

Here's the middle of one, for question 1, "somebody else has the data we need":

| You might | When | What you pay |
| --- | --- | --- |
| Ask them every time | It has to be right this minute, or it's private, and you can do without it when they're down | You're as slow as they are, and down when they are |
| Keep a copy, and be told when it changes | You need it all the time, or while they're down, and being a little old does no harm | Code to keep it up to date, and a day when it's wrong |
| Ask, and remember the answer for a while | Being old is fine, and you can say how old | Nobody tells you when it stops being true |
| Share the database | It's really one team and one release | Neither of you can change a table alone |

**What we did:** the first for a vendor's contact, and the second for whether a vendor can be paid. **What would change our minds:** a vendor never stops being payable
here, so our copy can only be wrong by saying no. If one could, we'd be approving things we can't pay for, and we'd have to ask.

I'd write that one first, as `notes/guides/somebody-elses-data.md`, because it's the middle of the class. Then we stop, and Jeff sees how it reads. If it's right, the three guides we have get the same treatment.

They'd also say when they were last checked, and how to check again. **(Claude, then Jeff):** that's an idea from some of Jeff's other documentation.

## Decision: The environment is a question too, and the second discussion
- where: `SoftwareSolution/AppHost/AppHost.cs`
- quote: `// Another team's API, faked: what it says is in AccountsPayable/mappings.`

**Because (Jeff):** Jeff teaches with Aspire, and hardly any of the students use it in their own projects. What it's good for in a class is drawing the boundary: that Postgres is a stand-in, and so is
NATS. "Expressed as a question that needs an answer? That would be interesting."

So there's a twelfth question on the page. **(Claude, not asked)**, its words:

**12. "We don't use Aspire. Is this any use to me?"**
Look at `AppHost/AppHost.cs`, then `VendorManagement/Program.cs`.
*Try:* which of the things it starts are ours, and which stand in for something somebody else runs? Now start `VendorManagement` without Aspire. What does it need to be told?

Its discussion comes after Jeff has seen the first one.

## Decline: A page for every approach
**Because (Claude, not asked):** anyone can get a fair page about Dapper in ten seconds now. What they can't get is when *they* should choose it, and what it cost somebody who did. A row is enough for that.

## Decision: "Complete, if limited" means every question has both sides to show

**Because (Claude, not asked):** Jeff asked for the app to be a "complete, if limited" place for the guides to refer to. "Complete" needs an end, or
we'd build for ever. This is the end I'd choose: where a question is about a choice, the app has made it both ways, each for a good reason.

Today it mostly made them one way, and that's what's missing:

| What's missing | Which questions | Whose |
| --- | --- | --- |
| Changing a contact: an ordinary request, with a page. No page shows a contact at all yet ([#21](https://github.com/hypertheory-labs/software-center/issues/21)) | 1, 6 | Jeff's |
| A store with no events in it. The contact is a good one, because only one page cares | 8 | With #21 |
| Retiring an item as an ordinary request ([#20](https://github.com/hypertheory-labs/software-center/issues/20)) | 6 | Jeff's looking first |
| Signing out reaches everyone. The vendor and catalog stores don't listen, so as I read it, a second tab goes on showing its lists after you've signed out in the first | 7 | Claude |
| Somebody is told when Accounts Payable says no ([#17](https://github.com/hypertheory-labs/software-center/issues/17)) | 4 | Claude |
| A few unit tests for the frontend ([#19](https://github.com/hypertheory-labs/software-center/issues/19)). Reducers are easy to test, which is an argument for them | 7, 11 | Claude |

Each gets a draft of its own. After those, the app is finished unless a question turns up that has nowhere to point.

**(Claude, unanswered, so its fallback):** that's the right place to stop, and after the discussions I'd start with signing out. It's small, it's in both classes, and question 7 is
better if its second half has an answer.

## Decline: Fixing every gap
**Because (Claude, not asked):** an item can be proposed twice (#15), a request can be lost on reload (#14), and Accounts Payable isn't told about a removal (#16).
Those are good things to find. A list of what we know is wrong is part of not being the answer key.

## Decline: A Starlight site, for now
**Because (Jeff raised it, Claude, not asked):** Jeff likes [Starlight](https://starlight.astro.build), and asked when we'd want one. Four guides and a page of questions read fine on GitHub, where the code they link to is one click
away. It'd be worth it when somebody has to *search* for a guide, or when the link Jeff hands out needs to be something other than a repository. They're plain markdown, so nothing we do now makes it harder.

## Decline: Building the simple versions here
**Because (Claude, then Jeff):** the bank account, the counter, and whatever else starts each idea belong to the class, where they can be messy and go another way.
Two sizes of the same idea in one repository would be a lot to find your way around. Nor do we write them down here. Jeff: "I can write simple things."

## Decision: The repository is tagged for each class
**Because (Claude, then Jeff):** `main` goes on changing, and people's notes should still match what they saw. Jeff does the tagging, because
Jeff knows when a class is.

## Decision: After a class, we compare it with this
**Because (Jeff):** Jeff wants to go over the materials from each class when it's done, and that needs something to compare with. The tag is it. Where the class did something
that contradicts what's here, was that useful, or a mistake?

**(Claude, not asked):** there's a third answer, that the class was right and this is wrong, and I'd look for that one first. The review itself isn't kept here, because it's about
people and their work. What comes out of it is: a new question, a row in a discussion, or a plan to change something.

## Decision: It's a demonstration app, not a reference app
- where: `CLAUDE.md`
- quote: `A reference app for Wolverine and Marten`
- where: `README.md`
- quote: `It's a reference for [Wolverine](https://wolverinefx.io)`

**Because (Jeff):** a reference app shows a result and hides how it got there. This one's meant to show that too. And the class may well be built
another way, so this is for the question people don't ask: "if you were doing this for real, how might you do it?"

## Guess: A question works without any introduction
**Disproved if:** somebody in a class has to be told what the question means, or what the app is, before they can start looking.

## Guess: People take it back to their own work
**Disproved if:** after a couple of classes, nobody who writes to Jeff mentions one of these questions, or a choice they made because of one. (This was "people argue with it", in the
room. Jeff says that's hard to see during a class. Most of the signal comes afterwards, when they're digging into their own code.)

## Guess: Jeff can point at it
**Disproved if:** in a class, Jeff ends up explaining the page instead of naming the question, giving an answer, and going on.
