# We don't use Aspire. Is this any use to me?

Yes, because the hard part isn't starting things. It's knowing which of them are yours.

| Here | In a real company | Where ours is wrong |
| --- | --- | --- |
| `vendors`, `catalog`, `bff`, `frontend` | **Yours.** You build them, and they go to production | |
| Postgres | Somebody runs the server. What's *in* the database is yours | Nobody else is using it, it starts empty, and we may do anything we like to it |
| NATS | Somebody runs the server. The streams are yours, so they're [files in this repository](../../SoftwareSolution/nats-data/streams) | There's one of it, with a login that can do everything |
| The identity provider | Not yours at all | Anyone can be Mary, with no password. Any client will do, with any secret, and it gives out refresh tokens whether you ask properly or not |
| Accounts Payable | Another team's | It says what *we think* they say |

We call the last four **stand-ins**. A stand-in is outside your code: all of your code runs, and talks to something that may not be quite like the real one. A **test double** is inside your code, in place of some of it, so that part never ran. They go wrong
differently, so it's worth not calling both of them "mocks".

## You might...

| You might | When | What you pay |
| --- | --- | --- |
| **Use a shared dev environment** | It can't run on a laptop: a mainframe, or something with an expensive licence | One person's bad data is everyone's bad day, and no network means no work |
| **Install things on your own machine** | It's one thing, and it hardly ever changes | Every machine drifts, and the next project wants another version |
| **Write a compose file** | Everyone should get the same thing, whatever language they work in | It starts what's around your code. Your own projects, and telling them the addresses, are still up to you |
| **Use Aspire** | You have several projects of your own to start together, and somebody knows .NET | Another project in the solution, and some new words. It isn't your production |
| **Run a cluster on your laptop** | How it's deployed is what you're working on | Everything takes longer, and you're learning two things at once |
| **Let the tests start their own** | It's only for the tests | They start slower, and the build machine has to be able to run containers |

## What we did

Two of them. Aspire starts everything when you want to use the app. The services' own tests don't use it: they start a Postgres and a NATS, tell the service where they are, and throw them away.

That was right for us because there are four projects to start, and people get this app from a link and want it to run. Aspire also shows what they're all doing, in one place. Running Prometheus and Grafana for that is a lot to ask of a laptop.

## What would change our minds

- **If half the team didn't write .NET**, we'd want a compose file.
- **If the database were one nobody can run in a container**, the shared environment would have to be there for that, and we'd work hard to need it for nothing else.

## What's true where you are?

- Draw the first table for your own app. Which rows does nobody own?
- Can you change the database by yourselves? Then it's yours. If you have to ask, it isn't, whatever it runs on.
- What does your stand-in get wrong? If you can't think of anything, it'll find you.

---

That's the discussion. The rest is how ours works.

## The services can't tell

`VendorManagement` needs to be told four things: where its database is, where NATS is, where Accounts Payable is, and who issues tokens. The AppHost tells it:

[`AppHost.cs`](../../SoftwareSolution/AppHost/AppHost.cs)

```csharp
    .WithReference(softwareDb)
    .WithReference(natsTransport)
    .WithReference(payables.GetEndpoint("http")) // and no WaitFor: vendors can be added without it
    .WithEnvironment("Authentication__Schemes__Bearer__Authority", ReferenceExpression.Create($"{identity.GetEndpoint("http")}/software"))
```

Those turn into ordinary settings. So the tests give it the first three themselves, with no AppHost at all, and the same service starts:

[`Fixture.cs`](../../SoftwareSolution/VendorManagement.Tests/Fixture.cs)

```csharp
            .WithConfiguration("ConnectionStrings:software", _postgresContainer.GetConnectionString())
            .WithConfiguration("ConnectionStrings:nats",
                NatsUrl)
            .WithConfiguration("services:accounts-payable:http:0", Payables.Url!)
```

(For the fourth, they give it the keys the identity provider would have. That's a double, and a small one.)

A compose file, or whoever runs your production, can set the same ones. Start it with none of them and it stops, and says which one it's missing.

The services do have a little Aspire in them: a package that finds the database, and `ServiceDefaults`, which looks up the other addresses. Neither needs an AppHost.

## What it's doing is yours, and where that's kept isn't

Each service reports its logs, traces and numbers with OpenTelemetry, to wherever it's told:

[`Extensions.cs`](../../SoftwareSolution/ServiceDefaults/Extensions.cs)

```csharp
        var useOtlpExporter = !string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);
```

Here that's the Aspire dashboard, which is one more stand-in. It's easy to think of all this as somebody else's job. Storing it is. Only you can make your code say something useful.

## Two stories about stand-ins

**Two that disagreed.** For a while the app ran Postgres 18, and the tests ran 17. Nobody chose that. Aspire's package picked one, and we typed the other. It did no harm that we know of, and it might have: the point of testing on a real database is that it's the
same one. Now the versions are in one file that the app and the tests both use ([`StandIns.cs`](../../SoftwareSolution/StandIns.cs)), and it should say whatever production has. That's what we pay for choosing
two rows of the table: somebody has to make them agree.

**One that was shared.** The AppHost keeps the identity provider between runs. If the browser tests ran while the app was up, they took the app's one away and started another, at another address. From the app, the identity provider had just stopped answering, for no reason
you could see. Now the tests have their own. It was "use a shared dev environment", on one laptop.

## Is this still true?

Checked on 2026-12-04. To check again:

- **The versions agree:** nothing in the AppHost or the test projects should name a version of Postgres or NATS. They should all say `StandIns`.
- **The service runs without Aspire:** `dotnet test --project VendorManagement.Tests`. Nothing in it starts an AppHost.
- **The browser tests leave a running app alone:** start the app, run a lesson, and sign in to the app again.
