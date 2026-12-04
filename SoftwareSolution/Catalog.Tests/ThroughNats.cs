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
        await UntilYes(() => Ask("catalog.cmd.review", new ReviewItem(Guid.CreateVersion7(), item.RequestId, true, null, _mary), r => r.RequestId));

        Assert.True(await Ask("catalog.cmd.retire", new RetireItem(Guid.CreateVersion7(), item.RequestId, _mary), r => r.RequestId));

        var removal = Guid.CreateVersion7();
        await app.Put("catalog.cmd.close", new CloseVendor(removal, _vendor));
        Assert.Single(await app.Published("CATALOG", $"catalog.closing.{removal}.closed", 1));
        Assert.False(await Propose(Proposal()));

        await app.Put("catalog.cmd.reopen", new ReopenVendor(removal, _vendor));
        await UntilYes(() => Propose(Proposal()));
    }

    private ProposeItem Proposal() => new(Guid.CreateVersion7(), _vendor, "Rider", "2026.2", "An IDE", _mary);

    // A proposal waits for a manager. So the yes, for now, is that everyone's told about it.
    private async Task<bool> Propose(ProposeItem item)
    {
        await app.Put("catalog.cmd.propose", item);
        return await WhichComes(("CATALOG", $"catalog.evt.{item.RequestId}.proposed"), item.RequestId);
    }

    private async Task<bool> Ask<T>(string subject, T request, Func<T, Guid> id) where T : notnull
    {
        await app.Put(subject, request);
        return await WhichComes(("CATALOG-REQUESTS", $"catalog-requests.evt.{id(request)}.accepted"), id(request));
    }

    private async Task<bool> WhichComes((string Stream, string Subject) yes, Guid requestId)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            if ((await app.Published(yes.Stream, yes.Subject, 0)).Count > 0) return true;
            if ((await app.Published("CATALOG-REQUESTS", $"catalog-requests.evt.{requestId}.rejected", 0)).Count > 0) return false;
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException($"Neither {yes.Subject} nor a no. Did Catalog hear?");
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
