# Adding a feature

Start with the user action and the feature that owns it. Write down who can do it, which states allow it, what the response contains, and who should see the result. The [API contract](api-contract.md) describes the current behavior, and the [backend operation index](backend-operations.md) links each operation to its implementation and tests.

The example below follows **Reopen request**. The assigned agent can move a resolved ticket back to In progress. Both participants see the new status, the client gets a notification, and the conversation accepts new messages again.

## Backend

1. **Add the operation.** Put the MediatR command or query, handler, and any pure rules under `ServiceDesk.Application/Features/<Feature>/<Operation>`. Use the feature's persistence interfaces for data access. For cross-feature calls, use a contract owned by the feature that supplies it. Reopen uses the notification writer contract to create the client's notification. [Handler](../backend/ServiceDesk.Application/Features/Tickets/Reopen/ReopenTicketHandler.cs) · [Notification writer](../backend/ServiceDesk.Application/Features/Notifications/Contracts/INotificationWriter.cs)
2. **Check permissions and state where the write happens.** The handler checks the role, locks the ticket row, then checks the assignment and current status. It saves the status change and notification in one transaction. Reopen uses the same row lock as resolution, cancellation, and message sending. This keeps competing actions consistent with the state that actually reached the database. [Reopen rules](../backend/ServiceDesk.Application/Features/Tickets/Reopen/ReopenTicketRules.cs) · [Ticket repository](../backend/ServiceDesk.Infrastructure/Features/Tickets/TicketRepository.cs)
3. **Map HTTP and live events in the API.** Register the endpoint in its feature group. Translate the handler result into an HTTP response and publish SignalR events after a successful database commit. Reopen returns `403` for the wrong role, `404` for a missing ticket or wrong assignment, and `409` for an incompatible status. On success, the ticket update goes to both participants and the notification goes to the client. [Endpoint](../backend/ServiceDesk.Api/Features/Tickets/Reopen/ReopenTicketEndpoint.cs) · [Endpoint registration](../backend/ServiceDesk.Api/Features/Tickets/TicketEndpoints.cs) · [Event routing](../backend/ServiceDesk.Api/Realtime/TicketEventRoutes.cs)

## Frontend

1. **Add the request in the owning feature's `api/` folder.** Validate the response with a Zod schema in `api/contracts/`. Reopen reuses the ticket schema that also validates live updates. If you add an event or change its payload, check the HTTP and SignalR consumers together. [Reopen request](../frontend/src/features/tickets/api/reopenTicket.ts) · [Ticket schema](../frontend/src/features/tickets/api/contracts/ticketDto.ts) · [SignalR hook](../frontend/src/app/realtime/useTicketHub.ts)
2. **Keep rules, state, and rendering close to the feature.** For a ticket action, add its name to `TicketAction`, a visibility rule to `model/`, its request to the action hook in `state/`, and its label and icon to the action component. The UI rule controls button visibility. The backend enforces access. [Action type](../frontend/src/features/tickets/types.ts) · [Visibility rules](../frontend/src/features/tickets/model/ticketPermissions.ts) · [Action hook](../frontend/src/features/tickets/state/useTicketActions.ts) · [Action buttons](../frontend/src/features/tickets/components/TicketActions.tsx)
3. **Compose features in `app/`.** Use the feature's public `index.ts` from the workspace. Keep workflows that coordinate multiple features in `app/workflows/`. Existing ticket actions already update the selected ticket and reconcile live events, so an action that returns the same ticket shape can use that path. [Tickets entry point](../frontend/src/features/tickets/index.ts) · [Workspace workflows](../frontend/src/app/workflows)

## Coordinate shared changes

For parallel work, agree on the route, payload, and event recipients before splitting the backend and frontend. Coordinate edits to shared files such as endpoint registration, event routing, and the frontend action map. If persistence changes, have one person generate the EF migration after integrating the model changes. When the ticket status catalog changes, keep the existing IDs stable and regenerate the TypeScript contract. Reopen reuses `InProgress`, so it needs no new status or migration. [Migration and contract commands](development.md#database)

## What if the agent submits twice?

Two requests can reach the API before the first response reaches the browser. Disabling the button only helps in that browser.

1. The first request locks the resolved ticket, moves it to In progress and commits one notification.
2. The second request acquires the lock and reads the updated status. The reopen rule rejects it with a conflict. The API returns `409` and sends no second notification.

In [the transaction suite](../backend/Tests/ServiceDesk.IntegrationTests/Features/Tickets/Workflows/TicketActionTransactionsTests.cs), `Duplicate_action_requests_commit_one_notification` holds the ticket lock until both requests are waiting. This makes the overlap repeatable without guessing how long either request takes. For another action, decide what a retry should return and check both the HTTP responses and the stored result. See [the transaction decision](decisions/004-transactions-and-realtime.md).

## Verify the behavior

Use unit tests for pure rules, PostgreSQL integration tests for permissions and competing writes, and React integration tests for pending states and API errors. Use a two-session browser test when both participants need to see the result. For Reopen, check the wrong role, competing requests, notification rollback, and a frontend retry after a conflict. [Rules tests](../backend/Tests/ServiceDesk.UnitTests/Features/Tickets/Reopen/ReopenTicketRulesTests.cs) · [Transaction tests](../backend/Tests/ServiceDesk.IntegrationTests/Features/Tickets/Workflows/TicketActionTransactionsTests.cs) · [React test](../frontend/tests/integration/tickets/reopenTicket.spec.tsx) · [Browser workflow](../frontend/tests/e2e/workflows/support-workflow.spec.ts)

With the dependencies installed, run the focused checks from the repository root. The PostgreSQL tests require Docker.

```sh
dotnet test backend/Tests/ServiceDesk.UnitTests --filter 'FullyQualifiedName~ReopenTicketRulesTests'
dotnet test backend/Tests/ServiceDesk.IntegrationTests --filter 'FullyQualifiedName~ReopenTicketTests|FullyQualifiedName~TicketActionTransactionsTests'
npm run test:integration --prefix frontend -- reopenTicket
npm test --prefix .github
```

Update the API contract if the public behavior changes, and add or update the operation's row in the backend index. The workflow tests verify that index links resolve and cover every handler. See the [development guide](development.md#build-and-test) for the full build and browser suite.
