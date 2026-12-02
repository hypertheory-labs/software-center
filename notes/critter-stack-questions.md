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

**What we did.** The specs read JetStream instead (`VendorManagementHost.Published`).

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
