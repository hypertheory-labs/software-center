# Is that a unit test or an integration test?

Two other questions will tell you more. **What did you replace inside your own code?** None of that ran, so the test can't find anything wrong with it. **What does it reach that isn't yours?** That can fail when you've done nothing wrong.

If a test only reaches things you run, it can run in your pipeline. And if it can only fail because of something you did, it can stop a release.

## You might...

| You might | When | What you pay |
| --- | --- | --- |
| **Test one piece by itself** | It works something out: a price, a date, where to send someone next | It says nothing about whether the pieces fit |
| **Put doubles at the edges** | You want something that's hard to cause, like a sign-in that runs out in the middle | The part you replaced never ran, and the double agrees with whoever wrote it |
| **Run one whole service, on stand-ins** | Most of what it does is talk to a database and send messages | Your build has to run containers, and the first test waits for them |
| **Run everything, and use a browser** | What you're promising is only true if several services get it right | It's the slowest, and a failure says *something's* wrong, and not where |
| **Use somebody else's running copy** | You need to know if they really do what you think they do | It needs an environment, and it fails on the day they're down |

(A **double** is inside your code, in place of some of it. A **stand-in** is outside it. [More about those](what-it-runs-on.md).)

## What we did

The first four.

| | Replaced inside | Reaches that isn't ours | How long |
| --- | --- | --- | --- |
| `Catalog.Tests` | Nothing, but see below | Nothing | 28 tests, 9 seconds |
| `VendorManagement.Tests` | The identity provider's keys | Nothing. We play Accounts Payable | 36 tests, 30 seconds |
| `People.Tests` | The identity provider's keys | Nothing. The tests only use NATS and HTTP | 17 tests, 13 seconds |
| `Bff.Yarp.Tests` | The sign-in cookie: a header says who you are | Nothing. We play the other services | 85 tests, 13 seconds |
| `Waiting.Tests` | Nothing. Four of them are only arithmetic | Nothing | 9 tests, 15 seconds |
| `Walkthrough.Tests` | Nothing | A stylesheet and a logo, from the internet | 21 tests, 3 and a half minutes |

By our own rule, the first five could stop a release, and the last one nearly. There are 175 quick ones and 21 slow ones, which wasn't a plan. We ask something in the browser when it's only true with everything running.

If you'd like names: we call them **system tests**, except for the arithmetic, which is a unit test by anybody's rules. Reaching somebody else's running copy would make one a **system integration test**. We have none of those, so nothing here can tell us if we're wrong about Accounts Payable.

## What would change our minds

- **If one of these services belonged to another team,** the browser tests would need their copy, or a stand-in for it. With their copy, we wouldn't let those tests stop our release.
- **If the slow ones took twenty minutes,** we'd run them after merging, and not before.

## What's true where you are?

- Think of the last bug that got out. Which of your tests could have found it? What had they replaced?
- It's Sunday, and nobody's at work. What has to be running for your build to pass? Whose is it? (We asked ourselves that, and it's how we found the stylesheet.)
- The last time a test failed and nobody had changed anything, what did you do? If you ran it again, what is it for?

---

That's the discussion. The rest is how ours works.

## Nothing replaced

Catalog's tests start the real service. They tell it where a throwaway Postgres and a throwaway NATS are, and that's all they tell it:

[`Fixture.cs`](../../SoftwareSolution/Catalog.Tests/Fixture.cs)

```csharp
        Host = await AlbaHost.For<Program>()
            .WithConfiguration("ConnectionStrings:catalog-db", _postgresContainer.GetConnectionString())
            .WithConfiguration("ConnectionStrings:nats",
                NatsUrl)
            .StartAsync();
```

## One thing replaced, on purpose

The BFF keeps who you are in a cookie, and you get one by signing in. Its tests replace the part that reads the cookie, and nothing after it:

[`BffHost.cs`](../../SoftwareSolution/Bff.Yarp.Tests/BffHost.cs)

```csharp
                // Who's signed in comes from a header, in place of the cookie. Everything after
                // that (policies, and what a 401 looks like) is the app's own.
                services.PostConfigure<AuthenticationOptions>(options =>
                    options.SchemeMap[CookieAuthenticationDefaults.AuthenticationScheme].HandlerType = typeof(HeaderSignIn));
```

So a test can be anybody, with a token that ran out an hour ago, in a line or two. What we pay is that none of those 85 tests could notice if signing in were broken. The browser tests sign in for real, every time, and that's why we can afford it.

## Where ours are weak

- **Most of them use a side door.** The real messages arrive through NATS. Most tests of `Catalog`, `VendorManagement` and the BFF hand them straight to Wolverine, because they're about what's decided. A few come in by the front ([the first story](#four-stories-about-tests) says why), and they only show that it opens.
- **We play both sides.** In the BFF's tests we play the vendors service, and in the vendors service's tests we play the BFF. They share the types of the messages, so the compiler catches some of it. It can't catch the two sides disagreeing about what a message *means*.
- **The browser tests reach something that isn't ours.** The [fake login page](../../SoftwareSolution/MockOauth2/html/login.html) gets its stylesheet from a public site. If that were slow one day, every browser test might be.

## Four stories about tests

**138 that passed when nobody could hear.** We made `Catalog`, `VendorManagement` and the BFF listen in the wrong places, so that most of the real messages could never reach them. Every one of their own tests passed. So did all of Catalog's when a message lost a field on its way through NATS, because
handing over an object skips the JSON. Now each has a test or two that tell it everything it's ever told, through NATS, and wait for what comes out:

[`ThroughNats.cs`](../../SoftwareSolution/VendorManagement.Tests/ThroughNats.cs)

```csharp
        var later = await AskToRemoveIt();
        await app.Put($"catalog.closing.{later}.closed", new VendorIsClosed(later, _vendor));
        await Hears("VENDOR-REQUESTS", $"vendor-requests.evt.{later}.accepted");
```

They take about a second and a half altogether. We didn't change the others: a door only needs opening once for each message. [`Check.cs`](Check.cs) fails the build if a service listens for something that none of its tests puts on NATS. Before these, it would have listed 21.

**One that failed for a reason no Mac would show you.** We said the browser tests could run in a pipeline, and they did, on the fifth try. Two of them stop a container. On Linux that changes the machine's own network, and Chrome drops every connection when that happens. On a Mac
it never notices, because containers run in a virtual machine. So the machine is a stand-in too, for the one it'll really run on. [`build.yml`](../../.github/workflows/build.yml) says what we did.

**One that failed when nothing was wrong.** It sent copies of a request at the same instant, and insisted on seeing two of them collide. Run by itself, it failed 3 times in 12. The code was right, and the test was asking for luck. Trying it again would have turned it green, and we'd
still have it. Now it makes its own luck: it goes on until two collide, and checks the answer every time
([`AddingAVendor.cs`](../../SoftwareSolution/Bff.Yarp.Tests/AddingAVendor.cs)).

**149 that passed when something was.** On the fake login page you could press "Mary", change her roles, and see what she couldn't do any more. We changed where the roles come from, and took that away without meaning to. Every test passed, because they only type a name. We even wrote down that
nobody would notice. The same day, somebody using it asked why the buttons didn't fill in the roles any more, and that's how we found the rest. A test only answers what someone thought to ask.

## Is this still true?

Checked on 2026-12-04. To check again:

- **How many, and how long:** the last lines of the Tests job in the [pipeline](https://github.com/hypertheory-labs/software-center/actions). It runs one project at a time, and whichever goes first is slower than it should be.
- **What's replaced:** look for `ConfigureServices` in the test projects. There should be one in `BffHost.cs`, one in VendorManagement's `Fixture.cs`, and no others.
- **The front door:** in `Catalog/Program.cs`, change `catalog.cmd.>` to something else, and run `Catalog.Tests`. One should fail, and it should be the one in `ThroughNats.cs`.
