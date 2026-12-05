using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Walkthrough.Tests;

/// <summary>Someone at a browser: what they do, and what they see.</summary>
public class Person(IPage page)
{
    /// <summary>For when a lesson needs to get between the browser and the server.</summary>
    public IPage Page => page;

    public static async Task<Person> SignIn(IPage page, string name)
    {
        await page.GotoAsync("/");
        await page.GetByRole(AriaRole.Link, new() { Name = "Login" }).ClickAsync();
        await page.Locator("[name=username]").FillAsync(name);
        await page.Locator("button[type=submit]").ClickAsync();
        await Expect(page.GetByRole(AriaRole.Button, new() { Name = "Log Out" })).ToBeVisibleAsync();
        return new Person(page);
    }

    public async Task GoesTo(string place)
    {
        await page.GetByRole(AriaRole.Navigation).GetByRole(AriaRole.Link, new() { Name = place }).ClickAsync();
        await page.WaitForURLAsync($"**/{place.ToLowerInvariant()}");
    }

    /// <summary>What the page says they can do. It changes by itself when that does.</summary>
    public Task IsA(string role) =>
        Expect(page.Locator("footer").GetByText(role, new() { Exact = true })).ToBeVisibleAsync(new() { Timeout = 60_000 });

    public Task Reloads() => page.ReloadAsync();

    // Vendors

    public async Task StartsAskingForAVendor(string name)
    {
        await GoesTo("Vendors");
        await Expect(page.GetByText(new Regex(@"^\s*Version \d+"))).ToBeVisibleAsync(); // the list has loaded
        await Field("Name").FillAsync(name);
    }

    public async Task FillsInTheRest(string address)
    {
        await Field("Web address").FillAsync(address);
        await Field("Contact name").FillAsync("Pat Jones");
        await Field("Contact email").FillAsync("pat@example.com");
    }

    public Task Asks() => Button("Ask").ClickAsync();

    public async Task AsksForAVendor(string name, string address)
    {
        await StartsAskingForAVendor(name);
        await FillsInTheRest(address);
        await Asks();
    }

    public Task RemovesTheVendor(string name) =>
        Row(name).GetByRole(AriaRole.Button, new() { Name = "Remove" }).ClickAsync();

    public Task SeesTheVendor(string name) => Expect(Row(name)).ToHaveCountAsync(1);

    public Task SeesItCantBePaidYet(string vendor) => Expect(Row(vendor)).ToContainTextAsync("Can't be paid yet");

    /// <summary>Waits, because we may be between one try and the next.</summary>
    public Task SeesItCanBePaid(string vendor) =>
        Expect(Row(vendor)).Not.ToContainTextAsync("Can't be paid yet", new() { Timeout = 60_000 });

    public Task IsWarned(string words) => Expect(page.GetByRole(AriaRole.Status).GetByText(words)).ToBeVisibleAsync();

    // The catalog

    public async Task ProposesAnItem(string vendor, string name)
    {
        await GoesTo("Catalog");
        await page.GetByLabel("Vendor").SelectOptionAsync(new SelectOptionValue { Label = vendor });
        await Field("Name").FillAsync(name);
        await Field("Release").FillAsync("2026.2");
        await Button("Propose").ClickAsync();
    }

    public Task SeesWaitingForAManager(string item) => Expect(Waiting(item)).ToHaveCountAsync(1);

    public Task SeesInTheCatalog(string item) =>
        Expect(page.Locator("[data-list=approved] li", new() { HasText = item })).ToHaveCountAsync(1);

    public Task Approves(string item) => Waiting(item).GetByRole(AriaRole.Button, new() { Name = "Approve" }).ClickAsync();

    // People

    /// <summary>Looks again until they're on the list: it isn't live.</summary>
    public async Task Finds(string name)
    {
        for (var tries = 0; await Listed(name).CountAsync() == 0; tries++)
        {
            Assert.True(tries < 60, $"{name} never turned up.");
            await Button("Look again").ClickAsync();
            await Task.Delay(500);
        }
    }

    public async Task Makes(string name, string role)
    {
        await AsksToMake(name, role);
        await Is(name, role);
    }

    /// <summary>Only the click. What comes of it may take a while.</summary>
    public async Task AsksToMake(string name, string role)
    {
        await Finds(name);
        await Listed(name).GetByRole(AriaRole.Button, new() { Name = role }).ClickAsync();
    }

    /// <summary>On the admin's list. A minute, in case People was down.</summary>
    public Task Is(string name, string role) => Expect(Listed(name).GetByRole(AriaRole.Button, new() { Name = role, Pressed = true }))
        .ToBeVisibleAsync(new() { Timeout = 60_000 });

    public Task CanAskForAVendor() => Expect(Button("Ask")).ToBeVisibleAsync();
    public Task CantAskForAVendor() => Expect(Button("Ask")).ToHaveCountAsync(0);

    // What they've asked for

    /// <summary>What's said about something they asked for. Waits for it to say that.</summary>
    /// <remarks>WHY a minute: being told that it's late takes nearly half of one, even with the waits turned down.</remarks>
    public async Task IsTold(string about, params string[] words)
    {
        var request = page.Locator("app-my-intents li", new() { HasText = about });
        await Expect(request).ToHaveCountAsync(1);
        foreach (var word in words) await Expect(request).ToContainTextAsync(word, new() { Timeout = 60_000 });
    }

    /// <summary>Nothing about it on this page: it's about another one.</summary>
    public Task IsntToldHere(string about) =>
        Expect(page.Locator("app-my-intents li", new() { HasText = about })).ToHaveCountAsync(0);

    public async Task GoesToTheirOwnPage()
    {
        await page.GetByRole(AriaRole.Navigation).Locator("a[href='/me']").ClickAsync();
        await page.WaitForURLAsync("**/me");
    }

    public Task SeesOnTheirPage(string about, string word) =>
        Expect(page.Locator("app-my-page li", new() { HasText = about })).ToContainTextAsync(word);

    /// <summary>Whether one is above the other on their page. Look for both first: this doesn't wait.</summary>
    public async Task<bool> SeesAboveOnTheirPage(string higher, string lower)
    {
        var all = await page.Locator("app-my-page li").AllInnerTextsAsync();
        return all.ToList().FindIndex(t => t.Contains(higher)) < all.ToList().FindIndex(t => t.Contains(lower));
    }

    public async Task<string> HearsAbout(string about, string orElse, string either)
    {
        var request = page.Locator("app-my-intents li", new() { HasText = about }).First;
        await Expect(request.GetByText(either).Or(request.GetByText(orElse))).ToBeVisibleAsync();
        return await request.GetByText(either).CountAsync() > 0 ? either : orElse;
    }

    private ILocator Field(string label) => page.GetByLabel(label, new() { Exact = true });
    private ILocator Button(string name) => page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });
    private ILocator Row(string vendor) => page.Locator("app-vendors-page section").First.Locator("li", new() { HasText = vendor });
    private ILocator Listed(string person) => page.Locator("[data-list=people] li", new() { HasText = person });
    private ILocator Waiting(string item) => page.Locator("[data-list=proposed] li", new() { HasText = item });
}
