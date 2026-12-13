# Questions to ask about this code

**What questions should I be asking about this?** It's a good one to ask about any code, and a hard one to answer when the code is new to you. These are
some for this app, in the words people use.

They aren't a test. Nobody expects you to know the answers, and for a few of them we don't either. Pick the one that's bothering you. Look at the
code, try what it says, and decide what *you'd* do. Then compare. What we did was right for us, for reasons, and yours may be different.

Asking an AI is a good way to do this. Tell it what's true where you are first, and ask what goes wrong each way before you ask what to do. Then ask it for the best argument against what it just said.

Look before you compare: the comments in the code often give our reasons away. Paths are in [`SoftwareSolution`](../SoftwareSolution), and the
[README](../README.md) says how to run it.

## Services

### 1. "Why not just call the other service?"

**Look at** [`VendorManagement/Contacts.cs`](../SoftwareSolution/VendorManagement/Contacts.cs), then
[`Catalog/PayableVendors.cs`](../SoftwareSolution/Catalog/PayableVendors.cs). One is asked every time. The other is a copy.

**Try:** swap them, in your head. What goes wrong with each?

**Compare:** [Somebody else has the data we need](../guides/somebody-elses-data.md)

### 2. "But the copy will be wrong."

**Look at** [`Bff.Yarp/Vendors/VendorList.cs`](../SoftwareSolution/Bff.Yarp/Vendors/VendorList.cs), and the lesson `Your_list_was_old_and_thats_ok` in
[`Walkthrough.Tests/Lessons.cs`](../SoftwareSolution/Walkthrough.Tests/Lessons.cs).

**Try:** who is hurt when it's old, and how badly? Now think of a list where that answer would be different.

**Compare:** [What would change our minds](../guides/somebody-elses-data.md#what-would-change-our-minds)

### 3. "What if it crashes between saving and telling everyone?"

**Look at** [`VendorManagement/CreateVendorHandler.cs`](../SoftwareSolution/VendorManagement/CreateVendorHandler.cs). It saves nothing and sends nothing. Who does?

**Try:** write it by hand, sending first. Then saving first. What does somebody see after a crash, each way?

**Compare:** [When something crashes](services.md#when-something-crashes)

### 4. "Their system was down. Can't we just try again?"

**Look at** [`VendorManagement/PayingVendors.cs`](../SoftwareSolution/VendorManagement/PayingVendors.cs).

**Try:** what if the first try worked, and only the reply was lost? Which failures should never be tried again? Who finds out about those?

**Compare:** [Paying a vendor](services.md#paying-a-vendor-when-its-somebody-elses-system). We don't do the last part well
([#17](https://github.com/hypertheory-labs/software-center/issues/17)).

### 5. "How do you undo it, if there's no transaction?"

**Look at** [`VendorManagement/RemovingVendors.cs`](../SoftwareSolution/VendorManagement/RemovingVendors.cs).

**Try:** what if the "never mind" arrives before the thing it's undoing?

**Compare:** [Removing a vendor](services.md#removing-a-vendor-when-no-transaction-covers-it). We're not sure we've written it the best way
([#8](https://github.com/hypertheory-labs/software-center/issues/8)).

### 6. "It's a lookup and an `if`. What could go wrong?"

**Look at** [`HelpDeskBridge/Titles.cs`](../SoftwareSolution/HelpDeskBridge/Titles.cs). An approved item and its vendor come on different streams,
and the help desk needs both, so the title waits for whichever is second.

**Try:** write it the obvious way. When an item comes, look up its vendor. When a vendor comes, look up its items. Run the tests in
[`HelpDeskBridge.Tests/ThroughNats.cs`](../SoftwareSolution/HelpDeskBridge.Tests/ThroughNats.cs) a few times. Which fail, and is it
the same ones each time? The tests send the vendor first. Why isn't that enough? Would you have written
`Heard_at_the_same_moment_and_still_told`?

**Compare:** [Telling the help desk what software there is](services.md#telling-the-help-desk-what-software-there-is), and the comment on `Shelf`

### 7. "Isn't this an awful lot of code to add a row?"

**Look at** [`Bff.Yarp/Intents/AddVendor.cs`](../SoftwareSolution/Bff.Yarp/Intents/AddVendor.cs).

**Try:** sometimes, yes. Which requests in this app didn't need all this? We think there's at least one.

**Compare:** [Where the line is](guide.md#where-the-line-is), and for the whole app, [isn't this too much?](../guides/too-much.md)

## The page

These are in [`frontend/src/app/areas`](../SoftwareSolution/frontend/src/app/areas).

### 8. "That's the most complicated way to add one to a number I've ever seen."

**Look at** everywhere that says `logoutSucceeded`. (It *is* too complicated for a number.)

**Try:** do it with method calls instead. Who has to know about whom? And who should be listening, and isn't?

**Compare:** we haven't written ours down yet.

### 9. "When is a plain signal enough?"

**Look at** `#model` in [`vendors/widgets/add-vendor.ts`](../SoftwareSolution/frontend/src/app/areas/vendors/widgets/add-vendor.ts). It's a half-filled form, and no store knows about it.

**Try:** what would have to change before it belonged in one? Then: which of our six stores didn't need events?

**Compare:** we haven't written ours down yet, and all six have them.

### 10. "If the server can push, why not push the new list?"

**Look at** [`live/live-events.ts`](../SoftwareSolution/frontend/src/app/areas/live/live-events.ts). An intent is sent whole. The vendor list only sends a number.

**Try:** why the difference? What happens if two of them arrive in the wrong order?

**Compare:** [What we'd tell someone starting](guide.md#what-wed-tell-someone-starting), the one about whether it can change

### 11. "The button's hidden, so they can't do it. Right?"

**Look at** [`auth/signed-in-guard.ts`](../SoftwareSolution/frontend/src/app/areas/auth/signed-in-guard.ts), then
[`Bff.Yarp/Extensions/Policies.cs`](../SoftwareSolution/Bff.Yarp/Extensions/Policies.cs).

**Try:** sign in as Alice, and ask for a vendor without the button.

**Compare:** [How do people sign in and out?](../guides/sign-in.md)

### 12. "`switchMap`, `mergeMap`, `exhaustMap`... does it matter?"

**Look at** [`catalog/catalog-store.ts`](../SoftwareSolution/frontend/src/app/areas/catalog/catalog-store.ts),
[`intents/intents-store.ts`](../SoftwareSolution/frontend/src/app/areas/intents/intents-store.ts) and
[`live/live-store.ts`](../SoftwareSolution/frontend/src/app/areas/live/live-store.ts). There's one of each.

**Try:** swap any two. What breaks? Would you have noticed by clicking around?

**Compare:** the comment beside each one

## Running it

### 13. "We don't use Aspire. Is this any use to me?"

**Look at** [`AppHost/AppHost.cs`](../SoftwareSolution/AppHost/AppHost.cs), then [`VendorManagement/Program.cs`](../SoftwareSolution/VendorManagement/Program.cs).

**Try:** which of the things it starts are ours, and which stand in for something somebody else runs? Now start `VendorManagement` by itself, without Aspire. What does it
need to be told?

**Compare:** [What's yours, and what's a stand-in](../guides/what-it-runs-on.md)

### 14. "Is that a unit test or an integration test?"

**Look at** [`Catalog.Tests/Fixture.cs`](../SoftwareSolution/Catalog.Tests/Fixture.cs), then [`Bff.Yarp.Tests/BffHost.cs`](../SoftwareSolution/Bff.Yarp.Tests/BffHost.cs).

**Try:** forget the names. For each, what did we replace inside our own code? What does it reach that we don't run? Which of them would you let stop a release?

**Compare:** [What a test is for](../guides/what-a-test-is-for.md)

## One that isn't here

If you have a question this page doesn't, that's the one we'd most like to hear. [Open an issue](https://github.com/hypertheory-labs/software-center/issues/new).
