using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Auth.Security;

public interface IPasswordVerifier
{
    bool Verify(AppUser user, string password);
}
