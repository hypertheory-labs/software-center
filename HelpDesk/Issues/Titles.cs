using System.Text.Json.Serialization;
using JasperFx;
using Polecat;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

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
    bool Supported) : IRevisioned
{
    // IRevisioned needs a setter. Nothing of ours sets it: it's the Software Center's version, and Polecat's revision.
    public int Version { get; set; } = Version;
}

public static class TitleHandler
{
    // The database says it already has this version or a newer one. That's not a failure: there's nothing to do.
    public static void Configure(HandlerChain chain) => chain.OnException<ConcurrencyException>().Discard();

    /// <summary>Keeps the newest. The same version again is the same message, so only a newer one replaces it.</summary>
    /// <remarks>A retired title is just a newer version, with Supported false. Nothing is ever deleted.</remarks>
    public static void Handle(Title title, IDocumentSession session) => session.UpdateRevision(title, title.Version);
}
