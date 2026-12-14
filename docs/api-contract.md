# API contract

The local API serves [Swagger UI](http://localhost:8080/swagger). Request and response bodies use camelCase JSON. Send `Authorization: Bearer <token>` except for health, login and the Stripe webhook.

## Health and authentication

| Endpoint | Behavior |
| --- | --- |
| `GET /api/health` | Returns `{"status":"ok"}`. |
| `POST /api/auth/login` | Accepts `{ email, password }` and returns `{ token, user }`. |
| `GET /api/auth/me` | Returns the current user with `id`, `name`, `email`, `role` and `credits`. |

Roles are `Client` and `Agent`. Logout clears the browser session. Issued JWTs remain valid until expiry, subject to the HTTP validation clock skew.

## Tickets

| Endpoint | Behavior |
| --- | --- |
| `GET /api/tickets` | Clients see their own tickets. Agents see open tickets and tickets assigned to them. |
| `GET /api/tickets/{id}` | Returns one ticket within the caller's visibility. |
| `POST /api/tickets` | A client creates a ticket with `{ title, description, category, priority }` and spends one credit. Insufficient credit returns `409`. |
| `POST /api/tickets/{id}/assign` | An agent claims an open ticket. A ticket that is no longer available returns `409`. |
| `PATCH /api/tickets/{id}/status` | The assigned agent resolves an in-progress ticket with `{"statusId":3}`. |
| `POST /api/tickets/{id}/reopen` | The assigned agent reopens a resolved ticket. |
| `POST /api/tickets/{id}/cancel` | The client who created the ticket cancels it while it is assigned and in progress. |
| `GET /api/tickets/statuses` | Returns the status catalog as `[{ id, code, name }]` in ID order. |

The ticket response contains `id`, `title`, `description`, `category`, `priority`, `statusId`, `status`, `createdAt`, `createdById`, `createdByName`, `assignedToId` and `assignedToName`.

Status IDs are `1` for `Open`, `2` for `InProgress`, `3` for `Resolved` and `4` for `Cancelled`. Use `statusId` in new clients. Responses also include the legacy `status` string. Resolution accepts the legacy body `{"status":"Resolved"}` and returns `400` for conflicting status fields.

Reopen and cancel take no request body and return the updated ticket. They preserve the assignment, conversation history and credit balance. The wrong role receives `403`. The right role receives `404` for missing tickets or when the caller lacks the required assignment or ownership. An incompatible state returns `409`. Cancellation is terminal.

## Messages and notifications

| Endpoint | Behavior |
| --- | --- |
| `GET /api/tickets/{id}/messages` | Lists messages for the ticket's client or assigned agent. |
| `POST /api/tickets/{id}/messages` | The same participants can send `{ content }`. Sending on a resolved or cancelled ticket returns `409`. The history stays readable, and reopening restores sending. |
| `GET /api/notifications` | Returns up to 100 notifications for the caller, newest first. |
| `POST /api/notifications/{id}/read` | Returns `204` for an owned notification and preserves its first read time on repeat requests. Returns `404` for missing or unowned notifications. |

Messages include `id`, `ticketId`, `authorId`, `authorName`, `content` and `createdAt`. Notifications include `id`, `ticketId`, `message`, `createdAt` and nullable `readAt`.

## SignalR

Connect to `/hubs/tickets` with the session JWT. Use `JoinTicket(id)` and `LeaveTicket(id)` to manage conversation subscriptions. The hub authorizes group joins and closes connections when their JWT expires.

Events are `TicketUpdated(ticket)`, `TicketRemoved(id)`, `MessageCreated(message)` and `NotificationCreated(notification)`. A client subscribed to multiple groups may receive the same resolution update more than once. Reopening notifies the client, and cancellation notifies the assigned agent.

## Test-mode billing

| Endpoint | Behavior |
| --- | --- |
| `GET /api/billing/status` | Returns `{ enabled, credits }` for a client. |
| `POST /api/billing/checkout` | Starts a test checkout for a client and returns `{ url }`. Returns `503` when checkout is disabled. |
| `GET /api/billing/checkouts/{sessionId}` | Returns `{ completed }` for a purchase owned by the client. Unknown and unowned sessions return `404`. |
| `POST /api/billing/webhook` | Verifies `Stripe-Signature` and grants credits once for a matching paid test checkout. |

The browser checks the local purchase and refreshes the balance before confirming payment. See the [Stripe setup](development.md#stripe-test-checkout).
