using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace ServiceDefaults;

/// <summary>Our id for a person: always the same one for the same <c>sub</c>.</summary>
/// <remarks>
/// WHY not the sub itself: it's the identity provider's, it may be someone's email, and this
/// id goes into messages other services keep. As a Guid it can also be a stream id.
/// WHY a version 5 UUID (a hash) and not 7: a 7 is made from the current time, so the same
/// sub would get a new id each time. A 5 needs no lookup table.
/// WHY every service has this: one may know someone by our id, from a message, and then meet them by their sub, in a
/// token. This is how it knows they're the same person.
/// It isn't a secret: anyone who can guess a sub can work out its id.
/// </remarks>
public static class UserId
{
    // Ours, made once. Changing it gives everyone a new id.
    private static readonly Guid Namespace = new("6f0f3b0a-7c1e-4b52-9d39-5a1f0c2e8d47");

    public static Guid FromSub(string sub)
    {
        // RFC 9562 §5.5: SHA-1 of the namespace then the name, the first 16 bytes of it,
        // with the version and variant bits set.
        Span<byte> hash = stackalloc byte[SHA1.HashSizeInBytes];
        SHA1.HashData([.. Namespace.ToByteArray(bigEndian: true), .. Encoding.UTF8.GetBytes(sub)], hash);
        hash[6] = (byte)((hash[6] & 0x0F) | 0x50);
        hash[8] = (byte)((hash[8] & 0x3F) | 0x80);
        return new Guid(hash[..16], bigEndian: true);
    }

    /// <summary>The signed-in person's id. Only for endpoints that require someone to be signed in.</summary>
    public static Guid Id(this ClaimsPrincipal user) =>
        FromSub(user.FindFirstValue("sub") ?? throw new InvalidOperationException("There's nobody signed in, or they have no sub."));
}
