using System.Collections.Concurrent;
using System.Reflection;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;
using Walkthrough.Tests;

[assembly: AssemblyFixture(typeof(RunningApp))]
// One app, and some lessons turn parts of it off.
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]

namespace Walkthrough.Tests;

/// <summary>Everything, as the AppHost runs it, and a browser. Only what belongs to somebody else is faked.</summary>
/// <remarks>
/// Needs Docker and Chrome. It's a second copy of everything, so it can run beside the AppHost.
/// To watch: WATCH=1 shows the browser and slows it down.
/// </remarks>
public class RunningApp : IAsyncLifetime
{
    private static readonly TimeSpan Startup = TimeSpan.FromMinutes(3);
    private static readonly bool Watch = Environment.GetEnvironmentVariable("WATCH") == "1";

    private DistributedApplication _app = null!;
    private IPlaywright _playwright = null!;
    private IBrowser _browser = null!;
    private string _url = "";
    private readonly ConcurrentQueue<string> _blocked = new();

    public async ValueTask InitializeAsync()
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync(Assembly.Load("AppHost").EntryPoint!.DeclaringType!);
        // A minute is a long time to watch nothing happen.
        Set("vendors", "RemovalPatience", "00:00:08");
        Set("bff", "AnswerPatience", "00:00:10");
        void Set(string service, string name, string value) => builder
            .CreateResourceBuilder(builder.Resources.OfType<IResourceWithEnvironment>().Single(r => r.Name == service))
            .WithEnvironment(name, value);

        // The AppHost keeps this one between runs, under a name that comes from the folder. Ours would have the same name
        // and a different port, so it would replace the one a running app is using.
        builder.CreateResourceBuilder(builder.Resources.OfType<ContainerResource>().Single(r => r.Name == "identity"))
            .WithLifetime(ContainerLifetime.Session);

        // Every service's log, or the results. (For the logs, run the app itself.)
        builder.Services.AddLogging(logging => logging.AddFilter(null, LogLevel.Warning));

        _app = await builder.BuildAsync();
        await _app.StartAsync();
        using var limit = new CancellationTokenSource(Startup);
        await _app.ResourceNotifications.WaitForResourceHealthyAsync("bff", limit.Token);
        await _app.ResourceNotifications.WaitForResourceAsync("frontend", KnownResourceStates.Running, limit.Token);
        _url = _app.GetEndpoint("bff", "https").ToString().TrimEnd('/');

        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new()
        {
            Channel = "chrome", // the one that's installed, so there's nothing to download
            Headless = !Watch,
            SlowMo = Watch ? 400 : 0,
        });
    }

    public Task<Person> Mary() => SignIn("mary", "Manager");
    public Task<Person> Sue() => SignIn("sue", "Manager");
    public Task<Person> Earl() => SignIn("earl", "Member");
    public Task<Person> Alice() => SignIn("alice", "Newcomer");
    public Task<Person> TheAdmin() => SignIn("admin", "Admin");
    public Task<Person> SomebodyNew(string name) => SignIn(name, "Newcomer");

    private async Task<Person> SignIn(string name, string role)
    {
        var context = await _browser.NewContextAsync(new() { BaseURL = _url, IgnoreHTTPSErrors = true });
        context.Console += (_, message) =>
        {
            if (message.Text.Contains("Content Security Policy")) _blocked.Enqueue(message.Text);
        };
        var person = await Person.SignIn(await context.NewPageAsync(), name);
        await person.IsA(role); // the first time, it may be a few seconds after the app starts (AppHost/DemoData.cs)
        return person;
    }

    /// <summary>What the browser has refused to do since we last asked, because of our policy.</summary>
    public IReadOnlyList<string> TakeWhatWasBlocked()
    {
        var blocked = new List<string>();
        while (_blocked.TryDequeue(out var message)) blocked.Add(message);
        return blocked;
    }

    public HttpClient Http(string service, string endpoint) => _app.CreateHttpClient(service, endpoint);

    public Task Stop(string service) => Command(service, KnownResourceCommands.StopCommand);

    public async Task Start(string service)
    {
        await Command(service, KnownResourceCommands.StartCommand);
        using var limit = new CancellationTokenSource(Startup);
        await _app.ResourceNotifications.WaitForResourceHealthyAsync(service, limit.Token);
    }

    public async Task Command(string service, string command)
    {
        var result = await _app.Services.GetRequiredService<ResourceCommandService>().ExecuteCommandAsync(service, command);
        Assert.True(result.Success, $"Couldn't {command} {service}: {result.Message}");
    }

    public async ValueTask DisposeAsync()
    {
        if (_browser is not null) await _browser.DisposeAsync();
        _playwright?.Dispose();
        if (_app is not null) await _app.DisposeAsync();
    }
}
