using System.Security.Claims;
using MediatR;

namespace ServiceDesk.Application.Features.Chat.Access;

public sealed record CanJoinTicketQuery(long TicketId, ClaimsPrincipal User) : IRequest<bool>;
