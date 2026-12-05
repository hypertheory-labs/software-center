using CatalogMessages;
using VendorMessages;

namespace Catalog.Tests;

/// <summary>Everything Catalog is ever told, the way it's really told. The other tests hand it messages from inside.</summary>
/// <remarks>It's only about whether they arrive. What Catalog decides is in the other tests.</remarks>
public class ThroughNats(CatalogHost app)
{
    private readonly Guid _vendor = Guid.NewGuid();
    private readonly Guid _mary = Guid.NewGuid();

    [Fact]
    public async Task An_item_comes_and_goes_and_then_its_vendor_does()
    {
        var item = Proposal();
        Assert.True(await Propose(item));

        // Nobody says when Catalog has heard that a vendor can be paid, so ask until it has. The same goes for "reopen".
        await app.Put($"vendors.evt.{_vendor}.payable",
            new VendorSummary(_vendor, 2, "JetBrains", "https://example.com", "example.com", CanBePaid: true));
        await UntilYes(() => Approve(item));

        Assert.True(await Retire(item));

        var removal = Guid.CreateVersion7();
        await app.Put("catalog.cmd.close", new CloseVendor(removal, _vendor));
        Assert.Single(await app.Published("CATALOG", $"catalog.closing.{removal}.closed", 1));
        Assert.False(await Propose(Proposal()));

        await app.Put("catalog.cmd.reopen", new ReopenVendor(removal, _vendor));
        await UntilYes(() => Propose(Proposal()));
    }

    // CATALOG-COMMANDS is a work queue: NATS gives each command to Catalog alone, and forgets it once it's handled.
    [Fact]
    public async Task A_command_is_for_Catalog_alone_and_is_forgotten_once_its_handled()
    {
        Assert.True(await Propose(Proposal()));

        for (var attempt = 0; await NatsStreams.Kept(app.NatsUrl, "CATALOG-COMMANDS") > 0; attempt++)
        {
            Assert.True(attempt < 50, "NATS still has a command.");
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        var refused = await NatsStreams.ListenAsSomebodyElse(app.NatsUrl, "CATALOG-COMMANDS", "catalog.cmd.propose");
        Assert.Equal(10100, refused?.Error.ErrCode); // "filtered consumer not unique on workqueue stream"
    }

    private ProposeItem Proposal() => new(Guid.CreateVersion7(), _vendor, "Rider", "2026.2", "An IDE", _mary);

    // A proposal waits for a manager. So the yes, for now, is that everyone's told about it.
    private async Task<bool> Propose(ProposeItem item)
    {
        await app.Put("catalog.cmd.propose", item);
        return await IsYes(item.RequestId, "CATALOG", $"catalog.evt.{item.RequestId}.proposed");
    }

    private async Task<bool> Approve(ProposeItem item)
    {
        var review = new ReviewItem(Guid.CreateVersion7(), item.RequestId, true, null, _mary);
        await app.Put("catalog.cmd.review", review);
        return await IsYes(review.RequestId, "CATALOG-REQUESTS", $"catalog-requests.evt.{review.RequestId}.accepted");
    }

    private async Task<bool> Retire(ProposeItem item)
    {
        var retire = new RetireItem(Guid.CreateVersion7(), item.RequestId, _mary);
        await app.Put("catalog.cmd.retire", retire);
        return await IsYes(retire.RequestId, "CATALOG-REQUESTS", $"catalog-requests.evt.{retire.RequestId}.accepted");
    }

    private async Task<bool> IsYes(Guid requestId, string stream, string yes)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            if ((await app.Published(stream, yes, 0)).Count > 0) return true;
            if ((await app.Published("CATALOG-REQUESTS", $"catalog-requests.evt.{requestId}.rejected", 0)).Count > 0) return false;
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException($"Neither {yes} nor a no. Did Catalog hear?");
    }

    private static async Task UntilYes(Func<Task<bool>> ask)
    {
        for (var attempt = 0; !await ask(); attempt++)
        {
            Assert.True(attempt < 50, "It's still no.");
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
    }
}
