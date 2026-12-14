using MediatR;
using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Common.Results;
using ServiceDesk.Application.Features.Chat.Models;

namespace ServiceDesk.Application.Features.Chat.List;

public sealed record ListMessagesQuery(long TicketId, AuthenticatedUser User) : IRequest<Result<IReadOnlyList<MessageDto>, ListMessagesError>>;

public enum ListMessagesError { NotFound, Forbidden }
