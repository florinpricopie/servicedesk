using System.Security.Claims;
using MediatR;
using ServiceDesk.Application.Features.Chat.Models;
using ServiceDesk.Application.Features.Chat.Results;

namespace ServiceDesk.Application.Features.Chat.List;

public sealed record ListMessagesQuery(long TicketId, ClaimsPrincipal User) : IRequest<ChatResult<IReadOnlyList<MessageDto>>>;
