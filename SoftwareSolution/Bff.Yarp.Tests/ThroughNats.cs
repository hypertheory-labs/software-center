using Alba;
using Bff.Yarp.Catalog;
using Bff.Yarp.Intents;
using Bff.Yarp.Vendors;
using CatalogMessages;
using PeopleMessages;
using VendorMessages;

namespace Bff.Yarp.Tests;

/// <summary>What the BFF is told, the way it's really told, and what a page would see. The other tests hand it messages from inside.</summary>
/// <remarks>
/// It's only about whether they arrive. What's done about them is in the other tests. And people's roles always come this
/// way (<see cref="BffHost.PeopleSays"/>).
/// </remarks>
public class ThroughNats(BffHost app)
{
    private const string Mary = "mary";

    private readonly Guid _vendor = Guid.NewGuid();
    private readonly Guid _item = Guid.NewGuid();

    [Fact]
    public async Task A_vendor_comes_and_goes()
    {
        var vendor = new VendorSummary(_vendor, 1, "Acme", $"https://{_vendor:N}.example.com", $"{_vendor:N}.example.com");

        await app.Put($"vendors.evt.{_vendor}.created", vendor);
        await Until(async () => await Listed() is { CanBePaid: false });

        await app.Put($"vendors.evt.{_vendor}.payable", vendor with { Version = 2, CanBePaid = true });
        await Until(async () => await Listed() is { CanBePaid: true });

        await app.Put($"vendors.evt.{_vendor}.removed", new VendorGone(_vendor, 3));
        await Until(async () => await Listed() is null);
    }

    [Fact]
    public async Task An_item_comes_and_goes()
    {
        await app.Put($"catalog.evt.{_item}.proposed", Item(1, ItemStatus.Proposed));
        await Until(() => IsIn("/api/catalog/proposed"));

        await app.Put($"catalog.evt.{_item}.approved", Item(2, ItemStatus.Approved));
        await Until(() => IsIn("/api/catalog"));

        await app.Put($"catalog.evt.{_item}.retired", Item(3, ItemStatus.Retired));
        await Until(async () => !await IsIn("/api/catalog"));
    }

    [Fact]
    public async Task Or_its_turned_down()
    {
        await app.Put($"catalog.evt.{_item}.proposed", Item(1, ItemStatus.Proposed));
        await Until(() => IsIn("/api/catalog/proposed"));

        await app.Put($"catalog.evt.{_item}.turneddown", Item(2, ItemStatus.TurnedDown));
        await Until(async () => !await IsIn("/api/catalog/proposed"));
    }

    [Fact]
    public async Task Whoever_asked_gets_a_yes_or_a_no()
    {
        var (yes, no) = (await AskToRemoveTheVendor(), await AskToRemoveTheVendor());
        await app.Put($"vendor-requests.evt.{yes}.accepted", new VendorRemoveAccepted(yes, _vendor));
        await app.Put($"vendor-requests.evt.{no}.rejected", new VendorRemoveRejected(no, VendorRemovalRejection.HasItems, 1));
        await Until(async () => await Status(yes) == "accepted");
        await Until(async () => await Status(no) == "declined");

        (yes, no) = (await AskToChangeItsContact(), await AskToChangeItsContact());
        await app.Put($"vendor-requests.evt.{yes}.accepted", new ContactChangeAccepted(yes, _vendor));
        await app.Put($"vendor-requests.evt.{no}.rejected", new ContactChangeRejected(no, ContactChangeRejection.ChangedSinceYouLooked));
        await Until(async () => await Status(yes) == "accepted");
        await Until(async () => await Status(no) == "declined");

        (yes, no) = (await AskToApproveTheItem(), await AskToApproveTheItem());
        await app.Put($"catalog-requests.evt.{yes}.accepted", new CatalogRequestAccepted(yes, _item));
        await app.Put($"catalog-requests.evt.{no}.rejected", new CatalogRequestRejected(no, CatalogRejection.AlreadyApproved));
        await Until(async () => await Status(yes) == "accepted");
        await Until(async () => await Status(no) == "declined");

        var admin = $"admin-{Guid.NewGuid():N}";
        await app.PeopleSays(admin, 2, Role.Admin);
        (yes, no) = (await AskToMakeEarlAMember(admin), await AskToMakeEarlAMember(admin));
        await app.Put($"people-requests.evt.{yes}.accepted", new RoleChangeAccepted(yes, Guid.NewGuid()));
        await app.Put($"people-requests.evt.{no}.rejected", new RoleChangeRejected(no, RoleRejection.ChangedSinceYouLooked));
        await Until(async () => await Status(yes, admin) == "accepted");
        await Until(async () => await Status(no, admin) == "declined");
    }

    private CatalogItemSummary Item(int version, ItemStatus status) => new(_item, version, _vendor, "Rider", "2026.2", "An IDE", status);

    private Task<Guid> AskToRemoveTheVendor() => Ask("remove-vendor", new RemoveVendorAsk(_vendor));
    private Task<Guid> AskToChangeItsContact() =>
        Ask("change-contact", new ChangeContactAsk(_vendor, new PointOfContact("Pat", "pat@example.com", "1"), 0));
    private Task<Guid> AskToApproveTheItem() => Ask("review-item", new ReviewItemAsk(_item, true, null));

    private Task<Guid> AskToMakeEarlAMember(string admin) => Ask("change-role", new ChangeRoleAsk(Guid.NewGuid(), "Member", 2, "Earl"), admin);

    private async Task<Guid> Ask(string kind, object ask, string who = Mary)
    {
        var id = Guid.NewGuid();
        await app.Host.Scenario(s =>
        {
            s.Post.Json(ask).ToUrl($"/api/intents/{kind}");
            s.WithRequestHeader("Idempotency-Key", id.ToString());
            s.WithRequestHeader(HeaderSignIn.Header, who);
            s.StatusCodeShouldBe(201);
        });
        return id;
    }

    private async Task<ListedVendor?> Listed() => (await Get<VendorListView>("/api/vendors")).Vendors.SingleOrDefault(v => v.Id == _vendor);
    private async Task<bool> IsIn(string url) => (await Get<List<CatalogItemView>>(url)).Any(i => i.Id == _item);
    private async Task<string> Status(Guid intent, string who = Mary) => (await Get<IntentView>($"/api/intents/{intent}", who)).Status;

    private async Task<T> Get<T>(string url, string who = Mary) => (await app.Host.Scenario(s =>
    {
        s.Get.Url(url);
        s.WithRequestHeader(HeaderSignIn.Header, who);
    })).ReadAsJson<T>()!;

    private static async Task Until(Func<Task<bool>> so)
    {
        for (var attempt = 0; !await so(); attempt++)
        {
            Assert.True(attempt < 100, "It never happened. Did the BFF hear?");
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
    }
}
