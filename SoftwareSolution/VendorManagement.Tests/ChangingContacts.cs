using System.Text.Json;
using Bobcat;
using Bobcat.Runtime;
using Bobcat.Xunit;
using CatalogMessages;
using Microsoft.Extensions.DependencyInjection;
using ServiceDefaults;
using VendorMessages;
using Wolverine;
using Wolverine.Bobcat;

namespace VendorManagement.Tests;

[BobcatFeature("Changing who to talk to at a vendor")]
public class ChangingContacts : WolverineSpec
{
    private static readonly PointOfContact Pat = new("Pat Jones", "pat@example.com", "555-1212");
    private static readonly PointOfContact PatsNewEmail = Pat with { Email = "pat@new.example.com" };
    private static readonly PointOfContact PatsNewPhone = Pat with { Phone = "555-9999" };

    private readonly VendorManagementHost app;
    private readonly Guid _vendor = Guid.CreateVersion7();
    private readonly Guid _mary = UserId.FromSub("mary");

    public ChangingContacts(VendorManagementHost app) : base(app.Host)
    {
        this.app = app;
        Scenario.IncludeExternalTransports = false;
    }

    private CreateVendor MaryAddsIt =>
        new(_vendor, "Test Vendor", $"https://{_vendor:N}.example.com", Pat, AddedBy: _mary);

    private ChangeContact Change(PointOfContact poc, int version, Guid? by = null, Guid? request = null) =>
        new(request ?? Guid.CreateVersion7(), _vendor, poc, version, by ?? _mary);

    private ContactChangeAccepted Yes(ChangeContact ask) => new(ask.RequestId, _vendor);
    private static ContactChangeRejected No(ChangeContact ask, ContactChangeRejection why) => new(ask.RequestId, why);

    [Fact]
    public async Task Whoever_added_it_can_change_it()
    {
        await GivenReceived(MaryAddsIt);
        var ask = Change(PatsNewEmail, version: 0);

        await WhenReceived(ask);

        ThenEvents(typeof(ContactChanged));
        await ThenTheAnswerIs(ask, Yes(ask));
        var vendor = await TheAggregate<Vendor>(_vendor);
        Assert.Equal((PatsNewEmail, 1), (vendor!.Poc, vendor.ContactVersion));
    }

    [Fact]
    public async Task Nobody_else_can()
    {
        await GivenReceived(MaryAddsIt);
        var ask = Change(PatsNewEmail, version: 0, by: UserId.FromSub("sue"));

        await WhenReceived(ask);

        ThenNoEvents();
        await ThenTheAnswerIs(ask, No(ask, ContactChangeRejection.NotYours));
    }

    // Mary has it open on her laptop and her phone. She fixes the email on one, then the phone on the other.
    [Fact]
    public async Task A_change_from_an_old_version_is_refused_so_it_cant_undo_a_newer_one()
    {
        await GivenReceived(MaryAddsIt);
        await GivenReceived(Change(PatsNewEmail, version: 0));
        var fromThePhone = Change(PatsNewPhone, version: 0);

        await WhenReceived(fromThePhone);

        ThenNoEvents();
        await ThenTheAnswerIs(fromThePhone, No(fromThePhone, ContactChangeRejection.ChangedSinceYouLooked));
        Assert.Equal(PatsNewEmail, (await TheAggregate<Vendor>(_vendor))!.Poc); // the email didn't come back
    }

    // Adding it opens an account with Accounts Payable (PayingVendors), and that moves the vendor's version, not the contact's.
    [Fact]
    public async Task Being_able_to_pay_them_doesnt_make_what_you_were_looking_at_old()
    {
        await GivenReceived(MaryAddsIt);
        var before = await TheAggregate<Vendor>(_vendor);
        Assert.Equal((2, 0), (before!.Version, before.ContactVersion));
        var ask = Change(PatsNewEmail, version: 0);

        await WhenReceived(ask);

        await ThenTheAnswerIs(ask, Yes(ask));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_vendor_that_isnt_there_has_no_contact_to_change(bool itWas)
    {
        if (itWas) await Remove();
        var ask = Change(PatsNewEmail, version: 0);

        await WhenReceived(ask);

        ThenNoEvents();
        await ThenTheAnswerIs(ask, No(ask, ContactChangeRejection.NoSuchVendor));
    }

    // Mary saves, it works, and the answer is lost. The same request comes again, from what's now an old version.
    // If the version were checked first, she'd be told somebody else had changed it. It was her.
    [Fact]
    public async Task Asked_again_after_its_moved_on_a_yes_is_still_a_yes()
    {
        await GivenReceived(MaryAddsIt);
        var ask = Change(PatsNewEmail, version: 0);
        await GivenReceived(ask);
        await GivenReceived(Change(PatsNewPhone, version: 1));

        await WhenReceived(ask);

        ThenNoEvents();
        await ThenTheAnswerIs(ask, Yes(ask), Yes(ask));
        Assert.Equal(PatsNewPhone, (await TheAggregate<Vendor>(_vendor))!.Poc);
    }

    // The noes aren't remembered. This is why they needn't be: after anything that could happen next, each is still true.
    [Theory]
    [InlineData(ContactChangeRejection.NotYours)]
    [InlineData(ContactChangeRejection.ChangedSinceYouLooked)]
    [InlineData(ContactChangeRejection.NoSuchVendor)]
    public async Task Asked_again_after_its_moved_on_each_no_is_still_the_same_no(ContactChangeRejection why)
    {
        await GivenReceived(MaryAddsIt);
        await GivenReceived(Change(PatsNewEmail, version: 0));
        var ask = why switch
        {
            ContactChangeRejection.NotYours => Change(PatsNewPhone, version: 1, by: UserId.FromSub("sue")),
            ContactChangeRejection.ChangedSinceYouLooked => Change(PatsNewPhone, version: 0),
            _ => Change(PatsNewPhone, version: 1),
        };
        if (why == ContactChangeRejection.NoSuchVendor) await Remove();
        await GivenReceived(ask);

        await GivenReceived(Change(Pat, version: 1)); // it moves on
        await WhenReceived(ask);

        ThenNoEvents();
        await ThenTheAnswerIs(ask, No(ask, why), No(ask, why));
    }

    // Both read version 0. Whichever saves second finds it changed, whether they really overlapped or not.
    [Fact]
    public async Task Of_two_at_once_from_one_version_one_is_refused()
    {
        await GivenReceived(MaryAddsIt);
        var (laptop, phone) = (Change(PatsNewEmail, version: 0), Change(PatsNewPhone, version: 0));

        await Task.WhenAll(Send(laptop), Send(phone));

        var answers = new[] { await OnlyAnswerTo(laptop), await OnlyAnswerTo(phone) };
        Assert.Single(answers, a => a is ContactChangeAccepted);
        Assert.Single(answers, a => a is ContactChangeRejected { Reason: ContactChangeRejection.ChangedSinceYouLooked });
        Assert.Equal(1, (await TheAggregate<Vendor>(_vendor))!.ContactVersion);
    }

    private async Task Remove()
    {
        var removal = Guid.CreateVersion7();
        await Send(MaryAddsIt);
        await Send(new RemoveVendor(removal, _vendor, _mary));
        await Send(new VendorIsClosed(removal, _vendor));
    }

    private async Task Send(object message)
    {
        await using var scope = app.Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(message);
    }

    private async Task<object> OnlyAnswerTo(ChangeContact ask)
    {
        var (subject, body) = Assert.Single(await app.Published("VENDOR-REQUESTS", $"vendor-requests.evt.{ask.RequestId}.>", 1));
        return subject.EndsWith(".accepted")
            ? body.Deserialize<ContactChangeAccepted>(JsonSerializerOptions.Web)!
            : body.Deserialize<ContactChangeRejected>(JsonSerializerOptions.Web)!;
    }

    [Then("the answer to {ask} is {answers}")]
    internal async Task ThenTheAnswerIs(ChangeContact ask, params object[] answers)
    {
        var published = await app.Published("VENDOR-REQUESTS", $"vendor-requests.evt.{ask.RequestId}.>", answers.Length);

        Assert.Equal(answers.Length, published.Count);
        Assert.Equal(answers, published.Select((p, i) => p.Body.Deserialize(answers[i].GetType(), JsonSerializerOptions.Web)));
        Assert.All(published, (p, i) =>
            Assert.EndsWith(answers[i] is ContactChangeAccepted ? ".accepted" : ".rejected", p.Subject));
    }
}
