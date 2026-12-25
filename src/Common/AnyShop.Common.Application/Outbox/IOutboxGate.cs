namespace AnyShop.Common.Application.Outbox;

/// <summary>Keeps one kind of work waiting, for example while a server outside does not answer. All other work goes on.</summary>
public interface IOutboxGate
{
    string Kind { get; }

    /// <summary>Asked before every piece of work, so it has to answer at once.</summary>
    bool IsOpen { get; }
}
