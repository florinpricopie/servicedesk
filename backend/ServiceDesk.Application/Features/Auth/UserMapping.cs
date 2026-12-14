using ServiceDesk.Application.Features.Auth.Models;
using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Auth;

internal static class UserMapping
{
    public static UserDto ToDto(this AppUser user) =>
        new(user.Id, user.Name, user.Email, user.Role, user.SupportCredits);
}
