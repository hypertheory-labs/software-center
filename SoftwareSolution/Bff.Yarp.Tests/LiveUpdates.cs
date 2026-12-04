using System.Net;
using System.Net.ServerSentEvents;
using System.Text.Json;
using Alba;
using Bff.Yarp.Intents;
using Bff.Yarp.Vendors;
using Microsoft.Extensions.DependencyInjection;
using PeopleMessages;
using VendorMessages;
using Wolverine;

namespace Bff.Yarp.Tests;

public class LiveUpdates(BffHost app)
{
    private const string Mary = "mary";
    private const string Sue = "sue";

    private readonly Guid _id = Guid.NewGuid();
    private readonly string _domain = $"{Guid.NewGuid():N}.example.com";
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>A tab: an open stream, past its "subscribed".</summary>
    private sealed class Tab(HttpResponseMessage response, IAsyncEnumerator<SseItem<string>> events) : IAsyncDisposable
    {
        /// <summary>The next event this test caused, skipping any others'. Null if none comes.</summary>
        public async Task<JsonElement?> Next(string type, Func<JsonElement, bool> ours, int withinMs = 5000)
        {
            using var limit = new CancellationTokenSource(withinMs);
            try
            {
                while (await events.MoveNextAsync().AsTask().WaitAsync(limit.Token))
                {
                    var data = JsonDocument.Parse(events.Current.Data).RootElement;
                    if (events.Current.EventType == type && ours(data)) return data;
                }
            }
            catch (OperationCanceledException) { }

            return null;
        }

        /// <summary>Whether the stream ends. Heartbeats and other tests' events may come first.</summary>
        public async Task<bool> Ends(int withinMs = 5000)
        {
            using var limit = new CancellationTokenSource(withinMs);
            try
            {
                while (await events.MoveNextAsync().AsTask().WaitAsync(limit.Token)) { }
                return true;
            }
            catch (OperationCanceledException)
            {
                return false;
            }
        }

        public ValueTask DisposeAsync()
        {
            response.Dispose();
            return ValueTask.CompletedTask;
        }
    }

    private async Task<Tab> Open(string who, DateTimeOffset? until = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/events");
        request.Headers.Add(HeaderSignIn.Header, who);
        if (until is not null) request.Headers.Add(HeaderSignIn.Until, until.Value.ToString("O"));
        var response = await app.Host.Server.CreateClient()
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, Cancellation);
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
        var events = SseParser.Create(await response.Content.ReadAsStreamAsync(Cancellation))
            .EnumerateAsync(Cancellation).GetAsyncEnumerator(Cancellation);
        Assert.True(await events.MoveNextAsync());
        Assert.Equal("subscribed", events.Current.EventType);
        return new Tab(response, events);
    }

    private Task Ask(string who) => app.Host.Scenario(s =>
    {
        s.Post.Json(new AddVendor("Example", $"https://{_domain}", new PointOfContact("Pat", "pat@example.com", "1")))
            .ToUrl("/api/intents/add-vendor");
        s.WithRequestHeader("Idempotency-Key", _id.ToString());
        s.WithRequestHeader(HeaderSignIn.Header, who);
        s.StatusCodeShouldBe(201);
    });

    private async Task Receive(object message)
    {
        await using var scope = app.Host.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(message, Cancellation);
    }

    private bool IsOurs(JsonElement intent) => intent.GetProperty("id").GetGuid() == _id;

    [Fact]
    public async Task Every_tab_of_whoever_asked_hears_the_decision_and_nobody_else_does()
    {
        await using var one = await Open(Mary);
        await using var two = await Open(Mary);
        await using var sues = await Open(Sue);
        await Ask(Mary);

        await Receive(new VendorCreateAccepted(_id, _id));

        foreach (var tab in new[] { one, two })
        {
            var heard = await tab.Next("intent-decided", IsOurs);
            Assert.Equal("accepted", heard?.GetProperty("status").GetString());
            Assert.Equal(_id, heard?.GetProperty("made").GetGuid());
        }

        Assert.Null(await sues.Next("intent-decided", IsOurs, withinMs: 500));
    }

    [Fact]
    public async Task What_the_stream_says_is_what_asking_says()
    {
        await using var tab = await Open(Mary);
        await Ask(Mary);
        await Receive(new VendorCreateRejected(_id, VendorRejection.DomainAlreadyTaken, Guid.NewGuid()));

        var heard = await tab.Next("intent-decided", IsOurs);

        var asked = await app.Host.Scenario(s =>
        {
            s.Get.Url($"/api/intents/{_id}");
            s.WithRequestHeader(HeaderSignIn.Header, Mary);
        });
        var read = asked.ReadAsJson<JsonElement>();
        foreach (var field in new[] { "id", "kind", "status", "reason", "existing", "made" })
            Assert.Equal(read.GetProperty(field).ToString(), heard!.Value.GetProperty(field).ToString());
    }

    [Fact]
    public async Task A_no_from_our_own_list_is_heard_too()
    {
        await Receive(new VendorSummary(Guid.NewGuid(), 1, "Quicker", $"https://{_domain}", _domain));
        await using var otherTab = await Open(Mary);

        await Ask(Mary);

        Assert.Equal("declined", (await otherTab.Next("intent-decided", IsOurs))?.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Everyone_hears_the_list_changed_and_the_version_they_then_read_has_it()
    {
        await using var marys = await Open(Mary);
        await using var sues = await Open(Sue);

        var vendor = new VendorSummary(Guid.NewGuid(), 1, "New", $"https://{_domain}", _domain);
        await Receive(vendor);

        var version = (await marys.Next("vendors-changed", _ => true))?.GetProperty("version").GetInt32();
        Assert.NotNull(await sues.Next("vendors-changed", _ => true));
        var list = (await app.Host.Scenario(s =>
        {
            s.Get.Url("/api/vendors");
            s.WithRequestHeader(HeaderSignIn.Header, Sue);
        })).ReadAsJson<VendorListView>()!;
        Assert.True(list.Version >= version);
        Assert.Equal(version, Assert.Single(list.Vendors, v => v.Id == vendor.Id).Since);
    }

    [Fact]
    public async Task Only_you_hear_that_your_role_changed()
    {
        var pat = $"pat-{_id:N}";
        await using var pats = await Open(pat);
        await using var sues = await Open(Sue);

        await app.PeopleSays(pat, 2, Role.Manager);

        Assert.NotNull(await pats.Next("role-changed", _ => true));
        Assert.Null(await sues.Next("role-changed", _ => true, withinMs: 500));
    }

    [Fact]
    public async Task Signing_out_ends_every_stream_of_yours_and_nobody_elses()
    {
        await using var one = await Open("signs-out");
        await using var two = await Open("signs-out");
        await using var sues = await Open(Sue);

        await app.Host.Scenario(s =>
        {
            s.Post.Url("/bff/logout");
            s.WithRequestHeader(HeaderSignIn.Header, "signs-out");
            s.StatusCodeShouldBe(302);
        });

        Assert.True(await one.Ends());
        Assert.True(await two.Ends());
        Assert.False(await sues.Ends(withinMs: 500));
    }

    [Fact]
    public async Task A_stream_doesnt_outlive_the_cookie()
    {
        await using var tab = await Open("expires", until: DateTimeOffset.UtcNow.AddSeconds(1));

        Assert.True(await tab.Ends());
    }

    [Fact]
    public async Task Nobody_signed_in_means_no_stream() =>
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await app.Host.Server.CreateClient().GetAsync("/api/events", Cancellation)).StatusCode);
}
