using PeopleMessages;

namespace People.Tests;

public class TurningUp(PeopleHost app) : AskingPeople(app)
{
    [Fact]
    public async Task Somebody_new_is_a_newcomer_and_nobody_needs_telling()
    {
        var pat = Somebody();

        await App.TurnsUp(pat);

        var found = await Find(pat);
        Assert.Equal((pat, Role.Newcomer, 1), (found?.Name, found?.Role, found?.Version));
        Assert.Empty(await App.Told(pat, 0));
    }

    [Fact]
    public async Task Signing_in_again_changes_nothing()
    {
        var pat = Somebody();
        await HasTurnedUp(pat);
        await Make(pat, Role.Manager, version: 1);

        await App.TurnsUp(pat);
        await HasTurnedUp(Somebody()); // it's one queue, so when they're here, so was Pat

        Assert.Equal((Role.Manager, 2), (await Find(pat) is { } found) ? (found.Role, found.Version) : default);
    }

    [Fact]
    public async Task Signing_in_twice_at_the_same_moment_is_one_person()
    {
        for (var round = 0; round < 10; round++)
        {
            var pat = Somebody();

            await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => App.TurnsUp(pat)));

            await HasTurnedUp(Somebody());
            Assert.Equal(1, (await Find(pat))?.Version);
        }

        Assert.Empty(await App.GivenUpOn());
    }

    [Fact]
    public async Task The_first_admin_is_whoever_the_settings_name_and_only_once()
    {
        await App.TurnsUp("admin");
        await HasTurnedUp(Somebody());

        var told = Assert.Single(await App.Told("admin", 1));
        Assert.Equal((2, Role.Admin), (told.Version, told.Role));
    }

    [Fact]
    public async Task NATS_doesnt_keep_the_names()
    {
        await HasTurnedUp(Somebody());

        for (var attempt = 0; await App.ArrivalsKept() > 0; attempt++)
        {
            Assert.True(attempt < 50, "It still has an arrival.");
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
    }
}
