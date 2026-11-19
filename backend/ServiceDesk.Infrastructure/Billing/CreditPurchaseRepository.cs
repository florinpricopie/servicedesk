using Microsoft.EntityFrameworkCore;
using ServiceDesk.Application.Abstractions.Persistence;
using ServiceDesk.Domain;

namespace ServiceDesk.Infrastructure.Billing;

public sealed class CreditPurchaseRepository(AppDbContext db) : ICreditPurchaseRepository
{
    public Task<CreditPurchase?> FindBySessionIdAsync(string sessionId, CancellationToken cancellationToken) =>
        db.CreditPurchases.AsNoTracking().SingleOrDefaultAsync(purchase => purchase.SessionId == sessionId, cancellationToken);

    public void Insert(CreditPurchase purchase) => db.CreditPurchases.Add(purchase);

    public async Task<bool> TryCompleteAsync(long purchaseId, CancellationToken cancellationToken) =>
        await db.CreditPurchases.Where(purchase => purchase.Id == purchaseId && purchase.CompletedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(purchase => purchase.CompletedAt, DateTime.UtcNow), cancellationToken) == 1;
}
