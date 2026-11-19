using MediatR;
using ServiceDesk.Application.Abstractions.Persistence;
using ServiceDesk.Application.Features.Auth;
using ServiceDesk.Application.Features.Tickets;
using ServiceDesk.Application.Features.Tickets.Results;
using ServiceDesk.Application.Features.Notifications;
using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Tickets.Resolve;

public sealed class ResolveTicketHandler(ITicketRepository tickets, INotificationRepository notifications, IUnitOfWork unitOfWork)
    : IRequestHandler<ResolveTicketCommand, TicketResult<TicketChange>>
{
    public async Task<TicketResult<TicketChange>> Handle(ResolveTicketCommand request, CancellationToken cancellationToken)
    {
        if (!request.User.IsInRole("Agent")) return TicketResult<TicketChange>.Failure(TicketError.Forbidden);
        if (request.Status != TicketStatus.Resolved) return TicketResult<TicketChange>.Failure(TicketError.InvalidStatus);

        var agentId = CurrentUser.Id(request.User);
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var ticket = await tickets.FindForUpdateAsync(request.TicketId, cancellationToken);
        if (ticket is null || ticket.AssignedToId != agentId) return TicketResult<TicketChange>.Failure(TicketError.NotFound);
        if (ticket.StatusId != TicketStatus.InProgress) return TicketResult<TicketChange>.Failure(TicketError.NotInProgress);

        ticket.StatusId = TicketStatus.Resolved;
        tickets.UpdateStatus(ticket);
        var notification = new Notification
        {
            UserId = ticket.CreatedById, TicketId = ticket.Id, Message = "Your ticket has been resolved."
        };
        notifications.Insert(notification);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return TicketResult<TicketChange>.Success(new TicketChange(ticket.ToDto(), notification.ToDto()));
    }
}
