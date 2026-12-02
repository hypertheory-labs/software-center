using Alba;
using Bff.Yarp.Intents;
using Bff.Yarp.Vendors;
using Microsoft.Extensions.DependencyInjection;
using VendorMessages;
using Wolverine;

namespace Bff.Yarp.Tests;

public class RemovingAVendor(BffHost app)
{
    private const string Mary = "mary SoftwareCenter Manager";
    private const string Earl = "earl SoftwareCenter";

    private readonly Guid _id = Guid.NewGuid();
    private readonly Guid _vendor = Guid.NewGuid();
    private string Domain => $"{_vendor:N}.example.com";
    private VendorSummary Summary => new(_vendor, 1, "Acme", $"https://{Domain}", Domain);

    private Task Post(string who, string kind, object ask, int expected, Guid key) => app.Host.Scenario(s =>
    {
        s.Post.Json(ask).ToUrl($"/api/intents/{kind}");
        s.WithRequestHeader("Idempotency-Key", key.ToString());
        s.WithRequestHeader(HeaderSignIn.Header, who);
        s.StatusCodeShouldBe(expected);
    });

    private async Task<T> Get<T>(string url) => (await app.Host.Scenario(s =>
    {
        s.Get.Url(url);
        s.WithRequestHeader(HeaderSignIn.Header, Mary);
    })).ReadAsJson<T>()!;

    private async Task Receive(object message)
    {
        await using var scope = app.Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(message);
    }

    [Fact]
    public async Task Only_managers_ask_and_once()
    {
        await Post(Earl, "remove-vendor", new RemoveVendorAsk(_vendor), 403, _id);
        await Post(Mary, "remove-vendor", new RemoveVendorAsk(_vendor), 201, _id);
        await Post(Mary, "remove-vendor", new RemoveVendorAsk(_vendor), 200, _id);

        var command = Assert.Single(await app.CommandsFor(_id, 1, subject: "vendors.cmd.remove"));
        Assert.Equal(_vendor, command.GetProperty("vendorId").GetGuid());

        await Receive(new VendorRemoveAccepted(_id, _vendor));
        Assert.Equal("accepted", (await Get<IntentView>($"/api/intents/{_id}")).Status);
    }

    [Theory]
    [InlineData(VendorRemovalRejection.HasItems, 1, "It still has an item in the catalog, or waiting for a manager. Deal with that first.")]
    [InlineData(VendorRemovalRejection.HasItems, 2, "It still has 2 items in the catalog, or waiting for a manager. Deal with those first.")]
    [InlineData(VendorRemovalRejection.CatalogDidNotAnswer, 0, "We couldn't check the catalog, so nothing was removed. You can ask again.")]
    public async Task A_no_says_why(VendorRemovalRejection reason, int items, string expected)
    {
        await Post(Mary, "remove-vendor", new RemoveVendorAsk(_vendor), 201, _id);

        await Receive(new VendorRemoveRejected(_id, reason, items));

        var intent = await Get<IntentView>($"/api/intents/{_id}");
        Assert.Equal(("declined", expected), (intent.Status, intent.Reason));
    }

    [Fact]
    public async Task Gone_it_leaves_the_list_once_and_its_domain_can_be_asked_for()
    {
        await Receive(Summary);
        var before = (await Get<VendorListView>("/api/vendors")).Version;

        await Receive(new VendorGone(_vendor, 3));
        await Receive(new VendorGone(_vendor, 3));

        var after = await Get<VendorListView>("/api/vendors");
        Assert.Equal(before + 1, after.Version);
        Assert.DoesNotContain(after.Vendors, v => v.Id == _vendor);
        await Post(Mary, "add-vendor", new AddVendor("Acme", $"https://{Domain}", new("Pat", "pat@example.com", "1")), 201, _id);
        Assert.Equal("pending", (await Get<IntentView>($"/api/intents/{_id}")).Status);
    }

    [Fact]
    public async Task News_that_its_gone_can_come_before_news_of_it()
    {
        await Receive(new VendorGone(_vendor, 3));
        await Receive(Summary);

        Assert.DoesNotContain((await Get<VendorListView>("/api/vendors")).Vendors, v => v.Id == _vendor);
    }
}
