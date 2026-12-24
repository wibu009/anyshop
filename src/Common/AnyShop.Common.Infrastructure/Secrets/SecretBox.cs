using System.Security.Cryptography;
using System.Text;
using AnyShop.Common.Application.Secrets;

namespace AnyShop.Common.Infrastructure.Secrets;

/// <summary>AES-256 in GCM mode, which also notices every change. A box is: version, nonce, tag, encrypted text.</summary>
public sealed class SecretBox : ISecretBox
{
    public const int KeyLength = 32;
    private const byte Version = 1;
    private const int NonceLength = 12;
    private const int TagLength = 16;

    /// <summary>Where the encrypted text starts.</summary>
    private const int Start = 1 + NonceLength + TagLength;
    private readonly byte[]? _key;

    /// <param name="key">32 random bytes in Base64, or nothing if the server keeps no secrets.</param>
    public SecretBox(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return;
        }

        var bytes = new byte[KeyLength + 1];
        if (!Convert.TryFromBase64String(key, bytes, out var length) || length != KeyLength)
        {
            throw new InvalidOperationException("Secrets:Key needs 32 random bytes in Base64, for example from \"openssl rand -base64 32\".");
        }

        _key = bytes[..KeyLength];
    }

    public bool IsReady => _key is not null;

    public string Close(string purpose, string secret)
    {
        var text = Encoding.UTF8.GetBytes(secret);
        var box = new byte[Start + text.Length];
        box[0] = Version;
        RandomNumberGenerator.Fill(box.AsSpan(1, NonceLength));
        using var aes = new AesGcm(_key ?? throw new InvalidOperationException("The server has no key for secrets."), TagLength);
        aes.Encrypt(box.AsSpan(1, NonceLength), text, box.AsSpan(Start), box.AsSpan(1 + NonceLength, TagLength), Encoding.UTF8.GetBytes(purpose));
        return Convert.ToBase64String(box);
    }

    public string? Open(string purpose, string box)
    {
        var bytes = new byte[box.Length];
        if (_key is null || !Convert.TryFromBase64String(box, bytes, out var length) || length < Start || bytes[0] != Version)
        {
            return null;
        }

        var text = new byte[length - Start];
        using var aes = new AesGcm(_key, TagLength);
        try
        {
            aes.Decrypt(bytes.AsSpan(1, NonceLength), bytes.AsSpan(Start, text.Length), bytes.AsSpan(1 + NonceLength, TagLength), text,
                Encoding.UTF8.GetBytes(purpose));
            return Encoding.UTF8.GetString(text);
        }
        catch (AuthenticationTagMismatchException)
        {
            return null;
        }
    }
}
