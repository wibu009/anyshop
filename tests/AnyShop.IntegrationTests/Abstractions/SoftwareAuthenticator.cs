using System.Buffers.Binary;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AnyShop.IntegrationTests.Abstractions;

/// <summary>A device with one passkey. It makes real WebAuthn answers, so the server's real verification runs.</summary>
public sealed class SoftwareAuthenticator
{
    private const string WebApp = "http://localhost:5173";
    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly byte[] _id = RandomNumberGenerator.GetBytes(32);
    private byte[] _userHandle = [];

    /// <summary>The page that asks. A fake shop on another address gets answers that the real one refuses.</summary>
    public string Origin { get; init; } = WebApp;

    /// <summary>False for someone who holds the device but cannot unlock it.</summary>
    public bool IsUnlocked { get; set; } = true;

    /// <summary>Passkeys that are shared between devices never count, so the counter cannot protect them.</summary>
    public bool IsSynced { get; init; }

    public uint SignCount { get; set; }

    public string Create(JsonNode options)
    {
        _userHandle = Decode(options["user"]!["id"]!);
        var clientData = ClientData("webauthn.create", options);
        var publicKey = _key.ExportParameters(includePrivateParameters: false).Q;
        byte[] cose = [0xa5, 0x01, 0x02, 0x03, 0x26, 0x20, 0x01, 0x21, 0x58, 0x20, .. publicKey.X!, 0x22, 0x58, 0x20, .. publicKey.Y!];
        byte[] data = [.. AuthenticatorData(options["rp"]!["id"]!.GetValue<string>(), hasCredential: true), .. new byte[16], 0, (byte)_id.Length, .. _id, .. cose];
        byte[] attestation = [0xa3, .. Cbor("fmt"), .. Cbor("none"), .. Cbor("attStmt"), 0xa0, .. Cbor("authData"), 0x58, (byte)data.Length, .. data];
        return Answer(new { clientDataJSON = Encode(clientData), attestationObject = Encode(attestation), transports = new[] { "internal" } });
    }

    public string Get(JsonNode options)
    {
        SignCount += IsSynced ? 0u : 1u;
        var clientData = ClientData("webauthn.get", options);
        var data = AuthenticatorData(options["rpId"]!.GetValue<string>(), hasCredential: false);
        var signature = _key.SignData([.. data, .. SHA256.HashData(clientData)], HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        return Answer(new
        {
            clientDataJSON = Encode(clientData), authenticatorData = Encode(data), signature = Encode(signature), userHandle = Encode(_userHandle),
        });
    }

    private byte[] ClientData(string type, JsonNode options) => JsonSerializer.SerializeToUtf8Bytes(
        new { type, challenge = options["challenge"]!.GetValue<string>(), origin = Origin, crossOrigin = false });

    private byte[] AuthenticatorData(string domain, bool hasCredential)
    {
        var flags = 0x01 | (IsUnlocked ? 0x04 : 0) | (hasCredential ? 0x40 : 0);
        var count = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(count, SignCount);
        return [.. SHA256.HashData(Encoding.UTF8.GetBytes(domain)), (byte)flags, .. count];
    }

    private string Answer(object response) =>
        JsonSerializer.Serialize(new { id = Encode(_id), rawId = Encode(_id), type = "public-key", clientExtensionResults = new { }, response });

    private static byte[] Cbor(string text) => [(byte)(0x60 | text.Length), .. Encoding.ASCII.GetBytes(text)];

    private static string Encode(byte[] bytes) => Base64Url.EncodeToString(bytes);

    private static byte[] Decode(JsonNode text) => Base64Url.DecodeFromChars(text.GetValue<string>());
}
