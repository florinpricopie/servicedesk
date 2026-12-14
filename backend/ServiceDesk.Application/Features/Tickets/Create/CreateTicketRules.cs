using ServiceDesk.Application.Common.Identity;
using ServiceDesk.Application.Common.Results;
using ServiceDesk.Domain;

namespace ServiceDesk.Application.Features.Tickets.Create;

using PreparedTicket = Result<Ticket, CreateTicketError>;

internal static class CreateTicketRules
{
    public static PreparedTicket Prepare(CreateTicketCommand request)
    {
        if (request.User.Role != UserRole.Client)
            return PreparedTicket.Failure(CreateTicketError.Forbidden);

        var title = request.Title?.Trim();
        var description = request.Description?.Trim();
        if (string.IsNullOrEmpty(title) || title.Length > 120 ||
            string.IsNullOrEmpty(description) || description.Length > 5000 ||
            request.Category is not ("General" or "Technical" or "Billing" or "Account") ||
            request.Priority is not ("Low" or "Medium" or "High"))
            return PreparedTicket.Failure(CreateTicketError.InvalidTicket);

        return PreparedTicket.Success(new Ticket
        {
            Title = title,
            Description = description,
            Category = request.Category,
            Priority = request.Priority,
            CreatedById = request.User.Id
        });
    }
}
