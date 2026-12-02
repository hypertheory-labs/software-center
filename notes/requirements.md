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

  
## Thoughts of where this belongs 

As we said earlier, this is a *lot* for a so-called "Bff". The biggest argument I can see for having this in another process is that any *other* BFF would be either a superset or subset of the intents. 

So, maybe it *is* an orchestration layer. 

Part of my original thinking here was addressing some of the things we lost when we lost server-side web applications (PHP, Rails, Web Forms, MVC, whatever) which is that sort of user-centered orchestration. I think I like what we have here much better, tbh. 

I think another thing that happens - and I feel this here, too - you kind of turn the UI into a new monolith. I was always thinking with the frontend here it was a tool for SoftwareCenter folks *and* for just everyday employees. Employees would use this to create issues with software, maybe make a request for unlisted software, etc. So a frontend app that is really at least a couple apps. 

What if that app (the employee facing app) was another app - maybe even React or Vue -  I don't think in that case the intents would be in common, which does make it more "bff" feeling?

So, architecturally, would you have on "orchestrator" that has *all* the intentions, and a set of BFF that each use a subset of those? (I do think I'm sold on the bff always having it's own read models/reference data).

Still not too sure on all this yet.
