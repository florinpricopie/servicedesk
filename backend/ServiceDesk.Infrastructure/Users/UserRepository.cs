using Microsoft.EntityFrameworkCore;
using ServiceDesk.Application.Abstractions.Persistence;
using ServiceDesk.Domain;

namespace ServiceDesk.Infrastructure.Users;

public sealed class UserRepository(AppDbContext db) : IUserRepository
{
    public Task<AppUser?> FindByEmailAsync(string normalizedEmail, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().FirstOrDefaultAsync(user => user.Email == normalizedEmail, cancellationToken);

    public Task<AppUser?> FindByIdAsync(long userId, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().FirstOrDefaultAsync(user => user.Id == userId, cancellationToken);

    public Task<string?> FindNameByIdAsync(long userId, CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().Where(user => user.Id == userId)
            .Select(user => user.Name).FirstOrDefaultAsync(cancellationToken);

    public async Task<bool> TryAddCreditsAsync(long userId, int credits, CancellationToken cancellationToken) =>
        await db.Users.Where(user => user.Id == userId)
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.SupportCredits, user => user.SupportCredits + credits), cancellationToken) == 1;

    public async Task<bool> TryConsumeCreditAsync(long userId, CancellationToken cancellationToken) =>
        await db.Users.Where(user => user.Id == userId && user.SupportCredits > 0)
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.SupportCredits, user => user.SupportCredits - 1),
                cancellationToken) > 0;
}
