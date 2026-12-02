# Requirements 


These are pretty much made up. We can change them if they will serve the demo better, or whatever. 

## Vendor 

Members of the SoftwareCenter and Manager roles can add vendors. 

The vendor is immutable except for the point of contact. The user that added the vendor can change the POC. 

A vendor can be "removed" only if they have no active catalog items. 


## Catalog 

Members of the SoftwareCenter role can add items to a vendor's catalog.

We can make the model look like whatever here - no real thoughts.

Should be immutable. New versions of a catalog item are new entities. 

Catalog items can be retired by a manager. 

I've thought about making this a bit of a saga - a softwarecenter worker adds a catalog item, but it doesn't show up until a manager approves it? Something like that. 


## Issues 

Any auth'd employee can file an issue for a catalog item. Maybe something like the manager that "owns" the vendor sees this issue and can resolve it, and the same with the softwarecenter worker that added the catalog item (unless they are the same) 


## UI 

What the user can see/do is based on their roles. (the /api/user gives the roles (did I rename that from /bff/user? if not, we should)) 

So, route guards, etc. 

Use NGRX Signal Store (always provide at routes or globally, I don't like `@Service()` or `@Injectable(...)`)

I have an errors store, but there is no UI for it. 

Prefer using Signal Forms wherever there are forms. 


## Nice to Haves? 

Just some thoughts as this takes shape:

- Some real "integration" tests - I know the Aspire thing has an integration test project, I've never used Playwright in C# - would those in combination (and maybe with some Bobcat love) work for automating the browser? 
- Trying to think of something we can add - maybe using WireMock (there is an Aspire integration, the "WebApi300" project has an example, I think)
  - Something that is just "pass-through" - the frontend (Angular) makes a request for "/api/something", and Yarp just forwards it. (Maybe test the exchange cookie for token?)
  - *Maybe* a fake (WireMock again?) RPC call from VendorManagement to an internal (other team) API to set up Accounts Payable for the new vendor or something?
