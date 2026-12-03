using System.Security.Cryptography;
using Alba;
using Bobcat;
using CatalogMessages;
using Microsoft.IdentityModel.Tokens;
using ServiceDefaults;
using VendorMessages;
using Wolverine.Bobcat;

namespace VendorManagement.Tests;

[BobcatFeature("Seeing who to talk to at a vendor")]
public class SeeingContacts : WolverineSpec
{
    private static readonly PointOfContact Pat = new("Pat Jones", "pat@example.com", "555-1212");
    private static readonly string[] Manager = ["SoftwareCenter", "Manager"];

    private readonly VendorManagementHost app;

    public SeeingContacts(VendorManagementHost app) : base(app.Host)
    {
        this.app = app;
        Scenario.IncludeExternalTransports = false;
    }

    private async Task<Guid> GivenMaryAddedAVendor()
    {
        var ask = new CreateVendor(Guid.CreateVersion7(), "Test Vendor", $"https://{Guid.NewGuid():N}.example.com", Pat,
            AddedBy: UserId.FromSub("mary"));
        await GivenReceived(ask);
        return ask.RequestId;
    }

    private async Task<VendorContact?> Ask(Guid vendorId, string? token, int expect = 200)
    {
        var result = await app.Host.Scenario(s =>
        {
            s.Get.Url($"/api/vendors/{vendorId}/contact");
            if (token is not null) s.WithRequestHeader("Authorization", $"Bearer {token}");
            s.StatusCodeShouldBe(expect);
        });
        return expect == 200 ? result.ReadAsJson<VendorContact>() : null;
    }

    [Fact]
    public async Task Whoever_added_the_vendor_can_change_it_and_others_can_only_look()
    {
        var vendor = await GivenMaryAddedAVendor();

        Assert.Equal(new VendorContact(Pat, CanChange: true), await Ask(vendor, Tokens.For("mary", Manager)));
        Assert.Equal(new VendorContact(Pat, CanChange: false), await Ask(vendor, Tokens.For("sue", Manager)));
    }

    [Fact]
    public async Task Outside_the_software_center_you_cant_see_it() =>
        await Ask(await GivenMaryAddedAVendor(), Tokens.For("alice", []), expect: 403);

    [Fact]
    public async Task There_isnt_one_for_a_vendor_we_dont_have() =>
        await Ask(Guid.NewGuid(), Tokens.For("mary", Manager), expect: 404);

    [Fact]
    public async Task Or_for_one_thats_been_removed()
    {
        var vendor = await GivenMaryAddedAVendor();
        var removal = Guid.CreateVersion7();
        await GivenReceived(new RemoveVendor(removal, vendor, UserId.FromSub("mary")));
        await GivenReceived(new VendorIsClosed(removal, vendor));

        await Ask(vendor, Tokens.For("mary", Manager), expect: 404);
    }

    public static TheoryData<string, string?> BadTokens => new()
    {
        { "none", null },
        { "somebody else signed it", Tokens.For("mary", Manager, key: new RsaSecurityKey(RSA.Create(2048)) { KeyId = "ours" }) },
        { "from another provider", Tokens.For("mary", Manager, issuer: "https://elsewhere.test") },
        { "for another service", Tokens.For("mary", Manager, audience: "payroll") },
        { "expired", Tokens.For("mary", Manager, expiresIn: TimeSpan.FromMinutes(-10)) },
    };

    [Theory]
    [MemberData(nameof(BadTokens))]
    public async Task A_token_thats_wrong_in_any_way_is_no_token(string why, string? token)
    {
        TestContext.Current.TestOutputHelper?.WriteLine(why);
        await Ask(await GivenMaryAddedAVendor(), token, expect: 401);
    }
}
