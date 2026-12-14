using MediatR;
using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Common.Results;

namespace ServiceDesk.Application.Features.Chat.Send;

public sealed record SendMessageCommand(long TicketId, string Content, AuthenticatedUser User)
    : IRequest<Result<MessageChange, SendMessageError>>;

public enum SendMessageError { NotFound, Forbidden, Closed, Cancelled, InvalidMessage }
