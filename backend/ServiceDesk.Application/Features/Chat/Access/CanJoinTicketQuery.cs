using ServiceDesk.Application.Common.Identity;
using MediatR;

namespace ServiceDesk.Application.Features.Chat.Access;

public sealed record CanJoinTicketQuery(long TicketId, AuthenticatedUser User) : IRequest<bool>;
