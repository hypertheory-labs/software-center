---
base: f585e24
---

# The vendors service checks who you are

The BFF has a YARP transform that adds your token to a request it forwards, and it has never had a request to forward. It
came from older demos, and nobody knows whether it works here. [#21](https://github.com/hypertheory-labs/software-center/issues/21)
(changing a vendor's contact) will need it: that's an ordinary request, so the BFF can just pass it on, and the vendors service
has to know who's asking.

This is the part before that. The vendors service gets its first HTTP endpoint, one that reads a vendor's contact. The BFF
forwards it with your token, and the service checks the token itself. Writing the contact, with its ETag and idempotency key,
stays #21 and stays Jeff's.

Claude asked the mock identity provider for a token, to see what we'd be passing on. It has `sub`, `aud: software-api` and the roles,
it lasts an hour, and a refresh token comes with it.

## Decision: The first thing forwarded is reading a vendor's contact
- where (new): `SoftwareSolution/VendorManagement/Contacts.cs`
- where: `SoftwareSolution/Bff.Yarp/appsettings.json › ReverseProxy › Routes`

**Because (Claude, not asked):** #21 needs it anyway: you have to see the contact before you can change it, and it's where an ETag
would come from. Today nobody can read a contact at all, because it goes into the vendors service and never comes out. It's
`GET /api/vendors/{id}/contact`, the same path on both sides, so the route has nothing to rewrite.

## Decision: Anyone in the Software Center can see a contact
- where (new): `SoftwareSolution/VendorManagement/Contacts.cs`

**Because (Claude, then Jeff):** it's a person's name, email and phone number, and Alice, who's only browsing, doesn't need it. It
also gives the service a rule of its own to apply. Jeff finds it odd to say what people can do by the roles in their token, and
may move that into the app one day. So the rule is one named policy, which reads the role from the token today, and only the
policy would change.

## Decision: When a rule is a toss-up, take the one that demonstrates more

**Because (Jeff):** these aren't real business rules, they're plausible ones that let us show things. Who can see a contact could be
argued either way.

## Decision: The vendors service checks the token itself
- where: `SoftwareSolution/VendorManagement/Program.cs`
- quote: `app.MapDefaultEndpoints();`

**Because (Claude, not asked):** "Only the owner decides" is already a rule here, and who may see or change a vendor's contact is
part of that. It can't decide on someone else's word. It checks the signature, who issued the token, who it's for and whether
it has expired, with ASP.NET's ordinary JWT bearer authentication. The health checks stay open.

## Decline: Trust the BFF
**Because (Claude, not asked):** the BFF could check you, then send a header saying "this is Mary". That's less code, and it's what
many systems do. But then anything that can reach the service can be Mary.

We do exactly that for messages, though: a command on NATS says who asked, and the service believes it. NATS has no
sign-in yet ([#26](https://github.com/hypertheory-labs/software-center/issues/26)). A token doesn't suit a message, because it
may have expired by the time the message is read. So after this, the HTTP side is checked and the message side isn't. Jeff's
hunch is that the two go together: the more that's trusted to the BFF, the more NATS needs protecting. A guide should show both
choices, and where we landed.

## Decision: The services share one way to turn a `sub` into our id
- where: `` roslyn nuget Bff.Yarp . Bff/Yarp/Extensions/UserId#FromSub(). ``
- quote: `public static Guid FromSub(string sub)`
- where: `` roslyn nuget VendorManagement . VendorManagement/VendorAdded#AddedBy. ``

**Because (Claude, not asked):** a vendor remembers who added it by the BFF's id for them, never their `sub`. The token only has the
`sub`. So the service could check the token perfectly and still not know whether this is the person who added the vendor,
which is the whole rule in #21. The id is worked out from the `sub` and needs no lookup, so the service can work it out too, if
it has the same code.

To show that it works, the answer includes `canChange`: true if you're the person who added this vendor.

The code goes in `ServiceDefaults`, which every service already uses (Jeff agreed). It becomes a rule they all share: change it,
and everyone gets a new id.

## Decline: A User service, for now

**Because (Jeff and Claude):** Jeff had one in mind early on, to keep a map from our ids to `sub`s and perhaps people's preferences, and
these decisions pull that way. Going from a `sub` to our id needs no lookup, though, and if services had to ask for it, nobody
could do anything while it was down. Checking a token doesn't need one either: the identity provider publishes its keys. It
could come later and keep the ids we have. What would change this: wanting to show "added by Mary", the app deciding who's a
manager, a second app, or a new identity provider that gives everyone a new `sub`.

## Decision: No token means a 401, and nothing is forwarded
- where: `` roslyn nuget Bff.Yarp . Bff/Yarp/Extensions/Transforms/AddBearerTokenToHeadersTransform#ApplyAsync(). ``
- quote: `"Could not get access token: {GetUserAccessTokenError} for request path: {RequestPath}. {Error}",`

**Because (Claude, not asked):** today, if it can't get a token, it logs an error and forwards the request without one. The service
would say 401 anyway, but that's relying on every service to be careful. The BFF knows, so it should say so.

## Decline: Read it in the BFF and pass it on ourselves
**Because (Claude, not asked):** an endpoint in the BFF that calls the service with `HttpClient` would work too, and it's the right
thing when the answer needs reshaping or combining. This one needs neither, so it would only be code that copies.

## Decline: Put the contact in the BFF's copy of the vendors
**Because (Claude, not asked):** then there'd be nothing to forward. But the copy is made from messages that stay on a stream for
good, and that's no place for someone's phone number. Nothing but this one screen would want it.

## Decline: A token made for the vendors service
**Because (Claude, not asked):** every token here is for `software-api`, so a token sent to one service would be accepted by another.
With a real provider, each service would have its own audience, and the BFF would ask for a token for the one it's calling. One
audience is enough to show this, and the guide should say what's missing.

## Decision: No page yet

**Because (Claude, not asked):** what it looks like belongs with changing it, in #21. This is proved by tests: the service's own, with
tokens that are wrong in each way that matters; the BFF's, with a stand-in for the service; and one through the whole app, signed
in as Mary and then as Sue. (Jeff was asked if the page could wait, and didn't say.)

## Guess: The transform works as it is, apart from the 401
- where: `` roslyn nuget Bff.Yarp . Bff/Yarp/Extensions/Transforms/AddBearerTokenToHeadersTransform# ``

**Disproved if:** the request reaches the vendors service without the right token, or the transform needs any other change to get
it there.

## Guess: Duende's library gets a new token when the old one expires
- where: `SoftwareSolution/Bff.Yarp/Program.cs`
- quote: `builder.Services.AddOpenIdConnectAccessTokenManagement();`

The cookie can last two weeks, and the token lasts an hour, so this happens to anyone who leaves the page open over lunch.

**Disproved if:** with tokens that last a few seconds, someone who's still signed in gets a 401. (The mock gives us a refresh token
without being asked. Jeff thinks this is right too, but hasn't looked in a long time. Many real providers only do if you ask for the `offline_access` scope, which we don't.)
