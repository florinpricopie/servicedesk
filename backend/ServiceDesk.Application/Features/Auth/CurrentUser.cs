using System.Security.Claims;

namespace ServiceDesk.Application.Features.Auth;

public static class CurrentUser
{
    public static long Id(ClaimsPrincipal principal) => long.Parse(principal.FindFirst(ClaimTypes.NameIdentifier)?.Value!);
}
