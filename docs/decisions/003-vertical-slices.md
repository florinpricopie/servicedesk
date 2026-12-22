# 003 · Organize use cases by operation

Reopening and claiming both change a ticket, but they have different actors, preconditions and failure responses. A change to one should be easy to review on its own.

## Decision

Group the request, MediatR handler and local rules under `Features/<Feature>/<Operation>` in Application. Compare [Claim](../../backend/ServiceDesk.Application/Features/Tickets/Claim) with [Reopen](../../backend/ServiceDesk.Application/Features/Tickets/Reopen). Each has its own entry in the [operation index](../backend-operations.md).

## Trade-off

Small operations repeat some structure. Keeping their rules local lets two contributors change them independently. Share a rule when both operations must follow the same policy. Coordinate changes to [endpoint registration](../../backend/ServiceDesk.Api/Features/Tickets/TicketEndpoints.cs) and event routing when work overlaps.

[Adding a feature](../adding-a-feature.md) follows one operation through the API, React and tests.
