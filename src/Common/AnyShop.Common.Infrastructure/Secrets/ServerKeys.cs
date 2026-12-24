using System.Xml.Linq;
using AnyShop.Common.Application.Secrets;
using AnyShop.Common.Infrastructure.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AnyShop.Common.Infrastructure.Secrets;

/// <summary>A key that signs and encrypts the session cookies. All servers of the shop use the same ones.</summary>
internal sealed class ServerKey
{
    public Guid Id { get; init; }
    public required string Name { get; init; }
    public required string Xml { get; init; }
}

internal sealed class ServerKeyConfiguration : IEntityTypeConfiguration<ServerKey>
{
    public void Configure(EntityTypeBuilder<ServerKey> builder)
    {
        builder.ToTable("server_keys");
        builder.Property(k => k.Id).ValueGeneratedNever();
        builder.Property(k => k.Name).HasMaxLength(200);
    }
}

public static class ServerKeys
{
    /// <summary>
    /// Keeps the keys in the database, encrypted with the key for secrets. A server without that key keeps its own in its own
    /// files, as ASP.NET Core does by default, and that is enough for a single server.
    /// </summary>
    internal static void AddServerKeys(this IServiceCollection services, ISecretBox secrets)
    {
        services.AddDataProtection().SetApplicationName("AnyShop");
        if (secrets.IsReady)
        {
            services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(provider => new ConfigureOptions<KeyManagementOptions>(options =>
            {
                options.XmlRepository = new ServerKeyRepository(provider.GetRequiredService<IServiceScopeFactory>());
                options.XmlEncryptor = new ServerKeyEncryptor(secrets);
            }));
        }
    }

    /// <summary>Makes the first key, while no other server starts, so all of them begin with the same one.</summary>
    public static void Prepare(IServiceProvider services) => services.GetRequiredService<IDataProtectionProvider>().CreateProtector("first key").Protect("");
}

internal sealed class ServerKeyRepository(IServiceScopeFactory scopes) : IXmlRepository
{
    public IReadOnlyCollection<XElement> GetAllElements()
    {
        using var scope = scopes.CreateScope();
        return [.. scope.ServiceProvider.GetRequiredService<AnyShopDbContext>().Set<ServerKey>().AsNoTracking().Select(k => k.Xml).AsEnumerable().Select(XElement.Parse)];
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AnyShopDbContext>();
        db.Add(new ServerKey { Id = Guid.CreateVersion7(), Name = friendlyName, Xml = element.ToString(SaveOptions.DisableFormatting) });
        db.SaveChanges();
    }
}

internal sealed class ServerKeyEncryptor(ISecretBox secrets) : IXmlEncryptor
{
    public const string Purpose = "server-key";

    public EncryptedXmlInfo Encrypt(XElement plaintextElement) => new(
        new XElement("box", secrets.Close(Purpose, plaintextElement.ToString(SaveOptions.DisableFormatting))), typeof(ServerKeyDecryptor));
}

/// <summary>ASP.NET Core makes it by the name of its type, which is saved with every key.</summary>
internal sealed class ServerKeyDecryptor(IServiceProvider services) : IXmlDecryptor
{
    /// <summary>With another key for secrets, the old keys do not count any more: new ones are made, and people sign in again.</summary>
    public XElement Decrypt(XElement encryptedElement) => XElement.Parse(
        services.GetRequiredService<ISecretBox>().Open(ServerKeyEncryptor.Purpose, encryptedElement.Value)
        ?? throw new InvalidOperationException("Secrets:Key does not open this key."));
}
