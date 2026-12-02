

## Creating Vendors 

Bff sends `vendors.cmd.create` with `CreateVendor`

Vendors response with:

`vendor-requests.evt.{id}.accepted` with `VendorCreateAccepted`

- or -

`vendor-requests.evt.{id}.rejected` with `VendorCreatRejected`



```
vendors.cmd.create                        # carries requestId in payload/header
vendor-requests.evt.<requestId>.accepted
vendor-requests.evt.<requestId>.rejected
vendor-requests.evt.<requestId>.completed # payload includes the new vendorId
vendors.evt.<vendorId>.created
```


```mermaid
flowchart LR
    resource0["bff"]
    resource1["frontend"]
    resource2["frontend-installer"]
    resource3["identity"]
    resource4["nats"]
    resource5["postgres"]
    resource6["software"]
    resource7["vendors"]
    resource0 --> resource1
    resource0 --> resource3
    resource0 --> resource4
    resource0 --> resource7
    resource1 --> resource2
    resource2 --> resource1
    resource6 --> resource5
    resource7 --> resource4
    resource7 --> resource6
```