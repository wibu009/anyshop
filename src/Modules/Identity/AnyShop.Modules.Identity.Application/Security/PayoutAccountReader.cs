using AnyShop.Common.Application.Data;
using AnyShop.Modules.Identity.Contracts;
using AnyShop.Modules.Identity.Domain.Security;
using Microsoft.EntityFrameworkCore;

namespace AnyShop.Modules.Identity.Application.Security;

internal sealed class PayoutAccountReader(IReadDb db) : IPayoutAccount
{
    public async Task<PayoutAccount?> GetAsync(CancellationToken ct) =>
        await db.Query<ShopSecurity>().SingleAsync(ct) is { PayoutBankName: { } bank } security
            ? new PayoutAccount(bank, security.PayoutBankCode, security.PayoutAccountNumber!, security.PayoutHolder!)
            : null;
}
