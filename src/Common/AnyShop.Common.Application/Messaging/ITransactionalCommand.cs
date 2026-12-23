namespace AnyShop.Common.Application.Messaging;

/// <summary>A command whose whole work is saved in one transaction, or not at all.</summary>
public interface ITransactionalCommand
{
    /// <summary>
    /// Commands with the same key wait for each other, so a repeated command always sees the finished
    /// result of the first one.
    /// </summary>
    string LockKey { get; }
}
