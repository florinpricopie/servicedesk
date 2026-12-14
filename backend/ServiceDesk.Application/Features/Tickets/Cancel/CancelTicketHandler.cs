using MediatR;
using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Common.Persistence;
using ServiceDesk.Application.Common.Results;
using ServiceDesk.Application.Features.Notifications.Contracts;
using ServiceDesk.Application.Features.Tickets.Persistence;
using ServiceDesk.Application.Features.Tickets.Results;
using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Tickets.Cancel;

using CancelTicketResult = Result<TicketChange, CancelTicketError>;

internal sealed class CancelTicketHandler(ITicketRepository tickets, INotificationWriter notifications, IUnitOfWork unitOfWork)
    : IRequestHandler<CancelTicketCommand, CancelTicketResult>
{
    public async Task<CancelTicketResult> Handle(CancelTicketCommand request, CancellationToken cancellationToken)
    {
        if (request.User.Role != UserRole.Client) return CancelTicketResult.Failure(CancelTicketError.Forbidden);

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var ticket = await tickets.FindForUpdateAsync(request.TicketId, cancellationToken);
        if (ticket is null) return CancelTicketResult.Failure(CancelTicketError.NotFound);
        if (CancelTicketRules.Validate(ticket, request.User.Id) is { } error)
            return CancelTicketResult.Failure(error);

        ticket.StatusId = TicketStatus.Cancelled;
        tickets.UpdateStatus(ticket);
        var notification = notifications.Create(ticket.AssignedToId!.Value, ticket.Id, "The client cancelled your ticket.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return CancelTicketResult.Success(new TicketChange(ticket.ToDto(), notification.ToDto()));
    }
}
