using MediatR;
using ServiceDesk.Application.Abstractions.Persistence;
using ServiceDesk.Application.Features.Auth;
using ServiceDesk.Application.Features.Tickets;
using ServiceDesk.Application.Features.Tickets.Models;
using ServiceDesk.Application.Features.Tickets.Results;
using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Tickets.Create;

public sealed class CreateTicketHandler(ITicketRepository tickets, IUserRepository users, IUnitOfWork unitOfWork)
    : IRequestHandler<CreateTicketCommand, TicketResult<TicketDto>>
{
    private static readonly string[] Categories = ["General", "Technical", "Billing", "Account"];
    private static readonly string[] Priorities = ["Low", "Medium", "High"];

    public async Task<TicketResult<TicketDto>> Handle(CreateTicketCommand request, CancellationToken cancellationToken)
    {
        if (!request.User.IsInRole("Client")) return TicketResult<TicketDto>.Failure(TicketError.Forbidden);

        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length > 120 ||
            string.IsNullOrWhiteSpace(request.Description) || request.Description.Trim().Length > 5000 ||
            !Categories.Contains(request.Category) || !Priorities.Contains(request.Priority))
            return TicketResult<TicketDto>.Failure(TicketError.InvalidTicket);

        var clientId = CurrentUser.Id(request.User);
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        if (!await users.TryConsumeCreditAsync(clientId, cancellationToken))
            return TicketResult<TicketDto>.Failure(TicketError.NoCredits);

        var ticket = new Ticket
        {
            Title = request.Title.Trim(), Description = request.Description.Trim(), Category = request.Category,
            Priority = request.Priority, CreatedById = clientId
        };
        tickets.Insert(ticket);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        // Keep the newly created entity's timestamp and load only the name needed for the response.
        var ownerName = await users.FindNameByIdAsync(clientId, cancellationToken)
            ?? throw new InvalidOperationException("The ticket owner could not be loaded.");
        return TicketResult<TicketDto>.Success(ticket.ToDto(ownerName));
    }
}
