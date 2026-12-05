using System.Text.Json;
using Bobcat;
using Bobcat.Runtime;
using Bobcat.Xunit;
using CatalogMessages;
using Microsoft.Extensions.DependencyInjection;
using VendorMessages;
using Wolverine;
using Wolverine.Bobcat;

namespace VendorManagement.Tests;

/// <summary>These play Catalog: they say what it would, in every order it could arrive.</summary>
[BobcatFeature("Removing vendors")]
public class RemovingVendors : WolverineSpec
{
    private readonly VendorManagementHost app;

    public RemovingVendors(VendorManagementHost app) : base(app.Host)
    {
        this.app = app;
        Scenario.IncludeExternalTransports = false;
    }

    private readonly string _domain = $"{Guid.NewGuid():N}.example.com";
    private readonly Guid _vendor = Guid.CreateVersion7();
    private readonly Guid _removal = Guid.CreateVersion7();

    private CreateVendor Add(Guid id) => new(id, "Test Vendor", $"https://{_domain}", new("Pat", "pat@example.com", "1"), Guid.NewGuid());
    private RemoveVendor Remove(Guid? removal = null) => new(removal ?? _removal, _vendor, Guid.NewGuid());
    private VendorIsClosed ItsClosed => new(_removal, _vendor);
    private VendorHasItems ItHasItems => new(_removal, _vendor, 2);
    private RemovalTookTooLong TooLong => new(_vendor, _removal);

    private VendorRemoveAccepted Yes => new(_removal, _vendor);
    private VendorRemoveRejected No(VendorRemovalRejection reason, int items = 0) => new(_removal, reason, items);

    [Fact]
    public async Task Catalog_is_asked_first_and_the_answer_waits()
    {
        await GivenReceived(Add(_vendor));

        await WhenReceived(Remove());

        ThenEvents(typeof(VendorRemovalStarted));
        await ThenCatalogIsToldTo("close", new CloseVendor(_removal, _vendor));
        await ThenTheAnswerIs(_removal);
    }

    [Fact]
    public async Task Closed_in_catalog_its_removed_and_everyone_is_told()
    {
        await GivenReceived(Add(_vendor));
        await GivenReceived(Remove());

        await WhenReceived(ItsClosed);

        ThenEvents(typeof(VendorRemoved));
        await ThenTheAnswerIs(_removal, Yes);
        var gone = Assert.Single(await app.Published("VENDORS", $"vendors.evt.{_vendor}.removed", 1));
        Assert.Equal(new VendorGone(_vendor, 4), gone.Body.Deserialize<VendorGone>(JsonSerializerOptions.Web));
        Assert.Equal(4, (await TheAggregate<Vendor>(_vendor))!.Version); // what we announced
    }

    [Fact]
    public async Task With_items_its_refused_and_can_be_asked_again_later()
    {
        await GivenReceived(Add(_vendor));
        await GivenReceived(Remove());

        await WhenReceived(ItHasItems);

        ThenEvents(typeof(VendorRemovalRefused));
        await ThenTheAnswerIs(_removal, No(VendorRemovalRejection.HasItems, 2));

        var later = Guid.CreateVersion7();
        await Send(Remove(later));
        await Send(new VendorIsClosed(later, _vendor));
        await ThenTheAnswerIs(later, new VendorRemoveAccepted(later, _vendor));
    }

    [Fact]
    public async Task With_no_word_from_catalog_we_give_up_and_tell_it_to_undo()
    {
        await GivenReceived(Add(_vendor));
        await GivenReceived(Remove());

        await WhenReceived(TooLong);

        ThenEvents(typeof(VendorRemovalRefused));
        await ThenTheAnswerIs(_removal, No(VendorRemovalRejection.CatalogDidNotAnswer));
        await ThenCatalogIsToldTo("reopen", new ReopenVendor(_removal, _vendor));
    }

    // Catalog did close it, and we heard after giving up. The vendor stays, so it has to be opened.
    [Fact]
    public async Task Closed_too_late_its_not_removed_and_catalog_is_told_to_undo()
    {
        await GivenReceived(Add(_vendor));
        await GivenReceived(Remove());
        await GivenReceived(TooLong);

        await WhenReceived(ItsClosed);

        ThenNoEvents();
        await ThenTheAnswerIs(_removal, No(VendorRemovalRejection.CatalogDidNotAnswer));
        var reopen = new ReopenVendor(_removal, _vendor);
        await ThenCatalogIsToldTo("reopen", reopen, reopen);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Once_its_decided_later_news_changes_nothing(bool removed)
    {
        await GivenReceived(Add(_vendor));
        await GivenReceived(Remove());
        await GivenReceived(removed ? ItsClosed : ItHasItems);

        await GivenReceived(TooLong);
        await GivenReceived(ItHasItems);
        if (removed) await GivenReceived(ItsClosed);
        await WhenReceived(Remove()); // and the same request again gets the same answer

        ThenNoEvents();
        object answer = removed ? Yes : No(VendorRemovalRejection.HasItems, 2);
        await ThenTheAnswerIs(_removal, answer, answer);
        await ThenCatalogIsToldTo("reopen"); // never
    }

    [Fact]
    public async Task A_second_removal_is_refused_and_stays_refused()
    {
        var second = Guid.CreateVersion7();
        await GivenReceived(Add(_vendor));
        await GivenReceived(Remove());

        await WhenReceived(Remove(second));

        var no = new VendorRemoveRejected(second, VendorRemovalRejection.AlreadyBeingRemoved);
        await ThenTheAnswerIs(second, no);
        // The first one fails, so there's nothing in the second one's way. It's still a no.
        await Send(ItHasItems);
        await Send(Remove(second));
        await ThenTheAnswerIs(second, no, no);
    }

    [Theory]
    [InlineData(true, VendorRemovalRejection.AlreadyRemoved)]
    [InlineData(false, VendorRemovalRejection.NoSuchVendor)]
    public async Task A_vendor_that_isnt_there_cant_be_removed(bool itWas, VendorRemovalRejection expected)
    {
        if (itWas)
            foreach (var message in new object[] { Add(_vendor), Remove(), ItsClosed })
                await GivenReceived(message);
        var late = Guid.CreateVersion7();

        await WhenReceived(Remove(late));

        ThenNoEvents();
        await ThenTheAnswerIs(late, new VendorRemoveRejected(late, expected));
    }

    [Fact]
    public async Task Its_domain_is_free_again_but_earlier_requests_get_their_earlier_answers()
    {
        var (refused, next) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        foreach (var message in new object[] { Add(_vendor), Add(refused), Remove(), ItsClosed }) await GivenReceived(message);

        await GivenReceived(Add(refused));
        await GivenReceived(Add(_vendor));
        await WhenReceived(Add(next));

        ThenEvents(typeof(VendorAdded));
        await ThenTheAnswerIs(next, new VendorCreateAccepted(next, next));
        var yes = new VendorCreateAccepted(_vendor, _vendor);
        await ThenTheAnswerIs(_vendor, yes, yes);
        var no = new VendorCreateRejected(refused, VendorRejection.DomainAlreadyTaken, _vendor);
        await ThenTheAnswerIs(refused, no, no);
    }

    private async Task Send(object message)
    {
        await using var scope = app.Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(message);
    }

    [Then("the answer to {requestId} is {answers}")]
    internal async Task ThenTheAnswerIs(Guid requestId, params object[] answers)
    {
        var published = await app.Published("VENDOR-REQUESTS", $"vendor-requests.evt.{requestId}.>", answers.Length);

        Assert.Equal(answers.Length, published.Count);
        Assert.Equal(answers, published.Select((p, i) => p.Body.Deserialize(answers[i].GetType(), JsonSerializerOptions.Web)));
        Assert.All(published, (p, i) =>
            Assert.EndsWith(answers[i] is VendorRemoveAccepted or VendorCreateAccepted ? ".accepted" : ".rejected", p.Subject));
    }

    [Then("catalog is told to {command} it: {messages}")]
    internal async Task ThenCatalogIsToldTo(string command, params object[] messages)
    {
        for (var attempt = 0; ; attempt++)
        {
            var ours = (await app.Published("CATALOG-COMMANDS", $"catalog.cmd.{command}", 0))
                .Where(p => p.Body.GetProperty("vendorId").GetGuid() == _vendor).ToList();
            if (ours.Count < messages.Length && attempt < 50)
            {
                await Task.Delay(100);
                continue;
            }

            Assert.Equal(messages, ours.Select((p, i) => p.Body.Deserialize(messages[i].GetType(), JsonSerializerOptions.Web)));
            return;
        }
    }
}
