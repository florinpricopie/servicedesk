using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Billing.Persistence;

public interface ICreditPurchaseRepository
{
    Task<CreditPurchase?> FindBySessionIdAsync(string sessionId, CancellationToken cancellationToken);
    void Insert(CreditPurchase purchase);
    // Conditional update executes immediately; combine with credit grant in a transaction.
    Task<bool> TryCompleteAsync(long purchaseId, CancellationToken cancellationToken);
}
