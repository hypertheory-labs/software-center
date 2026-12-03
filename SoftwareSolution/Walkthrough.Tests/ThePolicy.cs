using Microsoft.Playwright;

namespace Walkthrough.Tests;

/// <summary>What the browser won't do for someone who gets something of theirs into our page (Bff.Yarp/Extensions/PageHeaders.cs).</summary>
public class ThePolicy(RunningApp app)
{
    [Fact]
    public async Task Somebody_elses_script_doesnt_run_and_cant_send_anything_away()
    {
        var page = await OnAFreshPage(await app.Mary());

        // There's no need to find a way in. We start where an attacker would be if they had.
        var ran = await page.EvaluateAsync<string[]>("""
            async () => {
              window.ran = [];
              const add = (tag, how) => document.body.append(Object.assign(document.createElement(tag), how));
              add('div', { innerHTML: `<img src="nothing" onerror="ran.push('an event handler')">` });
              add('script', { textContent: `ran.push('a script in the page')` });
              add('script', { src: `data:text/javascript,ran.push('a script from somewhere else')` });
              await fetch('https://elsewhere.example', { mode: 'no-cors' }).then(() => ran.push('sending'), () => {});
              await new Promise(done => setTimeout(done, 500));
              return ran;
            }
            """);

        Assert.Empty(ran);
        // And it was the policy that stopped them.
        var blocked = string.Join('\n', app.TakeWhatWasBlocked());
        foreach (var rule in new[] { "inline event handler", "inline script", "data:text/javascript", "elsewhere.example" })
            Assert.Contains(rule, blocked);
    }

    [Fact]
    public async Task Signing_out_still_gets_to_the_identity_provider()
    {
        var page = await OnAFreshPage(await app.Mary());

        await page.RunAndWaitForResponseAsync(
            () => page.GetByRole(AriaRole.Button, new() { Name = "Log Out" }).ClickAsync(),
            response => response.Url.Contains("/endsession"));

        Assert.Empty(app.TakeWhatWasBlocked());
    }

    private async Task<IPage> OnAFreshPage(Person person)
    {
        await person.Reloads();
        await Assertions.Expect(person.Page.GetByRole(AriaRole.Button, new() { Name = "Log Out" })).ToBeVisibleAsync();
        app.TakeWhatWasBlocked();
        return person.Page;
    }
}
