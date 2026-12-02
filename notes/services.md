# How the services talk

## Adding a vendor

A manager doesn't create a vendor. They ask for one, and the BFF keeps track of the asking.

```mermaid
sequenceDiagram
    participant B as Browser
    participant E as BFF
    participant N as NATS
    participant V as VendorManagement
    B->>E: POST /api/intents/add-vendor (Idempotency-Key: id)
    Note over E: saves the intent and the command together
    E-->>B: 201, Location: /api/intents/{id}, pending
    E->>N: vendors.cmd.create (CreateVendor)
    N->>V: CreateVendor
    Note over V: one vendor per web domain
    alt nobody has the domain
        V->>N: vendor-requests.evt.{id}.accepted (VendorCreateAccepted)
        V->>N: vendors.evt.{vendorId}.created (VendorSummary)
    else another vendor has it
        V->>N: vendor-requests.evt.{id}.rejected (VendorCreateRejected)
    end
    N->>E: the answer
    Note over E: the intent is accepted, or declined with a reason
    B->>E: GET /api/intents/{id}
```

| Subject | Stream | Says |
| --- | --- | --- |
| `vendors.cmd.create` | `VENDORS` | Please add this vendor. |
| `vendors.evt.{vendorId}.created` | `VENDORS` | There's a new vendor. For everyone. |
| `vendor-requests.evt.{requestId}.accepted` / `.rejected` | `VENDOR-REQUESTS` | The answer to one request. For whoever asked. |

- **One id the whole way.** The browser's `Idempotency-Key` is the intent's id, the command's
  `RequestId`, and (if it's a yes) the vendor's id. Asking again at any step is safe.
- **There's no `completed`.** An earlier sketch had it after `accepted`; by the time
  VendorManagement says yes, the vendor exists.

## What runs

```mermaid
flowchart LR
    bff --> frontend
    bff --> identity
    bff --> nats
    bff --> bffdb["bff-db"]
    vendors --> nats
    vendors --> software
    bffdb --> postgres
    software --> postgres
```
