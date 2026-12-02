using Alba;
using Bff.Yarp.Catalog;
using Bff.Yarp.Intents;
using CatalogMessages;
using Microsoft.Extensions.DependencyInjection;
using VendorMessages;
using Wolverine;

namespace Bff.Yarp.Tests;

public class CatalogItems(BffHost app)
{
    private const string Earl = "earl SoftwareCenter";
    private const string Mary = "mary SoftwareCenter Manager";
    private const string Alice = "alice";

    private readonly Guid _id = Guid.NewGuid();
    private readonly Guid _vendor = Guid.NewGuid();

    private ProposeItemAsk Proposal => new(_vendor, "Rider", "2026.2", "An IDE");
    private CatalogItemSummary Summary(int version, ItemStatus status) =>
        new(_id, version, _vendor, "Rider", "2026.2", "An IDE", status);

    private Task<IScenarioResult> Post(string who, string kind, object ask, int expected, Guid? key = null) => app.Host.Scenario(s =>
    {
        s.Post.Json(ask).ToUrl($"/api/intents/{kind}");
        s.WithRequestHeader("Idempotency-Key", (key ?? _id).ToString());
        s.WithRequestHeader(HeaderSignIn.Header, who);
        s.StatusCodeShouldBe(expected);
    });

    private async Task<T> Get<T>(string who, string url) => (await app.Host.Scenario(s =>
    {
        s.Get.Url(url);
        s.WithRequestHeader(HeaderSignIn.Header, who);
    })).ReadAsJson<T>()!;

    private async Task<bool> IsIn(string url, string who) =>
        (await Get<List<CatalogItemView>>(who, url)).Any(i => i.Id == _id);

    private async Task Receive(object message)
    {
        await using var scope = app.Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(message);
    }

    private async Task TheVendorIsListed()
    {
        var domain = $"{_vendor:N}.example.com";
        await Receive(new VendorSummary(_vendor, 1, "JetBrains", $"https://{domain}", domain));
    }

    [Fact]
    public async Task Proposing_an_item_asks_the_catalog_and_waits()
    {
        await TheVendorIsListed();

        var intent = (await Post(Earl, "propose-item", Proposal, 201)).ReadAsJson<IntentView>()!;
        await Post(Earl, "propose-item", Proposal, 200);

        Assert.Equal("pending", intent.Status);
        var command = Assert.Single(await app.CommandsFor(_id, 1, "CATALOG", "catalog.cmd.propose"));
        Assert.Equal((_vendor, "Rider"), (command.GetProperty("vendorId").GetGuid(), command.GetProperty("name").GetString()));
    }

    [Fact]
    public async Task Only_for_a_vendor_we_have_and_only_from_the_software_center()
    {
        await Post(Earl, "propose-item", Proposal, 400);
        await TheVendorIsListed();
        await Post(Alice, "propose-item", Proposal, 403);
        await Post(Earl, "propose-item", Proposal with { Release = " " }, 400);
    }

    [Fact]
    public async Task Only_managers_review_and_a_no_needs_a_reason()
    {
        await Post(Earl, "review-item", new ReviewItemAsk(_id, true, null), 403);
        await Post(Mary, "review-item", new ReviewItemAsk(_id, false, " "), 400);
        await Post(Mary, "review-item", new ReviewItemAsk(_id, false, "We have three."), 201);

        var command = Assert.Single(await app.CommandsFor(_id, 1, "CATALOG", "catalog.cmd.review"));
        Assert.Equal((false, "We have three."), (command.GetProperty("approve").GetBoolean(), command.GetProperty("reason").GetString()));
    }

    [Fact]
    public async Task A_yes_names_the_item_to_whoever_proposed_it_but_a_review_made_nothing()
    {
        await TheVendorIsListed();
        var review = Guid.NewGuid();
        await Post(Earl, "propose-item", Proposal, 201);
        await Post(Mary, "review-item", new ReviewItemAsk(_id, true, null, "Rider 2026.2"), 201, review);

        await Receive(new CatalogRequestAccepted(review, _id));
        await Receive(new CatalogRequestAccepted(_id, _id));

        var earls = await Get<IntentView>(Earl, $"/api/intents/{_id}");
        var marys = await Get<IntentView>(Mary, $"/api/intents/{review}");
        Assert.Equal(("accepted", (Guid?)_id), (earls.Status, earls.Made));
        Assert.Equal(("accepted", null), (marys.Status, marys.Made));
    }

    [Theory]
    [InlineData(CatalogRejection.TurnedDown, "We have three.", "A manager turned it down: We have three.")]
    [InlineData(CatalogRejection.AlreadyApproved, null, "It had already been approved.")]
    [InlineData(CatalogRejection.VendorCannotBePaidYet, null,
        "We can't pay that vendor yet. The item is still waiting, so you can approve it when we can.")]
    [InlineData(CatalogRejection.AlreadyTurnedDown, null, "It had already been turned down.")]
    public async Task A_no_says_why(CatalogRejection reason, string? words, string expected)
    {
        await Post(Mary, "review-item", new ReviewItemAsk(Guid.NewGuid(), true, null), 201);

        await Receive(new CatalogRequestRejected(_id, reason, words));

        var intent = await Get<IntentView>(Mary, $"/api/intents/{_id}");
        Assert.Equal(("declined", expected), (intent.Status, intent.Reason));
    }

    [Fact]
    public async Task An_item_is_for_managers_until_its_approved_and_then_for_everyone()
    {
        await Receive(Summary(1, ItemStatus.Proposed));
        Assert.True(await IsIn("/api/catalog/proposed", Mary));
        Assert.False(await IsIn("/api/catalog", Alice));
        await app.Host.Scenario(s =>
        {
            s.Get.Url("/api/catalog/proposed");
            s.WithRequestHeader(HeaderSignIn.Header, Earl);
            s.StatusCodeShouldBe(403);
        });

        await Receive(Summary(2, ItemStatus.Approved));
        Assert.False(await IsIn("/api/catalog/proposed", Mary));
        Assert.True(await IsIn("/api/catalog", Alice));
    }

    [Fact]
    public async Task Only_managers_retire_an_item_and_then_its_out_of_the_catalog()
    {
        await Receive(Summary(2, ItemStatus.Approved));
        await Post(Earl, "retire-item", new RetireItemAsk(_id), 403);
        var retire = Guid.NewGuid();
        await Post(Mary, "retire-item", new RetireItemAsk(_id), 201, retire);
        Assert.Single(await app.CommandsFor(retire, 1, "CATALOG", "catalog.cmd.retire"));

        await Receive(new CatalogRequestAccepted(retire, _id));
        await Receive(Summary(3, ItemStatus.Retired));

        Assert.Equal("accepted", (await Get<IntentView>(Mary, $"/api/intents/{retire}")).Status);
        Assert.False(await IsIn("/api/catalog", Alice));
    }

    [Fact]
    public async Task Old_news_about_an_item_is_ignored()
    {
        await Receive(Summary(2, ItemStatus.Approved));
        await Receive(Summary(1, ItemStatus.Proposed));
        await Receive(Summary(2, ItemStatus.Approved));

        Assert.True(await IsIn("/api/catalog", Alice));
        Assert.False(await IsIn("/api/catalog/proposed", Mary));
    }
}
