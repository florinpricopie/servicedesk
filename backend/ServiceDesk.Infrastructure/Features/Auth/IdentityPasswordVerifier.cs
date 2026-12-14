using Microsoft.AspNetCore.Identity;
using ServiceDesk.Application.Features.Auth.Security;
using ServiceDesk.Domain;

namespace ServiceDesk.Infrastructure.Features.Auth;

internal sealed class IdentityPasswordVerifier(IPasswordHasher<AppUser> hasher) : IPasswordVerifier
{
    public bool Verify(AppUser user, string password) =>
        hasher.VerifyHashedPassword(user, user.PasswordHash, password) != PasswordVerificationResult.Failed;
}
