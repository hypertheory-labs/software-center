using System.Collections.Immutable;

namespace Waiting;

/// <summary>When each item was proposed, and when a manager decided.</summary>
public record Waits
{
    private ImmutableDictionary<string, DateTimeOffset> Proposed { get; init; } = ImmutableDictionary<string, DateTimeOffset>.Empty;
    private ImmutableDictionary<string, DateTimeOffset> Decided { get; init; } = ImmutableDictionary<string, DateTimeOffset>.Empty;

    /// <remarks>The same thing can be announced more than once. The first is when it happened.</remarks>
    public Waits Hear(string item, string what, DateTimeOffset at) => what switch
    {
        "proposed" when !Proposed.ContainsKey(item) => this with { Proposed = Proposed.Add(item, at) },
        "approved" or "turneddown" when !Decided.ContainsKey(item) => this with { Decided = Decided.Add(item, at) },
        _ => this,
    };

    public string InWords(DateTimeOffset now)
    {
        var over = Proposed.Where(p => Decided.ContainsKey(p.Key)).Select(p => Decided[p.Key] - p.Value).Order().ToList();
        var waiting = Proposed.Where(p => !Decided.ContainsKey(p.Key)).Select(p => now - p.Value).OrderDescending().ToList();

        return $"""
            How long do people wait for a manager?

            Decided: {over.Count}{(over.Count == 0 ? "" : $". The one in the middle waited {Long(over[over.Count / 2])}, and the longest {Long(over[^1])}")}.
            Still waiting: {waiting.Count}{(waiting.Count == 0 ? "" : $". The longest so far is {Long(waiting[0])}")}.
            """;
    }

    private static string Long(TimeSpan wait) => wait switch
    {
        { TotalDays: >= 2 } => $"{wait.TotalDays:0} days",
        { TotalHours: >= 2 } => $"{wait.TotalHours:0} hours",
        { TotalMinutes: >= 2 } => $"{wait.TotalMinutes:0} minutes",
        { TotalSeconds: >= 2 } => $"{wait.TotalSeconds:0} seconds",
        _ => "a moment",
    };
}
