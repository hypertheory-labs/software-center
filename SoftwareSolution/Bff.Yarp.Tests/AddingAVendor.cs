using System.Net.Http.Json;
using Alba;
using Bff.Yarp.Intents;
using Bff.Yarp.Vendors;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using ServiceDefaults;
using VendorMessages;
using Wolverine;

namespace Bff.Yarp.Tests;

public class AddingAVendor(BffHost app)
{
    private const string Mary = "mary";
    private const string Sue = "sue";
    private const string Earl = "earl";

    private readonly Guid _id = Guid.NewGuid();

    // Every test gets a domain of its own, because they share a vendor list.
    private readonly string _domain = $"{Guid.NewGuid():N}.example.com";

    private AddVendor Ask =>
        new("Example", $"https://{_domain}/about", new PointOfContact("Pat Jones", "pat@example.com", "555-1212"));

    private async Task<IScenarioResult> Post(string? who, int expect, AddVendor? ask = null, string? key = null) =>
        await app.Host.Scenario(s =>
        {
            s.Post.Json(ask ?? Ask).ToUrl("/api/intents/add-vendor");
            s.WithRequestHeader("Idempotency-Key", key ?? _id.ToString());
            if (who is not null) s.WithRequestHeader(HeaderSignIn.Header, who);
            s.StatusCodeShouldBe(expect);
        });

    private async Task<IScenarioResult> Get(string who, int expect = 200) => await app.Host.Scenario(s =>
    {
        s.Get.Url($"/api/intents/{_id}");
        s.WithRequestHeader(HeaderSignIn.Header, who);
        s.StatusCodeShouldBe(expect);
    });

    private async Task<VendorListView> Vendors() => (await app.Host.Scenario(s =>
    {
        s.Get.Url("/api/vendors");
        s.WithRequestHeader(HeaderSignIn.Header, Earl);
    })).ReadAsJson<VendorListView>()!;

    private async Task<VendorSummary> SomeoneAddsAVendorThere()
    {
        var vendor = new VendorSummary(Guid.NewGuid(), 1, "Quicker", $"https://{_domain}", _domain);
        await Receive(vendor);
        return vendor;
    }

    private async Task Receive(object answer)
    {
        await using var scope = app.Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(answer);
    }

    [Fact]
    public async Task Asking_creates_a_pending_intent_and_sends_the_command()
    {
        var result = await Post(Mary, 201);

        Assert.Equal($"/api/intents/{_id}", result.Context.Response.Headers.Location);
        Assert.Equal("pending", (await Get(Mary)).ReadAsJson<IntentView>()!.Status);
        var command = Assert.Single(await app.CommandsFor(_id, 1));
        Assert.Equal(UserId.FromSub("mary"), command.GetProperty("addedBy").GetGuid());
    }

    [Fact]
    public async Task Asking_again_with_the_same_key_is_the_same_intent()
    {
        await Post(Mary, 201);
        await Post(Mary, 200);

        await Post(Mary, 422, Ask with { Name = "Something else" });
        await Post(Sue, 422);

        Assert.Single(await app.CommandsFor(_id, 1));
    }

    // A double-click. One is a 201. The others find it already there, or (if it's still being
    // saved) are told so; sending one of those again gets the 200.
    // WHY more than one double-click: the first copy can be saved before the others look, and then nobody gets the 409.
    [Fact]
    public async Task Copies_sent_at_the_same_instant_ask_once()
    {
        for (var tries = 1; ; tries++)
        {
            var id = Guid.NewGuid();
            var statuses = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
            {
                var request = new HttpRequestMessage(HttpMethod.Post, "/api/intents/add-vendor") { Content = JsonContent.Create(Ask) };
                request.Headers.Add("Idempotency-Key", id.ToString());
                request.Headers.Add(HeaderSignIn.Header, Mary);
                return (int)(await app.Host.Server.CreateClient().SendAsync(request, TestContext.Current.CancellationToken)).StatusCode;
            }));

            Assert.Single(statuses, 201);
            Assert.All(statuses, s => Assert.Contains(s, new[] { 200, 201, 409 }));
            await Post(Mary, 200, key: id.ToString());
            Assert.Single(await app.CommandsFor(id, 1));

            if (statuses.Contains(409)) return;
            Assert.True(tries < 25, "Nobody got a 409, so this didn't test what it's for.");
        }
    }

    [Fact]
    public async Task A_yes_says_what_was_made()
    {
        await Post(Mary, 201);

        await Receive(new VendorCreateAccepted(_id, _id));

        var intent = (await Get(Mary)).ReadAsJson<IntentView>()!;
        Assert.Equal(("accepted", (Guid?)_id), (intent.Status, intent.Made));
    }

    [Fact]
    public async Task A_no_says_why_in_words_for_a_person()
    {
        await Post(Mary, 201);
        var existing = Guid.NewGuid();

        await Receive(new VendorCreateRejected(_id, VendorRejection.DomainAlreadyTaken, existing));

        var intent = (await Get(Mary)).ReadAsJson<IntentView>()!;
        Assert.Equal(("declined", $"Another vendor was added at {_domain} just before yours.", (Guid?)existing),
            (intent.Status, intent.Reason, intent.Existing));
    }

    [Fact]
    public async Task Announced_vendors_are_listed_once_and_each_moves_the_version_on()
    {
        var before = await Vendors();

        var vendor = await SomeoneAddsAVendorThere();
        await Receive(vendor);

        var after = await Vendors();
        Assert.Equal(before.Version + 1, after.Version);
        Assert.Equal(new ListedVendor(vendor.Id, "Quicker", vendor.Url, _domain, after.Version),
            Assert.Single(after.Vendors, v => v.Domain == _domain));
    }

    // The first ones are the hard case: they race to create the list, not just to add to it.
    [Fact]
    public async Task The_first_vendors_announced_at_once_are_all_listed()
    {
        await app.Host.Services.GetRequiredService<IDocumentStore>().Advanced.ResetAllData(TestContext.Current.CancellationToken);
        await app.PeopleSaysWhoEveryoneIs(); // it forgot them too
        Assert.Equal(0, (await Vendors()).Version);
        var many = Enumerable.Range(0, 5)
            .Select(n => new VendorSummary(Guid.NewGuid(), 1, $"V{n}", $"https://{n}.{_domain}", $"{n}.{_domain}")).ToArray();

        await Task.WhenAll(many.Select(v => Receive(v)));

        var after = await Vendors();
        Assert.Equal(5, after.Version);
        Assert.Equal(many.Select(v => v.Id).Order(), after.Vendors.Where(v => v.Domain.EndsWith(_domain)).Select(v => v.Id).Order());
    }

    [Fact]
    public async Task A_vendor_on_their_list_is_declined_without_asking()
    {
        var existing = await SomeoneAddsAVendorThere();
        var seen = (await Vendors()).Version;

        var intent = (await Post(Mary, 201, Ask with { ListVersion = seen })).ReadAsJson<IntentView>()!;

        Assert.Equal(("declined", $"There's already a vendor at {_domain}: Quicker.", (Guid?)existing.Id),
            (intent.Status, intent.Reason, intent.Existing));
        Assert.Equal("declined", (await Get(Mary)).ReadAsJson<IntentView>()!.Status);
        // Once a later request's command has arrived, this one's would have too.
        var later = Guid.NewGuid();
        await Post(Mary, 201, Ask with { Url = $"https://later.{_domain}" }, later.ToString());
        Assert.Single(await app.CommandsFor(later, 1));
        Assert.Empty(await app.CommandsFor(_id, 0));
    }

    [Fact]
    public async Task A_vendor_added_since_they_looked_is_declined_and_says_so()
    {
        var seen = (await Vendors()).Version;
        await SomeoneAddsAVendorThere();

        var intent = (await Post(Mary, 201, Ask with { ListVersion = seen })).ReadAsJson<IntentView>()!;

        Assert.Equal(("declined", $"Quicker was added at {_domain} while you were filling this in."), (intent.Status, intent.Reason));
    }

    // The list moved on, but not in a way that matters to this: no need to make them look again.
    [Fact]
    public async Task An_old_list_is_fine_when_nobody_took_the_domain()
    {
        var seen = (await Vendors()).Version;
        await Receive(new VendorSummary(Guid.NewGuid(), 1, "Other", $"https://other.{_domain}", $"other.{_domain}"));

        var intent = (await Post(Mary, 201, Ask with { ListVersion = seen })).ReadAsJson<IntentView>()!;

        Assert.Equal("pending", intent.Status);
        Assert.Single(await app.CommandsFor(_id, 1));
    }

    // By the time they send it again, their own vendor is on the list.
    [Fact]
    public async Task Sending_it_again_after_a_yes_is_still_a_yes()
    {
        await Post(Mary, 201);
        await Receive(new VendorCreateAccepted(_id, _id));
        await Receive(new VendorSummary(_id, 1, Ask.Name, Ask.Url, _domain));

        Assert.Equal("accepted", (await Post(Mary, 200)).ReadAsJson<IntentView>()!.Status);
    }

    [Fact]
    public async Task The_first_answer_stands()
    {
        await Post(Mary, 201);

        await Receive(new VendorCreateAccepted(_id, _id));
        await Receive(new VendorCreateAccepted(_id, _id));
        await Receive(new VendorCreateRejected(_id, VendorRejection.DomainAlreadyTaken, Guid.NewGuid()));

        Assert.Equal("accepted", (await Get(Mary)).ReadAsJson<IntentView>()!.Status);
    }

    [Fact]
    public async Task An_answer_to_someone_elses_request_is_ignored() =>
        await Receive(new VendorCreateAccepted(Guid.NewGuid(), Guid.NewGuid()));

    [Fact]
    public async Task Intents_are_private_to_whoever_asked()
    {
        await Post(Mary, 201);

        await Get(Sue, 404);
        Assert.Contains(await List(Mary), i => i.Id == _id);
        Assert.DoesNotContain(await List(Sue), i => i.Id == _id);

        async Task<IntentView[]> List(string who) => (await app.Host.Scenario(s =>
        {
            s.Get.Url("/api/intents");
            s.WithRequestHeader(HeaderSignIn.Header, who);
        })).ReadAsJson<IntentView[]>()!;
    }

    [Fact]
    public async Task Only_software_center_managers_may_ask()
    {
        await Post(null, 401);
        await Post(Earl, 403);
        await Post("bob Manager", 403);
    }

    [Fact]
    public async Task What_nobody_could_say_yes_to_is_refused_and_not_recorded()
    {
        await Post(Mary, 400, Ask with { Url = "example" });
        await Post(Mary, 400, Ask with { Name = " " });
        await Post(Mary, 400, key: "not-a-uuid");

        await Get(Mary, 404);
    }

    [Fact]
    public void The_same_sub_is_always_the_same_id()
    {
        Assert.Equal(UserId.FromSub("mary"), UserId.FromSub("mary"));
        Assert.NotEqual(UserId.FromSub("mary"), UserId.FromSub("sue"));
        // Worked out separately, with Python's uuid.uuid5.
        Assert.Equal(new Guid("ae677ec8-cee0-5459-b4f2-322d1a92caf4"), UserId.FromSub("mary"));
    }
}
