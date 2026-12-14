namespace ServiceDesk.Application.Features.Auth.Contracts;

public interface IUserLookup
{
    Task<bool> ExistsAsync(long userId, CancellationToken cancellationToken);
    Task<string?> FindNameByIdAsync(long userId, CancellationToken cancellationToken);
}
