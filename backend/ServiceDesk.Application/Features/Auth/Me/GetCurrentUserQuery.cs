using MediatR;
using ServiceDesk.Application.Features.Auth.Models;

namespace ServiceDesk.Application.Features.Auth.Me;

public sealed record GetCurrentUserQuery(long UserId) : IRequest<UserDto?>;
