using System.Security.Cryptography;

namespace AnyShop.Api.Extensions;

/// <summary>
/// A developer should not have to make a key before trying a payment gateway. So Development keeps one in the folder of
/// the user, outside the repository. A real server needs its own (see docs/OPERATIONS.md).
/// </summary>
internal static class DevelopmentSecrets
{
    public static string LoadOrCreateKey()
    {
        var folder = Directory.CreateDirectory(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), "AnyShop"));
        var file = Path.Combine(folder.FullName, "development-secrets.key");
        if (!File.Exists(file))
        {
            File.WriteAllText(file, Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        }

        return File.ReadAllText(file);
    }
}
