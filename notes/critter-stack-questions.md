# Questions for the Critter Stack team

Things we ran into and couldn't settle ourselves. A question leaves this file when it's
answered. (The intents experiment has its own list, in `intents/unsettled/`.)

## 1. Bobcat says "scheduled, not sent" for computed NATS subjects

**Versions:** WolverineFx.Bobcat and WolverineFx.Nats 6.67.0 (the same with Bobcat 6.66.1).

**What we saw.** VendorManagement publishes its answers with
`opts.PublishMessagesToNatsSubject<VendorCreateAccepted>(v => $"vendor-requests.evt.{v.RequestId}.accepted")`.
After `WhenReceived(...)`, `ThenMessageSent` fails: "Expected a VendorCreateAccepted to be
sent, but none was (one was SCHEDULED for later: use ThenMessageScheduled)". The envelope has no
`ScheduledTime` and no `ScheduleDelay`, and the message is in JetStream straight away, on the
right subject. It's the same with and without the durable outbox, and with external
transports disabled. The destination shows as `nats://subject/wolverine.topics.1`.

**What we did.** The specs read JetStream instead (`VendorManagementHost.Published`). (Those routes were
core NATS when we first saw this. They're JetStream with a durable outbox now, and it says the same.)

**What we'd like to know.** Is the report wrong for topic-routed messages, or are we
configuring something wrong? We haven't read the source or tried another transport.

## 2. A message nobody handles shows up as "Serialization Failure"

**Versions:** WolverineFx and WolverineFx.Nats 6.67.0, WolverineFx.Marten 6.66.1.

**What we saw.** VendorManagement listened to `vendors.>`, so it received its own
`vendors.evt.{id}.created` messages and had no handler for them. In the traces, each one is a
failed span with the status "Serialization Failure". The log for the same trace says "No known
handler for VendorMessages.Vendor". The payload was fine; the BFF's other messages weren't
affected. (Unrelated to question 1.)

**What we did.** VendorManagement listens only to `vendors.cmd.>` now, and the errors are gone.

**What we'd like to know.** Could the span say "no handler" instead? We went looking for a
JSON problem that wasn't there.

## 3. A nullable `[WriteAggregate]` is still required, and the message vanishes

**Versions:** WolverineFx.Marten 6.67.0.

**What we saw.** A handler took `[WriteAggregate(nameof(ProposeItem.RequestId))] CatalogItem? item`,
meaning "there may not be one yet". When there wasn't, the handler was never called and nothing
failed: the only sign was a log line, "Not processing envelope ... because the required entity
Catalog.CatalogItem ('stream_item.Aggregate') cannot be found".

**What we did.** `Required = false`, with a comment.

**What we'd like to know.** Could a nullable parameter mean not required? We read `?` that way, and
expect others would.

## 4. A typed `HttpClient` in a handler gives a baffling error

**Versions:** WolverineFx 6.67.0.

**What we saw.** With `AddHttpClient<AccountsPayable>(...)` and a handler that takes an `AccountsPayable`, handling
failed with "Frame chain is being re-arranged, tried to set Wolverine.Runtime.Handlers.MessageFrame as the
'Next' property on JasperFx.CodeGeneration.Services.GetServiceFromScopedContainerFrame". `CreateVendor`
failed too, and its handler doesn't use the client: it only sends the message whose handler does.

**What we did.** `opts.CodeGeneration.AlwaysUseServiceLocationFor<AccountsPayable>()`. We only found it because
`codegen preview` says what's wrong: "The service registration for AccountsPayable is an 'opaque' lambda factory".

**What we'd like to know.** Could the running app say what `codegen preview` says? And could typed clients be
allowed without asking? They're always registered that way, and it's how most people learned to do it.

## 5. The application assembly was the test project

**Versions:** WolverineFx 6.67.0, WolverineFx.Bobcat 6.67.0, Alba 9.0.0.

**What we saw.** The specs had been passing for days. After an edit to one spec, which made it use
`IDocumentStore` directly, every run failed with "Could not determine any valid subscribers or local
handlers". Wolverine logged a very good warning: it had adopted the test project as the application
assembly, and named GH-3521. Only one host is started in that process. We haven't found out what picked the
test project, or whether that edit is the reason.

**What we did.** `opts.ApplicationAssembly = typeof(Vendor).Assembly`, and the same in the other services. The BFF's
tests guessed wrong too, once its code was written ahead (`TypeLoadMode.Static`).

**What we'd like to know.** Should every service set it, as a matter of course?

## 6. A durable outbox that isn't, without a word

**Versions:** WolverineFx.Nats 6.67.0.

**What we saw.** We had `opts.Policies.UseDurableOutboxOnAllSendingEndpoints()`, and routes like
`opts.PublishMessage<CreateVendor>().ToNatsSubject("vendors.cmd.create")`, with a JetStream stream over
`vendors.>`. Messages arrived in the stream, so it looked right. But without `.UseJetStream("VENDORS")` on the
route it's core NATS, and the policy skips it. Killing the service lost answers it had saved vendors for. The
NATS guide does say so, in one sentence under dead letters.

**What we did.** `.UseJetStream(...)` on every route, and a test that looks for endpoints that aren't durable.

**What we'd like to know.** Could the policy log a warning at startup for each endpoint it skips?

## 7. The docs: "dev-time only" doesn't turn the compiler off

**Page:** https://wolverinefx.io/guide/codegen.html#recommended-pattern-dev-time-only (read 2026-12-02).
**Versions:** WolverineFx.RuntimeCompilation 6.67.0.

**What it says.** Reference the package for the whole project, "but only register it in development", with
`if (builder.Environment.IsDevelopment()) opts.UseRuntimeCompilation();`.

**What we saw.** Referencing the package registers it, as the same page says elsewhere. With the package there, no
call to `UseRuntimeCompilation()` at all, a Release build and `Production`, it still compiled handlers at runtime
(`TypeLoadMode.Dynamic`). So the `if` does nothing. What works is the next section's way: a `PackageReference` with
`Condition="'$(Configuration)' == 'Debug'"`. That also took about 33 MB off the build.

**What we'd suggest** (a PR, if they agree). Make the conditional reference the recommended way, and say that
`UseRuntimeCompilation()` is only needed when extension discovery is `ManualOnly`. Also, in "Optimized Workflow", a
comment says to use "Auto" in development and the code says `Dynamic`.
