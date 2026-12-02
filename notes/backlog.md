# Backlog

Known gaps and ideas, until they're issues.

## Next

1. A look from someone who knows the Critter Stack well ([start-here.md](start-here.md)).
2. A review of the tests. A *few* should put a message into NATS and read what comes back: the specs hand commands to
   Wolverine, so a wrong subject on the way in isn't caught. VendorManagement could also be a plain Wolverine host, not
   ASP.NET.
3. A seeder that *asks* for things, with fixed ids, so running it twice does no harm.
4. OpenAPI for the BFF.
5. A message that changes shape while old ones are still in the stream.
6. Perhaps "Issues", from [requirements.md](requirements.md).

## Not right yet

- `/bff/logout` is a GET, and shouldn't be: it changes something. (Login is fine as one.)
- A request the BFF never got is only in the page's memory, so a reload loses it. Keeping it in `sessionStorage` would
  fix it. (`ng serve` reloads the page when the BFF comes back, which looks like a bug and isn't ours.)
- Nothing stops the same item being proposed twice.
- Accounts Payable isn't told when a vendor is removed, so its account stays open. And if it refuses a vendor, only the
  dead letters know: the page says "Can't be paid yet" forever.
- An open event stream outlives signing out in another tab, or the cookie expiring. It's only checked when it opens.
- The frontend has no unit tests, and no test runner installed.
- Retiring an item is an intent, and probably shouldn't be. Changing a vendor's contact isn't built, and shouldn't be one.

## Ideas

- **A second app, with its own BFF**, for every employee: report a problem with some software, or ask for something that isn't
  in the catalog. A manager deals with it in this one, and the answer finds its way back. Not necessarily Angular. Two
  BFFs would show what they really have in common, which is what we'd need to know before making a library.
- **One list of everything you've asked for, in every app.** A service that only listens
  ([guide.md](guide.md#where-intents-live)). To settle first: is it a person's list, or the list for the thing they share?
- **Auth for NATS.** Permissions are per subject, so "only the owner decides" could be enforced: only VendorManagement
  may publish `vendors.evt.>`. Users in `nats-data/nats.conf` replace the one Aspire passes as flags, so its connection
  strings stop working and each service needs its own.
- **More than one BFF process.** Send `BrowserEvent`s to all of them over a plain NATS subject. The transport to the
  browser doesn't matter to this: WebSockets would need it too.
- **An ADMIN role**, for when the only person who may do something has left. And an override: two managers approve
  removing a vendor another manager added.
- **Requiring sign-in on the YARP `frontend` route.** Unauthenticated is a 401 everywhere now (`Auth.cs`), so pages would
  need to redirect while `/api` keeps the 401. When we tried, it looped. An untested guess: the cookie is
  `SameSite=Strict`, and sign-in ends with a cross-site POST, so the next page load doesn't send it.
