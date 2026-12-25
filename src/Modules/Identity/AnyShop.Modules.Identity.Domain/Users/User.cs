using System.Net.Mail;
using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Identity.Domain.Users;

public sealed class User
{
    /// <summary>Wrong passwords in a row before the password stops working for a while.</summary>
    public const int MaxFailedSignIns = 10;

    public static readonly TimeSpan LockTime = TimeSpan.FromMinutes(15);

    /// <summary>One in 300,000 codes is right by chance, so there must not be many tries in a month.</summary>
    public static readonly TimeSpan LongestLockTime = TimeSpan.FromDays(1);

    private User()
    {
    }

    public Guid Id { get; private set; }
    public string Email { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string PasswordHash { get; private set; } = null!;
    public ActorType Type { get; private set; }

    /// <summary>Has a public password, so it only works while SampleData:AiAgentAccounts is on.</summary>
    public bool IsSample { get; private set; }

    /// <summary>May do everything. Everyone else has a role.</summary>
    public bool IsOwner { get; private set; }
    public Guid? RoleId { get; private set; }

    /// <summary>Works at every location, also at new ones.</summary>
    public bool AllLocations { get; private set; }
    public IReadOnlyList<Guid> LocationIds { get; private set; } = [];

    /// <summary>The owner chose the password, so it has to be replaced before anything else.</summary>
    public bool MustChangePassword { get; private set; }
    public bool IsDisabled { get; private set; }

    /// <summary>Every session carries it. A new number ends all sessions at once.</summary>
    public int SessionVersion { get; private set; }
    public int FailedSignIns { get; private set; }
    public DateTimeOffset? LockedUntil { get; private set; }

    /// <summary>How often wrong codes have locked the password since the last sign-in. Whoever types them knows the password.</summary>
    public int LocksByCodes { get; private set; }

    /// <summary>Wrong passwords in a row in an open session.</summary>
    public int FailedConfirmations { get; private set; }

    public static User CreateOwner(string email, string passwordHash) =>
        new()
        {
            Id = Guid.CreateVersion7(), Email = NormalizeEmail(email), Name = "Owner", PasswordHash = passwordHash, Type = ActorType.Human,
            IsOwner = true, AllLocations = true,
        };

    public static User CreateSampleAiOwner(string email, string passwordHash) =>
        new()
        {
            Id = Guid.CreateVersion7(), Email = NormalizeEmail(email), Name = "AI owner", PasswordHash = passwordHash, Type = ActorType.AiAgent,
            IsSample = true, IsOwner = true, AllLocations = true,
        };

    public static User CreateSampleAiStaff(string email, string passwordHash, Guid roleId, Guid locationId) =>
        new()
        {
            Id = Guid.CreateVersion7(), Email = NormalizeEmail(email), Name = "AI staff", PasswordHash = passwordHash, Type = ActorType.AiAgent,
            IsSample = true, RoleId = roleId, LocationIds = [locationId],
        };

    public static Result<User> CreateStaff(string? email, string? name, string passwordHash, StaffWork work)
    {
        var checks = new InputChecks();
        var address = checks.Text(email, "email", "Email", 254);
        checks.That(IsEmail(address), "email", "This is not an email address.");
        var fullName = checks.Text(name, "name", "Name", 100);
        if (checks.Error is { } error)
        {
            return error;
        }

        var user = new User
        {
            Id = Guid.CreateVersion7(), Email = NormalizeEmail(address), Name = fullName, PasswordHash = passwordHash, Type = ActorType.Human,
            MustChangePassword = true,
        };
        user.Assign(work);
        return user;
    }

    public static string NormalizeEmail(string? email) => email?.Trim().ToLowerInvariant() ?? "";

    /// <summary>Only catches typing mistakes. Whether an address works shows when a message arrives.</summary>
    public static bool IsEmail(string text) =>
        MailAddress.TryCreate(text, out var address) && address.Address == text && text.All(c => !char.IsWhiteSpace(c) && !char.IsControl(c));

    public Actor ToActor() => new(Type, Id, OnBehalfOfId: null);

    public Result ChangeStaff(string? name, StaffWork work)
    {
        var checks = new InputChecks();
        var fullName = checks.Text(name, "name", "Name", 100);
        if (checks.Error is { } error)
        {
            return error;
        }

        Name = fullName;
        Assign(work);
        return Result.Success;
    }

    /// <summary>Ends the access at once, with every open session.</summary>
    public void Disable()
    {
        IsDisabled = true;
        EndSessions();
    }

    public void Enable() => IsDisabled = false;

    public void ChangePassword(string passwordHash)
    {
        (PasswordHash, MustChangePassword, FailedSignIns, FailedConfirmations, LocksByCodes, LockedUntil) = (passwordHash, false, 0, 0, 0, null);
        EndSessions();
    }

    /// <summary>The owner helps someone who cannot sign in any more.</summary>
    public void ResetPassword(string passwordHash)
    {
        ChangePassword(passwordHash);
        MustChangePassword = true;
    }

    public void EndSessions() => SessionVersion++;

    public bool IsLocked(DateTimeOffset now) => now < LockedUntil;

    /// <returns>True if this was one wrong password too many.</returns>
    public bool FailSignIn(DateTimeOffset now)
    {
        FailedSignIns++;
        if (FailedSignIns < MaxFailedSignIns)
        {
            return false;
        }

        (FailedSignIns, LockedUntil) = (0, now + LockTime);
        return true;
    }

    /// <returns>True if this was one wrong password too many. Then all sessions have ended.</returns>
    public bool FailConfirmation()
    {
        FailedConfirmations++;
        if (FailedConfirmations < MaxFailedSignIns)
        {
            return false;
        }

        FailedConfirmations = 0;
        EndSessions();
        return true;
    }

    /// <summary>Like a wrong password, but the time doubles with every lock until the right person signs in.</summary>
    /// <returns>For how long the password stops working, if this was one wrong code too many.</returns>
    public TimeSpan? FailCode(DateTimeOffset now)
    {
        if (!FailSignIn(now))
        {
            return null;
        }

        var time = LockTime * Math.Pow(2, Math.Min(LocksByCodes++, 10));
        time = time < LongestLockTime ? time : LongestLockTime;
        LockedUntil = now + time;
        return time;
    }

    public void PassConfirmation() => FailedConfirmations = 0;

    public void PassSignIn() => (FailedSignIns, LocksByCodes, LockedUntil) = (0, 0, null);

    private void Assign(StaffWork work) =>
        (RoleId, AllLocations, LocationIds) = (work.RoleId, work.AllLocations, work.AllLocations ? [] : work.LocationIds);
}
