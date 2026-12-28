---
head: 7a2ad46
---

# As built: every package to its latest

Everything is on its latest: WolverineFx 7.4.3, Marten 10.7.0, CritterWatch 2.2.0, Bobcat 1.5.2, NATS.Net 3.4.1,
and the rest, in four commits: the small updates, the Critter Stack together, the user name, and the SDK with two
pins. The whole suite passed on the small updates and again at the end (220 tests). The commits in between were
built, not tested. A Release build of People, started in Production, loaded its pre-built types under Wolverine 7's
new static default and stopped only at its missing database, which is all `build-release.sh` can show without one.

The audit is on the issues, one comment each, all on 2026-12-28. Fixed: #1. Half fixed: #4, where the running app now
names the opaque registration and typed clients still need permission. Didn't happen, which isn't the same as fixed:
#5. Still there: #2, #3, #6 and #35. Read against the docs and not yet looked at in the app: #36 and #39. Still a
question: #37. Partly changed: #40. Nothing was closed.

Found along the way, not done: `CritterWatchConsole.csproj` pins five packages to keep every WolverineFx package on
one version, and CritterWatch 2.2.0 now asks for WolverineFx 7.4.3 itself, so those pins may no longer be needed. The
VendorManagement specs read JetStream because of #1, and could go back to `ThenMessageSent`. And phoropter: `hello`
counts work since the last `Plan:` trailer, and this repository had been naming plans in subjects, so recent planned
work looked unplanned. These commits carry the trailer, and the root `CLAUDE.md` says to.

## Changed: The SDK is named, and two packages are pinned past their advisories
- where: `SoftwareSolution/global.json`
- quote: `"version": "11.0.101",`
- where: `.github/workflows/build.yml`
- quote: `global-json-file: SoftwareSolution/global.json`
- where: `SoftwareSolution/People/People.csproj`
- quote: `<PackageReference Include="Microsoft.Bcl.Cryptography" Version="10.0.16" />`
- where: `SoftwareSolution/AppHost/AppHost.csproj`
- quote: `<PackageReference Include="YamlDotNet" Version="18.1.2" />`

**Because (Claude, then Jeff):** the build warned about two packages, and the plan hadn't seen them. One advisory,
GHSA-jhxf-6qff-p2jg, covers the .NET 11.0.0 runtime as well as `Microsoft.Bcl.Cryptography` 10.0.2, which JwtBearer
brings through IdentityModel. The other, GHSA-r5w3-c3gf-w53h, covers YamlDotNet before 18.1.2, which Aspire brings.
The test projects' copy went away with the new Bobcat. Jeff installed SDK 11.0.101, and said of `global.json` "a
good move - and one I forget often", and that the pins were fine. The pipeline gets the SDK from `setup-dotnet`, since
the runner's image may be behind it. Each pin says when it can go.

## Changed: The pipeline's Aspire CLI moved with the Critter Stack, not with the small updates

**Because (Claude):** it was missed in the first commit, and found while the second was being tested.

## Chose: The vulnerable package is pinned, not IdentityModel
- where: `SoftwareSolution/Bff.Yarp/Bff.Yarp.csproj`
- quote: `Remove once IdentityModel brings 10.0.16 or later.`

**Because (Claude, not asked):** `Microsoft.IdentityModel.Tokens` 8.26.0 would bring the fixed version too, but the
rest of IdentityModel would stay at 8.19.2, and mixed versions in that family are a known source of trouble at
runtime. Pinning the one package changes nothing else.

## Chose: CritterWatch hears the services by their AppHost names, and the walkthrough follows
- where: `SoftwareSolution/Walkthrough.Tests/Watching.cs`
- quote: `"\"id\":\"bff\"", "\"id\":\"vendors\"", "\"id\":\"catalog\"", "\"id\":\"people\"", "\"id\":\"help-desk-bridge\"",`

**Because (Claude, from the plan's taking the defaults):** Wolverine 7 names a service by `OTEL_SERVICE_NAME` when
nothing else does, and Aspire sets that to the resource's name, so CritterWatch heard `people` where it heard
`People`. That's the new default, so the test changed, not the services.

## Answered: The upgrade changes little of our code
**Answer (measured):** partly disproved. By its own test, more than a handful of files changed beyond the project
files: eight for one rename, `ExistingStreamIdCollisionException` moving from Marten to JasperFx; five for the user
name, which the plan decided; one test following a default; and `global.json` and the pipeline. By kind, though,
it was one rename the compiler found, and nothing about how a handler works had to change. One upgrade's worth of
evidence.

## Answered: `Waiting` doesn't notice NATS.Net 3
**Answer (measured):** held. No change to `Waiting`, and its nine tests pass, on one machine.
