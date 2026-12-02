using System.Diagnostics.CodeAnalysis;

namespace VendorMessages;

/// <summary>The part of a vendor's URL that has to be unique: its fully qualified domain name, lowercased.</summary>
/// <remarks>
/// WHY here, in the shared messages: the BFF checks its own list before asking, and two
/// versions of "the same domain" would disagree sooner or later.
/// So www.example.com and example.com are two domains. The rule is there to give the
/// feature a way to say no; nobody's business depends on it being cleverer.
/// </remarks>
public record WebDomain(string Value)
{
    public static bool TryFrom(string? url, [NotNullWhen(true)] out WebDomain? domain)
    {
        domain = Uri.TryCreate(url, UriKind.Absolute, out var uri)
                 && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            ? new WebDomain(uri.IdnHost.ToLowerInvariant())
            : null;
        return domain is not null;
    }
}
