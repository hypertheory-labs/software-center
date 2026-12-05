using System.Text.Json.Serialization;
using Polecat;

namespace Issues;

/// <summary>One title the Software Center says there is, in the words of contracts/help-desk.md. Ours, and kept as it came.</summary>
/// <remarks>
/// WHY a document and not events: we decide nothing about a title. The Software Center does, and this is our copy.
/// WHY <c>Name</c>: C# won't let a record called Title have a property called Title. The contract calls it <c>title</c>.
/// </remarks>
public record Title(
    Guid Id,
    int Version,
    [property: JsonPropertyName("title")] string Name,
    string Release,
    string Vendor,
    bool Supported);

public static class TitleHandler
{
    /// <summary>Keeps the newest. The same version again is the same message, so only a newer one replaces it.</summary>
    /// <remarks>A retired title is just a newer version, with Supported false. Nothing is ever deleted.</remarks>
    public static async Task Handle(Title title, IDocumentSession session)
    {
        var kept = await session.LoadAsync<Title>(title.Id);
        if (kept is not null && kept.Version >= title.Version) return;
        session.Store(title);
    }
}
