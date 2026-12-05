using PeopleMessages;
using ServiceDefaults;

namespace People.Tests;

public class ChangingRoles(PeopleHost app) : AskingPeople(app)
{
    [Fact]
    public async Task The_admin_makes_somebody_a_manager_and_everyone_is_told()
    {
        var pat = Somebody();
        await HasTurnedUp(pat);

        Assert.Null(await Make(pat, Role.Manager, version: 1));

        var now = await Find(pat);
        Assert.Equal((Role.Manager, 2), (now!.Role, now.Version));
        Assert.Equal([new PersonSummary(UserId.FromSub(pat), 2, Role.Manager)], await App.Told(pat, 1));
    }

    [Fact]
    public async Task And_can_take_it_away()
    {
        var pat = Somebody();
        await HasTurnedUp(pat);
        await Make(pat, Role.Manager, version: 1);

        Assert.Null(await Make(pat, Role.Newcomer, version: 2));

        Assert.Equal(new PersonSummary(UserId.FromSub(pat), 3, Role.Newcomer), (await App.Told(pat, 2))[^1]);
    }

    [Fact]
    public async Task Asking_twice_is_asking_once()
    {
        var pat = Somebody();
        await HasTurnedUp(pat);
        var request = Guid.CreateVersion7();

        await Make(pat, Role.Member, version: 1, requestId: request);
        await App.Asks(new ChangeRole(request, UserId.FromSub(pat), Role.Member, 1, UserId.FromSub("admin")));

        Assert.Equal([null, null], await App.Answers(request, count: 2));
        Assert.Single(await App.Told(pat, 1));
    }

    // The BFF asks again if it hasn't heard. By then somebody may have changed them back, and it happened all the same.
    [Fact]
    public async Task Asked_again_later_a_yes_is_still_a_yes()
    {
        var pat = Somebody();
        await HasTurnedUp(pat);
        var request = Guid.CreateVersion7();
        await Make(pat, Role.Manager, version: 1, requestId: request);
        await Make(pat, Role.Member, version: 2);

        await App.Asks(new ChangeRole(request, UserId.FromSub(pat), Role.Manager, 1, UserId.FromSub("admin")));

        Assert.Equal([null, null], await App.Answers(request, count: 2));
        Assert.Equal(Role.Member, (await Find(pat))!.Role);
    }

    // And the other way round: it was too late, and since then somebody else has made them that.
    [Fact]
    public async Task Asked_again_later_a_no_is_still_a_no()
    {
        var pat = Somebody();
        await HasTurnedUp(pat);
        await Make(pat, Role.Member, version: 1);
        var request = Guid.CreateVersion7();
        await Make(pat, Role.Manager, version: 1, requestId: request);
        await Make(pat, Role.Manager, version: 2);

        await App.Asks(new ChangeRole(request, UserId.FromSub(pat), Role.Manager, 1, UserId.FromSub("admin")));

        Assert.Equal([RoleRejection.ChangedSinceYouLooked, RoleRejection.ChangedSinceYouLooked], await App.Answers(request, count: 2));
    }

    [Fact]
    public async Task An_old_request_that_turns_up_late_doesnt_undo_a_newer_one()
    {
        var pat = Somebody();
        await HasTurnedUp(pat);
        await Make(pat, Role.Manager, version: 1);
        await Make(pat, Role.Newcomer, version: 2);

        Assert.Equal(RoleRejection.ChangedSinceYouLooked, await Make(pat, Role.Manager, version: 1));

        Assert.Equal(Role.Newcomer, (await Find(pat))!.Role);
    }

    // Whoever saves second was looking at something old, the same as if they'd been a minute later.
    [Fact]
    public async Task Two_at_the_same_moment_and_one_counts()
    {
        for (var round = 0; round < 20; round++)
        {
            var pat = Somebody();
            await HasTurnedUp(pat);

            var answers = await Task.WhenAll(new[] { Role.Member, Role.Manager, Role.Member, Role.Manager }
                .Select(role => Make(pat, role, version: 1)));

            // The ones that asked for what won say yes: it's already so.
            var won = (await Find(pat))!;
            Assert.Equal(2, won.Version);
            Assert.All(answers, a => Assert.True(a is null or RoleRejection.ChangedSinceYouLooked));
        }
    }

    // There's no token on a message. People trusts the BFF to say who's asking, and looks them up itself.
    [Fact]
    public async Task Only_the_admin_can_whoever_the_command_says_asked()
    {
        var (pat, sue) = (Somebody(), Somebody());
        await HasTurnedUp(pat);
        await HasTurnedUp(sue);
        await Make(sue, Role.Manager, version: 1);

        Assert.Equal(RoleRejection.NotTheAdmin, await Make(pat, Role.Manager, version: 1, by: sue));
        Assert.Equal(RoleRejection.NotTheAdmin, await Make(pat, Role.Manager, version: 1, by: Somebody()));
    }

    [Fact]
    public async Task There_is_one_admin()
    {
        var pat = Somebody();
        await HasTurnedUp(pat);

        Assert.Equal(RoleRejection.OneAdmin, await Make(pat, Role.Admin, version: 1));
        Assert.Equal(RoleRejection.OneAdmin, await Make("admin", Role.Newcomer, version: 2));
    }

    [Fact]
    public async Task Somebody_who_never_turned_up_cant_be_anything() =>
        Assert.Equal(RoleRejection.NoSuchPerson, await Make(Somebody(), Role.Member, version: 1));

    [Fact]
    public async Task A_command_is_for_People_alone_and_is_forgotten_once_its_handled()
    {
        var pat = Somebody();
        await HasTurnedUp(pat);
        await Make(pat, Role.Member, version: 1);

        for (var attempt = 0; await NatsStreams.Kept(App.NatsUrl, "PEOPLE-COMMANDS") > 0; attempt++)
        {
            Assert.True(attempt < 50, "NATS still has a command.");
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        var refused = await NatsStreams.ListenAsSomebodyElse(App.NatsUrl, "PEOPLE-COMMANDS", "people.cmd.change-role");
        Assert.Equal(10100, refused?.Error.ErrCode); // "filtered consumer not unique on workqueue stream"
    }
}
