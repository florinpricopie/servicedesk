using Microsoft.AspNetCore.Identity;
using ServiceDesk.Application.Abstractions.Security;
using ServiceDesk.Domain;

namespace ServiceDesk.Infrastructure.Auth;

public sealed class IdentityPasswordVerifier(IPasswordHasher<AppUser> hasher) : IPasswordVerifier
{
    public bool Verify(AppUser user, string password) =>
        hasher.VerifyHashedPassword(user, user.PasswordHash, password) != PasswordVerificationResult.Failed;
}
