using MediatR;
using ServiceDesk.Application.Common.Persistence;
using ServiceDesk.Application.Common.Results;
using ServiceDesk.Application.Features.Auth.Contracts;
using ServiceDesk.Application.Features.Chat.Persistence;
using ServiceDesk.Application.Features.Notifications.Contracts;
using ServiceDesk.Application.Features.Tickets.Contracts;

namespace ServiceDesk.Application.Features.Chat.Send;

using SendMessageResult = Result<MessageChange, SendMessageError>;

internal sealed class SendMessageHandler(
    ITicketConversations tickets,
    IMessageRepository messages,
    INotificationWriter notifications,
    IUserLookup users,
    IUnitOfWork unitOfWork) : IRequestHandler<SendMessageCommand, SendMessageResult>
{
    public async Task<SendMessageResult> Handle(SendMessageCommand request, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var ticket = await tickets.LockAsync(request.TicketId, cancellationToken);
        if (ticket is null) return SendMessageResult.Failure(SendMessageError.NotFound);

        var prepared = SendMessageRules.Prepare(ticket, request);
        if (prepared.Error is { } error)
            return SendMessageResult.Failure(error);

        var message = prepared.Value;
        var targetId = message.AuthorId == ticket.CreatedById ? ticket.AssignedToId!.Value : ticket.CreatedById;
        messages.Insert(message);
        var notification = notifications.Create(targetId, message.TicketId, "You have a new message on your ticket.");
        // The ticket lock is held until both inserts commit.
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var authorName = await users.FindNameByIdAsync(message.AuthorId, cancellationToken)
            ?? throw new InvalidOperationException("The message author could not be loaded.");
        return SendMessageResult.Success(new MessageChange(message.ToDto(authorName), notification.ToDto(), targetId));
    }
}
