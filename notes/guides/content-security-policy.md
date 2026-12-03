# How do we stop other people's scripts?

If someone gets a script into our page, it runs as whoever is signed in. It can't take the cookie
([signing in](sign-in.md)), but it can ask for things as them, and read what's on the screen.

Angular does most of the work of keeping scripts out, by treating what people type as text. A Content Security Policy is for the
day something gets past that. It's a header that tells the browser what may be in our page, and the browser refuses the rest.

## The policy

[`PageHeaders.cs`](../../SoftwareSolution/Bff.Yarp/Extensions/PageHeaders.cs)

```csharp
    private readonly string _policy = string.Join("; ",
        "default-src 'self'",
        "img-src 'self' data:", // daisyUI has a picture written into its stylesheet
        "base-uri 'self'",
        // Signing out is a form that comes to us and is sent on to the identity provider, and the browser checks both.
        $"form-action 'self' {AddressOf(signIn.Get(OpenIdConnectDefaults.AuthenticationScheme))}",
        "frame-ancestors 'none'");
```

Each rule is a name, then where that kind of thing may come from. `'self'` is our own address.

| Rule | Says |
| --- | --- |
| `default-src` | Scripts, styles, `fetch`, fonts, and anything else the page loads, unless another rule says otherwise |
| `img-src` | Images. A picture can't run anything, so `data:` is all right here. It wouldn't be for scripts |
| `base-uri` | Nobody can change what our relative addresses mean |
| `form-action` | Where a form can go. `default-src` doesn't cover this, so without it a form added to our page could send what you type anywhere |
| `frame-ancestors` | Who can show our page inside theirs. Nobody, so they can't trick you into clicking on it. `default-src` doesn't cover this either |

We also send `X-Content-Type-Options: nosniff`, so a file that isn't a script can't be used as one.

## Try it

Sign in, open the browser's console, and be the attacker:

```js
document.body.insertAdjacentHTML('beforeend', `<img src="nothing" onerror="alert('This could be anything')">`)
```

You get an error about the policy, and no alert. Comment out `app.UseMiddleware<PageHeaders>();` in the BFF's `Program.cs`, restart it, and try
again.

## What's a nonce, and do I need one?

A script can be in a page in two ways. It can be **a file**, `<script src="main.js">`, or it can be **written into the page**,
`<script>doSomething()</script>`.

Files are easy to judge, because the browser knows the address. Scripts written into the page have no address. If the page has one of
ours and one of an attacker's, they look the same, so the policy says no to all of them.

A nonce is how you say "this one's mine". The server makes up a random value for **this one response**, and puts it in two places:

- in the header: `script-src 'nonce-r4nd0m'`
- on our script: `<script nonce="r4nd0m">`

The browser runs the ones that match. An attacker's script got into the page without knowing the value, and the next response has a
different one. It's a wristband: they're handed out at the door tonight, and tomorrow's are another colour. That's also why it's no use if it's
always the same, or if the page is cached.

**You need one if you have scripts or styles written into your page. We don't, so we don't have one.** You might, if:

- a component has `styles` of its own, because Angular writes those into the page. Ours use Tailwind classes. (If you do, Angular takes
  a nonce from [`ngCspNonce`](https://angular.dev/best-practices/security#content-security-policy). For styles only, many people
  settle for `'unsafe-inline'`.)
- something you use, like analytics, gives you a piece of script to paste in
- people can upload files, and you serve them from your own address. `'self'` trusts every file there

## Don't let it break things quietly

A policy that's too strict doesn't look like an error. A style is missing, or a button does half its job. **`form-action 'self'` broke our
Log Out button and the page said you were signed out.** The form came to us, we forgot who you were, and then the browser blocked the redirect
to the identity provider, which still had you signed in.

So every browser test fails if the browser refused to do anything:

[`Lessons.cs`](../../SoftwareSolution/Walkthrough.Tests/Lessons.cs)

```csharp
    public void Dispose() => Assert.Empty(app.TakeWhatWasBlocked());
```

[`ThePolicy.cs`](../../SoftwareSolution/Walkthrough.Tests/ThePolicy.cs) does what an attacker would, and checks that it doesn't work.

**If your app is already in use,** start with the same policy in a header called `Content-Security-Policy-Report-Only`. The browser says what
it would have blocked, and blocks nothing.

## The build matters too

`ng build` writes the most important styles into the page, and a small script to load the rest. It's a little quicker the first time, and
this policy blocks both. So it's turned off:

[`angular.json`](../../SoftwareSolution/frontend/angular.json)

```json
                "inlineCritical": false
```

## What this doesn't do

- **It doesn't keep things out of the page.** It makes them harmless once they're in, or nearly.
- **It isn't perfect.** Something added to the page can still show people things, and a link can still take them somewhere else.
- **It doesn't protect you from your own packages.** A bad one is in `main.js`, which is ours.

What we thought beforehand, and what else we could have done, is in the plan,
[organdie](../../plans/2026-12-03-organdie.md).
