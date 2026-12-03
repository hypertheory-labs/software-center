namespace Bff.Yarp.Tests;

public class WhatThePageMayDo(BffHost app)
{
    [Fact]
    public async Task The_browser_is_told_with_everything_we_send()
    {
        var response = await app.Host.Server.CreateClient().GetAsync("/api/user", TestContext.Current.CancellationToken);

        var policy = Assert.Single(response.Headers.GetValues("Content-Security-Policy")).Split("; ");
        Assert.Contains("default-src 'self'", policy);
        Assert.Contains("frame-ancestors 'none'", policy);
        Assert.Contains("form-action 'self' http://localhost:1", policy); // where the identity provider is, in these tests
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
    }
}
