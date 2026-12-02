using System.Text.Json;
using Bobcat;
using Bobcat.Runtime;
using Bobcat.Xunit;
using VendorMessages;
using Wolverine.Bobcat;

namespace VendorManagement.Tests;

[BobcatFeature("Adding vendors")]
public class AddingVendors : WolverineSpec
{
    private readonly VendorManagementHost app;

    public AddingVendors(VendorManagementHost app) : base(app.Host)
    {
        this.app = app;
        // The answers go to the BFF, which isn't here: don't wait for someone to receive them.
        Scenario.IncludeExternalTransports = false;
    }

    private static readonly PointOfContact Poc = new("Pat Jones", "pat@example.com", "555-1212");

    // Every spec gets a domain of its own, because they share a database.
    private readonly string _domain = $"{Guid.NewGuid():N}.example.com";

    private CreateVendor Ask(string? url = null, Guid? requestId = null) =>
        new(requestId ?? Guid.CreateVersion7(), "Test Vendor", url ?? $"https://{_domain}/about", Poc, Guid.NewGuid());

    [Fact]
    public async Task A_new_domain_is_accepted()
    {
        var ask = Ask();
        await GivenNoEventsFor<Vendor>(ask.RequestId);

        await WhenReceived(ask);

        ThenEvents(typeof(VendorAdded));
        await ThenTheAnswersAre(ask, new VendorCreateAccepted(ask.RequestId, ask.RequestId));
        await ThenEveryoneIsTold(new VendorSummary(ask.RequestId, 1, ask.Name, ask.Url, _domain));
        var vendor = await TheAggregate<Vendor>(ask.RequestId);
        Assert.Equal((ask.Name, _domain, ask.AddedBy, 1), (vendor!.Name, vendor.Domain, vendor.AddedBy, vendor.Version));
    }

    [Fact]
    public async Task A_domain_another_vendor_has_is_rejected()
    {
        var first = Ask();
        await GivenReceived(first);

        var second = Ask(url: $"http://{_domain.ToUpperInvariant()}/some/other/page");
        await WhenReceived(second);

        ThenNoEvents();
        await ThenTheAnswersAre(second,
            new VendorCreateRejected(second.RequestId, VendorRejection.DomainAlreadyTaken, first.RequestId));
    }

    // NATS may deliver a command twice, and the BFF may send one twice.
    [Fact]
    public async Task The_same_request_again_gets_the_same_answer()
    {
        var ask = Ask();
        await GivenReceived(ask);

        await WhenReceived(ask);

        ThenNoEvents();
        var yes = new VendorCreateAccepted(ask.RequestId, ask.RequestId);
        await ThenTheAnswersAre(ask, yes, yes);
        await ThenEveryoneIsTold(new VendorSummary(ask.RequestId, 1, ask.Name, ask.Url, _domain));
    }

    [Theory]
    [InlineData("not a url")]
    [InlineData("/about")]
    [InlineData("ftp://example.com")]
    public async Task A_url_without_a_web_domain_is_rejected(string url)
    {
        var ask = Ask(url);

        await WhenReceived(ask);

        ThenNoEvents();
        await ThenTheAnswersAre(ask, new VendorCreateRejected(ask.RequestId, VendorRejection.UrlNotUsable));
    }

    // Both look, and nobody has the domain yet. Then the other one saves first.
    [Fact]
    public async Task Of_two_at_once_for_one_domain_the_second_is_rejected()
    {
        var ask = Ask();
        var other = new VendorAdded(Guid.CreateVersion7(), "Quicker Vendor", $"https://{_domain}", new WebDomain(_domain),
            Poc, Guid.NewGuid(), DateTimeOffset.UtcNow);

        WhileActing(other);
        await WhenReceived(ask);

        ThenRetried();
        await ThenTheAnswersAre(ask,
            new VendorCreateRejected(ask.RequestId, VendorRejection.DomainAlreadyTaken, other.VendorId));
    }

    [Then("the answers to the request are")]
    internal async Task ThenTheAnswersAre(CreateVendor ask, params object[] answers)
    {
        var published = await app.Published("VENDOR-REQUESTS", $"vendor-requests.evt.{ask.RequestId}.>", answers.Length);

        Assert.Equal(
            answers.Select(a => $"vendor-requests.evt.{ask.RequestId}.{(a is VendorCreateAccepted ? "accepted" : "rejected")}"),
            published.Select(p => p.Subject));
        Assert.Equal(answers, published.Select((p, i) => p.Body.Deserialize(answers[i].GetType(), JsonSerializerOptions.Web)));
    }

    // Exactly once, however many times it was asked for.
    [Then("everyone is told about the vendor, once")]
    internal async Task ThenEveryoneIsTold(VendorSummary vendor)
    {
        var published = await app.Published("VENDORS", $"vendors.evt.{vendor.Id}.>", 1);

        Assert.Equal(vendor, Assert.Single(published).Body.Deserialize<VendorSummary>(JsonSerializerOptions.Web));
    }
}
