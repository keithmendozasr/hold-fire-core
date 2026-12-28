using System.Buffers.Binary;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HoldFire.Api.Features.Passkeys;

namespace HoldFire.IntegrationTests.Infrastructure;

/// <summary>
/// A passkey as a device would hold it: a P-256 key that answers a WebAuthn prompt for the site it belongs to. Set
/// <see cref="Origin"/> to answer from another site.
/// </summary>
public sealed class SoftwarePasskey
{
    private const byte UserPresent = 0x01;

    private const byte UserVerified = 0x04;

    private const byte HasCredentialData = 0x40;

    private readonly ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    private readonly byte[] credentialId = RandomNumberGenerator.GetBytes(32);

    private string? userHandle;

    private uint signCount;

    public string Origin { get; init; } = "https://app.holdfire.app";

    public PasskeyAnswer Register(PasskeyPrompt prompt)
    {
        userHandle = prompt.Options.GetProperty("user").GetProperty("id").GetString();

        var domain = prompt.Options.GetProperty("rp").GetProperty("id").GetString()!;
        var authenticatorData = AuthenticatorData(
            domain,
            HasCredentialData,
            [.. new byte[16], 0, (byte)credentialId.Length, .. credentialId, .. CosePublicKey()]);

        return Answer(prompt, new
        {
            clientDataJSON = Encode(ClientData("webauthn.create", prompt)),
            attestationObject = Encode(AttestationObject(authenticatorData)),
            transports = new[] { "internal" },
        });
    }

    public PasskeyAnswer SignIn(PasskeyPrompt prompt)
    {
        signCount++;

        var domain = prompt.Options.GetProperty("rpId").GetString()!;
        var authenticatorData = AuthenticatorData(domain, 0, []);
        var clientData = ClientData("webauthn.get", prompt);
        var signature = key.SignData(
            [.. authenticatorData, .. SHA256.HashData(clientData)],
            HashAlgorithmName.SHA256,
            DSASignatureFormat.Rfc3279DerSequence);

        return Answer(prompt, new
        {
            clientDataJSON = Encode(clientData),
            authenticatorData = Encode(authenticatorData),
            signature = Encode(signature),
            userHandle,
        });
    }

    private static string Encode(byte[] bytes) => Base64Url.EncodeToString(bytes);

    private PasskeyAnswer Answer(
        PasskeyPrompt prompt,
        object response) =>
        new(prompt.ChallengeId, JsonSerializer.SerializeToElement(new
        {
            id = Encode(credentialId),
            rawId = Encode(credentialId),
            type = "public-key",
            authenticatorAttachment = "platform",
            clientExtensionResults = new { },
            response,
        }));

    private byte[] ClientData(
        string type,
        PasskeyPrompt prompt) =>
        JsonSerializer.SerializeToUtf8Bytes(new
        {
            type,
            challenge = prompt.Options.GetProperty("challenge").GetString(),
            origin = Origin,
            crossOrigin = false,
        });

    private byte[] AuthenticatorData(
        string domain,
        byte flags,
        byte[] credentialData)
    {
        var count = new byte[4];

        BinaryPrimitives.WriteUInt32BigEndian(count, signCount);

        return
        [
            .. SHA256.HashData(Encoding.UTF8.GetBytes(domain)),
            (byte)(UserPresent | UserVerified | flags),
            .. count,
            .. credentialData,
        ];
    }

    /// <summary>CBOR for {1: 2 (EC2), 3: -7 (ES256), -1: 1 (P-256), -2: x, -3: y}.</summary>
    private byte[] CosePublicKey()
    {
        var point = key.ExportParameters(includePrivateParameters: false).Q;

        return [0xA5, 0x01, 0x02, 0x03, 0x26, 0x20, 0x01, 0x21, 0x58, 32, .. point.X!, 0x22, 0x58, 32, .. point.Y!];
    }

    /// <summary>CBOR for {"fmt": "none", "attStmt": {}, "authData": bytes}.</summary>
    private static byte[] AttestationObject(byte[] authenticatorData) =>
    [
        0xA3,
        0x63, .. "fmt"u8, 0x64, .. "none"u8,
        0x67, .. "attStmt"u8, 0xA0,
        0x68, .. "authData"u8, 0x58, (byte)authenticatorData.Length, .. authenticatorData,
    ];
}
