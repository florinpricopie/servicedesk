using Microsoft.EntityFrameworkCore;
using ServiceDesk.Application.Features.Auth.Persistence;
using ServiceDesk.Domain;

namespace ServiceDesk.Infrastructure.Features.Auth;

internal sealed class UserRepository(AppDbContext db) : IUserRepository
{
    public Task<AppUser?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().FirstOrDefaultAsync(user => user.Email == normalizedEmail, cancellationToken);

    public Task<AppUser?> FindByIdAsync(long userId, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().FirstOrDefaultAsync(user => user.Id == userId, cancellationToken);
}
