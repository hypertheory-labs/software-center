# How the services talk

## Adding a vendor

A manager doesn't create a vendor. They ask for one, and the BFF keeps track of the asking.

```mermaid
sequenceDiagram
    participant B as Browser
    participant E as BFF
    participant N as NATS
    participant V as VendorManagement
    B->>E: GET /api/events (stays open)
    E-->>B: subscribed
    B->>E: GET /api/vendors
    E-->>B: the list, version 7
    B->>E: POST /api/intents/add-vendor (Idempotency-Key: id, listVersion: 7)
    Note over E: if its list has the domain, it stops here: 201, declined
    Note over E: saves the intent and the command together
    E-->>B: 201, Location: /api/intents/{id}, pending
    E->>N: vendors.cmd.create (CreateVendor)
    N->>V: CreateVendor
    Note over V: one vendor per web domain
    alt nobody has the domain
        V->>N: vendor-requests.evt.{id}.accepted (VendorCreateAccepted)
        V->>N: vendors.evt.{vendorId}.created (VendorSummary)
        N->>E: VendorSummary: the list is now version 8
        E-->>B: vendors-changed, version 8 (everyone)
    else another vendor has it
        V->>N: vendor-requests.evt.{id}.rejected (VendorCreateRejected)
    end
    N->>E: the answer
    Note over E: the intent is accepted, or declined with a reason
    E-->>B: intent-decided, the whole intent (every tab of whoever asked)
```

| Subject | Stream | Says |
| --- | --- | --- |
| `vendors.cmd.create` | `VENDORS` | Please add this vendor. |
| `vendors.evt.{vendorId}.created` | `VENDORS` | There's a new vendor. For everyone. |
| `vendor-requests.evt.{requestId}.accepted` / `.rejected` | `VENDOR-REQUESTS` | The answer to one request. For whoever asked. |

- **One id the whole way.** The browser's `Idempotency-Key` is the intent's id, the command's
  `RequestId`, and (if it's a yes) the vendor's id. Asking again at any step is safe.
- **The BFF may say no, and never yes.** Its list can be behind. If the vendor in the way was removed a
  moment ago, the no is wrong, and asking again works. A wrong yes would be worse.
- **The list's version explains; it doesn't decide.** A taken domain is a no whatever they were
  looking at. The version says whether they could have known.
- **The answer and the announcement can arrive in either order.** An intent can be accepted
  before its vendor is on the list.
- **What goes on the stream depends on whether it can change.** (Pat Helland, "Data on the
  Outside versus Data on the Inside".) A decided intent never changes, so it's sent whole. The
  vendor list does, so only its version is sent, and the browser asks for the list. (An intent that's late is
  sent whole too, and it can still change. The browser never lets that undo a decision.)
- **The stream is a convenience.** Nothing is replayed. `subscribed` means "you're live now, look
  again", and a browser that never opens the stream can still find everything out by asking:
  `GET /api/intents/{id}` and `GET /api/vendors`. It ends when you sign out, or when the cookie it was opened
  with expires ([signing in](../guides/sign-in.md)).
- **Everyone's list is a copy, and only VendorManagement decides.** The page has a copy of the BFF's
  copy. The page can hint, the BFF can say an early no, and neither can say yes.
- **The browser makes the id when someone starts filling in the form, not when they click.** So
  however often it's sent (a double-click, a timeout, "Send it again"), it's one request. No reply
  means "it might have arrived", never "it failed".
- **There's no `completed`.** An earlier sketch had it after `accepted`; by the time
  VendorManagement says yes, the vendor exists.

## An answer that waits for a person

```mermaid
sequenceDiagram
    participant W as Worker's browser
    participant M as Manager's browser
    participant E as BFF
    participant C as Catalog
    W->>E: POST /api/intents/propose-item (key: A)
    E-->>W: 201, pending
    E->>C: catalog.cmd.propose (ProposeItem A)
    C->>E: catalog.evt.A.proposed (the item, version 1)
    E-->>M: catalog-changed
    Note over W,C: hours, or days
    M->>E: POST /api/intents/review-item (key: B, approve A)
    E-->>M: 201, pending
    E->>C: catalog.cmd.review (ReviewItem B)
    C->>E: catalog-requests.evt.B.accepted
    C->>E: catalog-requests.evt.A.accepted
    C->>E: catalog.evt.A.approved (the item, version 2)
    E-->>M: intent-decided, B
    E-->>W: intent-decided, A
```

(Everything between the BFF and Catalog goes through NATS: streams `CATALOG` and `CATALOG-REQUESTS`.)

- **Nothing is held open while it waits.** No transaction, no lock, no request: just an intent that's
  still pending and an item that's still proposed.
- **A manager's decision is an intent too.** Two can decide at once. The first one counts, and the
  other is told "It had already been approved."
- **What Catalog announces is the whole item and its version.** Whoever keeps a copy keeps the newest,
  so late or repeated news does no harm.
- **Catalog has a vendor's id, and whether it can be paid.** Nothing else: the name is VendorManagement's to say.

### A no that can turn into a yes

An item can be proposed for a vendor that can't be paid yet. A manager can't approve it until it can.

```mermaid
sequenceDiagram
    participant M as Manager's browser
    participant E as BFF
    participant C as Catalog
    participant V as VendorManagement
    M->>E: approve item A (key: B)
    E->>C: ReviewItem B
    Note over C: no word that the vendor can be paid. Remembers the no
    C->>E: catalog-requests.evt.B.rejected (VendorCannotBePaidYet)
    E-->>M: "We can't pay that vendor yet. The item is still waiting..."
    V->>C: vendors.evt.{id}.payable
    Note over C: keeps its own copy
    M->>E: approve item A (key: C)
    E->>C: ReviewItem C
    C->>E: accepted, B's answer unchanged
```

- **Catalog keeps a copy, and doesn't ask.** Otherwise nothing could be approved while VendorManagement is down.
- **The copy can be old, and that's safe.** A vendor never stops being payable, so being old can only mean a no
  that should have been a yes. It's never a yes that should have been a no.
- **Asking again later is a new request.** The first one keeps its no, even if it's delivered again after the
  vendor can be paid. So the no is an event (`ApprovalRefused`), and the item goes on waiting.

## Paying a vendor, when it's somebody else's system

A vendor needs an account with Accounts Payable. That's another team's HTTP API (here, WireMock: what it
says is in `AccountsPayable/mappings`).

```mermaid
sequenceDiagram
    participant E as BFF
    participant V as VendorManagement
    participant A as Accounts Payable
    E->>V: CreateVendor
    Note over V: saves the vendor and "open an account" together
    V->>E: accepted, and vendors.evt.{id}.created
    Note over E: on the list: "Can't be paid yet"
    loop until there's an answer: after 1s, 5s, 30s, then every minute
        V->>A: PUT /vendor-accounts/{vendorId}
    end
    alt yes
        A-->>V: the account number
        Note over V: saves the number
        V->>E: vendors.evt.{id}.payable (VendorSummary, CanBePaid)
        Note over E: the list moves on a version
    else no (a 4xx)
        A-->>V: refused
        Note over V: to the dead letters, for a person to look at
    end
```

- **Their being down doesn't stop us.** The vendor is there at once. What can't be done with it yet is on
  the page.
- **No reply means "it might have worked".** So it's a `PUT` to our own id for the vendor. We don't find out
  what happened the first time, we ask again, and there's one account either way.
- **No transaction is open during the call.** One message makes the call, and the next saves the answer.
- **The account number stays inside.** Everyone else is told only that the vendor can be paid.
- **It goes from no to yes, and never back.** So an old copy can only be wrong by saying no, and nobody has to
  compare versions.

## Removing a vendor, when no transaction covers it

Only if it has no active items (approved, or waiting for a manager). VendorManagement has the vendor,
and Catalog has the items.

```mermaid
sequenceDiagram
    participant V as VendorManagement
    participant C as Catalog
    Note over V: RemoveVendor arrives. The removal is started, with a reminder in a minute
    V->>C: catalog.cmd.close (CloseVendor)
    alt no active items
        Note over C: closed to new items, in the same decision
        C->>V: catalog.closing.{removalId}.closed
        Note over V: removed. Everyone is told: vendors.evt.{id}.removed
    else it has some
        C->>V: catalog.closing.{removalId}.has-items
        Note over V: not removed
    else no answer in a minute
        Note over V: not removed
        V->>C: catalog.cmd.reopen (ReopenVendor)
    end
```

- **Inside Catalog it's one transaction.** "None active" and "no new ones" are decided together, over
  every event tagged with the vendor. An item proposed at that moment is either counted or refused.
- **Between the services it's a conversation.** Each step is saved before the next message goes, and
  each can be repeated.
- **Undoing is a message too, and can arrive first.** Then Catalog remembers that the removal was called
  off, and the close does nothing when it comes.
- **For a while, the two disagree.** Catalog may be closed for a vendor that isn't removed yet, or won't
  be. The cost is that a new item is refused for a moment. That's what we pay instead of a lock.
- **The same request gets the same answer**, so the noes are remembered too. Otherwise an old request,
  delivered again after a domain is freed, would turn its no into a yes.

## When nobody answers

The BFF saves a reminder along with every intent. When it comes, either there's been an answer or there hasn't.

```mermaid
sequenceDiagram
    participant B as Browser
    participant E as BFF
    participant V as VendorManagement
    B->>E: POST /api/intents/add-vendor (key: A)
    Note over E: saves the intent, the command and a reminder together
    E-->>B: 201, pending
    E-xV: CreateVendor A
    Note over E: two minutes later: still pending
    E-xV: CreateVendor A, exactly the same
    Note over E: two more: still pending. It's late, and that's logged as an error
    E-->>B: intent-changed: "This is taking longer than it should."
    Note over V: somebody fixes it
    V->>E: accepted
    E-->>B: intent-decided
```

- **Asking again is safe** because the same request gets the same answer. If the first one arrived after all,
  there's still one vendor.
- **Late isn't no.** The BFF doesn't decide, so it can't give up for VendorManagement. If it said no, and the
  request was only waiting in NATS, the vendor would turn up anyway.
- **Waiting for a person isn't late.** Once Catalog has announced a proposed item, it can wait for a manager as
  long as it likes. If it was late getting there, it stops being late then.
- **It asks again once, not forever.** NATS keeps a request for a service that's down, so more copies wouldn't
  help. After that it needs a person, which is what the error in the log is for.

## Looking something up in another service

Not everything is a message. A vendor's contact belongs to VendorManagement, which doesn't announce it, so the BFF forwards the
request, with a token. [How that works](../guides/passing-on-who-you-are.md). (What somebody typed when they asked for the vendor is
in their intent, and in the command. That's what they asked for, and not who the contact is now.)

```mermaid
sequenceDiagram
    participant B as Browser
    participant E as BFF
    participant I as Identity provider
    participant V as VendorManagement
    B->>E: GET /api/vendors/{id}/contact (cookie)
    opt the token has expired
        E->>I: refresh token
        I-->>E: a new one, saved in the cookie
    end
    E->>V: the same request (token, and no cookie)
    Note over V: checks the token, then whether you may see it
    V-->>E: the contact, and whether you can change it
    E-->>B: the same answer
```

- **If VendorManagement is down, this fails**, and asking for a vendor doesn't. That's the difference an intent makes.

## Changing a vendor's contact

Only whoever added the vendor can. Reading it is an ordinary request (above), and it says which version of the contact you're
looking at. Changing it is an intent, because it's another service's to decide
([worsted](../plans/2026-12-12-worsted.md)). The version goes in the ask.

```mermaid
sequenceDiagram
    participant B as Browser
    participant E as BFF
    participant N as NATS
    participant V as VendorManagement
    B->>E: POST /api/intents/change-contact (Idempotency-Key, the contact, the version you saw)
    Note over E: in the software center? Whose vendor it is, only VendorManagement knows
    E->>N: vendors.cmd.change-contact (ChangeContact)
    E-->>B: 201, the intent: pending
    N->>V: ChangeContact
    Note over V: answered this one before? The same yes.<br/>Then: is it there, is it yours, is the version still the one you saw?
    alt yes
        V->>N: vendor-requests.evt.{id}.accepted (ContactChangeAccepted)
    else no
        V->>N: vendor-requests.evt.{id}.rejected (ContactChangeRejected)
    end
    N->>E: the answer
    E-->>B: intent-decided (every tab of whoever asked)
```

- **The id is checked before the version.** If the answer is lost and the same request comes again, the version it carries is
  old by then, because the request itself changed it. Checked first, the version would say somebody else had.
- **The version is the contact's own**, not the vendor's. Accounts Payable opening an account changes the vendor, and nobody
  editing the contact should be told it changed.
- **A no doesn't say what the contact is now.** The intent keeps the answer for good, which is no place for a phone number.
  The page asks for the contact again. (The intent does keep the new contact that was asked for: [#41](https://github.com/hypertheory-labs/software-center/issues/41).)
- **Nothing is announced.** The contact never goes on `VENDORS`, for the same reason.

## Who can do what

The identity provider says who you are, and People says what you can do. Nobody is invited: they sign in, and then the admin can see them.

```mermaid
sequenceDiagram
    participant P as Pat's browser
    participant A as The admin's browser
    participant E as BFF
    participant H as People
    participant V as VendorManagement
    P->>E: signs in
    E->>H: people-arrivals.turned-up (PersonTurnedUp)
    Note over H: never heard of Pat, so a newcomer. Nobody needs telling
    E-->>P: in, as a newcomer
    A->>E: GET /api/people
    E->>H: the same request (the admin's token)
    H-->>A: everyone, and each one's version
    A->>E: POST /api/intents/change-role (Pat, Manager, version 1)
    Note over E: the admin? (our copy says so)
    E-->>A: here's what you asked for (pending)
    E->>H: people.cmd.change-role (PEOPLE-COMMANDS)
    Note over H: is it really the admin? Is Pat still at version 1?
    H->>E: people-requests.evt.{id}.accepted
    E-->>A: done
    H->>E: people.evt.{pat}.role (Manager, version 2)
    H->>V: the same
    Note over E,V: each keeps its own copy
    E-->>P: role-changed (only Pat's tabs)
    P->>E: GET /api/user
    E-->>P: a manager. The buttons appear
```

- **If you aren't in the copy, you're a newcomer.** So an empty copy is safe, and only being *late* can do harm.
- **This copy can say yes for too long,** because a role can be taken away. What you asked for while the BFF thought you could, stands.
- **Catalog has no copy.** "May she ask?" is the BFF's question, and "does it happen?" is Catalog's, which is about the item.
- **It's an intent, though one service decides at once.** The admin needs to see later what they asked for
  (`plans/2026-12-05-muslin.md`). If People is down, the admin can still ask, and it waits. Everything else carries on.
- **People remembers what it answered**, yes or no, by the request's id. A role can be changed back, so working it out
  again could give a different answer.
- **The version is in the request too.** An old "make Pat a manager" that turns up late can't undo a newer answer.
- **Names don't stay on a stream.** An arrival has one, and NATS forgets it as soon as People has it. What's announced has only our id.

## Telling the help desk what software there is

The help desk is another team's app, and what we promised it is in [`.norn/published/titles.md`](../.norn/published/titles.md):
one message for each title, on a stream that keeps only the latest. `HelpDeskBridge` keeps that promise. It listens to
what the catalog and the vendors tell everyone, puts the vendor's name in, and nothing else of ours knows it's there.

```mermaid
sequenceDiagram
    participant C as Catalog
    participant V as VendorManagement
    participant H as HelpDeskBridge
    participant D as the help desk
    V->>H: vendors.evt.{vendorId}.created
    Note over H: keeps the vendor's name
    C->>H: catalog.evt.{itemId}.approved
    H->>D: software-center.titles.{itemId}, supported
    C->>H: catalog.evt.{itemId}.retired
    H->>D: software-center.titles.{itemId}, no longer supported
```

- **Either can come first.** The catalog and the vendors are different streams. An item heard before its vendor waits,
  and is told when the name arrives.
- **Proposed and turned-down items are never told.** Only what's approved, and then what's retired.
- **It reads both streams from the start**, so an empty database fills itself again, and tells the help desk everything
  again. The help desk keeps the newest version of each, so that's safe.

## When something crashes

"Saved first, then sent" has to be true at both ends, or a crash in the middle loses a message.

```mermaid
sequenceDiagram
    participant D1 as BFF's database
    participant E as BFF
    participant N as NATS
    participant V as VendorManagement
    participant D2 as its database
    E->>D1: the intent, and the command (outbox), together
    E->>N: the command
    N-->>E: got it
    E->>D1: forget the command
    N->>V: the command
    V->>D2: the command (inbox)
    V-->>N: got it
    V->>D2: the vendor, the answer (outbox), and "handled", together
    V->>N: the answer
```

- **At any arrow, whoever has it has saved it.** After a crash, it carries on from there.
- **It can be sent twice, and that's fine.** A crash after sending and before forgetting sends it again. Same
  id, same answer.
- **It isn't instant.** If a service is killed, it's about a minute before the next one decides it's dead and
  takes over what it had.
- **It's easy to turn off without noticing.** Wolverine's outbox only works for JetStream, so each `Publish` has to
  say which stream. Ours didn't, for a while, and the services listened without an inbox. We killed
  VendorManagement in the middle of 5,000 requests: 1,803 were never answered. Now all of them are. Each
  service has a test (`Crashes.cs`) that fails if a route isn't saved first.
- **The BFF listens without an inbox**, and is still safe: it doesn't say "got it" until it has handled it.

## Every subject

Between the Software Center and the help desk, which is another team's, the subjects are promises: ours in [`.norn/published/titles.md`](../.norn/published/titles.md), and theirs in [`issues.md`](../.norn/externals/raw.githubusercontent.com/hypertheory-labs/help-desk/issues.md), which we adopted.

| Subject | Stream | From | To |
| --- | --- | --- | --- |
| `vendors.cmd.create` / `.remove` / `.change-contact` | `VENDOR-COMMANDS` | BFF | VendorManagement |
| `vendors.evt.{vendorId}.created` | `VENDORS` | VendorManagement | BFF, HelpDeskBridge |
| `vendors.evt.{vendorId}.removed` | `VENDORS` | VendorManagement | BFF |
| `vendors.evt.{vendorId}.payable` | `VENDORS` | VendorManagement | BFF, Catalog |
| `vendor-requests.evt.{requestId}.accepted` / `.rejected` | `VENDOR-REQUESTS` | VendorManagement | BFF |
| `catalog.cmd.propose` / `.review` / `.retire` | `CATALOG-COMMANDS` | BFF | Catalog |
| `catalog.cmd.close` / `.reopen` | `CATALOG-COMMANDS` | VendorManagement | Catalog |
| `catalog.closing.{removalId}.closed` / `.has-items` | `CATALOG` | Catalog | VendorManagement |
| `catalog.evt.{itemId}.proposed` / `.approved` / `.turneddown` / `.retired` | `CATALOG` | Catalog | BFF, HelpDeskBridge |
| `catalog-requests.evt.{requestId}.accepted` / `.rejected` | `CATALOG-REQUESTS` | Catalog | BFF |
| `people-arrivals.turned-up` | `PEOPLE-ARRIVALS` | BFF | People |
| `people.cmd.change-role` | `PEOPLE-COMMANDS` | BFF | People |
| `people.evt.{personId}.role` | `PEOPLE` | People | BFF, VendorManagement |
| `people-requests.evt.{requestId}.accepted` / `.rejected` | `PEOPLE-REQUESTS` | People | BFF |
| `software-center.titles.{itemId}` | `SOFTWARE-CENTER-TITLES` | HelpDeskBridge | the help desk |

`cmd` asks for something, `evt` says what happened, and `closing` is the two services talking about one removal.

A command is for one service, so it's on a stream of its own, a work queue. NATS won't let anybody else read it, and it
forgets it as soon as that service has it. That's when it's saved, not when it's answered: killed with 3,000 in its inbox,
Catalog answered every one about a minute after it came back, and NATS had none of them by then. Everything else is kept for good.

The subjects are set up in each service's `Program.cs`, and [`Check.cs`](../guides/Check.cs) fails the build if this page says something else.

It can't see `Waiting`, which listens to what the catalog tells everyone without using Wolverine, and which none of the others know about. That's
[on purpose](../guides/too-much.md), and it's the one to remember if a subject ever changes its name.

## What runs

NATS streams are shared, like the databases, so no service makes them. `nats-streams` does, from the files in
`nats-data/streams`, and stops. Then the services start in any order. A request made before the service it's
for has ever run is kept by NATS, and answered when it does.

```mermaid
flowchart LR
    bff --> frontend
    bff --> identity
    bff --> nats
    bff -->|forwards| vendors
    bff --> bffdb["bff-db"]
    streams["nats-streams"] -.->|makes the streams, then stops| nats
    bff -->|forwards| people
    vendors --> nats
    vendors --> software
    vendors --> payables["accounts-payable"]
    vendors -->|its public keys| identity
    catalog --> nats
    catalog --> catalogdb["catalog-db"]
    people --> nats
    people --> peopledb["people-db"]
    people -->|its public keys| identity
    bffdb --> postgres
    software --> postgres
    catalogdb --> postgres
    peopledb --> postgres
    bridge["help-desk-bridge"] --> nats
    bridge --> bridgedb["help-desk-bridge-db"]
    bridgedb --> postgres
```

`critterwatch` isn't in the picture. The five services tell it what they're doing, and it asks them things, over HTTP, and nobody
waits for it. If it's down, the services carry on, and what they'd have told it is lost. It has a database of its own too.

Nor is `waiting`. It only needs `nats`, and it starts without it.
