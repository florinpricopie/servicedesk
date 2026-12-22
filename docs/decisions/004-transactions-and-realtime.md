# 004 · Commit before publishing live updates

A client cancels a ticket while the agent resolves it. Both screens still show **In progress**. Which action wins?

## Decision

The [ticket repository](../../backend/ServiceDesk.Infrastructure/Features/Tickets/TicketRepository.cs) uses PostgreSQL `SELECT … FOR UPDATE`. The first writer locks the row, checks the transition and saves the status and notification together. After that transaction commits, the second writer sees the new state and returns a conflict. Sending a message takes the same lock so the conversation cannot accept a message based on an outdated status.

The API publishes SignalR events after commit. If saving the notification fails, the status change rolls back and neither participant sees a live update. The [transaction tests](../../backend/Tests/ServiceDesk.IntegrationTests/Features/Tickets/Workflows/TicketActionTransactionsTests.cs) exercise both lock orders and force a notification failure.

## Trade-off

Writers on the same ticket can wait for each other. Publishing outside the transaction keeps network calls out of that wait. It also leaves a gap between commit and delivery. A disconnected browser can miss an event, so the workspace refreshes persisted data on reconnect. A guaranteed delivery requirement would call for durable event storage and retries.
