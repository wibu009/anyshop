using AnyShop.Common.Domain;

namespace AnyShop.Modules.Storefront.Domain.Media;

/// <summary>A picture of the shop. Its content never changes, but the owner can delete it.</summary>
public sealed class MediaFile
{
    private MediaFile()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>What the picture shows, for people who cannot see it.</summary>
    public string Description { get; private set; } = null!;
    public string ContentType { get; private set; } = null!;
    public int Width { get; private set; }
    public int Height { get; private set; }
    public int Size { get; private set; }

    /// <summary>The same picture is only stored once.</summary>
    public string Hash { get; private set; } = null!;

    /// <summary>No longer offered. Pages and products that use it still show it.</summary>
    public bool IsArchived { get; private set; }
    /// <summary>The content is gone for good. Whatever used the picture shows a gap.</summary>
    public DateTimeOffset? DeletedAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public Actor Actor { get; private set; } = null!;
    public MediaContent? Content { get; private set; }

    public static MediaFile Create(string description, ImageInfo image, byte[] bytes, string hash, Actor actor, DateTimeOffset now)
    {
        var id = Guid.CreateVersion7();
        return new MediaFile
        {
            Id = id, Description = description, ContentType = image.ContentType, Width = image.Width, Height = image.Height, Size = bytes.Length,
            Hash = hash, CreatedAt = now, Actor = actor, Content = new MediaContent(id, bytes),
        };
    }

    public void Describe(string description) => Description = description;

    public void Archive(bool isArchived) => IsArchived = isArchived;

    public void Delete(DateTimeOffset now) => (Description, IsArchived, DeletedAt) = ("", true, DeletedAt ?? now);

    /// <summary>Somebody added the same picture again on purpose.</summary>
    public MediaContent Restore(string description, byte[] bytes)
    {
        (Description, IsArchived, DeletedAt) = (description, false, null);
        return new MediaContent(Id, bytes);
    }
}

/// <summary>In a table of its own, so lists do not load the pictures.</summary>
public sealed class MediaContent
{
    private MediaContent()
    {
    }

    internal MediaContent(Guid id, byte[] bytes) => (Id, Bytes) = (id, bytes);

    public Guid Id { get; private set; }
    public byte[] Bytes { get; private set; } = [];
}
