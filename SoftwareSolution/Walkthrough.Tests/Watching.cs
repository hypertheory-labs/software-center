using System.Net;
using System.Net.Http.Headers;

namespace Walkthrough.Tests;

/// <summary>CritterWatch, which watches the services (CritterWatchConsole).</summary>
public class Watching(RunningApp app)
{
    [Fact]
    public async Task Everyone_reports_to_it()
    {
        using var console = app.Http("critterwatch", "http");
        var giveUp = DateTimeOffset.UtcNow.AddMinutes(1);
        // WHY the id, and not the name: "People" is also in every message type of PeopleMessages, which other services
        // report. Waiting for the name stopped as soon as one of them was heard, before People was. Each is the AppHost's
        // name for it, which Aspire passes on as OTEL_SERVICE_NAME, and Wolverine 7 takes.
        string[] everyone =
        [
            "\"id\":\"bff\"", "\"id\":\"vendors\"", "\"id\":\"catalog\"", "\"id\":\"people\"", "\"id\":\"help-desk-bridge\"",
        ];
        var heard = "";
        while (!everyone.All(heard.Contains) && DateTimeOffset.UtcNow < giveUp)
        {
            await Task.Delay(1000, TestContext.Current.CancellationToken);
            heard = await console.GetStringAsync("/api/critterwatch/services", TestContext.Current.CancellationToken);
        }

        Assert.All(everyone, service => Assert.Contains(service, heard));
    }

    [Theory]
    [InlineData("https", "/_wolverine/batch/critterwatch-control", HttpStatusCode.NotFound)] // where people go: no messages
    [InlineData("https", "/_wolverine/invoke", HttpStatusCode.NotFound)]
    [InlineData("critterwatch", "/api/intents/add-vendor", HttpStatusCode.NotFound)] // where CritterWatch goes: nothing but
    [InlineData("critterwatch", "/_wolverine/batch/critterwatch-control", HttpStatusCode.InternalServerError)] // it's there, and can't read this
    public async Task The_BFF_takes_messages_only_at_the_other_port(string endpoint, string path, HttpStatusCode expected)
    {
        using var bff = app.Http("bff", endpoint);
        var rubbish = new ByteArrayContent([1]) { Headers = { ContentType = new MediaTypeHeaderValue("binary/wolverine-envelopes") } };

        var response = await bff.PostAsync(path, rubbish, TestContext.Current.CancellationToken);

        Assert.Equal(expected, response.StatusCode);
    }
}
