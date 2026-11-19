using System.Security.Claims;
using MediatR;
using ServiceDesk.Application.Features.Chat.Results;

namespace ServiceDesk.Application.Features.Chat.Send;

public sealed record SendMessageCommand(long TicketId, string Content, ClaimsPrincipal User)
    : IRequest<ChatResult<MessageChange>>;
