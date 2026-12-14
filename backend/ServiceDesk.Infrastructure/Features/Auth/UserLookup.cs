using Microsoft.EntityFrameworkCore;
using ServiceDesk.Application.Features.Auth.Contracts;

namespace ServiceDesk.Infrastructure.Features.Auth;

internal sealed class UserLookup(AppDbContext db) : IUserLookup
{
    public Task<bool> ExistsAsync(long userId, CancellationToken cancellationToken) =>
        db.Users.AnyAsync(user => user.Id == userId, cancellationToken);

    public Task<string?> FindNameByIdAsync(long userId, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().Where(user => user.Id == userId)
            .Select(user => user.Name).FirstOrDefaultAsync(cancellationToken);
}
