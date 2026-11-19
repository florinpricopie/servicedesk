using MediatR;
using ServiceDesk.Application.Abstractions.Persistence;
using ServiceDesk.Application.Abstractions.Security;
using ServiceDesk.Application.Features.Auth;
using ServiceDesk.Application.Features.Auth.Models;

namespace ServiceDesk.Application.Features.Auth.Login;

public sealed class LoginHandler(IUserRepository users, IPasswordVerifier passwords) : IRequestHandler<LoginCommand, UserDto?>
{
    public async Task<UserDto?> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrEmpty(request.Password)) return null;

        var user = await users.FindByEmailAsync(request.Email.Trim().ToLowerInvariant(), cancellationToken);
        return user is null || !passwords.Verify(user, request.Password) ? null : user.ToDto();
    }
}
