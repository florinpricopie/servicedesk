# 005 · Let each feature define its public contracts

Chat needs to check whether a conversation is open and lock the ticket while saving a message. Giving it the full ticket repository would also let it claim tickets.

## Decision

Tickets exposes [ITicketConversations](../../backend/ServiceDesk.Application/Features/Tickets/Contracts/ITicketConversations.cs) with two methods, `FindAsync` and `LockAsync`. The [send handler](../../backend/ServiceDesk.Application/Features/Chat/Send/SendMessageHandler.cs) uses the narrower interface. The [repository](../../backend/ServiceDesk.Infrastructure/Features/Tickets/TicketRepository.cs) implements it alongside the persistence operations owned by Tickets.

Inside Application, other features can depend only on a producer's `Contracts` namespace. Keep dependencies acyclic. If a new call would create a cycle, let the initiating handler coordinate the work and pass the data the other feature needs.

## Trade-off

A separate interface adds a maintenance cost, but changes to ticket persistence stay local. Features share an assembly, so C# visibility alone cannot enforce the boundary. [Architecture tests](../../backend/Tests/ServiceDesk.ArchitectureTests/Features/FeatureBoundaryTests.cs) check compiled dependencies. [Transaction tests](004-transactions-and-realtime.md) cover behavior that static checks cannot establish.
