using System.Text.Json;
using System.Text.Json.Serialization;
using Alba;
using PeopleMessages;
using ServiceDefaults;
using VendorManagement.Tests;

namespace People.Tests;

/// <summary>What the tests of this service have in common: the admin's two requests.</summary>
public abstract class AskingPeople(PeopleHost app)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerOptions.Web) { Converters = { new JsonStringEnumConverter() } };

    protected PeopleHost App => app;

    /// <summary>Somebody nobody's heard of, so the tests don't get in each other's way.</summary>
    protected static string Somebody() => $"pat-{Guid.NewGuid():N}";

    /// <summary>The admin's list, once it has this person in it. Null if they never turn up.</summary>
    protected async Task<PersonView?> Find(string sub)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            var result = await app.Host.Scenario(s =>
            {
                s.Get.Url("/api/people");
                s.WithRequestHeader("Authorization", $"Bearer {Tokens.For("admin", [])}");
            });
            var people = JsonSerializer.Deserialize<PersonView[]>(await result.ReadAsTextAsync(), Json)!;
            if (people.SingleOrDefault(p => p.Id == UserId.FromSub(sub)) is { } found) return found;
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        return null;
    }

    protected async Task<PersonView> HasTurnedUp(string sub)
    {
        await app.TurnsUp(sub);
        return await Find(sub) ?? throw new Exception($"{sub} never turned up.");
    }

    protected async Task<PersonView?> Make(string sub, Role role, int version, int expect = 200, string? token = null)
    {
        var result = await app.Host.Scenario(s =>
        {
            s.Put.Json(new { role = role.ToString(), version }).ToUrl($"/api/people/{UserId.FromSub(sub)}/role");
            if (token != "") s.WithRequestHeader("Authorization", $"Bearer {token ?? Tokens.For("admin", [])}");
            s.StatusCodeShouldBe(expect);
        });
        return expect == 200 ? JsonSerializer.Deserialize<PersonView>(await result.ReadAsTextAsync(), Json) : null;
    }
}
