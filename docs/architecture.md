# Architecture

React uses the ASP.NET Core API for reads and writes. The API stores tickets, conversations, notifications and credit purchases in PostgreSQL and sends live updates through SignalR. Vite proxies `/api` and `/hubs` to the API during local development.

## Backend

| Project | Responsibility |
| --- | --- |
| [ServiceDesk.Api](../backend/ServiceDesk.Api) | HTTP endpoints, JWT authentication, dependency registration and the SignalR hub |
| [ServiceDesk.Application](../backend/ServiceDesk.Application) | MediatR commands and queries, access rules, and persistence and payment interfaces |
| [ServiceDesk.Domain](../backend/ServiceDesk.Domain) | Entities and ticket status definitions |
| [ServiceDesk.Infrastructure](../backend/ServiceDesk.Infrastructure) | EF Core repositories, read queries, migrations and the Stripe adapter |
| [ServiceDesk.Tests](../backend/ServiceDesk.Tests) | Unit and PostgreSQL integration tests |

The [claim endpoint](../backend/ServiceDesk.Api/Tickets/Claim/ClaimTicketEndpoint.cs) sends a command to the [claim handler](../backend/ServiceDesk.Application/Features/Tickets/Claim/ClaimTicketHandler.cs). The handler checks the role, claims the open ticket with a conditional update and saves a notification in the same transaction. After commit, the endpoint returns the updated ticket and publishes the SignalR events.

Ticket creation saves the ticket and debits one credit in the same transaction. Resolution and message sends lock the same ticket row, so a send that acquires the lock after resolution cannot add a message. Stripe fulfillment records the purchase as complete and adds credits in one transaction, once per checkout session.

## Frontend

The [application layer](../frontend/src/app) restores the session, composes the authenticated workspace and routes SignalR events to feature modules. React Router handles `/login`, `/requests`, `/requests/:ticketId` and `/notifications`.

[Feature modules](../frontend/src/features) own their API calls, UI and state for auth, tickets, chat, notifications and billing. TanStack Query manages the session-scoped credit balance. Redux Toolkit stores notifications and reconciles live changes with pending reads. [Shared code](../frontend/src/shared) contains reusable UI, styles and HTTP utilities.

Logout and token expiry clear session state and close the live connection. On reconnect, the workspace refreshes data and rejoins the selected ticket when access is available.

## Ticket status

The [backend enum](../backend/ServiceDesk.Domain/Enums/TicketStatus.cs) defines stable numeric IDs, and the [descriptor seed data](../backend/ServiceDesk.Infrastructure/Persistence/StaticData/DescriptorData.cs) defines their codes and labels. EF migrations manage the catalog and its foreign key. The frontend build checks that the generated TypeScript contract matches the backend.
