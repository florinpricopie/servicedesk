namespace ServiceDesk.Application.Features.Billing.Contracts;

public interface ICreditDebit
{
    // Executes immediately in the caller's transaction.
    Task<bool> TryConsumeCreditAsync(long userId, CancellationToken cancellationToken);
}
