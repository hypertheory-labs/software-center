---
head: 3e11d2c
---

# The vendors service checks who you are

It works, through the whole app and with a real token: Mary can change the contact of a vendor she added, Sue can only see it,
and Alice gets a 403. Most of the work went as planned. The exception is renewing a token, which had been broken since the BFF
was first built and would have shown up an hour after someone signed in.

## Changed: The token library is told which scheme to use
- where: `SoftwareSolution/Bff.Yarp/Program.cs`
- quote: `options.ChallengeScheme = Scheme.Parse(OpenIdConnectDefaults.AuthenticationScheme));`

**Because (measured):** it renews a token using the default challenge scheme, unless it's told otherwise. Ours is the cookie, so that
`/api` answers 401 and not a redirect. The cookie scheme has no token endpoint, so renewing threw an exception and the browser got a 502.

## Answered: The transform works as it is, apart from the 401
- where: `` roslyn nuget Bff.Yarp . Bff/Yarp/Extensions/Transforms/AddBearerTokenToHeadersTransform# ``

**Answer (measured):** held. Before it was touched, it passed on the right token and left our cookie behind, and it forwarded the request
when it had no token. The 401 is the only change to it.

## Answered: Duende's library gets a new token when the old one expires

**Answer (measured):** disproved as it was configured, and true now. Not with tokens that last a few seconds, as the guess said. Two other ways:
a test of the BFF with an expired token and a stand-in for the provider, and the whole app with the library told to renew two hours
early, so that it renewed on every request. Without the fix, both fail. The mock's renewed token still has the roles.

## Chose: The test of the whole app isn't a lesson
- where: `SoftwareSolution/Walkthrough.Tests/WhoYouAre.cs`
- quote: `Not a lesson, because there's nothing on the page for it yet.`

**Because (Claude, not asked):** the lessons are ideas you can watch happen. When #21 puts the contact on the page, there may be one.
