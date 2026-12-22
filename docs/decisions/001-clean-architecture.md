# 001 · One API and one database

Opening a ticket costs one credit. If the ticket insert fails, the client should keep the credit. If the debit fails, the queue should stay unchanged.

## Decision

Run the use cases in one ASP.NET Core service. The [create handler](../../backend/ServiceDesk.Application/Features/Tickets/Create/CreateTicketHandler.cs) coordinates the debit and the insert in a single PostgreSQL transaction. Application defines the interfaces it needs. Infrastructure implements them. The API wires them together and translates the result to HTTP.

## Trade-off

A single deployment keeps recovery simple. It also means billing and ticket changes ship together. Splitting them into separate services would require a way to recover when only one side succeeds.

The [layer tests](../../backend/Tests/ServiceDesk.ArchitectureTests/Layers/LayerDependencyTests.cs) check dependencies between projects. Inside Application, [feature contracts](005-module-boundaries.md) limit what one module can ask another to do.
