namespace AnyShop.Modules.Identity.Domain.Users;

/// <summary>What a member of staff does, and where.</summary>
public sealed record StaffWork(Guid RoleId, bool AllLocations, IReadOnlyList<Guid> LocationIds);
