# Project purpose

ServiceDesk is a portfolio proof of concept for a support desk. I built it to bring together technologies I have worked with over the years and to apply practical lessons from hands-on learning and enterprise projects. I wanted to show how those tools fit together in a complete application and how the code can stay understandable as features grow.

## Lessons from a complete workflow

A client opens a support request, an agent claims it, and they can exchange messages before the agent resolves it. The agent can reopen the request to resume the conversation, and the client can cancel it while work is in progress. React and TypeScript provide the workspace, ASP.NET Core handles the use cases, PostgreSQL stores the data, and SignalR delivers live updates.

The workflow makes design decisions visible. For instance, creating a ticket and consuming a support credit happen in one transaction so a failed request leaves the balance intact. A browser test uses separate client and agent sessions to check the workflow from sign-in through resolution, reopening and cancellation. [Architecture](architecture.md) · [Browser test](../frontend/tests/e2e/workflows/support-workflow.spec.ts)

## Where generative AI helps

Generative AI can be cost-effective when the time it saves exceeds the time spent explaining the task, reviewing the output, and fixing mistakes. Clear module boundaries help keep that work manageable.

For example, when changing how notifications handle a delayed response, I can give an assistant the notification module, the expected behavior, and the relevant tests. Those tests check that a live update survives a delayed refresh and that an old response cannot restore notifications after logout. This gives me a concrete way to review the change and catch regressions. [Notification tests](../frontend/tests/unit/notifications/notificationsSlice.spec.ts)

## Working in a small team

The same boundaries help developers work in parallel. One person can improve the ticket queue while another changes how notifications are displayed. When work crosses a feature boundary, the team can agree on the API or event format first. Keeping most edits inside the feature that owns them makes pull requests easier to review and reduces the chance of merge conflicts.
