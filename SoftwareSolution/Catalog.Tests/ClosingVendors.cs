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

[BobcatFeature("Closing a vendor to new items")]
public class ClosingVendors : WolverineSpec
{
    private readonly CatalogHost app;

    public ClosingVendors(CatalogHost app) : base(app.Host)
    {
        this.app = app;
        Scenario.IncludeExternalTransports = false;
    }

    private readonly Guid _vendor = Guid.NewGuid();
    private readonly Guid _removal = Guid.CreateVersion7();

    private ProposeItem Propose() => new(Guid.CreateVersion7(), _vendor, "Rider", "2026.2", "An IDE", Guid.NewGuid());
    private static ReviewItem Approve(ProposeItem item) => new(Guid.CreateVersion7(), item.RequestId, true, null, Guid.NewGuid());
    private static ReviewItem TurnDown(ProposeItem item) => new(Guid.CreateVersion7(), item.RequestId, false, "No.", Guid.NewGuid());
    private static RetireItem Retire(ProposeItem item) => new(Guid.CreateVersion7(), item.RequestId, Guid.NewGuid());

    private VendorSummary ItCanBePaid => new(_vendor, 2, "JetBrains", "https://example.com", "example.com", CanBePaid: true);

    private CloseVendor Close => new(_removal, _vendor);
    private ReopenVendor Reopen => new(_removal, _vendor);

    [Fact]
    public async Task With_no_items_its_closed_and_new_ones_are_refused()
    {
        await WhenReceived(Close);

        await ThenTheRemovalHears(new VendorIsClosed(_removal, _vendor));
        var late = Propose();
        await Send(late);
        await ThenTheProposalIsRefused(late, times: 1);
    }

    [Fact]
    public async Task Items_waiting_or_approved_count_and_ones_turned_down_or_retired_dont()
    {
        var (waiting, approved, turnedDown, retired) = (Propose(), Propose(), Propose(), Propose());
        foreach (var command in new object[]
                 {
                     ItCanBePaid, waiting, approved, turnedDown, retired,
                     Approve(approved), TurnDown(turnedDown), Approve(retired), Retire(retired),
                 })
            await GivenReceived(command);

        await WhenReceived(Close);

        ThenNoEvents();
        await ThenTheRemovalHears(new VendorHasItems(_removal, _vendor, 2));
        // And it's still open.
        var another = Propose();
        await Send(another);
        Assert.Equal(ItemStatus.Proposed, (await TheAggregate<CatalogItem>(another.RequestId))!.Status);
    }

    [Fact]
    public async Task Once_they_are_dealt_with_it_can_be_closed()
    {
        var (first, second) = (Propose(), Propose());
        foreach (var command in new object[] { ItCanBePaid, first, second, Approve(first), TurnDown(second), Retire(first) })
            await GivenReceived(command);

        await WhenReceived(Close);

        await ThenTheRemovalHears(new VendorIsClosed(_removal, _vendor));
    }

    [Fact]
    public async Task Closing_again_for_the_same_removal_gets_the_same_answer()
    {
        await GivenReceived(Close);

        await WhenReceived(Close);

        ThenNoEvents();
        var closed = new VendorIsClosed(_removal, _vendor);
        await ThenTheRemovalHears(closed, closed);
    }

    [Fact]
    public async Task Called_off_it_takes_items_again_but_an_earlier_no_stays_a_no()
    {
        var early = Propose();
        await GivenReceived(Close);
        await GivenReceived(early);

        await WhenReceived(Reopen);

        var later = Propose();
        await Send(later);
        Assert.Equal(ItemStatus.Proposed, (await TheAggregate<CatalogItem>(later.RequestId))!.Status);
        await Send(early);
        await ThenTheProposalIsRefused(early, times: 2);
    }

    // They're two messages, and nothing promises they arrive in order.
    [Fact]
    public async Task Called_off_before_it_was_asked_it_never_closes()
    {
        await GivenReceived(Reopen);

        await WhenReceived(Close);

        ThenNoEvents();
        var item = Propose();
        await Send(item);
        Assert.Equal(ItemStatus.Proposed, (await TheAggregate<CatalogItem>(item.RequestId))!.Status);
    }

    [Fact]
    public async Task Calling_off_an_old_removal_doesnt_undo_a_newer_one()
    {
        var newer = new CloseVendor(Guid.CreateVersion7(), _vendor);
        await GivenReceived(Close);
        await GivenReceived(newer);

        await WhenReceived(Reopen);

        var late = Propose();
        await Send(late);
        await ThenTheProposalIsRefused(late, times: 1);
    }

    // Both look: no items, and not closed. Then someone else's proposal saves first.
    [Fact]
    public async Task An_item_proposed_while_its_closing_keeps_it_open()
    {
        WhileActing(new ItemProposed(Guid.CreateVersion7(), _vendor, "Rider", "2026.2", "", Guid.NewGuid(), DateTimeOffset.UtcNow));
        await WhenReceived(Close);

        ThenRetried();
        await ThenTheRemovalHears(new VendorHasItems(_removal, _vendor, 1));
    }

    [Fact]
    public async Task An_item_proposed_as_it_closes_is_refused()
    {
        var item = Propose();

        WhileActing(new VendorClosed(_vendor, _removal, DateTimeOffset.UtcNow));
        await WhenReceived(item);

        ThenRetried();
        await ThenTheProposalIsRefused(item, times: 1);
    }

    private async Task Send(object command)
    {
        await using var scope = app.Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(command);
    }

    [Then("the removal hears {answers}")]
    internal async Task ThenTheRemovalHears(params object[] answers)
    {
        var published = await app.Published("CATALOG", $"catalog.closing.{_removal}.>", answers.Length);

        Assert.Equal(answers, published.Select((p, i) => p.Body.Deserialize(answers[i].GetType(), JsonSerializerOptions.Web)));
        Assert.All(published, (p, i) => Assert.EndsWith(answers[i] is VendorIsClosed ? ".closed" : ".has-items", p.Subject));
    }

    [Then("{item} is refused, because the vendor is closed")]
    internal async Task ThenTheProposalIsRefused(ProposeItem item, int times)
    {
        var published = await app.Published("CATALOG-REQUESTS", $"catalog-requests.evt.{item.RequestId}.>", times);

        Assert.Equal(times, published.Count);
        Assert.All(published, p => Assert.Equal(
            new CatalogRequestRejected(item.RequestId, CatalogRejection.VendorClosed),
            p.Body.Deserialize<CatalogRequestRejected>(JsonSerializerOptions.Web)));
    }
}
