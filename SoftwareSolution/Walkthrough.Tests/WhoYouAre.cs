namespace Walkthrough.Tests;

/// <summary>Not a lesson, because there's nothing on the page for it yet. It's the only test with a real token all the way.</summary>
public class WhoYouAre(RunningApp app)
{
    [Fact]
    public async Task The_vendors_service_knows_who_is_asking()
    {
        var name = $"Acme {Guid.NewGuid().ToString("N")[..6]}";
        var mary = await app.Mary();
        await mary.AsksForAVendor(name, $"https://{name[5..]}.example.com");
        await mary.SeesTheVendor(name);

        Assert.Equal((200, true), await CanChangeTheContact(mary, name));
        Assert.Equal((200, false), await CanChangeTheContact(await app.Sue(), name));
        Assert.Equal((403, null), await CanChangeTheContact(await app.Alice(), name));
    }

    private static async Task<(int Status, bool? CanChange)> CanChangeTheContact(Person person, string vendor)
    {
        var browser = person.Page.Context.APIRequest; // with their cookie
        var list = await (await browser.GetAsync("/api/vendors")).JsonAsync();
        var id = list!.Value.GetProperty("vendors").EnumerateArray()
            .Single(v => v.GetProperty("name").GetString() == vendor).GetProperty("id").GetString();

        var response = await browser.GetAsync($"/api/vendors/{id}/contact");
        return (response.Status, response.Ok ? (await response.JsonAsync())!.Value.GetProperty("canChange").GetBoolean() : null);
    }
}
