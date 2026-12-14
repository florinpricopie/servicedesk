using MediatR;
using ServiceDesk.Application.Common.Persistence;
using ServiceDesk.Application.Common.Results;
using ServiceDesk.Application.Features.Auth.Contracts;
using ServiceDesk.Application.Features.Billing.Contracts;
using ServiceDesk.Application.Features.Tickets.Models;
using ServiceDesk.Application.Features.Tickets.Persistence;
using ServiceDesk.Application.Features.Tickets;

namespace ServiceDesk.Application.Features.Tickets.Create;

using CreateTicketResult = Result<TicketDto, CreateTicketError>;

internal sealed class CreateTicketHandler(
    ITicketRepository tickets, IUserLookup users, ICreditDebit credits, IUnitOfWork unitOfWork)
    : IRequestHandler<CreateTicketCommand, CreateTicketResult>
{
    public async Task<CreateTicketResult> Handle(CreateTicketCommand request, CancellationToken cancellationToken)
    {
        var prepared = CreateTicketRules.Prepare(request);
        if (prepared.Error is { } error)
            return CreateTicketResult.Failure(error);

        var ticket = prepared.Value;
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        if (!await credits.TryConsumeCreditAsync(ticket.CreatedById, cancellationToken))
            return CreateTicketResult.Failure(CreateTicketError.NoCredits);

        // A debit can wait on another transaction. Keep creation time tied to insertion.
        ticket.CreatedAt = DateTime.UtcNow;
        tickets.Insert(ticket);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        // Keep the newly created entity's timestamp and load only the name needed for the response.
        var ownerName = await users.FindNameByIdAsync(ticket.CreatedById, cancellationToken)
            ?? throw new InvalidOperationException("The ticket owner could not be loaded.");
        return CreateTicketResult.Success(ticket.ToDto(ownerName));
    }
}
