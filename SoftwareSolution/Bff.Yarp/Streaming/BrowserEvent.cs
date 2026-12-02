namespace Bff.Yarp.Streaming;

/// <summary>Something to tell open browsers. Return it from a handler or endpoint as a message.</summary>
/// <remarks>
/// WHY a message, and not a call to the hub: the hub sends at once, so a browser could hear
/// about a change that then fails to save. As a message it goes only after the commit.
///
/// What to put in one: data that will never change (a decided intent) can be sent whole. Data
/// that will (the vendor list) is named by its version, and the browser asks for it. Otherwise
/// the browser holds a copy that looks current and isn't.
/// </remarks>
public record BrowserEvent
{
    private BrowserEvent(Guid? to, string type, object data) => (To, Type, Data) = (to, type, data);

    /// <summary>Whose browsers; null is everyone's.</summary>
    public Guid? To { get; }

    /// <summary>What an EventSource listens for.</summary>
    public string Type { get; }

    public object Data { get; }

    public static BrowserEvent For(Guid userId, string type, object data) => new(userId, type, data);

    // By name, so that forgetting who something is for can't send it to everyone.
    public static BrowserEvent ForEveryone(string type, object data) => new(null, type, data);
}

public static class BrowserEventHandler
{
    public static void Handle(BrowserEvent sent, BrowserStreams streams) => streams.Send(sent);
}
