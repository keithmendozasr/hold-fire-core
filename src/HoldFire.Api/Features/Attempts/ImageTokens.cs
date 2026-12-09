using System.Security.Cryptography;

namespace HoldFire.Api.Features.Attempts;

public static class ImageTokens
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

    private static byte[] Hash(string token) => SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token));

    private static string Base64Url(byte[] bytes) => System.Buffers.Text.Base64Url.EncodeToString(bytes);
}
