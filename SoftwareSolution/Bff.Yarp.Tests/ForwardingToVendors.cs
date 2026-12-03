using System.Net;
using WireMock.Matchers;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;

namespace Bff.Yarp.Tests;

/// <summary>What we pass on to the vendors service, with the token of whoever asked. It decides. We don't.</summary>
public class ForwardingToVendors(BffHost app)
{
    // Each test has a vendor of its own, so it can tell which requests were its.
    private readonly string _path = $"/api/vendors/{Guid.NewGuid()}/contact";
    private readonly string _token = Guid.NewGuid().ToString("N");
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private void GivenTheServiceAnswers(int status) =>
        app.Elsewhere.Given(Request.Create().UsingGet().WithPath(_path))
            .RespondWith(Response.Create().WithStatusCode(status).WithBodyAsJson(new { canChange = true }));

    private async Task<HttpResponseMessage> Ask(string? who, string? token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, _path);
        request.Headers.Add("Cookie", "__Host-SoftwareCenter=ours");
        if (who is not null) request.Headers.Add(HeaderSignIn.Header, who);
        if (token is not null) request.Headers.Add(HeaderSignIn.Token, token);
        return await app.Host.Server.CreateClient().SendAsync(request, Cancellation);
    }

    private List<WireMock.IRequestMessage> Forwarded =>
        app.Elsewhere.LogEntries.Select(e => e.RequestMessage!).Where(r => r.Path == _path).ToList();

    [Fact]
    public async Task It_gets_your_token_and_not_our_cookie()
    {
        GivenTheServiceAnswers(200);

        var response = await Ask("mary SoftwareCenter", _token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("canChange", await response.Content.ReadAsStringAsync(Cancellation));
        var request = Assert.Single(Forwarded);
        Assert.Equal($"Bearer {_token}", Assert.Single(request.Headers!["Authorization"]));
        Assert.DoesNotContain("Cookie", request.Headers.Keys);
    }

    [Fact]
    public async Task Its_no_is_your_no()
    {
        GivenTheServiceAnswers(403);

        Assert.Equal(HttpStatusCode.Forbidden, (await Ask("alice", _token)).StatusCode);
    }

    [Fact]
    public async Task If_you_arent_signed_in_it_isnt_asked()
    {
        GivenTheServiceAnswers(200);

        Assert.Equal(HttpStatusCode.Unauthorized, (await Ask(who: null, token: null)).StatusCode);
        Assert.Empty(Forwarded);
    }

    [Fact]
    public async Task If_we_have_no_token_for_you_it_isnt_asked()
    {
        GivenTheServiceAnswers(200);

        Assert.Equal(HttpStatusCode.Unauthorized, (await Ask("mary SoftwareCenter", token: null)).StatusCode);
        Assert.Empty(Forwarded);
    }

    [Fact]
    public async Task If_your_token_has_expired_we_get_a_new_one()
    {
        GivenTheServiceAnswers(200);
        app.Elsewhere.Given(Request.Create().UsingPost().WithPath("/token").WithBody(new WildcardMatcher($"*refresh-{_token}*")))
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new
            {
                access_token = $"new-{_token}", token_type = "Bearer", expires_in = 3600, refresh_token = "another",
            }));

        var response = await Ask("mary SoftwareCenter", $"{_token} expired");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal($"Bearer new-{_token}", Assert.Single(Assert.Single(Forwarded).Headers!["Authorization"]));
    }
}
