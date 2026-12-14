using ServiceDesk.Application.Features.Billing.Contracts;

namespace ServiceDesk.Application.Features.Billing.Persistence;

public interface ICreditRepository : ICreditDebit
{
    Task<int?> FindBalanceAsync(long userId, CancellationToken cancellationToken);
    Task<bool> TryAddCreditsAsync(long userId, int credits, CancellationToken cancellationToken);
}
