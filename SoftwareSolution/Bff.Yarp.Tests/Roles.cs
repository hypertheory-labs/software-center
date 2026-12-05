using System.Security.Claims;
using System.Text.Json;
using Alba;
using Bff.Yarp.Intents;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using PeopleMessages;
using ServiceDefaults;

namespace Bff.Yarp.Tests;

/// <summary>People says what you can do. We keep a copy, and look at it on every request.</summary>
public class Roles(BffHost app)
{
    private readonly string _pat = $"pat-{Guid.NewGuid():N}";

    private Task TriesToReview(string who, int expect) => app.Host.Scenario(s =>
    {
        s.Post.Json(new ReviewItemAsk(Guid.NewGuid(), true, null)).ToUrl("/api/intents/review-item");
        s.WithRequestHeader("Idempotency-Key", Guid.NewGuid().ToString());
        s.WithRequestHeader(HeaderSignIn.Header, who);
        s.StatusCodeShouldBe(expect);
    });

    [Fact]
    public async Task If_we_havent_heard_of_you_youre_a_newcomer()
    {
        Assert.Equal("Newcomer", await app.RoleOf(_pat));
        await TriesToReview(_pat, 403);
    }

    [Fact]
    public async Task A_role_counts_on_your_next_request_and_so_does_losing_it()
    {
        await app.PeopleSays(_pat, 2, Role.Manager);
        await TriesToReview(_pat, 201);

        await app.PeopleSays(_pat, 3, Role.Newcomer);
        await TriesToReview(_pat, 403);
    }

    [Fact]
    public async Task Old_news_doesnt_bring_it_back()
    {
        await app.PeopleSays(_pat, 3, Role.Newcomer);

        await app.PeopleSays(_pat, 2, Role.Manager, orElse: Role.Newcomer);
        await app.PeopleSays($"{_pat}-next", 2, Role.Member); // one queue, so by now it's been heard

        Assert.Equal("Newcomer", await app.RoleOf(_pat));
    }

    [Fact]
    public async Task A_role_in_your_token_means_nothing() => await TriesToReview($"{_pat} Manager SoftwareCenter", 403);

    [Fact]
    public async Task The_admin_says_whos_a_manager_and_isnt_one()
    {
        await app.PeopleSays(_pat, 2, Role.Admin);
        await TriesToReview(_pat, 403);
    }

    // The early no is ours. The yes is People's: it looks the admin up for itself.
    [Fact]
    public async Task Only_the_admin_asks_for_somebody_to_be_something_else_and_People_is_asked()
    {
        var ask = new ChangeRoleAsk(Guid.NewGuid(), "Manager", 2, "Earl");
        await ChangesRole("mary", ask, 403);
        await app.PeopleSays(_pat, 2, Role.Admin);

        var id = Guid.NewGuid();
        await ChangesRole(_pat, ask, 201, id);
        await ChangesRole(_pat, ask, 200, id); // asking twice is asking once

        var command = Assert.Single(await app.CommandsFor(id, 1, "PEOPLE-COMMANDS", "people.cmd.change-role"));
        Assert.Equal(new ChangeRole(id, ask.PersonId, Role.Manager, 2, UserId.FromSub(_pat)), command.Deserialize<ChangeRole>(JsonSerializerOptions.Web));
    }

    [Fact]
    public async Task Nobody_can_be_made_something_that_doesnt_exist()
    {
        await app.PeopleSays(_pat, 2, Role.Admin);
        await ChangesRole(_pat, new ChangeRoleAsk(Guid.NewGuid(), "Wizard", 2), 400);
    }

    private Task ChangesRole(string who, ChangeRoleAsk ask, int expect, Guid? id = null) => app.Host.Scenario(s =>
    {
        s.Post.Json(ask).ToUrl("/api/intents/change-role");
        s.WithRequestHeader("Idempotency-Key", (id ?? Guid.NewGuid()).ToString());
        s.WithRequestHeader(HeaderSignIn.Header, who);
        s.StatusCodeShouldBe(expect);
    });

    [Fact]
    public async Task People_hears_that_you_signed_in()
    {
        await using var scope = app.Host.Services.CreateAsyncScope();
        var options = scope.ServiceProvider.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
            .Get(OpenIdConnectDefaults.AuthenticationScheme);
        var ticket = new AuthenticationTicket(
            new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", _pat), new Claim("name", "Pat")], "test")), "test");

        // The provider's side of signing in is real in the browser tests. This is what we do when it's over.
        await options.Events.TicketReceived(new TicketReceivedContext(
            new DefaultHttpContext { RequestServices = scope.ServiceProvider },
            new AuthenticationScheme(OpenIdConnectDefaults.AuthenticationScheme, null, typeof(OpenIdConnectHandler)), options, ticket));

        Assert.Equal("Pat", await app.NameOfWhoTurnedUp(_pat));
    }
}
