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

    [Fact]
    public async Task Its_contact_is_changed_and_then_a_change_from_before_is_refused()
    {
        await app.Put("vendors.cmd.create",
            new CreateVendor(_vendor, "Acme", $"https://{_vendor:N}.example.com", new PointOfContact("Pat", "pat@example.com", "1"), _mary));
        await Hears("VENDOR-REQUESTS", $"vendor-requests.evt.{_vendor}.accepted");

        var (first, second) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        await app.Put("vendors.cmd.change-contact",
            new ChangeContact(first, _vendor, new PointOfContact("Pat", "pat@new.example.com", "1"), 0, _mary));
        await Hears("VENDOR-REQUESTS", $"vendor-requests.evt.{first}.accepted");
        await app.Put("vendors.cmd.change-contact",
            new ChangeContact(second, _vendor, new PointOfContact("Pat", "pat@example.com", "2"), 0, _mary));
        await Hears("VENDOR-REQUESTS", $"vendor-requests.evt.{second}.rejected");
    }

    // VENDOR-COMMANDS is a work queue: NATS gives each command to VendorManagement alone, and forgets it once it's handled.
    [Fact]
    public async Task A_command_is_for_VendorManagement_alone_and_is_forgotten_once_its_handled()
    {
        var vendor = Guid.CreateVersion7();
        await app.Put("vendors.cmd.create",
            new CreateVendor(vendor, "Acme", $"https://{vendor:N}.example.com", new PointOfContact("Pat", "pat@example.com", "1"), _mary));
        await Hears("VENDOR-REQUESTS", $"vendor-requests.evt.{vendor}.accepted");

        for (var attempt = 0; await NatsStreams.Kept(app.NatsUrl, "VENDOR-COMMANDS") > 0; attempt++)
        {
            Assert.True(attempt < 50, "NATS still has a command.");
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        var refused = await NatsStreams.ListenAsSomebodyElse(app.NatsUrl, "VENDOR-COMMANDS", "vendors.cmd.create");
        Assert.Equal(10100, refused?.Error.ErrCode); // "filtered consumer not unique on workqueue stream"
    }

    // Until it's asked Catalog. We're Catalog, and can't answer before that.
    private async Task<Guid> AskToRemoveIt()
    {
        var removal = Guid.CreateVersion7();
        await app.Put("vendors.cmd.remove", new RemoveVendor(removal, _vendor, _mary));
        for (var attempt = 0; attempt < 50; attempt++)
        {
            if ((await app.Published("CATALOG-COMMANDS", "catalog.cmd.close", 0)).Any(m => m.Body.GetProperty("removalId").GetGuid() == removal)) return removal;
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException("It never asked Catalog. Did it hear?");
    }

    private async Task Hears(string stream, string subject) => Assert.Single(await app.Published(stream, subject, 1));
}
