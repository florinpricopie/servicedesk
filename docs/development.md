# Development guide

Run the commands from the repository root. See the [README](../README.md#run-locally) for the demo stack and login details. For where to put new code and tests, see [Adding a feature](adding-a-feature.md).

## Build and test

Run the frontend build, unit tests and React integration tests with Node.js 22 and npm. The build also checks the generated status contract and module boundaries.

```sh
npm ci --prefix frontend
npm run build --prefix frontend
npm run test:unit --prefix frontend
npm run test:integration --prefix frontend
```

The backend solution includes unit, architecture and integration tests. Use the .NET SDK pinned in [global.json](../global.json) and a running Docker daemon for the disposable PostgreSQL integration database.

```sh
dotnet test backend/ServiceDesk.sln --configuration Release
```

Run the full Playwright suite against an isolated Compose stack. It starts its own database, disables Stripe and cleans up the stack on exit.

```sh
./scripts/smoke-compose.sh
```

Set `SMOKE_ARTIFACTS_DIR` to an absolute path to keep the browser test reports. [GitHub Actions](../.github/workflows/ci.yml) runs these checks, the backend operation index checks and the EF model check on public pushes and pull requests. The workflow also supports manual runs.

## Database

The API applies EF Core migrations at startup and seeds demo data when the local database has no users. The Compose database persists across `docker compose down`. Use `docker compose down --volumes` only when you want to delete that database.

The Compose `ef` service runs migration commands without a host .NET SDK. Generate a migration after changing the model, review the generated files, then apply it to the local database.

```sh
docker compose run --rm ef migrations add DescribeChange
docker compose run --rm ef database update
```

After adding a ticket status or editing its descriptor, regenerate the TypeScript contract. Keep existing status IDs stable.

```sh
npm run generate:statuses --prefix frontend
```

The [upgrade harness](../scripts/check-upgrade-compatibility.sh) uses disposable databases. With a full clone, test both public snapshots. The first run applies and rolls back the cancellation migration. The second checks that the previous application still works after restart and restore on the same schema.

```sh
UPGRADE_BASELINE_REF=136fdc4eaae87479ac25958471676812b76ef8ed \
UPGRADE_ROLLBACK_TARGET=TicketStatusDescriptors \
./scripts/check-upgrade-compatibility.sh

UPGRADE_BASELINE_REF=6e2bc9fe95eb1acf4b052d5078add1b4a4b813c8 \
UPGRADE_ROLLBACK_TARGET=CancelledTicketStatus \
./scripts/check-upgrade-compatibility.sh
```

## Stripe test checkout

Stripe is optional. To enable it, copy [`.env.example`](../.env.example) to `.env` and set `STRIPE_SECRET_KEY` to a Stripe test secret key. Start the Compose listener and read its signing secret.

```sh
docker compose up -d stripe
docker compose logs stripe
```

Set `STRIPE_WEBHOOK_SECRET` in `.env` to the `whsec_...` value from the listener, then recreate the backend to load it.

```sh
docker compose up -d --no-deps --force-recreate backend
```

Keep the listener running, sign in as the demo client and complete a checkout started from the app using Stripe test payment details. After webhook delivery, the app should confirm payment and reload the credit balance. The automated tests simulate provider responses and webhook events. Use this flow to verify delivery through Stripe.
