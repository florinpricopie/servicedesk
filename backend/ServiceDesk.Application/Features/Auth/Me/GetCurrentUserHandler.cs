using MediatR;
using ServiceDesk.Application.Features.Auth.Persistence;
using ServiceDesk.Application.Features.Auth.Models;
using ServiceDesk.Application.Features.Auth;

namespace ServiceDesk.Application.Features.Auth.Me;

internal sealed class GetCurrentUserHandler(IUserRepository users) : IRequestHandler<GetCurrentUserQuery, UserDto?>
{
    public async Task<UserDto?> Handle(GetCurrentUserQuery request, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(request.UserId, cancellationToken);
        return user?.ToDto();
    }
}
