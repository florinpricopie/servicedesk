using MediatR;
using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Common.Persistence;
using ServiceDesk.Application.Common.Results;
using ServiceDesk.Application.Features.Notifications.Contracts;
using ServiceDesk.Application.Features.Tickets.Persistence;
using ServiceDesk.Application.Features.Tickets.Results;

namespace ServiceDesk.Application.Features.Tickets.Claim;

using ClaimTicketResult = Result<TicketChange, ClaimTicketError>;

internal sealed class ClaimTicketHandler(
    ITicketRepository tickets, ITicketQueries ticketQueries, INotificationWriter notifications, IUnitOfWork unitOfWork)
    : IRequestHandler<ClaimTicketCommand, ClaimTicketResult>
{
    public async Task<ClaimTicketResult> Handle(ClaimTicketCommand request, CancellationToken cancellationToken)
    {
        if (request.User.Role != UserRole.Agent) return ClaimTicketResult.Failure(ClaimTicketError.Forbidden);

        var agentId = request.User.Id;
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        if (!await tickets.TryClaimOpenAsync(request.TicketId, agentId, cancellationToken))
            return ClaimTicketResult.Failure(ClaimTicketError.Unavailable);

        var ticket = await ticketQueries.FindVisibleAsync(request.TicketId, agentId, isAgent: true, cancellationToken)
            ?? throw new InvalidOperationException("The claimed ticket could not be loaded.");
        var notification = notifications.Create(ticket.CreatedById, ticket.Id, $"{ticket.AssignedToName} picked up your ticket.");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ClaimTicketResult.Success(new TicketChange(ticket, notification.ToDto()));
    }
}
