using System.Text.Json;
using CatalogMessages;
using VendorMessages;

namespace HelpDeskBridge.Tests;

/// <summary>
/// What the help desk is told, from what the catalog and the vendors tell everyone. All of it goes through NATS, because the
/// bridge only listens and tells.
/// </summary>
/// <remarks>The JSON is checked by name, the way .norn/published/titles.md says it, and not with our types.</remarks>
public class ThroughNats(BridgeHost app)
{
    private readonly Guid _vendor = Guid.NewGuid();

    [Fact]
    public async Task An_approved_item_is_told_with_its_vendors_name_and_nothing_else()
    {
        await Vendor("JetBrains");
        var rider = Item("Rider", "2026.3");

        await Catalog(rider with { Version = 2, Status = ItemStatus.Approved });

        var title = await app.Told(rider.Id);
        Assert.NotNull(title);
        Assert.Equal(
            ["id", "version", "title", "release", "vendor", "supported"],
            title.Value.EnumerateObject().Select(p => p.Name));
        Assert.Equal(
            (rider.Id, 2, "Rider", "2026.3", "JetBrains", true),
            (title.Value.GetProperty("id").GetGuid(), title.Value.GetProperty("version").GetInt32(),
                title.Value.GetProperty("title").GetString(), title.Value.GetProperty("release").GetString(),
                title.Value.GetProperty("vendor").GetString(), title.Value.GetProperty("supported").GetBoolean()));
    }

    [Fact]
    public async Task A_retired_one_is_the_same_title_no_longer_supported()
    {
        await Vendor("JetBrains");
        var rider = Item("Rider", "2026.3");
        await Catalog(rider with { Version = 2, Status = ItemStatus.Approved });

        await Catalog(rider with { Version = 3, Status = ItemStatus.Retired });

        var title = await app.Told(rider.Id, t => t.GetProperty("version").GetInt32() == 3);
        Assert.False(title?.GetProperty("supported").GetBoolean());
    }

    [Fact]
    public async Task Somebodys_idea_and_one_a_manager_turned_down_are_never_told()
    {
        await Vendor("JetBrains");
        var (idea, no, yes) = (Item("Fleet", "1.0"), Item("AppCode", "2023.1"), Item("Rider", "2026.3"));
        await Catalog(idea);
        await Catalog(no);
        await Catalog(no with { Version = 2, Status = ItemStatus.TurnedDown });

        await Catalog(yes with { Version = 2, Status = ItemStatus.Approved });
        Assert.NotNull(await app.Told(yes.Id)); // told in order, so the others would be there by now

        Assert.Empty(await NatsStreams.Read(app.NatsUrl, "SOFTWARE-CENTER-TITLES", $"software-center.titles.{idea.Id}"));
        Assert.Empty(await NatsStreams.Read(app.NatsUrl, "SOFTWARE-CENTER-TITLES", $"software-center.titles.{no.Id}"));
    }

    // The catalog and the vendors are different streams, so nothing says which is heard first.
    [Fact]
    public async Task An_item_heard_before_its_vendor_waits_for_it()
    {
        var rider = Item("Rider", "2026.3");
        await Catalog(rider with { Version = 2, Status = ItemStatus.Approved });
        Assert.Null(await NothingFor(rider.Id));

        await Vendor("JetBrains");

        Assert.Equal("JetBrains", (await app.Told(rider.Id))?.GetProperty("vendor").GetString());
    }

    // Read from the start again, or just late: what came after it still stands.
    [Fact]
    public async Task An_old_one_heard_late_doesnt_undo_a_newer_one()
    {
        await Vendor("JetBrains");
        var rider = Item("Rider", "2026.3");
        await Catalog(rider with { Version = 3, Status = ItemStatus.Retired });
        Assert.NotNull(await app.Told(rider.Id));

        await Catalog(rider with { Version = 2, Status = ItemStatus.Approved });
        var after = Item("Fleet", "1.0") with { Version = 2, Status = ItemStatus.Approved };
        await Catalog(after);
        Assert.NotNull(await app.Told(after.Id)); // heard in order, so the old one has been too

        var title = await app.Told(rider.Id);
        Assert.Equal((3, false), (title?.GetProperty("version").GetInt32(), title?.GetProperty("supported").GetBoolean()));
    }

    // Whichever saves second tells the help desk, and if they save at once, one tries again.
    [Fact]
    public async Task Heard_at_the_same_moment_and_still_told()
    {
        for (var round = 0; round < 20; round++)
        {
            var vendor = Guid.NewGuid();
            var item = Item("Rider", "2026.3") with { VendorId = vendor, Version = 2, Status = ItemStatus.Approved };

            await Task.WhenAll(
                Catalog(item),
                app.Put($"vendors.evt.{vendor}.created", new VendorSummary(vendor, 1, "JetBrains", "https://example.com", "example.com")));

            Assert.NotNull(await app.Told(item.Id));
        }
    }

    private CatalogItemSummary Item(string name, string release) =>
        new(Guid.CreateVersion7(), 1, _vendor, name, release, "Something", ItemStatus.Proposed);

    private Task Vendor(string name) =>
        app.Put($"vendors.evt.{_vendor}.created", new VendorSummary(_vendor, 1, name, "https://example.com", "example.com"));

    private Task Catalog(CatalogItemSummary item) =>
        app.Put($"catalog.evt.{item.Id}.{item.Status.ToString().ToLowerInvariant()}", item);

    private async Task<JsonElement?> NothingFor(Guid titleId)
    {
        await Task.Delay(1000, TestContext.Current.CancellationToken);
        var kept = await NatsStreams.Read(app.NatsUrl, "SOFTWARE-CENTER-TITLES", $"software-center.titles.{titleId}");
        return kept.Count == 0 ? null : JsonDocument.Parse(kept[^1].Data).RootElement;
    }
}
