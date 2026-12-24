using AnyShop.IntegrationTests.Abstractions;
using AnyShop.Modules.Payments.Application.Gateways;
using AnyShop.VnpaySimulator;
using Microsoft.Extensions.DependencyInjection;

namespace AnyShop.IntegrationTests.Payments;

/// <summary>
/// What every payment gateway must do. To add one, make a class like <see cref="VnpayContractTests"/>: the tests here
/// then run against it.
/// </summary>
public abstract class GatewayContractTests
{
    protected abstract IPaymentGateway Gateway { get; }
    protected abstract GatewayAccount Account { get; }

    /// <summary>The same account with another secret.</summary>
    protected abstract GatewayAccount Stranger { get; }

    /// <summary>The customer opens the page and pays, or does something else there.</summary>
    protected abstract Task VisitAsync(Uri page, CustomerDoes what, decimal? pays = null);

    /// <summary>What the gateway tells the shop about a payment.</summary>
    protected abstract IReadOnlyDictionary<string, string> MessageAbout(Guid reference);

    protected abstract void Break(Trouble trouble);

    protected enum CustomerDoes
    {
        Nothing,
        Pays,
        Cancels,
    }

    [Fact]
    public async Task A_payment_is_paid_only_when_the_customer_paid_and_in_the_amount_that_arrived()
    {
        foreach (var (what, pays, state, amount) in new[]
        {
            (CustomerDoes.Nothing, (decimal?)null, PaymentState.Waiting, 0m), (CustomerDoes.Pays, null, PaymentState.Paid, 150_000m),
            (CustomerDoes.Pays, 70_000m, PaymentState.Paid, 70_000m), (CustomerDoes.Cancels, null, PaymentState.Failed, 0m),
        })
        {
            var payment = await StartAsync(what, pays);
            var answer = await Gateway.CheckAsync(Account, payment, CancellationToken.None);
            Assert.Equal(state, answer.State);
            if (state == PaymentState.Paid)
            {
                Assert.Equal((amount, true), (answer.Amount, answer.Number is { Length: > 0 }));
                var told = Gateway.ReadNotification(Account, MessageAbout(payment.Reference))!;
                Assert.Equal((payment.Reference, PaymentState.Paid, amount), (told.Reference, told.Answer.State, told.Answer.Amount));
            }
        }
    }

    [Fact]
    public async Task A_payment_that_nobody_opened_waits()
    {
        var unknown = new GatewayPaymentRef(Guid.NewGuid(), DateTimeOffset.UtcNow);
        Assert.Equal(PaymentState.Waiting, (await Gateway.CheckAsync(Account, unknown, CancellationToken.None)).State);
    }

    [Fact]
    public async Task Every_change_of_a_message_makes_it_worthless()
    {
        var message = MessageAbout((await StartAsync(CustomerDoes.Pays)).Reference);
        Assert.NotNull(Gateway.ReadNotification(Account, message));
        Assert.Null(Gateway.ReadNotification(Stranger, message));
        Assert.Null(Gateway.ReadNotification(Account, new Dictionary<string, string>()));
        foreach (var key in message.Keys)
        {
            Assert.True(Gateway.ReadNotification(Account, new Dictionary<string, string>(message) { [key] = message[key] + "1" }) is null, key);
            Assert.True(Gateway.ReadNotification(Account, message.Where(m => m.Key != key).ToDictionary()) is null, key);
        }
    }

    [Theory]
    [InlineData(Trouble.Unreachable)]
    [InlineData(Trouble.AnswerIsLost)]
    [InlineData(Trouble.WrongSignature)]
    public async Task No_answer_and_an_answer_without_proof_say_nothing(Trouble trouble)
    {
        var payment = await StartAsync(CustomerDoes.Pays);
        Break(trouble);
        Assert.Equal(PaymentState.Unknown, (await Gateway.CheckAsync(Account, payment, CancellationToken.None)).State);
        Assert.Equal(RefundState.Unknown, (await Gateway.RefundAsync(Account, RefundOf(payment, 150_000), CancellationToken.None)).State);
        Assert.Equal(RefundState.Unknown, (await Gateway.CheckRefundAsync(Account, RefundOf(payment, 150_000), CancellationToken.None)).State);
        Break(Trouble.None);
    }

    [Fact]
    public async Task A_refund_goes_out_once_and_can_be_asked_about()
    {
        var payment = await StartAsync(CustomerDoes.Pays);
        var refund = RefundOf(payment, 50_000);
        Assert.Equal(RefundState.NotReceived, (await Gateway.CheckRefundAsync(Account, refund, CancellationToken.None)).State);

        Break(Trouble.AnswerIsLost);
        Assert.Equal(RefundState.Unknown, (await Gateway.RefundAsync(Account, refund, CancellationToken.None)).State);
        Break(Trouble.None);
        Assert.Equal(RefundState.Done, (await Gateway.CheckRefundAsync(Account, refund, CancellationToken.None)).State);

        // Sent again by mistake. It must not pay twice.
        Assert.NotEqual(RefundState.Refused, (await Gateway.RefundAsync(Account, refund, CancellationToken.None)).State);
        Assert.Equal(50_000, RefundedAmountOf(payment.Reference));
    }

    [Fact]
    public async Task A_payment_that_did_not_work_has_nothing_to_refund()
    {
        var payment = await StartAsync(CustomerDoes.Cancels);
        Assert.Equal(RefundState.Refused, (await Gateway.RefundAsync(Account, RefundOf(payment, 150_000), CancellationToken.None)).State);
    }

    [Fact]
    public void Every_field_is_explained_and_every_outcome_has_an_answer()
    {
        Assert.Contains(Gateway.Info.Fields, f => f.IsSecret);
        Assert.All(Gateway.Info.Fields, f => Assert.True(f.Name.Length > 0 && f.Description.Length > 0 && f.MaxLength > 0));
        Assert.All(Enum.GetValues<NotificationOutcome>(), o => Assert.NotEmpty(Gateway.Reply(o)));
        // A log that prints the account must not print its secret.
        Assert.All(Gateway.Info.Fields.Where(f => f.IsSecret), f => Assert.DoesNotContain(Account[f.Key], Account.ToString()));
    }

    protected abstract decimal RefundedAmountOf(Guid reference);

    private async Task<GatewayPaymentRef> StartAsync(CustomerDoes what, decimal? pays = null)
    {
        var start = new PaymentStart(Guid.NewGuid(), 150_000, "VND", "Order W000001", new Uri("https://shop.test/paid/W-000001"), "203.0.113.9",
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(15));
        await VisitAsync(await Gateway.StartAsync(Account, start, CancellationToken.None), what, pays);
        return new GatewayPaymentRef(start.Reference, start.StartedAt);
    }

    private static RefundOrder RefundOf(GatewayPaymentRef payment, decimal amount) =>
        new(Guid.NewGuid(), payment, PaymentNumber: null, 150_000, amount, "VND", "Refund", DateTimeOffset.UtcNow);
}

public sealed class VnpayContractTests : GatewayContractTests, IAsyncLifetime
{
    private TestDatabase _database = null!;
    private VnpayServer _server = null!;
    private ShopFactory _factory = null!;
    private IServiceScope _scope = null!;

    protected override IPaymentGateway Gateway => _scope.ServiceProvider.GetServices<IPaymentGateway>().Single(g => g.Info.Key == "vnpay");
    protected override GatewayAccount Account => AccountWith(Simulator.MerchantSecret);
    protected override GatewayAccount Stranger => AccountWith("another secret");

    public async ValueTask InitializeAsync()
    {
        _server = await VnpayServer.StartAsync();
        _database = await TestDatabase.CreateAsync();
        _factory = new ShopFactory(_database.ConnectionString) { Settings = _server.Settings };
        _scope = _factory.Services.CreateScope();
    }

    public async ValueTask DisposeAsync()
    {
        _scope.Dispose();
        await _factory.DisposeAsync();
        await _database.DisposeAsync();
        await _server.DisposeAsync();
    }

    protected override async Task VisitAsync(Uri page, CustomerDoes what, decimal? pays = null)
    {
        using var customer = new HttpClient();
        using var opened = await customer.GetAsync(page);
        opened.EnsureSuccessStatusCode();
        var payment = _server.Simulator.Find(System.Web.HttpUtility.ParseQueryString(page.Query)["vnp_TxnRef"]!)!;
        Assert.Equal(15_000_000, payment.Asked);
        payment.Status = what switch { CustomerDoes.Pays => "00", CustomerDoes.Cancels => "24", _ => "01" };
        payment.Amount = (long)((pays ?? 150_000) * 100);
    }

    protected override IReadOnlyDictionary<string, string> MessageAbout(Guid reference) => Read(Simulator.Notify(_server.Simulator.Get(reference)));

    protected override void Break(Trouble trouble) => _server.Simulator.Trouble = trouble;

    protected override decimal RefundedAmountOf(Guid reference) => _server.Simulator.Get(reference).Refunds.Sum(r => r.Amount) / 100m;

    internal static Dictionary<string, string> Read(string query)
    {
        var values = System.Web.HttpUtility.ParseQueryString(query);
        return values.AllKeys.ToDictionary(k => k!, k => values[k]!);
    }

    private static GatewayAccount AccountWith(string secret) =>
        new(GatewayEnvironment.Practice, new Dictionary<string, string> { ["code"] = Simulator.MerchantCode, ["secret"] = secret });
}
