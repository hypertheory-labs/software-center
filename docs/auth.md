# How auth works here

Written as if you'd said "not getting it, show me how auth works here again?": sign-in, roles,
tokens and the services, in the order a request meets them.

## The four parts, before any code

There are four things in play, and most confusion comes from mixing up which one is answering.

- **The identity provider** (a stand-in during development) knows *who you are*. It has the login
  page, and it issues tokens.
- **The BFF** ("backend for frontend", `Bff.Yarp`) is the only thing the browser talks to. It does
  the signing in, keeps your tokens, and hands the browser a cookie instead.
- **People** is a service that knows *what you can do*: your role, one of Newcomer, Member, Manager
  or Admin.
- **The services** (VendorManagement, Catalog) do the work. They're reached through the BFF, and
  they check the token for themselves.

Hold onto one sentence: the identity provider says who you are, People says what you can do, and the
browser never sees a token. Everything below is that sentence, in code.

```mermaid
sequenceDiagram
    participant B as Browser
    participant F as BFF
    participant I as Identity provider
    participant P as People
    participant S as A service

    Note over B,I: 1. Signing in is leaving
    B->>F: GET /bff/login (a link, not a fetch)
    F->>B: go to the identity provider
    B->>I: sign in on its page
    I->>B: back to the BFF, with a code
    B->>F: the code
    F->>I: swap the code for tokens
    F-->>P: PersonTurnedUp (a message, so People may be down)
    F->>B: a cookie, never the tokens

    Note over B,S: 2–4. Every request after that
    B->>F: a request, with the cookie
    F->>F: throw away the token's role, put on our copy of People's
    F->>F: does the policy allow this role? (else 403)
    F->>S: the request, cookie off, access token on
    S->>S: check the token itself (else 401)
    S->>F: the answer
    F->>B: the answer
```

## 1. Signing in is leaving

The button isn't a fetch. It's a plain link to `/bff/login`, because signing in means going to
someone else's page.

`/bff/login` is the BFF's, and all it does is say "go and prove who you are" in the OpenID Connect
way, which sends the browser to the identity provider.

You sign in there. The identity provider sends you back to the BFF with a code, the BFF swaps the
code for tokens, and keeps them (`SaveTokens` is in `appsettings.Development.json`). What the browser
gets is a cookie, and its settings are the security story in three lines: its name,
`__Host-SoftwareCenter`, pins it to this host; it's sent only over HTTPS; and it's same-site strict,
so a page on another site can't make the browser send it.

One more thing happens on the way back, and it's how People finds out you exist: the BFF announces
you. It's a message, `PersonTurnedUp`, not a call, so if People is down you still get in.

## 2. Every request after that: the cookie, and a role that isn't the token's

From now on the browser sends the cookie, and the BFF knows who you are. When it doesn't, it says
401 rather than redirecting, because the page's code calls with `fetch`, and a fetch can't follow
someone to a login page.

Here's the part people miss. The token may carry a role, and the BFF throws it away. On every
request it looks up your role in its own copy of what People said, and puts that on instead.

Two consequences, both on purpose. Taking someone's role away works on their next request, not their
next sign-in. And someone People has never heard of is a Newcomer. The copy is fed by People's
messages, so it can be a moment behind; for approving software, that's been judged acceptable.

The role is then what the BFF's policies ask about. "Who may do what" is one list of policies, each naming the roles it allows.

A 403 almost always ends here: the role in the BFF's copy isn't one this policy names.

## 3. Going on to a service: the cookie stops, a token goes

When a request is for a service, the BFF passes it on (that's YARP, a reverse proxy). Two things
happen to it on the way: the cookie is taken off, and if the route needs you signed in, your access
token goes on in its place, as a `Bearer` header.

If the token can't be had (it expired and couldn't be renewed), you get a 401 and nothing is sent
on.

## 4. The service checks the token itself

The service doesn't take the BFF's word for it. It checks the token's signature and who it's for: its audience, `software-api`.

The honest weakness: every service accepts tokens "for `software-api`", so one token opens every
service. The passing-on guide says so too. And a service that needs a role keeps its own copy from
People, the same way the BFF does; it never trusts a role in the token either.

## 5. The browser's side, which protects nothing

The page asks "who am I?" at `/api/user` and shows the right things. Its route guard is for showing
the right page; it is not security, and says so.

If you ever find yourself fixing a permission in the frontend, the fix belongs in a policy in the
BFF (section 2) or in the service.

## 6. Signing out is leaving too

A form that posts to `/bff/logout`, not a fetch, because signing out ends at the identity provider
as well.

The BFF signs you out of both the cookie and OpenID Connect, and closes your live updates.

## When something's wrong, where to start

- **Can't sign in at all:** section 1. A Content Security Policy change can break the form post back
  from the identity provider (see the content security policy guide).
- **401:** no cookie, or the token couldn't be renewed: sections 2 and 3.
- **403:** the BFF's copy of your role, against the policy: section 2.
- **A role change didn't take:** People's message hasn't reached the BFF's copy yet: section 2.
- **A service doesn't know who's asking:** the route has no policy, so no token went on: section 3.
