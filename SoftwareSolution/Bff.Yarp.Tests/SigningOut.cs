using System.Net;

namespace Bff.Yarp.Tests;

public class SigningOut(BffHost app)
{
    private async Task<HttpResponseMessage> Send(HttpMethod method, string? who)
    {
        var request = new HttpRequestMessage(method, "/bff/logout");
        if (who is not null) request.Headers.Add(HeaderSignIn.Header, who);
        // This client doesn't follow redirects, so we see where the browser would be sent.
        return await app.Host.Server.CreateClient().SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static bool ForgetsWhoYouAre(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.Any(c => c.Contains("expires=Thu, 01 Jan 1970"));

    [Fact]
    public async Task Forgets_who_you_are_and_tells_the_identity_provider()
    {
        var response = await Send(HttpMethod.Post, "mary");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith(BffHost.EndSession, response.Headers.Location?.ToString());
        Assert.True(ForgetsWhoYouAre(response));
    }

    // Another site's form looks like this too: the cookie is SameSite=Strict, so it doesn't come along.
    [Fact]
    public async Task Without_the_cookie_it_only_sends_you_home()
    {
        var response = await Send(HttpMethod.Post, who: null);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.ToString());
        Assert.False(ForgetsWhoYouAre(response));
    }

    [Fact]
    public async Task A_link_cant_do_it() => Assert.False(ForgetsWhoYouAre(await Send(HttpMethod.Get, "mary")));
}
