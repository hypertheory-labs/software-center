---
base: ac42571
---

# The auth doc, grounded passage by passage

`docs/auth.md` was a walkthrough, with the code it talks about anchored inside it. Phoropter's kasuri
made docs product: they hold no anchors, and a plan grounds them from outside. This is that plan for
the auth doc. Each entry anchors at a passage and at what makes it true, so when the code moves,
`phoropter affected` names the passage, and when the doc changes without a plan, it shows as
unplanned on a file plans are anchored in.

## Decision: The doc says signing in is a link, not a fetch
- where: `docs/auth.md › 1. Signing in is leaving`
- quote: `It's a plain link to`
- where: `SoftwareSolution/frontend/src/app/areas/auth/widgets/login-state.ts`
- quote: `<a class="btn btn-primary btn-sm" href="/bff/login">Login</a>`
- where: `SoftwareSolution/Bff.Yarp/Endpoints/User/Operations/GetLogin.cs`
- quote: `[OpenIdConnectDefaults.AuthenticationScheme]);`

**Because (Claude, from the walkthrough's excerpts):** signing in means going to the identity
provider's page, and `/bff/login` only challenges with OpenID Connect.

## Decision: The doc says the cookie's settings are the security story
- where: `docs/auth.md › 1. Signing in is leaving`
- quote: `` `__Host-SoftwareCenter`, pins it to this host ``
- where: `SoftwareSolution/Bff.Yarp/Extensions/Auth.cs`
- quote: `options.Cookie.SameSite = SameSiteMode.Strict;`

**Because (Claude, read in `Auth.cs`):** its name, same-site strict and secure always are the three
lines. The walkthrough anchored only the name; the doc now says all three.

## Decision: The doc says People hears of you by a message, not a call
- where: `docs/auth.md › 1. Signing in is leaving`
- quote: `` It's a message, `PersonTurnedUp`, not a call ``
- where: `SoftwareSolution/Bff.Yarp/Extensions/Auth.cs`
- quote: `.PublishAsync(new PersonTurnedUp(sub, context.Principal.FindFirst("name")?.Value ?? sub));`

**Because (Claude, from the walkthrough's excerpts):** a sign-in doesn't wait on People.

## Decision: The doc says the BFF answers 401, not a redirect, and replaces the token's role with its copy of People's
- where: `docs/auth.md › 2. Every request after that: the cookie, and a role that isn't the token's`
- quote: `it says
401 rather than redirecting`
- where: `SoftwareSolution/Bff.Yarp/Extensions/Auth.cs`
- quote: `context.Response.StatusCode = StatusCodes.Status401Unauthorized;`
- where: `SoftwareSolution/Bff.Yarp/People/Roles.cs`
- quote: `[.. identity.Claims.Where(c => c.Type != Claim), role], identity.AuthenticationType, identity.NameClaimType, Claim));`
- where: `SoftwareSolution/Bff.Yarp/Extensions/Policies.cs`
- quote: `.AddPolicy(ChangesRoles, policy => policy.RequireClaim(RoleFromOurCopy.Claim, nameof(Role.Admin)))`

**Because (Claude, from the walkthrough's excerpts):** the page calls with `fetch`, which can't follow
a redirect to a login page; and a role taken away works on the next request.

## Decision: The doc says the cookie stops at the BFF and a token goes on
- where: `docs/auth.md › 3. Going on to a service: the cookie stops, a token goes`
- quote: `the cookie is taken off`
- where: `SoftwareSolution/Bff.Yarp/Extensions/Yarp.cs`
- quote: `builderContext.RequestTransforms.Add(new RequestHeaderRemoveTransform("Cookie"));`
- where: `SoftwareSolution/Bff.Yarp/Extensions/Transforms/AddBearerTokenToHeadersTransform.cs`
- quote: `new AuthenticationHeaderValue("Bearer", accessToken.Token.AccessToken);`

**Because (Claude, from the walkthrough's excerpts):** the browser never sees a token.

## Decision: The doc says each service checks the token itself, and one audience opens them all
- where: `docs/auth.md › 4. The service checks the token itself`
- quote: `every service accepts tokens`
- where: `SoftwareSolution/VendorManagement/Program.cs`
- quote: `builder.Services.AddAuthentication().AddJwtBearer();`
- where: `SoftwareSolution/VendorManagement/appsettings.json`
- quote: `"ValidAudience": "software-api",`

**Because (Claude, from the walkthrough's excerpts):** the weakness is said, as the passing-on guide
says it.

## Decision: The doc says the browser's guard protects nothing
- where: `docs/auth.md › 5. The browser's side, which protects nothing`
- quote: `it is not security, and says so.`
- where: `SoftwareSolution/frontend/src/app/areas/auth/signed-in-guard.ts`
- quote: `/** Signed in, or back to the start. It's for showing the right page: the BFF does the protecting. */`

**Because (Claude, from the walkthrough's excerpts):** a permission fixed in the frontend belongs in a
BFF policy or the service.

## Decision: The doc says signing out is a form, and ends both sign-ins and the live updates
- where: `docs/auth.md › 6. Signing out is leaving too`
- quote: `` A form that posts to `/bff/logout` ``
- where: `SoftwareSolution/frontend/src/app/areas/auth/widgets/login-state.ts`
- quote: `<form method="post" action="/bff/logout">`
- where: `SoftwareSolution/Bff.Yarp/Endpoints/User/Operations/PostLogout.cs`
- quote: `streams.End(user.Id());`

**Because (Claude, read in `PostLogout.cs`):** it signs out of the cookie and OpenID Connect, and ends
the browser's stream.

## Guess: The doc moves with the code without being rewritten
**Disproved if:** the next change to auth's code leaves `phoropter affected` naming a passage whose
doc nobody updates, or the doc is edited without a plan and nobody notices.
