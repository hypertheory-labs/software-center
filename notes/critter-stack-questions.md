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
