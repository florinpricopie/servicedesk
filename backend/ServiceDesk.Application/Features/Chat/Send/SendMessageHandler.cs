using MediatR;
using ServiceDesk.Application.Abstractions.Persistence;
using ServiceDesk.Application.Features.Auth;
using ServiceDesk.Application.Features.Chat.Results;
using ServiceDesk.Application.Features.Notifications;
using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Chat.Send;

public sealed class SendMessageHandler(
    ITicketRepository tickets,
    IMessageRepository messages,
    INotificationRepository notifications,
    IUserRepository users,
    IUnitOfWork unitOfWork) : IRequestHandler<SendMessageCommand, ChatResult<MessageChange>>
{
    public async Task<ChatResult<MessageChange>> Handle(SendMessageCommand request, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var ticket = await tickets.FindForUpdateAsync(request.TicketId, cancellationToken);
        if (ticket is null) return ChatResult<MessageChange>.Failure(ChatError.NotFound);
        if (!ConversationAccess.CanChat(ticket, request.User)) return ChatResult<MessageChange>.Failure(ChatError.Forbidden);
        if (ticket.StatusId == TicketStatus.Resolved) return ChatResult<MessageChange>.Failure(ChatError.Closed);
        if (string.IsNullOrWhiteSpace(request.Content) || request.Content.Trim().Length > 2000)
            return ChatResult<MessageChange>.Failure(ChatError.InvalidMessage);

        var authorId = CurrentUser.Id(request.User);
        var targetId = authorId == ticket.CreatedById ? ticket.AssignedToId!.Value : ticket.CreatedById;
        var message = new TicketMessage { TicketId = request.TicketId, AuthorId = authorId, Content = request.Content.Trim() };
        var notification = new Notification { UserId = targetId, TicketId = request.TicketId, Message = "You have a new message on your ticket." };
        messages.Insert(message);
        notifications.Insert(notification);
        // The ticket lock is held until both inserts commit.
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var authorName = await users.FindNameByIdAsync(authorId, cancellationToken)
            ?? throw new InvalidOperationException("The message author could not be loaded.");
        return ChatResult<MessageChange>.Success(new MessageChange(message.ToDto(authorName), notification.ToDto(), targetId));
    }
}
