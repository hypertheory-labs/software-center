# How do people sign in and out?

The browser never has a token. The BFF signs you in with the identity provider (OpenID Connect, with a code and PKCE),
keeps the tokens, and gives the browser a cookie that script can't read. After that, everything the page asks for goes to
the BFF, with the cookie.

Why not tokens in the browser? Any script that gets into the page can take a token and use it from somewhere else, for as
long as it lasts. It can't take an `HttpOnly` cookie. It can still act as you while the page is open, which is a different
problem (see the end).

## The cookie

[`Auth.cs`](../../SoftwareSolution/Bff.Yarp/Extensions/Auth.cs)

```csharp
                    // "__Host-" is a rule browsers keep: only this exact host can set it, and only over https.
                    options.Cookie.Name = "__Host-SoftwareCenter";
                    options.Cookie.SameSite = SameSiteMode.Strict;
                    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
```

`HttpOnly` is the default, so it isn't there. The contents are encrypted, and only the BFF can read them.

`Strict` means the browser leaves the cookie off any request another *site* starts, even when you click a link to us in an
email. That would be a nuisance for pages made on the server. Here the first page is the same for everyone, and by the time
it asks who you are, it's our own page asking.

## Signing in is a link

[`login-state.ts`](../../SoftwareSolution/frontend/src/app/areas/auth/widgets/login-state.ts)

```html
      <a class="btn btn-primary btn-sm" href="/bff/login">Login</a>
```

[`GetLogin.cs`](../../SoftwareSolution/Bff.Yarp/Endpoints/User/Operations/GetLogin.cs)

```csharp
    public static ChallengeHttpResult Handle(string? returnUrl, HttpContext context) =>
        TypedResults.Challenge(
            new AuthenticationProperties { RedirectUri = context.BuildRedirectUrl(returnUrl) },
            [OpenIdConnectDefaults.AuthenticationScheme]);
```

You're leaving the page, so it's a link and not a `fetch`. A `fetch` would have to follow the redirect to the identity
provider's login page, and most providers don't allow that from another origin.

`BuildRedirectUrl` only accepts a path. Anyone can write a link to `/bff/login`, and if it could name another site, our
sign-in would deliver people there.

## Who am I?

The page asks `GET /api/user`, which always answers 200 and says whether you're signed in, and your role. The page uses
it to decide what to *show*. What you're *allowed* to do is decided by the BFF's policies
([`Policies.cs`](../../SoftwareSolution/Bff.Yarp/Extensions/Policies.cs)), every time you ask.

If you aren't signed in, everything else under `/api` answers 401 and not a redirect, because a `fetch` can't do anything
useful with a login page:

[`Auth.cs`](../../SoftwareSolution/Bff.Yarp/Extensions/Auth.cs)

```csharp
                    options.Events.OnRedirectToLogin = context =>
                    {
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        return Task.CompletedTask;
                    };
```

## What can I do?

The identity provider says who you are. What you can do is for the app to say, and the `People` service does. When you sign in,
the BFF tells it, with a message. If it's never heard of you, you're a newcomer, until the admin says otherwise.

The BFF keeps a copy of everyone's role, and looks you up on every request:

[`Roles.cs`](../../SoftwareSolution/Bff.Yarp/People/Roles.cs)

```csharp
        var known = await session.LoadAsync<PersonRole>(principal.Id());
        var role = new Claim(Claim, (known?.Role ?? Role.Newcomer).ToString());
        // A new one, because this can be called more than once for a request.
        return new ClaimsPrincipal(new ClaimsIdentity(
            [.. identity.Claims.Where(c => c.Type != Claim), role], identity.AuthenticationType, identity.NameClaimType, Claim));
```

So a role that's taken away is gone on your next request, and your page finds out by itself. If it were in the token, or the
cookie, it would last until you signed in again. A role that *is* in the token is thrown away.

What we pay is a look in the database for each request, and a copy that can be a moment behind. If the admin takes your role away
as you click, the click may count.

## Signing out is a form

[`login-state.ts`](../../SoftwareSolution/frontend/src/app/areas/auth/widgets/login-state.ts)

```html
      <form method="post" action="/bff/logout">
        <button class="btn btn-error btn-sm">Log Out {{ store.userName() }}</button>
      </form>
```

[`PostLogout.cs`](../../SoftwareSolution/Bff.Yarp/Endpoints/User/Operations/PostLogout.cs)

```csharp
        if (user.Identity is not { IsAuthenticated: true }) return TypedResults.LocalRedirect("/");

        streams.End(user.Id());
        return TypedResults.SignOut(new AuthenticationProperties { RedirectUri = "/" },
            [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme]);
```

It changes something, so it's a POST. If it were a GET, any link to it would sign you out. It's a form and not a `fetch` for
the same reason signing in is a link: it finishes at the identity provider, which has to sign you out too. Otherwise the next
person to click Login might be you again.

`streams.End` closes your open event streams. Who you are is checked when a stream opens, so without this, your other tabs
would go on hearing your news. They reconnect by themselves, get a 401, and find out. A stream also ends when the cookie it
was opened with expires.

## Do we need antiforgery tokens?

Not for what's here. It's worth knowing why, because `SameSite=Strict` isn't the whole answer.

A *site* is wider than it sounds: the scheme and the registrable domain. `software.company.com` and `old-wiki.company.com` are
the same site, and so is every port on `https://localhost`. A form on the old wiki that posts to us brings the cookie with it.

- **Signing out:** all a neighbour can do is sign you out.
- **Asking for things:** every POST under `/api/intents` needs an `Idempotency-Key` header. A form can't send one. Script on
  another origin can try, but the browser asks us first, and we don't allow any.

So the rule is: **anything that matters needs a header a form can't send.** If we ever have a POST that matters and can't ask
for one, it needs an antiforgery token, or a check that the browser's `Sec-Fetch-Site` header says `same-origin`.

## What this doesn't do

- **It doesn't stop script that gets into our page.** It can't take the cookie, but it can ask for things as you. An
  antiforgery token wouldn't help, because the script can read that too. A [Content Security Policy](content-security-policy.md) does.
- **It doesn't stop somebody who has left.** Taking away their role doesn't sign them out. Ending the account is the identity
  provider's job, and our cookie would go on working until it expires.
- **There's one admin.** It's the person named in a setting, and nobody can make another
  ([#30](https://github.com/hypertheory-labs/software-center/issues/30)).
- **It isn't ready for two BFFs.** They would have to share the keys that encrypt the cookie, and signing out only closes the
  streams in the process that hears it ([#27](https://github.com/hypertheory-labs/software-center/issues/27)).

## What we didn't do

- **Duende's BFF library.** It does all of this and more. It
  [needs a licence for production](https://docs.duendesoftware.com/general/licensing/), and we'd rather not build class
  material on something people have to buy. For a real system, look at it first. We're watching it: when we need something it
  does best, we'll add it, and a plan will say why.
- **Make you sign in before the page loads.** It works better as a demonstration when you can see the steps
  ([#31](https://github.com/hypertheory-labs/software-center/issues/31)).

Most of this was built before we wrote plans, so the reasons are here. Why the app decides what you can do is in
[nankeen](../../plans/2026-12-04-nankeen.md), and the plan for guides is [hopsack](../../plans/2026-12-03-hopsack.md).
