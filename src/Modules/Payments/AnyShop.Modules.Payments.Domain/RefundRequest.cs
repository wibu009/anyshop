using AnyShop.Common.Domain;
using AnyShop.Common.Domain.Results;

namespace AnyShop.Modules.Payments.Domain;

/// <summary>
/// Money that goes back to a bank account. One person asks for it and another one approves it (rule 6.6), because
/// nobody can get a wrong transfer back.
/// </summary>
public sealed class RefundRequest
{
    private RefundRequest()
    {
    }

    /// <summary>The refund gets the same ID when it is approved.</summary>
    public Guid Id { get; private set; }
    public Guid OrderId { get; private set; }
    public decimal Amount { get; private set; }

    /// <summary>The bank account of the customer. Emptied when personal details are removed.</summary>
    public string Destination { get; private set; } = null!;
    public RefundRequestStatus Status { get; private set; }
    public DateTimeOffset RequestedAt { get; private set; }
    public Actor RequestedBy { get; private set; } = null!;
    public DateTimeOffset? DecidedAt { get; private set; }
    public Actor? DecidedBy { get; private set; }

    public static RefundRequest Create(Guid id, Guid orderId, decimal amount, string destination, Actor actor, DateTimeOffset now) =>
        new()
        {
            Id = id, OrderId = orderId, Amount = amount, Destination = destination, Status = RefundRequestStatus.Waiting, RequestedAt = now,
            RequestedBy = actor,
        };

    public Result Decide(bool isApproved, Actor actor, DateTimeOffset now)
    {
        if (Status != RefundRequestStatus.Waiting)
        {
            return PaymentErrors.RefundDecided;
        }

        (Status, DecidedBy, DecidedAt) = (isApproved ? RefundRequestStatus.Approved : RefundRequestStatus.Rejected, actor, now);
        return Result.Success;
    }

    /// <summary>Enough to recognize the account in the log, which keeps it forever.</summary>
    public string ShortDestination
    {
        get
        {
            var digits = string.Concat(Destination.Where(char.IsAsciiDigit));
            return digits.Length < 6 ? "a bank account" : $"a bank account with the digits …{digits[^3..]}";
        }
    }

    public void ForgetDestination() => Destination = "";
}
