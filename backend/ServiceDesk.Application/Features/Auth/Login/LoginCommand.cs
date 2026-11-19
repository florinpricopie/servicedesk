using MediatR;
using ServiceDesk.Application.Features.Auth.Models;

namespace ServiceDesk.Application.Features.Auth.Login;

public sealed record LoginCommand(string? Email, string? Password) : IRequest<UserDto?>;
