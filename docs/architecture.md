# Architecture

React uses the ASP.NET Core API for reads and writes. The API stores tickets, conversations, notifications and credit purchases in PostgreSQL and sends live updates through SignalR. Vite proxies `/api` and `/hubs` to the API during local development.

## Backend

| Project | Responsibility |
| --- | --- |
| [ServiceDesk.Api](../backend/ServiceDesk.Api) | HTTP endpoints, JWT authentication, dependency registration and the SignalR hub |
| [ServiceDesk.Application](../backend/ServiceDesk.Application) | MediatR commands and queries, access rules, and persistence and payment interfaces |
| [ServiceDesk.Domain](../backend/ServiceDesk.Domain) | Entities and ticket status definitions |
| [ServiceDesk.Infrastructure](../backend/ServiceDesk.Infrastructure) | EF Core repositories, read queries, migrations and the Stripe adapter |
| [Backend tests](../backend/Tests) | Unit, architecture and PostgreSQL integration tests |

The [claim endpoint](../backend/ServiceDesk.Api/Features/Tickets/Claim/ClaimTicketEndpoint.cs) sends a command to the [claim handler](../backend/ServiceDesk.Application/Features/Tickets/Claim/ClaimTicketHandler.cs). The handler checks the role, claims the open ticket with a conditional update and saves a notification in the same transaction. After commit, the API publishes the SignalR events and returns the updated ticket. See the [backend operation index](backend-operations.md) for the other use cases and their tests.

Ticket creation saves the ticket and debits one credit in the same transaction. Resolve, reopen, cancel and message sends lock the same ticket row. Each handler checks the current state under that lock. The conversation remains readable after resolution or cancellation, and reopening enables new messages again. Stripe fulfillment records the purchase as complete and adds credits in one transaction, once per checkout session.

## Frontend

The [application layer](../frontend/src/app) restores the session, composes the authenticated workspace and routes SignalR events to feature modules. React Router handles `/login`, `/requests`, `/requests/:ticketId` and `/notifications`.

[Feature modules](../frontend/src/features) own their API calls, models, state and UI for auth, tickets, chat, notifications and billing. The app uses their public entry points. Zod schemas validate HTTP and SignalR payloads at the boundary. TanStack Query manages the session-scoped credit balance. Redux Toolkit stores notifications and reconciles live changes with pending reads. [Shared code](../frontend/src/shared) contains reusable UI, styles and HTTP utilities.

Logout and token expiry clear session state and close the live connection. On reconnect, the workspace refreshes data and rejoins the selected ticket when access is available.

## Ticket status

The [backend enum](../backend/ServiceDesk.Domain/Enums/TicketStatus.cs) defines stable numeric IDs, and the [descriptor seed data](../backend/ServiceDesk.Infrastructure/Persistence/StaticData/DescriptorData.cs) defines their codes and labels. EF migrations manage the catalog and its foreign key. The frontend build checks that the generated TypeScript contract matches the backend. The four statuses are Open, In progress, Resolved and Cancelled.

## Design decisions

Each record starts with a problem in ServiceDesk and links to the code and tests behind the decision.

| Question | Decision |
| --- | --- |
| What happens to a credit if ticket creation fails? | [001 · One API and one database](decisions/001-clean-architecture.md) |
| Who decides whether a ticket can reopen? | [002 · Rules beside the action](decisions/002-anemic-domain-model.md) |
| Where should a new ticket action go? | [003 · Vertical slices](decisions/003-vertical-slices.md) |
| What if a client cancels while an agent resolves? | [004 · Transactions and live updates](decisions/004-transactions-and-realtime.md) |
| How can Chat lock a ticket without gaining permission to claim it? | [005 · Feature contracts](decisions/005-module-boundaries.md) |
| Can a slow refresh undo a live notification? | [006 · Frontend state ownership](decisions/006-frontend-state.md) |
