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
- **The BFF may say no, and never yes.** Its list can be behind, but vendors are only ever
  added, so one that's on it exists. If vendors can ever be removed or change address, that
  stops being true and the BFF's no becomes a guess.
- **The list's version explains; it doesn't decide.** A taken domain is a no whatever they were
  looking at. The version says whether they could have known.
- **The answer and the announcement can arrive in either order.** An intent can be accepted
  before its vendor is on the list.
- **What goes on the stream depends on whether it can change.** (Pat Helland, "Data on the
  Outside versus Data on the Inside".) A decided intent never changes, so it's sent whole. The
  vendor list does, so only its version is sent, and the browser asks for the list.
- **The stream is a convenience.** Nothing is replayed. `subscribed` means "you're live now, look
  again", and a browser that never opens the stream can still find everything out by asking:
  `GET /api/intents/{id}` and `GET /api/vendors`.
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
- **Catalog has a vendor's id and nothing else about it.** The name is VendorManagement's to say.

## What runs

```mermaid
flowchart LR
    bff --> frontend
    bff --> identity
    bff --> nats
    bff --> bffdb["bff-db"]
    vendors --> nats
    vendors --> software
    catalog --> nats
    catalog --> catalogdb["catalog-db"]
    bffdb --> postgres
    software --> postgres
    catalogdb --> postgres
```
