using System.Security.Claims;
using ServiceDesk.Application.Common.Identity;

namespace ServiceDesk.Api.Identity;

internal static class PrincipalExtensions
{
    internal static AuthenticatedUser? ReadIdentity(this ClaimsPrincipal principal)
    {
        if (!long.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            return null;

        return principal.FindFirstValue(ClaimTypes.Role) switch
        {
            "Client" => new(id, UserRole.Client),
            "Agent" => new(id, UserRole.Agent),
            _ => null
        };
    }

    public static AuthenticatedUser ToAuthenticatedUser(this ClaimsPrincipal principal) =>
        principal.ReadIdentity() ?? throw new InvalidOperationException("Missing validated identity.");
}
