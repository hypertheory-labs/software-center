using System.Diagnostics.CodeAnalysis;

namespace VendorMessages;

/// <summary>The part of a vendor's URL that has to be unique: its host, lowercased.</summary>
/// <remarks>
/// WHY here, in the shared messages: the BFF checks its own list before asking, and two
/// versions of "the same domain" would disagree sooner or later.
/// NOT DONE: treating www.example.com and example.com as one vendor. That's a business
/// question nobody has answered yet.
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
