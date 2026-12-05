# Help desk

Another team's app: where people say what's wrong with the software they have. It's here, beside `SoftwareSolution/`,
for convenience, and it shares no code with it. All it knows about the Software Center is in
[`contracts/help-desk.md`](../contracts/help-desk.md). Nothing checks that yet but us: the pipeline will, once this is
merged (`plans/2026-12-05-poplin.md`).

So far it only knows what software there is. Nobody can report an issue yet.

```mermaid
flowchart LR
    standin["The Software Center, or its stand-in"] -->|software-center.titles| nats(["NATS JetStream"])
    nats --> issues["Issues"]
    issues --> sql[("SQL Server 2025, with Polecat")]
```

## Run it

You need the .NET 11 SDK, the [Aspire CLI](https://aspire.dev) and Docker.

```bash
cd HelpDesk
aspire start
```

It runs alone, with its own NATS and a stand-in for the Software Center: three buttons on `nats` in the dashboard.

| Button | Sends | And the help desk |
| --- | --- | --- |
| Publish some titles | five titles, at version 2 | keeps them. Pressing it twice changes nothing. |
| Retire one | Rider, at version 3, `"supported": false` | keeps it, no longer supported |
| Send an old version | Rider, at version 1 | keeps the newer one it has |

From a terminal, that's `aspire resource nats publish-titles` (or `retire-title`, or `send-old-title`). They send plain
JSON, the way the contract writes it, so nothing here depends on how the Software Center sends things.

SQL Server 2025 is only built for amd64. On an arm64 Mac it runs in emulation, which Microsoft doesn't support, but it
was healthy about 11 seconds after `aspire start`. `aspire stop --apphost AppHost/AppHost.csproj` stops it, and the data
goes with it. The titles come back from the stream.

## Test it

The tests start SQL Server and NATS in Docker, so nothing has to be running.

```bash
cd HelpDesk
dotnet test --project Issues.Tests
```

## Build it for release

```bash
./build-release.sh
```

Wolverine generates code. In Debug that happens as the app runs. This writes it ahead, then builds without the
compiler, into `HelpDesk/artifacts`.
