using MediatR;
using ServiceDesk.Application.Abstractions.Persistence;
using ServiceDesk.Application.Features.Auth;
using ServiceDesk.Application.Features.Tickets;
using ServiceDesk.Application.Features.Tickets.Results;
using ServiceDesk.Application.Features.Notifications;
using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Tickets.Claim;

public sealed class ClaimTicketHandler(
    ITicketRepository tickets, ITicketQueries ticketQueries, INotificationRepository notifications, IUnitOfWork unitOfWork)
    : IRequestHandler<ClaimTicketCommand, TicketResult<TicketChange>>
{
    public async Task<TicketResult<TicketChange>> Handle(ClaimTicketCommand request, CancellationToken cancellationToken)
    {
        if (!request.User.IsInRole("Agent")) return TicketResult<TicketChange>.Failure(TicketError.Forbidden);

        var agentId = CurrentUser.Id(request.User);
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        if (!await tickets.TryClaimOpenAsync(request.TicketId, agentId, cancellationToken))
            return TicketResult<TicketChange>.Failure(TicketError.Unavailable);

        var ticket = await ticketQueries.FindVisibleAsync(request.TicketId, agentId, isAgent: true, cancellationToken)
            ?? throw new InvalidOperationException("The claimed ticket could not be loaded.");
        var notification = new Notification
        {
            UserId = ticket.CreatedById, TicketId = ticket.Id, Message = $"{ticket.AssignedToName} picked up your ticket."
        };
        notifications.Insert(notification);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return TicketResult<TicketChange>.Success(new TicketChange(ticket, notification.ToDto()));
    }
}
