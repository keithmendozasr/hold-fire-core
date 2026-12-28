using System.Security.Cryptography;

namespace HoldFire.Api.Infrastructure.Tokens;

/// <summary>Random tokens for single-use links. Only the hash is stored, so a copy of the database opens nothing.</summary>
public static class SecretTokens
{
    public static (string Token, byte[] Hash) Create()
    {
        var token = Base64Url(RandomNumberGenerator.GetBytes(32));

        return (token, Hash(token));
    }

    // Constant time, so response timing does not leak the hash.
    public static bool Matches(
        string? token,
        byte[] hash) =>
        !string.IsNullOrEmpty(token) && CryptographicOperations.FixedTimeEquals(Hash(token), hash);

    public static byte[] Hash(string token) => SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token));

    private static string Base64Url(byte[] bytes) => System.Buffers.Text.Base64Url.EncodeToString(bytes);
}
