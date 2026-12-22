# 002 · Keep ticket rules beside the action

An agent can reopen a resolved ticket only if it belongs to them. Checking the status alone would let another agent change it.

## Decision

Domain holds entities and stable values. Application owns the rules for each action. The [reopen rule](../../backend/ServiceDesk.Application/Features/Tickets/Reopen/ReopenTicketRules.cs) checks assignment first. The [endpoint](../../backend/ServiceDesk.Api/Features/Tickets/Reopen/ReopenTicketEndpoint.cs) maps a different assignment to the same 404 response as a missing ticket. Only the assigned agent can get a status conflict.

## Trade-off

These [rules run in unit tests](../../backend/Tests/ServiceDesk.UnitTests/Features/Tickets/Reopen/ReopenTicketRulesTests.cs) without a database. The entity itself still allows direct status changes. Every writer must check the current state [under the lock](004-transactions-and-realtime.md). If several writers start repeating the same transition, move that rule to a shared owner.
