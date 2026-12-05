using System.Text.Json;
using System.Text.Json.Serialization;
using Alba;
using PeopleMessages;
using ServiceDefaults;
using VendorManagement.Tests;

namespace People.Tests;

/// <summary>What the tests of this service have in common: the admin's list, and the admin asking for a change.</summary>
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
                s.WithRequestHeader("Authorization", $"Bearer {Tokens.For("admin")}");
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

    /// <summary>The admin asks for somebody to be something else, and People answers: null for a yes, or why not.</summary>
    protected async Task<RoleRejection?> Make(string sub, Role role, int version, string by = "admin", Guid? requestId = null)
    {
        var change = new ChangeRole(requestId ?? Guid.CreateVersion7(), UserId.FromSub(sub), role, version, UserId.FromSub(by));
        await app.Asks(change);
        return (await app.Answers(change.RequestId))[0];
    }
}
