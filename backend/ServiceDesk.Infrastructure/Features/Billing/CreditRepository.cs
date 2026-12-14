using Microsoft.EntityFrameworkCore;
using ServiceDesk.Application.Features.Billing.Persistence;

namespace ServiceDesk.Infrastructure.Features.Billing;

internal sealed class CreditRepository(AppDbContext db) : ICreditRepository
{
    public Task<int?> FindBalanceAsync(long userId, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().Where(user => user.Id == userId)
            .Select(user => (int?)user.SupportCredits).FirstOrDefaultAsync(cancellationToken);

    public async Task<bool> TryAddCreditsAsync(long userId, int credits, CancellationToken cancellationToken) =>
        await db.Users.Where(user => user.Id == userId)
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.SupportCredits, user => user.SupportCredits + credits), cancellationToken) == 1;

    public async Task<bool> TryConsumeCreditAsync(long userId, CancellationToken cancellationToken) =>
        await db.Users.Where(user => user.Id == userId && user.SupportCredits > 0)
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.SupportCredits, user => user.SupportCredits - 1),
                cancellationToken) > 0;
}
