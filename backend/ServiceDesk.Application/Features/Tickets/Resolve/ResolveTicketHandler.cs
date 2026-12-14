using MediatR;
using ServiceDesk.Application.Common.Persistence;
using ServiceDesk.Application.Common.Results;
using ServiceDesk.Application.Features.Notifications.Contracts;
using ServiceDesk.Application.Features.Tickets.Persistence;
using ServiceDesk.Application.Features.Tickets.Results;
using ServiceDesk.Application.Features.Tickets;
using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Tickets.Resolve;

using ResolveTicketResult = Result<TicketChange, ResolveTicketError>;

internal sealed class ResolveTicketHandler(ITicketRepository tickets, INotificationWriter notifications, IUnitOfWork unitOfWork)
    : IRequestHandler<ResolveTicketCommand, ResolveTicketResult>
{
    public async Task<ResolveTicketResult> Handle(ResolveTicketCommand request, CancellationToken cancellationToken)
    {
        if (ResolveTicketRules.Validate(request) is { } error)
            return ResolveTicketResult.Failure(error);

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var ticket = await tickets.FindForUpdateAsync(request.TicketId, cancellationToken);
        if (ticket is null) return ResolveTicketResult.Failure(ResolveTicketError.NotFound);
        if (ResolveTicketRules.CheckAssignmentAndStatus(ticket, request.User.Id) is { } conflict)
            return ResolveTicketResult.Failure(conflict);

        ticket.StatusId = TicketStatus.Resolved;
        tickets.UpdateStatus(ticket);
        var notification = notifications.Create(ticket.CreatedById, ticket.Id, "Your ticket has been resolved.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ResolveTicketResult.Success(new TicketChange(ticket.ToDto(), notification.ToDto()));
    }
}
