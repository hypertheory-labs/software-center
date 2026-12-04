using CatalogMessages;
using VendorMessages;

namespace VendorManagement.Tests;

/// <summary>What VendorManagement is told, the way it's really told. The other tests hand it messages from inside.</summary>
/// <remarks>
/// It's only about whether they arrive. What's decided is in the other tests. And people's roles always come this way
/// (<see cref="VendorManagementHost.PeopleSays"/>).
/// </remarks>
public class ThroughNats(VendorManagementHost app)
{
    private readonly Guid _vendor = Guid.CreateVersion7();
    private readonly Guid _mary = Guid.NewGuid();

    [Fact]
    public async Task A_vendor_comes_and_after_one_no_it_goes()
    {
        await app.Put("vendors.cmd.create",
            new CreateVendor(_vendor, "Acme", $"https://{_vendor:N}.example.com", new PointOfContact("Pat", "pat@example.com", "1"), _mary));
        await Hears("VENDOR-REQUESTS", $"vendor-requests.evt.{_vendor}.accepted");

        var tooSoon = await AskToRemoveIt();
        await app.Put($"catalog.closing.{tooSoon}.has-items", new VendorHasItems(tooSoon, _vendor, 1));
        await Hears("VENDOR-REQUESTS", $"vendor-requests.evt.{tooSoon}.rejected");

        var later = await AskToRemoveIt();
        await app.Put($"catalog.closing.{later}.closed", new VendorIsClosed(later, _vendor));
        await Hears("VENDOR-REQUESTS", $"vendor-requests.evt.{later}.accepted");
    }

    // Until it's asked Catalog. We're Catalog, and can't answer before that.
    private async Task<Guid> AskToRemoveIt()
    {
        var removal = Guid.CreateVersion7();
        await app.Put("vendors.cmd.remove", new RemoveVendor(removal, _vendor, _mary));
        for (var attempt = 0; attempt < 50; attempt++)
        {
            if ((await app.Published("CATALOG", "catalog.cmd.close", 0)).Any(m => m.Body.GetProperty("removalId").GetGuid() == removal)) return removal;
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException("It never asked Catalog. Did it hear?");
    }

    private async Task Hears(string stream, string subject) => Assert.Single(await app.Published(stream, subject, 1));
}
