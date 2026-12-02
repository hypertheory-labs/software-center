namespace Bff.Yarp.Intents;

// What happened to an intent. Requested first, then accepted or declined. It may be late in between.

/// <param name="Kind">Which intent, as in its URL: "add-vendor".</param>
/// <param name="Ask">What they asked for: the request body, as JSON.</param>
public record IntentRequested(Guid IntentId, Guid UserId, string Kind, string Ask, DateTimeOffset RequestedAt);

/// <param name="Made">The id of what it made, if it made something.</param>
public record IntentAccepted(Guid IntentId, Guid? Made, DateTimeOffset DecidedAt);

/// <param name="Reason">Shown to the person, so written for one.</param>
/// <param name="Existing">The id of what was already there, when that's the reason.</param>
public record IntentDeclined(Guid IntentId, string Reason, Guid? Existing, DateTimeOffset DecidedAt);

/// <summary>We asked twice, and there's no answer yet. It's still pending (Unanswered.cs).</summary>
public record IntentLate(Guid IntentId, DateTimeOffset Since);

/// <summary>It was late, and now we know it arrived: it's waiting for a person, which can take as long as it likes.</summary>
public record IntentNotLate(Guid IntentId);

public enum IntentStatus { Pending, Accepted, Declined }

/// <summary>Something a person asked for, and what came of it. Built from its events.</summary>
/// <remarks>
/// WHY a stream per intent, and not one per person: an intent is short and ends. A person's
/// stream would never end, and two of their intents would get in each other's way.
/// "Everything Mary asked for" is a query over these.
/// </remarks>
public partial record Intent
{
    public Guid Id { get; init; }
    public int Version { get; init; }
    public Guid UserId { get; init; }
    public string Kind { get; init; } = "";
    public string Ask { get; init; } = "";
    public IntentStatus Status { get; init; }
    public string? Reason { get; init; }
    public Guid? Made { get; init; }
    public Guid? Existing { get; init; }
    public DateTimeOffset RequestedAt { get; init; }
    public DateTimeOffset? DecidedAt { get; init; }
    public DateTimeOffset? LateSince { get; init; }

    public static Intent Create(IntentRequested e) => new()
    {
        Id = e.IntentId, UserId = e.UserId, Kind = e.Kind, Ask = e.Ask, RequestedAt = e.RequestedAt,
    };

    public Intent Apply(IntentLate e) => this with { LateSince = e.Since };

    public Intent Apply(IntentNotLate _) => this with { LateSince = null };

    public Intent Apply(IntentAccepted e) =>
        this with { Status = IntentStatus.Accepted, Made = e.Made, DecidedAt = e.DecidedAt };

    public Intent Apply(IntentDeclined e) =>
        this with { Status = IntentStatus.Declined, Reason = e.Reason, Existing = e.Existing, DecidedAt = e.DecidedAt };
}
