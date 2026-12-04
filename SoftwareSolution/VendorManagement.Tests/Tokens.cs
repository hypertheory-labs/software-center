using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using System.Security.Cryptography;

namespace VendorManagement.Tests;

/// <summary>Plays the identity provider, including a careless one.</summary>
public static class Tokens
{
    private const string Issuer = "https://identity.test";
    private static readonly RsaSecurityKey Key = new(RSA.Create(2048)) { KeyId = "ours" };

    public static readonly OpenIdConnectConfiguration Provider = new() { Issuer = Issuer, SigningKeys = { Key } };

    /// <param name="roles">In case it says what they can do. That isn't its to say, so it should make no difference.</param>
    public static string For(string sub, string[]? roles = null, string issuer = Issuer, string audience = "software-api",
        TimeSpan? expiresIn = null, RsaSecurityKey? key = null)
    {
        var expires = DateTime.UtcNow + (expiresIn ?? TimeSpan.FromMinutes(5));
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            IssuedAt = expires.AddHours(-1),
            NotBefore = expires.AddHours(-1),
            Expires = expires,
            Claims = new Dictionary<string, object> { ["sub"] = sub, ["role"] = roles ?? [] },
            SigningCredentials = new SigningCredentials(key ?? Key, SecurityAlgorithms.RsaSha256),
        });
    }
}
