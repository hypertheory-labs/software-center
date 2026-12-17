---
at: 97d1183
---

# Who you are, and what you can do

**View (Claude, from the plans, the guides and the code, not yet read by Jeff):** the
identity provider says who you are, and People says what you can do. The browser never
holds a token: the BFF keeps the tokens, gives the browser a cookie, and on every request
replaces any role in the token with the role from its own copy of People. A service that's
asked directly checks the token itself, and the one that needs a role keeps its own copy.
A message says who asked, and nothing checks it.

Read this when there's a defect with signing in, signing out, a role, a 401 or 403, or a
service that doesn't know who's asking. Start with the decision closest to the symptom.
Under each one, "reaches" says which files it lives in now.

How sure we are: the shape, very. It's two guides, checked by `guides/Check.cs` on every
build, and plans whose guesses were measured. The weak places are the ones the guides
already admit: copies of roles can be late in both directions, messages aren't checked,
and one token opens every service.

Evidence wanted: a defect that was found by starting here, or one this view would have
sent you the wrong way for.

What it's for: finding your way in when something's wrong. It's mostly what the two guides
already say, arranged by decision instead of by question, so it may never graduate. The
guides are the graduated form.

- `guides/sign-in.md`
    How the browser signs in and out: the cookie, the link, "who am I", the form.
- `guides/passing-on-who-you-are.md`
    How a service knows who's asking: a token for a request, a name in a message.
- `plans/2026-12-04-nankeen.md › A service called People, that knows who's who and what they can do`
    Where roles come from.
- `plans/2026-12-04-nankeen.md › You have one role, and there are four`
- `plans/2026-12-04-nankeen.md › The roles come out of the token, and the login page is just names`
    It fixed the weakness the sign-in guide used to admit, that a role taken away lasted
    until you signed in again.
- `plans/2026-12-04-nankeen.md › The BFF and VendorManagement keep a copy, and Catalog doesn't`
    "May she ask?" is the BFF's, "does it happen?" is Catalog's, and Catalog doesn't ask
    about her at all.
    Against: "the only way that being wrong is dangerous is being late," but an approval
    that gets in before the news stands (the next decision in nankeen), so a late copy can
    say yes too long. Decided as acceptable for approving software, and no further.
- `SoftwareSolution/Bff.Yarp/People/Roles.cs`
    quote: `[.. identity.Claims.Where(c => c.Type != Claim), role], identity.AuthenticationType, identity.NameClaimType, Claim));`
    The line that throws away a role from the token and puts on ours. If a role looks
    wrong in the BFF, it's here or in the copy behind it.
- `plans/2026-12-04-nankeen.md › The first admin is named in a setting`
- `plans/2026-12-05-muslin.md › The BFF says an early no to anyone who isn't the admin`
    Changing a role is an intent. The BFF may say no early, and People decides.
- `plans/2026-12-03-calamanco.md › The vendors service checks the token itself`
    Against: one token opens every service, since they're all for `software-api`. The
    passing-on guide says so under "What this doesn't do".
- `plans/2026-12-03-calamanco.md › No token means a 401, and nothing is forwarded`
- `plans/2026-12-03-organdie.md › Forms may go to us and to the identity provider`
    Why signing in can break on a Content Security Policy change.
- `plans/2026-12-04-jaconet.md › Who the people are is in one file`
    The stand-in identity provider's people, for the app and the tests.
- `plans/2026-12-04-buckram.md › The browser tests get an identity provider of their own`
