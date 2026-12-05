using System.Text;
using System.Text.Json;
using Alba;
using Bff.Yarp.Intents;
using CatalogMessages;
using Microsoft.Extensions.DependencyInjection;
using VendorMessages;
using Wolverine;
using Wolverine.Persistence.Durability;
using Wolverine.Util;

namespace Bff.Yarp.Tests;

/// <summary>Nobody answers here unless a test does. The reminders come when a test sends them.</summary>
public class Unanswered(BffHost app)
{
    private const string Mary = "mary";

    private readonly Guid _id = Guid.NewGuid();
    private readonly Guid _vendor = Guid.NewGuid();
    private string Domain => $"{_id:N}.example.com";

    private StillWaiting First => new(_id, AskedAgain: false);
    private StillWaiting Second => new(_id, AskedAgain: true);

    private Task Ask(string kind, object ask) => app.Host.Scenario(s =>
    {
        s.Post.Json(ask).ToUrl($"/api/intents/{kind}");
        s.WithRequestHeader("Idempotency-Key", _id.ToString());
        s.WithRequestHeader(HeaderSignIn.Header, Mary);
        s.StatusCodeShouldBe(201);
    });

    private Task AskForAVendor() => Ask("add-vendor", new AddVendor("Acme", $"https://{Domain}", new("Pat", "pat@example.com", "1")));

    private async Task<IntentView> TheIntent() => (await app.Host.Scenario(s =>
    {
        s.Get.Url($"/api/intents/{_id}");
        s.WithRequestHeader(HeaderSignIn.Header, Mary);
    })).ReadAsJson<IntentView>()!;

    private async Task Receive(params object[] messages)
    {
        foreach (var message in messages)
        {
            await using var scope = app.Host.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(message);
        }
    }

    [Theory]
    [InlineData("add-vendor", "VENDOR-COMMANDS", "vendors.cmd.create")]
    [InlineData("remove-vendor", "VENDOR-COMMANDS", "vendors.cmd.remove")]
    [InlineData("propose-item", "CATALOG-COMMANDS", "catalog.cmd.propose")]
    [InlineData("review-item", "CATALOG-COMMANDS", "catalog.cmd.review")]
    [InlineData("retire-item", "CATALOG-COMMANDS", "catalog.cmd.retire")]
    public async Task We_ask_again_for_exactly_the_same_thing(string kind, string stream, string subject)
    {
        await Receive(new VendorSummary(_vendor, 1, "JetBrains", $"https://v{Domain}", $"v{Domain}"));
        await Ask(kind, kind switch
        {
            "add-vendor" => new AddVendor("Acme", $"https://{Domain}", new("Pat", "pat@example.com", "1"), 3),
            "remove-vendor" => new RemoveVendorAsk(_vendor, "JetBrains"),
            "propose-item" => new ProposeItemAsk(_vendor, "Rider", "2026.2", null),
            "review-item" => new ReviewItemAsk(_vendor, false, "No.", "Rider 2026.2"),
            _ => new RetireItemAsk(_vendor, "Rider 2026.2"),
        });

        await Receive(First);

        var commands = await app.CommandsFor(_id, 2, stream, subject);
        Assert.Equal(2, commands.Count);
        Assert.True(JsonElement.DeepEquals(commands[0], commands[1]));
        Assert.False((await TheIntent()).Late); // not yet: we've only just asked again
    }

    [Fact]
    public async Task Then_its_late_but_still_pending_and_the_answer_still_counts()
    {
        await AskForAVendor();

        await Receive(First, Second);
        var late = await TheIntent();
        Assert.Equal(("pending", true), (late.Status, late.Late));

        await Receive(new VendorCreateAccepted(_id, _id));
        var decided = await TheIntent();
        Assert.Equal(("accepted", false), (decided.Status, decided.Late));
    }

    [Fact]
    public async Task A_late_proposal_isnt_late_once_the_catalog_has_it()
    {
        await Receive(new VendorSummary(_vendor, 1, "JetBrains", $"https://v{Domain}", $"v{Domain}"));
        await Ask("propose-item", new ProposeItemAsk(_vendor, "Rider", "2026.2", ""));
        await Receive(First, Second);
        Assert.True((await TheIntent()).Late);

        await Receive(new CatalogItemSummary(_id, 1, _vendor, "Rider", "2026.2", "", ItemStatus.Proposed));

        var waiting = await TheIntent();
        Assert.Equal(("pending", false), (waiting.Status, waiting.Late));
    }

    [Fact]
    public async Task A_restart_doesnt_forget_the_reminder()
    {
        await AskForAVendor();

        var store = app.Host.Services.GetRequiredService<IMessageStore>();
        var saved = await store.Admin.AllIncomingAsync();

        Assert.Contains(saved, e => e.Status == EnvelopeStatus.Scheduled
            && e.MessageType == typeof(StillWaiting).ToMessageTypeName()
            && Encoding.UTF8.GetString(e.Data!).Contains(_id.ToString()));
    }

    [Fact]
    public async Task Once_its_answered_the_reminders_do_nothing()
    {
        await AskForAVendor();
        await Receive(new VendorCreateAccepted(_id, _id));

        await Receive(First, Second);

        Assert.Single(await app.CommandsFor(_id, 1));
        Assert.Equal(("accepted", false), ((await TheIntent()).Status, (await TheIntent()).Late));
    }

    [Theory]
    [InlineData(ItemStatus.Proposed, false)] // it's waiting for a manager, and that can take days
    [InlineData(ItemStatus.Approved, true)] // a manager decided, and we should have heard
    public async Task A_proposal_is_late_only_if_its_not_waiting_for_a_person(ItemStatus status, bool late)
    {
        await Receive(new VendorSummary(_vendor, 1, "JetBrains", $"https://v{Domain}", $"v{Domain}"));
        await Ask("propose-item", new ProposeItemAsk(_vendor, "Rider", "2026.2", ""));
        await Receive(new CatalogItemSummary(_id, 1, _vendor, "Rider", "2026.2", "", status));

        await Receive(First, Second);

        Assert.Equal(late, (await TheIntent()).Late);
        Assert.Equal(late ? 2 : 1, (await app.CommandsFor(_id, late ? 2 : 1, "CATALOG-COMMANDS", "catalog.cmd.propose")).Count);
    }
}
