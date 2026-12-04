using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using PeopleMessages;
using ServiceDefaults;
using VendorManagement.Tests;

namespace People.Tests;

public class ChangingRoles(PeopleHost app) : AskingPeople(app)
{
    [Fact]
    public async Task The_admin_makes_somebody_a_manager_and_everyone_is_told()
    {
        var pat = Somebody();
        await HasTurnedUp(pat);

        var made = await Make(pat, Role.Manager, version: 1);

        Assert.Equal((Role.Manager, 2), (made!.Role, made.Version));
        Assert.Equal([new PersonSummary(UserId.FromSub(pat), 2, Role.Manager)], await App.Told(pat, 1));
    }

    [Fact]
    public async Task And_can_take_it_away()
    {
        var pat = Somebody();
        await HasTurnedUp(pat);
        await Make(pat, Role.Manager, version: 1);

        await Make(pat, Role.Newcomer, version: 2);

        Assert.Equal(new PersonSummary(UserId.FromSub(pat), 3, Role.Newcomer), (await App.Told(pat, 2))[^1]);
    }

    [Fact]
    public async Task Asking_twice_is_asking_once()
    {
        var pat = Somebody();
        await HasTurnedUp(pat);

        var first = await Make(pat, Role.Member, version: 1);
        var second = await Make(pat, Role.Member, version: 1);

        Assert.Equal(first, second);
        Assert.Single(await App.Told(pat, 1));
    }

    [Fact]
    public async Task An_old_request_that_turns_up_late_doesnt_undo_a_newer_one()
    {
        var pat = Somebody();
        await HasTurnedUp(pat);
        await Make(pat, Role.Manager, version: 1);
        await Make(pat, Role.Newcomer, version: 2);

        await Make(pat, Role.Manager, version: 1, expect: 409);

        Assert.Equal(Role.Newcomer, (await Find(pat))!.Role);
    }

    // Whoever saves second was looking at something old, the same as if they'd been a minute later.
    [Fact]
    public async Task Two_at_the_same_moment_and_one_counts()
    {
        var http = App.Host.Server.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Tokens.For("admin"));
        for (var round = 0; round < 20; round++)
        {
            var pat = Somebody();
            await HasTurnedUp(pat);

            var answers = await Task.WhenAll(new[] { "Member", "Manager", "Member", "Manager" }.Select(role => http.PutAsJsonAsync(
                $"/api/people/{UserId.FromSub(pat)}/role", new { role, version = 1 }, TestContext.Current.CancellationToken)));

            Assert.All(answers, a => Assert.Contains(a.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));
            Assert.Equal(2, (await Find(pat))!.Version);
        }
    }

    [Fact]
    public async Task Nobody_else_can_whatever_their_token_says()
    {
        var (pat, sue) = (Somebody(), Somebody());
        await HasTurnedUp(pat);
        await HasTurnedUp(sue);
        await Make(sue, Role.Manager, version: 1);

        await Make(pat, Role.Manager, version: 1, expect: 403, token: Tokens.For(sue, ["Admin"]));
        await Make(pat, Role.Manager, version: 1, expect: 403, token: Tokens.For(Somebody(), ["Admin"]));
        await Make(pat, Role.Manager, version: 1, expect: 401, token: "");
    }

    [Fact]
    public async Task There_is_one_admin()
    {
        var pat = Somebody();
        await HasTurnedUp(pat);

        await Make(pat, Role.Admin, version: 1, expect: 400);
        await Make("admin", Role.Newcomer, version: 2, expect: 400);
    }

    [Fact]
    public async Task Somebody_who_never_turned_up_cant_be_anything() => await Make(Somebody(), Role.Member, version: 1, expect: 404);
}
