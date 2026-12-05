using NATS.Client.Core;

namespace Issues.Tests;

/// <summary>
/// What software there is, as the Software Center tells us (contracts/help-desk.md). The titles go in on NATS as plain
/// JSON, the way the contract writes it, and we look at what was kept.
/// </summary>
public class Titles(IssuesHost app)
{
    private readonly Guid _id = Guid.NewGuid();

    private Task Told(int version, string release = "2026.3", bool supported = true, NatsHeaders? headers = null) =>
        app.Put($"software-center.titles.{_id}",
            $$"""{"id":"{{_id}}","version":{{version}},"title":"Rider","release":"{{release}}","vendor":"JetBrains","supported":{{(supported ? "true" : "false")}}}""",
            headers);

    [Fact]
    public async Task A_title_is_kept_as_the_contract_says_it()
    {
        await Told(2);

        Assert.Equal(new Title(_id, 2, "Rider", "2026.3", "JetBrains", true), await app.Kept(_id));
    }

    // The bridge sends a title again when a vendor's name arrives late, and a stream can deliver one twice.
    [Fact]
    public async Task The_same_version_again_is_the_same_title()
    {
        await Told(2);
        await Told(2, release: "not what was said the first time");
        await Told(3, release: "2026.4"); // so we know the second has been and gone

        await app.Kept(_id, t => t.Version == 3);
        Assert.Equal("2026.4", (await app.Kept(_id))?.Release);
    }

    [Fact]
    public async Task A_newer_version_replaces_it()
    {
        await Told(2);
        await Told(3, release: "2026.4");

        Assert.Equal("2026.4", (await app.Kept(_id, t => t.Version == 3))?.Release);
    }

    // Read from the start again, or a sender that broke its promise.
    [Fact]
    public async Task An_older_version_heard_late_doesnt_undo_a_newer_one()
    {
        await Told(3, release: "2026.4");
        await app.Kept(_id);

        await Told(2);
        await Told(2, release: "still old"); // and this one is on the stream after it, so the other has been

        await Task.Delay(500, TestContext.Current.CancellationToken);
        Assert.Equal((3, "2026.4"), (await app.Kept(_id)) is { } t ? (t.Version, t.Release) : default);
    }

    [Fact]
    public async Task A_retired_title_stays_no_longer_supported()
    {
        await Told(2);
        await Told(3, supported: false);

        var title = await app.Kept(_id, t => t.Version == 3);
        Assert.False(title?.Supported);
    }

    // The Software Center's Wolverine names its own type in a header. That name is theirs, and means nothing to us.
    [Fact]
    public async Task Their_name_for_it_in_a_header_doesnt_matter()
    {
        await Told(2, headers: new NatsHeaders { ["message-type"] = "HelpDeskBridge.SoftwareTitle" });

        Assert.NotNull(await app.Kept(_id));
    }

    // Many at once, in any order: if two were handled together, an older one could be saved over a newer one.
    [Fact]
    public async Task Many_versions_at_once_and_the_newest_stands()
    {
        foreach (var version in Enumerable.Range(1, 20).OrderBy(_ => Random.Shared.Next()))
            await Told(version, release: $"2026.{version}");

        await Task.Delay(1000, TestContext.Current.CancellationToken);
        Assert.Equal((20, "2026.20"), (await app.Kept(_id)) is { } t ? (t.Version, t.Release) : default);
    }
}
