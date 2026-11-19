using ServiceDesk.Domain;

namespace ServiceDesk.Application.Abstractions.Persistence;

public interface IUserRepository
{
    // Read-only lookups return detached users or scalar values.
    Task<AppUser?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken);
    Task<AppUser?> FindByIdAsync(long userId, CancellationToken cancellationToken);
    Task<string?> FindNameByIdAsync(long userId, CancellationToken cancellationToken);
    Task<bool> TryConsumeCreditAsync(long userId, CancellationToken cancellationToken);
    Task<bool> TryAddCreditsAsync(long userId, int credits, CancellationToken cancellationToken);
}
