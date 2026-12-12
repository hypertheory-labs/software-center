# How does a service know who's asking?

Two ways, depending on how it's asked:

- **An ordinary request** comes with a token, and the service checks it. The BFF forwards the request with YARP and adds the
  token of whoever is signed in. The browser never sees the token ([signing in](sign-in.md)).
- **A message** says who asked, and the service believes it.

Reading a vendor's contact is an ordinary request. The vendors service owns the answer, and nobody else is told it.

## The BFF adds the token

[`appsettings.json`](../../SoftwareSolution/Bff.Yarp/appsettings.json)

```json
      "vendor-contacts": {
        "ClusterId": "vendors",
        "AuthorizationPolicy": "Default",
        "Match": {
          "Path": "/api/vendors/{id}/contact"
        }
      },
```

`Default` means you have to be signed in. A route with a policy also gets this, on every request:

[`AddBearerTokenToHeadersTransform.cs`](../../SoftwareSolution/Bff.Yarp/Extensions/Transforms/AddBearerTokenToHeadersTransform.cs)

```csharp
        context.ProxyRequest.Headers.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken.Token.AccessToken);
```

Our cookie is taken off first, because no other service has any use for it. If there's no token to add, the answer is a 401
and the request isn't forwarded.

## Tokens run out before cookies do

A token from our identity provider lasts an hour, and the cookie can last two weeks. So the BFF has to get new tokens while
you're still signed in. Duende's `AccessTokenManagement` (which is open source) does that, with the refresh token, and saves
the new one in your cookie.

[`Program.cs`](../../SoftwareSolution/Bff.Yarp/Program.cs)

```csharp
// It renews a token with whichever scheme challenges by default, and ours is the cookie (Auth.cs), which can't.
builder.Services.AddOpenIdConnectAccessTokenManagement(options =>
    options.ChallengeScheme = Scheme.Parse(OpenIdConnectDefaults.AuthenticationScheme));
```

**Without that option everything works, for an hour.** Then it's a 502. So test it with an expired token
([`ForwardingToVendors.cs`](../../SoftwareSolution/Bff.Yarp.Tests/ForwardingToVendors.cs)). With a real provider, check that you
get a refresh token at all. Many only give you one if you ask for the `offline_access` scope, and our fake one doesn't care.

## The service checks it

The BFF has already checked who you are. The service checks anyway, because it's the one that decides, and anything that can
reach it could claim to be the BFF.

[`Program.cs`](../../SoftwareSolution/VendorManagement/Program.cs)

```csharp
builder.Services.AddAuthentication().AddJwtBearer();
```

`AddJwtBearer` gets the identity provider's public keys by itself, and checks who signed the token, who issued it, who it's for,
and whether it has expired. It doesn't have to ask anyone about each request.

The token says who's asking, and not what they can do. That's for [People](sign-in.md#what-can-i-do) to say, and this service keeps its own
copy, because the request came to it and it's the one that answers:

[`Contacts.cs`](../../SoftwareSolution/VendorManagement/Contacts.cs)

```csharp
        await session.LoadAsync<PersonRole>(user.Id(), cancellation) is { Role: Role.Member or Role.Manager }
```

## Is this the person who added the vendor?

Messages never carry someone's `sub`, because other services keep them. They carry our own id, which is worked out from the
`sub`. A token has the `sub`. So a service can tell that the two are the same person by working it out again:

[`Contacts.cs`](../../SoftwareSolution/VendorManagement/Contacts.cs)

```csharp
        return new VendorContact(vendor.Poc, CanChange: vendor.AddedBy == user.Id(), vendor.ContactVersion);
```

`Id()` is in [`UserId.cs`](../../SoftwareSolution/ServiceDefaults/UserId.cs), and every service has it.

## What this doesn't do

- **Messages aren't checked.** Anything that can reach NATS can send a command and say Mary asked. A token isn't the answer
  there, because it may have expired by the time the message is read. Only letting the BFF send commands would be
  ([#26](https://github.com/hypertheory-labs/software-center/issues/26)).
- **One token opens every service.** They're all for `software-api`. With a real provider, each service would have an audience
  of its own, and the BFF would get a token for the one it's calling. Then a token that leaks from one is no use at another.
- **It doesn't wait.** If the vendors service is down you get an error, now. For looking something up, that's fine. When
  it isn't, that's what an intent is for ([guide](../guide.md#where-the-line-is)).

## What else you could do

Trust the BFF and send a header that says who it is, call the service from an endpoint in the BFF, or ask People each
time. Why we didn't is in the plans, [calamanco](../../plans/2026-12-03-calamanco.md) and [nankeen](../../plans/2026-12-04-nankeen.md).
