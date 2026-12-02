using System.Text.Json;
using Bobcat;
using Bobcat.Runtime;
using Bobcat.Xunit;
using CatalogMessages;
using Microsoft.Extensions.DependencyInjection;
using VendorMessages;
using Wolverine;
using Wolverine.Bobcat;

namespace Catalog.Tests;

[BobcatFeature("Proposing, reviewing and retiring catalog items")]
public class ReviewingItems : WolverineSpec
{
    private readonly CatalogHost app;

    public ReviewingItems(CatalogHost app) : base(app.Host)
    {
        this.app = app;
        // The answers go to the BFF, which isn't here: don't wait for someone to receive them.
        Scenario.IncludeExternalTransports = false;
    }

    private readonly ProposeItem _proposal =
        new(Guid.CreateVersion7(), Guid.NewGuid(), "Rider", "2026.2", "An IDE", Guid.NewGuid());

    private Guid ItemId => _proposal.RequestId;

    private ReviewItem Approve() => new(Guid.CreateVersion7(), ItemId, true, null, Guid.NewGuid());
    private ReviewItem TurnDown(string why) => new(Guid.CreateVersion7(), ItemId, false, why, Guid.NewGuid());

    private VendorSummary ItCanBePaid => new(_proposal.VendorId, 2, "JetBrains", "https://example.com", "example.com", CanBePaid: true);

    private CatalogItemSummary Summary(int version, ItemStatus status) =>
        new(ItemId, version, _proposal.VendorId, "Rider", "2026.2", "An IDE", status);

    private static CatalogRequestAccepted Yes(Guid requestId, Guid itemId) => new(requestId, itemId);

    private static CatalogRequestRejected No(Guid requestId, CatalogRejection reason, string? words = null) =>
        new(requestId, reason, words);

    [Fact]
    public async Task A_proposed_item_is_announced_and_its_answer_waits()
    {
        await GivenNoEventsFor<CatalogItem>(ItemId);

        await WhenReceived(_proposal);

        ThenEvents(typeof(ItemProposed));
        await ThenEveryoneIsTold(Summary(1, ItemStatus.Proposed));
        await ThenThereIsNoAnswerTo(ItemId);
    }

    [Fact]
    public async Task Proposing_it_again_while_it_waits_changes_nothing()
    {
        await GivenReceived(_proposal);

        await WhenReceived(_proposal);

        ThenNoEvents();
        await ThenEveryoneIsTold(Summary(1, ItemStatus.Proposed));
        await ThenThereIsNoAnswerTo(ItemId);
    }

    [Fact]
    public async Task Approving_it_answers_the_manager_and_whoever_proposed_it()
    {
        await GivenReceived(ItCanBePaid);
        await GivenReceived(_proposal);

        var review = Approve();
        await WhenReceived(review);

        ThenEvents(typeof(ItemApproved));
        await ThenTheAnswerIs(review.RequestId, Yes(review.RequestId, ItemId));
        await ThenTheAnswerIs(ItemId, Yes(ItemId, ItemId));
        await ThenEveryoneIsTold(Summary(1, ItemStatus.Proposed), Summary(2, ItemStatus.Approved));
        Assert.Equal(2, (await TheAggregate<CatalogItem>(ItemId))!.Version); // what we announced
    }

    [Fact]
    public async Task Turning_it_down_passes_on_why()
    {
        await GivenReceived(_proposal);

        var review = TurnDown("We have three IDEs.");
        await WhenReceived(review);

        ThenEvents(typeof(ItemTurnedDown));
        await ThenTheAnswerIs(review.RequestId, Yes(review.RequestId, ItemId)); // the manager got what they asked for
        await ThenTheAnswerIs(ItemId, No(ItemId, CatalogRejection.TurnedDown, "We have three IDEs."));
        await ThenEveryoneIsTold(Summary(1, ItemStatus.Proposed), Summary(2, ItemStatus.TurnedDown));
    }

    [Fact]
    public async Task The_same_requests_again_get_the_same_answers()
    {
        await GivenReceived(ItCanBePaid);
        var review = Approve();
        await GivenReceived(_proposal);
        await GivenReceived(review);

        await GivenReceived(_proposal);
        await WhenReceived(review);

        ThenNoEvents();
        await ThenTheAnswerIs(ItemId, Yes(ItemId, ItemId), Yes(ItemId, ItemId));
        await ThenTheAnswerIs(review.RequestId, Yes(review.RequestId, ItemId), Yes(review.RequestId, ItemId));
    }

    [Theory]
    [InlineData(true, CatalogRejection.AlreadyApproved)]
    [InlineData(false, CatalogRejection.AlreadyTurnedDown)]
    public async Task The_first_review_stands(bool approved, CatalogRejection expected)
    {
        await GivenReceived(ItCanBePaid);
        await GivenReceived(_proposal);
        await GivenReceived(approved ? Approve() : TurnDown("No."));

        var second = approved ? TurnDown("No.") : Approve();
        await WhenReceived(second);

        ThenNoEvents();
        await ThenTheAnswerIs(second.RequestId, No(second.RequestId, expected));
    }

    [Fact]
    public async Task Until_its_vendor_can_be_paid_it_cant_be_approved_and_goes_on_waiting()
    {
        await GivenReceived(_proposal);

        var early = Approve();
        await WhenReceived(early);

        ThenEvents(typeof(ApprovalRefused));
        var notYet = No(early.RequestId, CatalogRejection.VendorCannotBePaidYet);
        await ThenTheAnswerIs(early.RequestId, notYet);
        await ThenThereIsNoAnswerTo(ItemId); // whoever proposed it is still waiting

        await Send(ItCanBePaid);
        await Send(early); // the same request, so the same answer
        await ThenTheAnswerIs(early.RequestId, notYet, notYet);
        await ThenThereIsNoAnswerTo(ItemId);

        var later = Approve();
        await Send(later);
        await ThenTheAnswerIs(later.RequestId, Yes(later.RequestId, ItemId));
        await ThenTheAnswerIs(ItemId, Yes(ItemId, ItemId));
        await ThenEveryoneIsTold(Summary(1, ItemStatus.Proposed), Summary(3, ItemStatus.Approved));
    }

    [Fact]
    public async Task It_can_be_turned_down_whether_its_vendor_can_be_paid_or_not()
    {
        await GivenReceived(_proposal);

        await WhenReceived(TurnDown("No."));

        ThenEvents(typeof(ItemTurnedDown));
    }

    [Fact]
    public async Task An_item_nobody_proposed_cant_be_reviewed()
    {
        var review = Approve();

        await WhenReceived(review);

        ThenNoEvents();
        await ThenTheAnswerIs(review.RequestId, No(review.RequestId, CatalogRejection.NoSuchItem));
    }

    [Fact]
    public async Task An_approved_item_can_be_retired_and_the_earlier_answers_stay_the_same()
    {
        await GivenReceived(ItCanBePaid);
        var (review, retire) = (Approve(), new RetireItem(Guid.CreateVersion7(), ItemId, Guid.NewGuid()));
        await GivenReceived(_proposal);
        await GivenReceived(review);

        await WhenReceived(retire);

        ThenEvents(typeof(ItemRetired));
        await ThenTheAnswerIs(retire.RequestId, Yes(retire.RequestId, ItemId));
        await ThenEveryoneIsTold(
            Summary(1, ItemStatus.Proposed), Summary(2, ItemStatus.Approved), Summary(3, ItemStatus.Retired));

        foreach (var again in new object[] { _proposal, review, retire }) await Send(again);
        await ThenTheAnswerIs(ItemId, Yes(ItemId, ItemId), Yes(ItemId, ItemId));
        await ThenTheAnswerIs(review.RequestId, Yes(review.RequestId, ItemId), Yes(review.RequestId, ItemId));
        await ThenTheAnswerIs(retire.RequestId, Yes(retire.RequestId, ItemId), Yes(retire.RequestId, ItemId));
    }

    [Theory]
    [InlineData("proposed", CatalogRejection.NotApproved)]
    [InlineData("turned down", CatalogRejection.NotApproved)]
    [InlineData("retired", CatalogRejection.AlreadyRetired)]
    [InlineData("missing", CatalogRejection.NoSuchItem)]
    public async Task Only_an_approved_item_can_be_retired(string now, CatalogRejection expected)
    {
        await GivenReceived(ItCanBePaid);
        if (now != "missing") await GivenReceived(_proposal);
        if (now == "turned down") await GivenReceived(TurnDown("No."));
        if (now == "retired")
        {
            await GivenReceived(Approve());
            await GivenReceived(new RetireItem(Guid.CreateVersion7(), ItemId, Guid.NewGuid()));
        }

        var retire = new RetireItem(Guid.CreateVersion7(), ItemId, Guid.NewGuid());
        await WhenReceived(retire);

        ThenNoEvents();
        await ThenTheAnswerIs(retire.RequestId, No(retire.RequestId, expected));
    }

    // Not a Bobcat scenario: WhileActing's other writer uses a new stream, and this race is for one.
    [Fact]
    public async Task Of_many_managers_at_once_one_decides_and_the_rest_are_told()
    {
        await Send(ItCanBePaid);
        await Send(_proposal);
        var reviews = Enumerable.Range(0, 6).Select(_ => Approve()).ToArray();

        await Task.WhenAll(reviews.Select(Send));

        var answers = new List<string>();
        foreach (var review in reviews)
            answers.Add(Assert.Single(await app.Published("CATALOG-REQUESTS", $"catalog-requests.evt.{review.RequestId}.>", 1)).Subject);
        Assert.Single(answers, a => a.EndsWith(".accepted"));
        await ThenTheAnswerIs(ItemId, Yes(ItemId, ItemId));
    }

    private async Task Send(object command)
    {
        await using var scope = app.Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(command);
    }

    [Then("the answer to {requestId} is {answers}")]
    internal async Task ThenTheAnswerIs(Guid requestId, params object[] answers)
    {
        var published = await app.Published("CATALOG-REQUESTS", $"catalog-requests.evt.{requestId}.>", answers.Length);

        Assert.Equal(
            answers.Select(a => $"catalog-requests.evt.{requestId}.{(a is CatalogRequestAccepted ? "accepted" : "rejected")}"),
            published.Select(p => p.Subject));
        Assert.Equal(answers, published.Select((p, i) => p.Body.Deserialize(answers[i].GetType(), JsonSerializerOptions.Web)));
    }

    [Then("there's no answer yet to {requestId}")]
    internal async Task ThenThereIsNoAnswerTo(Guid requestId)
    {
        // Something sent later has arrived, so an answer would have too.
        var later = new ReviewItem(Guid.CreateVersion7(), Guid.NewGuid(), true, null, Guid.NewGuid());
        await using var scope = app.Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(later);
        Assert.Single(await app.Published("CATALOG-REQUESTS", $"catalog-requests.evt.{later.RequestId}.>", 1));

        Assert.Empty(await app.Published("CATALOG-REQUESTS", $"catalog-requests.evt.{requestId}.>", 0));
    }

    // Whatever order they arrive in, and each version once.
    [Then("everyone is told {summaries}")]
    internal async Task ThenEveryoneIsTold(params CatalogItemSummary[] summaries)
    {
        var published = await app.Published("CATALOG", $"catalog.evt.{ItemId}.>", summaries.Length);

        Assert.Equal(summaries,
            published.Select(p => p.Body.Deserialize<CatalogItemSummary>(JsonSerializerOptions.Web)!).OrderBy(s => s.Version));
        Assert.All(published, p => Assert.EndsWith(
            p.Body.Deserialize<CatalogItemSummary>(JsonSerializerOptions.Web)!.Status.ToString().ToLowerInvariant(), p.Subject));
    }
}
