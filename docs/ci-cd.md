# CI and delivery

[CI](../.github/workflows/ci.yml) tests the application, scans the runtime images and starts a demo on a fresh runner using the exported files. [Versioned release](../.github/workflows/release.yml) can distribute those same images through GitHub Releases and GHCR. Neither workflow deploys a service.

## Choose a run

| Event | Checks and output |
| --- | --- |
| Public branch push or PR | CI, CodeQL for C# and JavaScript/TypeScript, verified AMD64 demo |
| Actions → CI → Run workflow | AMD64 CI on the selected revision. CodeQL runs in public repositories only. |
| Actions → Versioned release → Run workflow | Full rehearsal for AMD64 and ARM64, including assembly of all three archives. No publishing. |
| New stable tag on the current main commit in the official public repository | Rehearsal checks, GHCR publication and a GitHub Release |

A new workflow must be on the default branch before it appears in the manual run menu. Choose a trusted revision and enter a version such as `v0.0.0` for rehearsal. Use **CI summary** as the aggregate check. It fails on failures, cancellation or unexpected skips. See [Releases](releases.md) for downloads and publication checks.

## Review a failure

- **Policy** checks GitHub expressions, release safeguards, shell syntax, Markdown links, images, anchors, JSON examples and the backend operation index. Run `npm ci --prefix .github`, `node .github/scripts/check-docs.mjs` and `npm test --prefix .github` from the repository root with Node 22, Bash, jq and shasum.
- **Security** checks npm dependencies from both lockfiles at moderate severity and above. NuGet checks direct and transitive dependencies and treats vulnerability and audit retrieval warnings as errors. Trivy blocks fixable High and Critical findings in the two application images. Review the npm, backend and platform-specific Trivy JSON artifacts. CodeQL alerts appear under GitHub Security. A completed scan can still contain alerts.
- **Application** checks architecture boundaries, generated contracts, builds, tests and migrations. See [the development guide](development.md) for reproduction steps. The first public snapshot exercises a schema upgrade and rollback. The second checks restart, recovery and application rollback on the same schema.
- **Delivery** builds on native Linux runners with separate BuildKit caches per service and architecture. Playwright exercises the saved images before packaging. A separate runner loads the archive, verifies its platform, source, version and revision, starts the bundled Compose stack, signs in and creates and reads a ticket. Assembly compares the configurations and checks transfer digests.

Reports and verified artifacts are retained for seven days. The unverified transfer expires after one day.

## Dependency updates

Review npm, NuGet, Docker and GitHub Actions updates manually. Prioritize security fixes and plan major migrations separately.

Run `python3 .github/scripts/check-dotnet.py` from the repository root with Docker Compose installed. The check reads the Compose configuration without starting containers.

- Keep the SDK in `global.json`, the Docker build stage and the Compose EF service identical.
- Keep the ASP.NET runtime, Microsoft EF Core packages and `dotnet-ef` on the same patch. Their major and minor versions must match the SDK and every target framework.
- ASP.NET Core, Extensions, BCL and the Npgsql EF provider can use independent patches on that release line. The test SDK has its own version scheme.

If a PR changes only part of a coordinated update, bring the related pins together before running CI.

## Coverage gates

Each suite has its own minimum. Missing or incomplete backend reports fail the check. The React thresholds apply to modules exercised by Vitest. Playwright runs separately.

| Suite | Lines | Branches | Functions |
| --- | ---: | ---: | ---: |
| .NET unit | 9% | 30% | — |
| .NET integration | 95% | 85% | — |
| React integration | 60% | 45% | 60% |

Both .NET reports measure the full backend. The focused rule tests exercise a small portion of it. The integration suite also runs the API, database adapters and SignalR. Treat these numbers as regression floors and review each report separately.

## Check runtime images locally

Use Bash, Docker Compose, jq and a clean checkout. This exercise runs the security and browser checks with local image tags and disposable data.

```bash
set -e
export IMAGE_PREFIX=servicedesk-local RELEASE_TAG=check
mkdir -p artifacts/images
docker build -t "$IMAGE_PREFIX/backend:$RELEASE_TAG" backend
docker build -f frontend/Dockerfile.release -t "$IMAGE_PREFIX/frontend:$RELEASE_TAG" .
for service in backend frontend; do
  docker save -o "artifacts/images/$service.tar" "$IMAGE_PREFIX/$service:$RELEASE_TAG"
done
bash scripts/scan-images.sh artifacts/images
./scripts/smoke-compose.sh
unset IMAGE_PREFIX RELEASE_TAG
```
