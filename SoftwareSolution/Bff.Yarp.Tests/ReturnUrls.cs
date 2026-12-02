using Bff.Yarp.Extensions;
using Microsoft.AspNetCore.Http;

namespace Bff.Yarp.Tests;

public class ReturnUrls
{
    [Theory]
    [InlineData("/vendors?page=2", "https://app.test/vendors?page=2")]
    [InlineData(null, "https://app.test/")]
    [InlineData("https://evil.example", "https://app.test/")]
    [InlineData("//evil.example", "https://app.test//evil.example")]
    [InlineData("javascript:alert(1)", "https://app.test/")]
    public void Signing_in_or_out_never_leaves_the_app(string? returnUrl, string expected)
    {
        var context = new DefaultHttpContext { Request = { Scheme = "https", Host = new HostString("app.test") } };

        Assert.Equal(expected, context.BuildRedirectUrl(returnUrl));
    }
}
