# Software Center

A small app for a company's software center: managers add vendors, workers propose software for the catalog, and
managers approve it. It demonstrates [Wolverine](https://wolverinefx.io) and [Marten](https://martendb.io), and a
place to try an idea:

**People ask; they don't command.** When someone clicks "Add", the app records what they asked for (we call it an
*intent*), another service decides, and the answer comes back when there is one. That might be in a moment, or after
the weekend.

Work in progress, and we may be wrong about some of it. If you've come to review it, read
[notes/start-here.md](notes/start-here.md).

Every decision is recorded as a plan, with its reasons, and the plans are a site:
[hypertheory-labs.github.io/software-center](https://hypertheory-labs.github.io/software-center/).

```mermaid
flowchart LR
    browser["Browser (Angular)"] <--> bff["BFF: sign-in, intents, live updates"]
    bff <--> nats(["NATS JetStream"])
    bff -->|looks things up| vendors
    bff -->|the admin's page| people
    nats <--> vendors["VendorManagement"]
    nats <--> catalog["Catalog"]
    nats <--> people["People"]
    vendors --> payables["Accounts Payable (a fake)"]
```

Each service has its own Postgres database.

## Run it

You need the .NET 11 SDK, the [Aspire CLI](https://aspire.dev), Docker, and Node (we use 26). If you've never trusted the
.NET development certificate, run `dotnet dev-certs https --trust` once.

```bash
git clone https://github.com/hypertheory-labs/software-center.git
cd software-center/SoftwareSolution
aspire start
```

It prints a link to the Aspire dashboard. The app is at <https://localhost:8000>. `aspire stop` stops it, and the data
goes with it.

Sign in by clicking one of the people on the login page, then the sign-in button. There are no passwords. The login page only says who you
are, and the app decides what you can do.

| | Can |
| --- | --- |
| Alice, or any name you type | look at the vendors and the catalog. A newcomer. |
| Earl | propose items. A member of the Software Center. |
| Mary and Sue | do that, add and remove vendors, and review and retire items. They're managers. |
| The admin | say what everyone else is, and none of the above. |

Earl, Mary and Sue are ready a few seconds after the app starts. To see how, sign in as somebody new in one browser and as the admin in another, and
make the new one a manager.

There are no vendors, and the catalog is empty. **Add demo data**, on `bff` in the dashboard, fills it in a few seconds by asking for things as those people would.
From a terminal, that's `aspire resource bff demo-data`. Pressing it twice does no harm.

[CritterWatch](https://critterwatch.jasperfx.net) is at <http://localhost:8001>, and shows what the services are sending each other and what
failed. It needs no licence for looking. The buttons that do something need one.

To see the point of it, stop `vendors` in the dashboard, add a vendor as Mary, and start it again.

## Test it

The tests start what they need in Docker, so nothing has to be running. `Walkthrough.Tests` also needs Chrome. All of
these are run from `SoftwareSolution`.

```bash
dotnet test --solution SoftwareSolution.slnx     # everything, in about four minutes
dotnet test --project Bff.Yarp.Tests             # one project
dotnet test --project Bff.Yarp.Tests --filter-class '*.Unanswered'
```

| Project | Tests | With |
| --- | --- | --- |
| `Bff.Yarp.Tests` | The BFF. The tests play the other services. | xUnit, Alba |
| `Catalog.Tests` and `VendorManagement.Tests` | Each service by itself, as specifications. | [Bobcat](https://wolverinefx.io/guide/testing-with-bobcat.html) |
| `People.Tests` | Who can do what. Only NATS and HTTP, the way everyone else sees it. | xUnit, Alba |
| `Waiting.Tests` | A small thing that only listens, and how it behaves when it can't. | xUnit, Alba |
| `Walkthrough.Tests` | The whole app in a browser. Ten lessons, one idea each, and tests of who you are, what the page may do, the demo data, and CritterWatch. | Aspire, Playwright |

The lessons are the best way to see what this is about. To watch one:

```bash
WATCH=1 dotnet test --project Walkthrough.Tests --filter-method '*Asking_twice_is_asking_once'
```

The tests log a lot of warnings while things start. The summary at the end is what counts.

GitHub runs all of it on every push to `main` and every pull request, and
[`build.yml`](.github/workflows/build.yml) is the same commands. If you're on Linux, read its comments: the services
have to trust the development certificate, and the lessons that stop a container need IPv6 turned off.

## Build it for release

```bash
./build-release.sh
```

Wolverine and Marten generate code. In Debug that happens as the app runs. This writes it ahead, then builds without
the compiler, into `SoftwareSolution/artifacts`.

## Read about it

- [notes/questions.md](notes/questions.md): questions to ask about this code, with a place to look and something to try.
- [notes/services.md](notes/services.md): how the services talk, with a diagram for each flow.
- [notes/guide.md](notes/guide.md): when to use an intent and when not to, and what we're unsure of.
- [notes/guides](notes/guides): our current thinking, one question each. So far: [isn't this too much for such a little app?](notes/guides/too-much.md),
  [asking another service or keeping a copy](notes/guides/somebody-elses-data.md),
  [what's yours and what's a stand-in](notes/guides/what-it-runs-on.md), [what a test is for](notes/guides/what-a-test-is-for.md),
  [signing in and out](notes/guides/sign-in.md),
  [how a service knows who's asking](notes/guides/passing-on-who-you-are.md), and
  [stopping other people's scripts](notes/guides/content-security-policy.md).
- [plans](plans): what we decided before doing it, and why.
- [notes/requirements.md](notes/requirements.md): where it might go.
- [notes/deploy-speculative.md](notes/deploy-speculative.md): what we worked out about deploying it, which nobody has done.
- [Issues](https://github.com/hypertheory-labs/software-center/issues): `design` is what we'd like opinions on, `critter-stack` is what we ran into with Wolverine and Marten,
  `gap` is what we know isn't right, and `enhancement` is what might come next.

## License

[MIT](LICENSE).
