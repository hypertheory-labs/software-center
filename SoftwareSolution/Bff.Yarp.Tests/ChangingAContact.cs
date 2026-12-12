using Alba;
using Bff.Yarp.Intents;
using Microsoft.Extensions.DependencyInjection;
using ServiceDefaults;
using VendorMessages;
using Wolverine;

namespace Bff.Yarp.Tests;

public class ChangingAContact(BffHost app)
{
    private readonly Guid _id = Guid.NewGuid();
    private readonly Guid _vendor = Guid.NewGuid();
    private ChangeContactAsk Ask => new(_vendor, new("Pat", "pat@new.example.com", "1"), Version: 3, Name: "Acme");

    private Task Post(string who, int expected) => app.Host.Scenario(s =>
    {
        s.Post.Json(Ask).ToUrl("/api/intents/change-contact");
        s.WithRequestHeader("Idempotency-Key", _id.ToString());
        s.WithRequestHeader(HeaderSignIn.Header, who);
        s.StatusCodeShouldBe(expected);
    });

    private async Task<IntentView> Intent() => (await app.Host.Scenario(s =>
    {
        s.Get.Url($"/api/intents/{_id}");
        s.WithRequestHeader(HeaderSignIn.Header, "earl");
    })).ReadAsJson<IntentView>()!;

    private async Task Receive(object message)
    {
        await using var scope = app.Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(message);
    }

    // Earl's a member, not a manager. Whether it's his vendor is for VendorManagement to say.
    [Fact]
    public async Task Anyone_in_the_software_center_asks_and_once()
    {
        await Post($"newcomer-{Guid.NewGuid():N}", 403);
        await Post("earl", 201);
        await Post("earl", 200);

        var command = Assert.Single(await app.CommandsFor(_id, 1, subject: "vendors.cmd.change-contact"));
        Assert.Equal(
            (_vendor, "pat@new.example.com", 3, UserId.FromSub("earl")),
            (command.GetProperty("vendorId").GetGuid(), command.GetProperty("poc").GetProperty("email").GetString(),
                command.GetProperty("contactVersion").GetInt32(), command.GetProperty("changedBy").GetGuid()));

        await Receive(new ContactChangeAccepted(_id, _vendor));
        Assert.Equal("accepted", (await Intent()).Status);
    }

    [Theory]
    [InlineData(ContactChangeRejection.ChangedSinceYouLooked, "Its contact was changed while you were editing. Look again.")]
    [InlineData(ContactChangeRejection.NotYours, "Only whoever added Acme can change its contact.")]
    [InlineData(ContactChangeRejection.NoSuchVendor, "We don't have that vendor.")]
    public async Task A_no_says_why(ContactChangeRejection reason, string expected)
    {
        await Post("earl", 201);

        await Receive(new ContactChangeRejected(_id, reason));

        var intent = await Intent();
        Assert.Equal(("declined", expected), (intent.Status, intent.Reason));
    }
}
