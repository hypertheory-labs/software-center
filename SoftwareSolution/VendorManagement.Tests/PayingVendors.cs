using System.Text.Json;
using Bobcat;
using Bobcat.Runtime;
using Bobcat.Xunit;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using VendorMessages;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using Wolverine.Bobcat;

namespace VendorManagement.Tests;

/// <summary>Accounts Payable is another team's, so here it's a fake that can misbehave.</summary>
[BobcatFeature("Paying vendors")]
public class PayingVendors : WolverineSpec
{
    private readonly VendorManagementHost app;

    public PayingVendors(VendorManagementHost app) : base(app.Host)
    {
        this.app = app;
        Scenario.IncludeExternalTransports = false;
    }

    private readonly Guid _vendor = Guid.CreateVersion7();
    private string Url => $"https://{_vendor:N}.example.com";
    private CreateVendor Add => new(_vendor, "Test Vendor", Url, new("Pat", "pat@example.com", "1"), Guid.NewGuid());
    private PayablesAccountIsOpen ItsOpen => new(_vendor, VendorManagementHost.AccountFor(_vendor));

    [Fact]
    public async Task An_account_is_opened_and_everyone_is_told_it_can_be_paid()
    {
        await WhenReceived(Add);

        await ThenItCanBePaid(version: 2);
        Assert.Equal(VendorManagementHost.AccountFor(_vendor), (await TheAggregate<Vendor>(_vendor))!.PayablesAccount);
    }

    // The first one may have worked, for all we know. So it has to be the same request again.
    [Fact]
    public async Task With_no_reply_the_vendor_is_added_anyway_and_we_ask_again()
    {
        GivenPayables("first", r => r.WithFault(FaultType.EMPTY_RESPONSE), times: 1);

        // Wolverine looks for what's due every few seconds, and the usual wait is about as long.
        await WhenReceived(Add, tracking => tracking.Timeout(TimeSpan.FromSeconds(20)));

        await ThenTheVendorIsAdded();
        await ThenItCanBePaid(version: 2);
        Assert.Equal(2, TimesAsked);
    }

    [Fact]
    public async Task Refused_the_vendor_stays_and_we_dont_ask_again()
    {
        GivenPayables("no", r => r.WithStatusCode(422));

        await WhenReceived(Add);

        await ThenTheVendorIsAdded();
        await Task.Delay(TimeSpan.FromSeconds(7), TestContext.Current.CancellationToken); // longer than asking again takes
        Assert.Equal(1, TimesAsked);
        await ThenNobodyIsToldItCanBePaid();
    }

    [Fact]
    public async Task Heard_twice_it_happened_once()
    {
        await GivenReceived(Add);

        await WhenReceived(ItsOpen);

        ThenNoEvents();
        await ThenItCanBePaid(version: 2);
    }

    [Fact]
    public async Task Opened_after_the_vendor_is_removed_nobody_is_told()
    {
        var domain = new WebDomain($"{_vendor:N}.example.com");
        await using (var session = app.Host.Services.GetRequiredService<IDocumentStore>().LightweightSession())
        {
            session.Events.StartStream<Vendor>(_vendor,
                new VendorAdded(_vendor, "Test Vendor", Url, domain, Add.Poc, Guid.NewGuid(), DateTimeOffset.UtcNow),
                new VendorRemoved(_vendor, domain, Guid.NewGuid(), DateTimeOffset.UtcNow));
            await session.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await WhenReceived(ItsOpen);

        ThenNoEvents();
        await ThenNobodyIsToldItCanBePaid();
    }

    private string Path => $"/vendor-accounts/{_vendor}";
    private int TimesAsked => app.Payables.FindLogEntries(Request.Create().UsingPut().WithPath(Path)).Count;

    private void GivenPayables(string says, Func<IResponseBuilder, IResponseBuilder> answer, int? times = null)
    {
        var mapping = app.Payables.Given(Request.Create().UsingPut().WithPath(Path)).AtPriority(1).WithTitle(says);
        if (times is { } n) mapping = mapping.InScenario(Path).WillSetStateTo("after", n);
        mapping.RespondWith(answer(Response.Create()));
        if (times is not null)
            app.Payables.Given(Request.Create().UsingPut().WithPath(Path)).AtPriority(1).InScenario(Path).WhenStateIs("after")
                .RespondWith(Response.Create().WithBodyAsJson(new { accountNumber = VendorManagementHost.AccountFor(_vendor) }));
    }

    [Then("the vendor is added")]
    internal async Task ThenTheVendorIsAdded()
    {
        Assert.Single(await app.Published("VENDOR-REQUESTS", $"vendor-requests.evt.{_vendor}.accepted", 1));
        Assert.Single(await app.Published("VENDORS", $"vendors.evt.{_vendor}.created", 1));
    }

    [Then("everyone is told, once, that it can be paid")]
    internal async Task ThenItCanBePaid(int version)
    {
        var told = Assert.Single(await app.Published("VENDORS", $"vendors.evt.{_vendor}.payable", 1));
        Assert.Equal(new VendorSummary(_vendor, version, "Test Vendor", Url, $"{_vendor:N}.example.com", CanBePaid: true),
            told.Body.Deserialize<VendorSummary>(JsonSerializerOptions.Web));
        Assert.DoesNotContain("AP-", told.Body.GetRawText()); // their number for it stays with us
    }

    [Then("nobody is told it can be paid")]
    internal async Task ThenNobodyIsToldItCanBePaid() =>
        Assert.Empty(await app.Published("VENDORS", $"vendors.evt.{_vendor}.payable", 0));
}
