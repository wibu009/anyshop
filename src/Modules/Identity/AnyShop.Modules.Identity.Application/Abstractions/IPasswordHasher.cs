namespace AnyShop.Modules.Identity.Application.Abstractions;

public interface IPasswordHasher
{
    string Hash(string password);

    /// <summary>Pass null if the account does not exist. The check then takes as long as a real one and fails.</summary>
    bool Verify(string? hash, string password);
}
