namespace AnyShop.Common.Application.Secrets;

/// <summary>
/// Encrypts secrets such as the key of a payment gateway before they are saved. The key to open them is not in the
/// database, so a copy of the database alone reveals nothing.
/// </summary>
public interface ISecretBox
{
    /// <summary>False if the server has no key, so nothing secret can be saved.</summary>
    bool IsReady { get; }

    /// <param name="purpose">What the secret is for. It opens only for the same purpose.</param>
    string Close(string purpose, string secret);

    /// <returns>Null if it was closed with another key, for another purpose, or changed since.</returns>
    string? Open(string purpose, string box);
}
