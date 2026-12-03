using System.Net.ServerSentEvents;
using Bff.Yarp.Streaming;
using Microsoft.Extensions.Hosting;

namespace Bff.Yarp.Tests;

/// <summary>When a stream ends. The browser reconnects by itself, and is told to look again.</summary>
public class OpenStreams
{
    private sealed class Lifetime : IHostApplicationLifetime
    {
        private readonly CancellationTokenSource _stopping = new();
        public CancellationToken ApplicationStarted => CancellationToken.None;
        public CancellationToken ApplicationStopping => _stopping.Token;
        public CancellationToken ApplicationStopped => CancellationToken.None;
        public void StopApplication() => _stopping.Cancel();
    }

    private readonly Lifetime _app = new();
    private readonly Guid _mary = Guid.NewGuid();
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static async Task<IAsyncEnumerator<SseItem<object>>> Open(BrowserStreams streams, Guid userId, DateTimeOffset? signedInUntil = null)
    {
        var stream = streams.Open(userId, signedInUntil, Cancellation).GetAsyncEnumerator(Cancellation);
        Assert.True(await stream.MoveNextAsync());
        Assert.Equal("subscribed", stream.Current.EventType);
        return stream;
    }

    [Fact]
    public async Task Open_streams_end_when_the_app_is_stopping()
    {
        await using var stream = await Open(new BrowserStreams(_app), _mary);
        var next = stream.MoveNextAsync().AsTask();

        _app.StopApplication();

        Assert.False(await next.WaitAsync(TimeSpan.FromSeconds(5), Cancellation));
    }

    [Fact]
    public async Task A_stream_ends_when_the_sign_in_does()
    {
        await using var stream = await Open(new BrowserStreams(_app), _mary, DateTimeOffset.UtcNow.AddMilliseconds(300));

        Assert.False(await stream.MoveNextAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5), Cancellation));
    }

    [Fact]
    public async Task A_tab_that_stops_reading_is_disconnected_rather_than_missing_events()
    {
        var streams = new BrowserStreams(_app);
        await using var stream = await Open(streams, _mary);

        for (var n = 0; n < 100; n++) streams.Send(BrowserEvent.For(_mary, "n", n));

        // It gets an unbroken run from the first one, and then the stream ends.
        var heard = new List<int>();
        while (await stream.MoveNextAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5), Cancellation))
            heard.Add((int)stream.Current.Data);
        Assert.InRange(heard.Count, 1, 99);
        Assert.Equal(Enumerable.Range(0, heard.Count), heard);
    }
}
