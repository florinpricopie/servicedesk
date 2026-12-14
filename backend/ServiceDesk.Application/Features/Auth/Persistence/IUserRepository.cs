using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Auth.Persistence;

public interface IUserRepository
{
    // Read-only lookups return detached users or scalar values.
    Task<AppUser?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken);
    Task<AppUser?> FindByIdAsync(long userId, CancellationToken cancellationToken);
}
