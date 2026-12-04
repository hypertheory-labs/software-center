using PeopleMessages;

namespace People;

/// <summary>Somebody we'd never heard of signed in.</summary>
public record PersonArrived(Guid PersonId, string Sub, string Name, DateTimeOffset ArrivedAt);

/// <summary>There was no admin, and the settings said it should be them.</summary>
public record BecameFirstAdmin(Guid PersonId, DateTimeOffset At);

/// <summary>The admin said what they can do.</summary>
public record RoleChanged(Guid PersonId, Role Role, Guid ChangedBy, DateTimeOffset ChangedAt);

/// <summary>Somebody who has signed in, and what they can do. Built from their events.</summary>
/// <remarks>It's whoever the identity provider says it is. Nothing here needs them to be human.</remarks>
public partial record Person
{
    public Guid Id { get; init; }
    public int Version { get; init; }
    public string Name { get; init; } = "";
    public Role Role { get; init; }
    public DateTimeOffset ArrivedAt { get; init; }

    public static Person Create(PersonArrived e) => new() { Id = e.PersonId, Name = e.Name, ArrivedAt = e.ArrivedAt };

    public Person Apply(BecameFirstAdmin e) => this with { Role = Role.Admin };

    public Person Apply(RoleChanged e) => this with { Role = e.Role };
}
