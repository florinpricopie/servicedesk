using ServiceDesk.Domain;

namespace ServiceDesk.Application.Abstractions.Security;

public interface IPasswordVerifier
{
    bool Verify(AppUser user, string password);
}
