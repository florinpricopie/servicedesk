using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using MediatR;
using Microsoft.IdentityModel.Tokens;
using ServiceDesk.Application.Features.Auth.Login;

namespace ServiceDesk.Api.Features.Auth.Login;

internal static class LoginEndpoint
{
    public static void MapLogin(this WebApplication app, SymmetricSecurityKey signingKey) =>
        app.MapPost("/api/auth/login", async (LoginRequest request, ISender sender) =>
        {
            var user = await sender.Send(new LoginCommand(request.Email, request.Password));
            if (user is null) return Results.Unauthorized();
            var token = new JwtSecurityToken("ServiceDesk", "ServiceDesk.Client", [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.Name),
                new Claim(ClaimTypes.Role, user.Role)
            ], expires: DateTime.UtcNow.AddHours(8), signingCredentials: new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256));
            return Results.Ok(new { token = new JwtSecurityTokenHandler().WriteToken(token), user });
        }).AllowAnonymous();
}
