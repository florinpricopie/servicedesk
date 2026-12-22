# ServiceDesk

[![CI](https://github.com/florinpricopie/servicedesk/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/florinpricopie/servicedesk/actions/workflows/ci.yml)

ServiceDesk is a portfolio proof of concept that demonstrates a support desk workflow. Clients open requests, agents take them from the queue, and both can chat and receive updates in real time. Agents can resolve or reopen their requests, and clients can cancel requests in progress.

The app uses ASP.NET Core (.NET 10), EF Core and PostgreSQL on the backend, and React, TypeScript and Vite on the frontend. SignalR delivers live updates. Optional Stripe Checkout lets clients buy support credits in test mode.

## Run locally

To run a published version without building from source, see [Release downloads](docs/releases.md).

Install Docker with Docker Compose, then run this command from the repository root.

```sh
docker compose up --build
```

When the [health endpoint](http://localhost:8080/api/health) reports `ok`, open the [app](http://localhost:5173). The sign-in page can fill in either demo account. The local API also provides [Swagger UI](http://localhost:8080/swagger).

| Role | Email | Password |
| --- | --- | --- |
| Client | `client@example.com` | `Client123!` |
| Agent | `agent@example.com` | `Agent123!` |

1. Sign in as the client and select **New request**.
2. In a separate browser profile or private window, sign in as the agent and select **Take request** on the new ticket.
3. Exchange a message, then select **Mark resolved** as the agent. The client receives a notification and the conversation becomes read-only.
4. Select **Reopen request** as the agent to resume the conversation. As the client, select **Cancel request** to close the request and keep its conversation history.

Compose creates the database and seeds fictional accounts and tickets on first run. The demo data, signing key and Compose settings are for local development.

```sh
docker compose down
```

## Screenshots

![Agent queue with search, status and priority filters, and open, in-progress and resolved requests](docs/screenshots/agent-queue.png)

![An in-progress request with a live conversation between the client and the assigned agent](docs/screenshots/ticket-conversation.png)

## Documentation

- [Project purpose](docs/project-purpose.md) explains what I wanted to demonstrate and how the architecture supports small teams and AI-assisted development.
- [Architecture](docs/architecture.md) explains how the frontend, API and database fit together. Explore [six design decisions](docs/architecture.md#design-decisions), from PostgreSQL row locks to delayed inbox updates.
- [API contract](docs/api-contract.md) lists endpoints, roles and SignalR events.
- [Adding a feature](docs/adding-a-feature.md) follows a ticket action from the API and database to the UI and tests. The [backend operation index](docs/backend-operations.md) maps each use case to its code and tests.
- [Development guide](docs/development.md) covers builds, tests, migrations and optional Stripe setup.
- [CI and delivery](docs/ci-cd.md) covers security checks, coverage thresholds and how each release archive is tested.

## License

ServiceDesk is released under the [MIT License](LICENSE).
