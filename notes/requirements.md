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

- TODO: Fix the codegen stuff for wolverine/marten 
- - https://wolverinefx.io/guide/codegen.html#optimized-workflow
- - https://wolverinefx.io/guide/codegen.html#recommended-pattern-dev-time-only 
  - I have also done it in the past with a conditional package in the csproj for the runtime compilation stuff, and a `#IF Debug` or something around it. But the approach above is probably enough?
- TODO: Transactional outbox/inboxes 
- MAYBE: OpenApi for BFF (Scalar in Aspire?)
- MAYBE: Headless for VendorManagement and Catalog, etc. https://wolverinefx.io/guide/configuration.html#headless-applications 
- MAYBE: Create a "seeded" images for the Aspire postgres databases - some vendors, some items in the catalog, etc. (Just better demo...)
  
  
## Questions for review 

- Do you think having the shared messages in each feature in a class library is a good pattern, or, since this is one "app", having them all in one class library in "shared" or something?
- - I think something like dotnet-affected in a github action would like this better, but open to whatever you've seen done. 
- Is there anything else distributed messaging pattern wise we should/could work into this without making it too much a grab-bag of demos? 
