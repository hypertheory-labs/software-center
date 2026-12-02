using Alba;
using Bff.Yarp.Extensions;
using Bff.Yarp.Intents;
using Microsoft.Extensions.DependencyInjection;
using VendorMessages;
using Wolverine;

namespace Bff.Yarp.Tests;

public class AddingAVendor(BffHost app)
{
    private const string Mary = "mary SoftwareCenter Manager";
    private const string Sue = "sue SoftwareCenter Manager";
    private const string Earl = "earl SoftwareCenter";

    private static readonly AddVendor Ask =
        new("Example", "https://example.com/about", new PointOfContact("Pat Jones", "pat@example.com", "555-1212"));

    private readonly Guid _id = Guid.NewGuid();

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

    private async Task Answer(object answer)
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

        await Post(Mary, 409, Ask with { Name = "Something else" });
        await Post(Sue, 409);

        Assert.Single(await app.CommandsFor(_id, 1));
    }

    [Fact]
    public async Task A_yes_says_what_was_made()
    {
        await Post(Mary, 201);

        await Answer(new VendorCreateAccepted(_id, _id));

        var intent = (await Get(Mary)).ReadAsJson<IntentView>()!;
        Assert.Equal(("accepted", (Guid?)_id), (intent.Status, intent.Made));
    }

    [Fact]
    public async Task A_no_says_why_in_words_for_a_person()
    {
        await Post(Mary, 201);
        var existing = Guid.NewGuid();

        await Answer(new VendorCreateRejected(_id, VendorRejection.DomainAlreadyTaken, existing));

        var intent = (await Get(Mary)).ReadAsJson<IntentView>()!;
        Assert.Equal(("declined", "There's already a vendor at example.com.", (Guid?)existing),
            (intent.Status, intent.Reason, intent.Existing));
    }

    [Fact]
    public async Task The_first_answer_stands()
    {
        await Post(Mary, 201);

        await Answer(new VendorCreateAccepted(_id, _id));
        await Answer(new VendorCreateAccepted(_id, _id));
        await Answer(new VendorCreateRejected(_id, VendorRejection.DomainAlreadyTaken, Guid.NewGuid()));

        Assert.Equal("accepted", (await Get(Mary)).ReadAsJson<IntentView>()!.Status);
    }

    [Fact]
    public async Task An_answer_to_someone_elses_request_is_ignored() =>
        await Answer(new VendorCreateAccepted(Guid.NewGuid(), Guid.NewGuid()));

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
