using System.Security.Cryptography;
using System.Text;

namespace AnyShop.Modules.Identity.Application.Accounts;

/// <summary>
/// Accounts for AI agents in local development. The passwords and the passkeys are public on purpose: they are in the
/// repository. See .claude/rules/ai-agent-accounts.md.
/// </summary>
public static class AiAgentAccounts
{
    public const string Setting = "SampleData:AiAgentAccounts";
    public const string LocationName = "AI Sandbox";
    public const string OwnerEmail = "ai.owner@anyshop.local";
    public const string OwnerPassword = "local-ai-agent-only";
    public const string StaffEmail = "ai.staff@anyshop.local";
    public const string StaffPassword = "local-ai-staff-only";

    /// <summary>A customer of the web shop. No message goes there, and this code always works.</summary>
    public const string CustomerEmail = "ai.customer@anyshop.local";
    public const string CustomerCode = "246810";

    /// <summary>The role of the staff account.</summary>
    public const string StaffRole = "Cashier";

    /// <summary>
    /// The fixed development authenticator: the private key of the passkey that both accounts have, as PKCS #8 in
    /// base64. A virtual authenticator in a browser can load it, so agents never need a person's device.
    /// </summary>
    public const string PasskeyPrivateKey = "MIGHAgEAMBMGByqGSM49AgEGCCqGSM49AwEHBG0wawIBAQQgXV2otbVCNPgKD7b3Mank15lYuGLa2Kf/7wzCbitIUTKhRANCAAR5o7vKeiETAsknkEP3+evyXoztj4NvomI8L1w9s1nKnMYfHNftAka8BxmuuYiGUYeZ+PTNfTNxrc0DhOFRlRSF";

    /// <summary>The public half of the key, in the form that a passkey stores (COSE).</summary>
    internal const string PasskeyPublicKey = "pQECAyYgASFYIHmju8p6IRMCySeQQ/f56/JejO2Pg2+iYjwvXD2zWcqcIlggxh8c1+0CRrwHGa65iIZRh5n49M19M3GtzQOE4VGVFIU=";

    /// <summary>Every account has its own credential ID, made from its email.</summary>
    public static byte[] PasskeyId(string email) => SHA256.HashData(Encoding.UTF8.GetBytes(email));

    internal static bool IsReserved(string email) =>
        email.StartsWith("ai.", StringComparison.Ordinal) && email.EndsWith("@anyshop.local", StringComparison.Ordinal);
}
