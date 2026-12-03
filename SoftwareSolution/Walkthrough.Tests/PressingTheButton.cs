namespace Walkthrough.Tests;

/// <summary>The "Add demo data" button in the dashboard (AppHost/DemoData.cs).</summary>
public class PressingTheButton(RunningApp app)
{
    [Fact]
    public async Task Fills_the_app_and_pressing_it_again_changes_nothing()
    {
        await app.Command("bff", "demo-data");

        var (mary, sue, earl) = (await app.Mary(), await app.Sue(), await app.Earl());
        await mary.GoesTo("Vendors");
        foreach (var vendor in new[] { "Microsoft", "Docker", "Hypertheory", "JasperFx" }) await mary.SeesTheVendor(vendor);
        await mary.GoesTo("Catalog");
        await mary.SeesInTheCatalog("Rider");
        await mary.SeesInTheCatalog("Visual Studio Code");
        await mary.SeesWaitingForAManager("Docker Desktop");
        await earl.GoesTo("Catalog");
        await earl.IsTold("Rocket Skates", "coyote");
        await sue.GoesTo("Vendors");
        await sue.IsTold("JetBrains s.r.o.", "JetBrains");
        var before = await Everything();

        await app.Command("bff", "demo-data");

        Assert.Equal(before, await Everything());

        async Task<string> Everything()
        {
            var all = new List<string>();
            foreach (var path in new[] { "/api/vendors", "/api/catalog", "/api/catalog/proposed" }) all.Add(await Get(mary, path));
            foreach (var person in new[] { mary, sue, earl }) all.Add(await Get(person, "/api/intents"));
            return string.Join('\n', all);
        }
    }

    private static Task<string> Get(Person person, string path) =>
        person.Page.EvaluateAsync<string>("path => fetch(path).then(r => r.text())", path);
}
