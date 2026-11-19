# ServiceDesk

ServiceDesk is a portfolio proof of concept that demonstrates a support desk workflow. Clients create requests, agents claim and resolve them, and both can chat and receive updates in real time.

The app uses ASP.NET Core (.NET 10), EF Core and PostgreSQL on the backend, and React, TypeScript and Vite on the frontend. SignalR delivers live updates. Optional Stripe Checkout lets clients buy support credits in test mode.

## Run locally

Install Docker with Docker Compose, then run this command from the repository root.

```sh
docker compose up --build
```

Open the [app](http://localhost:5173). Browse the local API in [Swagger UI](http://localhost:8080/swagger).

| Role | Email | Password |
| --- | --- | --- |
| Client | `client@example.com` | `Client123!` |
| Agent | `agent@example.com` | `Agent123!` |

To try the full workflow, sign in as the client and create a request. In a separate browser profile or private window, sign in as the agent and claim it. Exchange a message, then resolve the request as the agent.

Compose creates the database and seeds fictional accounts and tickets on first run. The demo data, signing key and Compose settings are for local development.

```sh
docker compose down
```

## Screenshots

![Agent queue showing open, in-progress and resolved requests with priority and assignee columns](docs/screenshots/agent-queue.png)

![An in-progress request with a live conversation between the client and the assigned agent](docs/screenshots/ticket-conversation.png)

## Documentation

- [Project purpose](docs/project-purpose.md) explains what I wanted to demonstrate and how the architecture supports small teams and AI-assisted development.
- [Architecture](docs/architecture.md) explains how the frontend, API and database fit together.
- [API contract](docs/api-contract.md) lists endpoints, roles and SignalR events.
- [Development guide](docs/development.md) covers builds, tests, migrations and optional Stripe setup.

## License

ServiceDesk is released under the [MIT License](LICENSE).
