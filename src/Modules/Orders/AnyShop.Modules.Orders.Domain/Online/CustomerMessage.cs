namespace AnyShop.Modules.Orders.Domain.Online;

public enum CustomerMessageStatus
{
    Waiting,

    /// <summary>The mail server was asked, and there is no answer yet. If there never is one, nobody knows whether it went out.</summary>
    Sending,
    Sent,

    /// <summary>The shop does not send this kind, or the customer has no address any more.</summary>
    Skipped,
    Failed,
}

/// <summary>
/// One message about one order. It is saved with the change that it is about, so none is forgotten, and none tells about
/// something that was undone (rule 5.21).
/// </summary>
public sealed class CustomerMessage
{
    private CustomerMessage()
    {
    }

    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public OrderNews News { get; private set; }
    public CustomerMessageStatus Status { get; private set; }

    /// <summary>The secret of the customer's link, encrypted, only until the first message has left.</summary>
    public string? SealedToken { get; private set; }
    public string? Problem { get; private set; }

    /// <summary>How often the mail server was asked.</summary>
    public int Tries { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }

    public static CustomerMessage Create(Guid orderId, OrderNews news, DateTimeOffset now, string? sealedToken = null) =>
        new() { Id = Guid.CreateVersion7(now), OrderId = orderId, News = news, Status = CustomerMessageStatus.Waiting, SealedToken = sealedToken, CreatedAt = now };

    /// <returns>False if somebody else sends it, or it is finished.</returns>
    public bool TrySend()
    {
        if (Status != CustomerMessageStatus.Waiting)
        {
            return false;
        }

        (Status, Tries) = (CustomerMessageStatus.Sending, Tries + 1);
        return true;
    }

    /// <summary>The mail server said no, or was not reached, so the message certainly did not go out.</summary>
    public void WaitAgain(string problem) => (Status, Problem) = (CustomerMessageStatus.Waiting, problem);

    public void Close(CustomerMessageStatus status, string? problem, DateTimeOffset now) =>
        (Status, Problem, SealedToken, ClosedAt) = (status, problem, null, now);
}
