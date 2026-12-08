using System.Security.Cryptography;

namespace HoldFire.Api.Features.Attempts;

/// <summary>Single-use image tokens: 256 random bits, sent once to the trainee, stored only as a SHA-256 hash.</summary>
public static class ImageTokens
{
    public static (string Token, byte[] Hash) Create()
    {
        var token = Base64Url(RandomNumberGenerator.GetBytes(32));

        return (token, Hash(token));
    }

    /// <summary>Whether the token is the one behind the stored hash, compared in constant time.</summary>
    public static bool Matches(
        string? token,
        byte[] hash) =>
        !string.IsNullOrEmpty(token) && CryptographicOperations.FixedTimeEquals(Hash(token), hash);

    private static byte[] Hash(string token) => SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token));

    private static string Base64Url(byte[] bytes) => System.Buffers.Text.Base64Url.EncodeToString(bytes);
}
