using MediatR;
using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Common.Persistence;
using ServiceDesk.Application.Common.Results;
using ServiceDesk.Application.Features.Notifications.Contracts;
using ServiceDesk.Application.Features.Tickets.Persistence;
using ServiceDesk.Application.Features.Tickets.Results;
using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Tickets.Reopen;

using ReopenTicketResult = Result<TicketChange, ReopenTicketError>;

internal sealed class ReopenTicketHandler(ITicketRepository tickets, INotificationWriter notifications, IUnitOfWork unitOfWork)
    : IRequestHandler<ReopenTicketCommand, ReopenTicketResult>
{
    public async Task<ReopenTicketResult> Handle(ReopenTicketCommand request, CancellationToken cancellationToken)
    {
        if (request.User.Role != UserRole.Agent) return ReopenTicketResult.Failure(ReopenTicketError.Forbidden);

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var ticket = await tickets.FindForUpdateAsync(request.TicketId, cancellationToken);
        if (ticket is null) return ReopenTicketResult.Failure(ReopenTicketError.NotFound);
        if (ReopenTicketRules.Validate(ticket, request.User.Id) is { } error)
            return ReopenTicketResult.Failure(error);

        ticket.StatusId = TicketStatus.InProgress;
        tickets.UpdateStatus(ticket);
        var notification = notifications.Create(ticket.CreatedById, ticket.Id, "Your ticket has been reopened.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ReopenTicketResult.Success(new TicketChange(ticket.ToDto(), notification.ToDto()));
    }
}
