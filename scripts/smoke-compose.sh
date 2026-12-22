#!/bin/sh
# Exercise the ordinary Compose application against a disposable database.
set -eu

root=$(CDPATH='' cd -- "$(dirname -- "$0")/.." && pwd)
temp_dir=$(mktemp -d "${TMPDIR:-/tmp}/servicedesk-smoke-XXXXXXXX")
project=$(basename "$temp_dir" | tr '[:upper:]' '[:lower:]')
env_file="$temp_dir/empty.env"
artifact_dir=''
: > "$env_file"

compose() {
  if [ -n "${RELEASE_TAG:-}" ]; then
    set -- -f "$root/docker-compose.release.yml" "$@"
  fi
  COMPOSE_PROFILES='' docker compose --project-name "$project" --env-file "$env_file" \
    -f "$root/docker-compose.yml" -f "$root/docker-compose.smoke.yml" "$@"
}

cleanup() {
  status=$?
  trap - EXIT HUP INT TERM
  if [ "$status" -ne 0 ]; then
    compose logs --no-color --tail 100 2>/dev/null || true
    if [ -n "$artifact_dir" ]; then
      compose logs --no-color > "$artifact_dir/compose.log" 2>&1 || true
    fi
  fi
  if ! compose down --volumes --remove-orphans --rmi local; then
    echo "Could not clean up the temporary Compose project: $project" >&2
    if [ "$status" -eq 0 ]; then status=1; fi
  fi
  rm -rf "$temp_dir"
  exit "$status"
}
trap cleanup EXIT
trap 'exit 130' HUP INT TERM

if [ -n "${SMOKE_ARTIFACTS_DIR:-}" ]; then
  mkdir -p "$SMOKE_ARTIFACTS_DIR"
  artifact_dir=$(CDPATH='' cd -- "$SMOKE_ARTIFACTS_DIR" && pwd)
fi

if [ -n "${RELEASE_TAG:-}" ]; then
  compose up --no-build --detach --wait
else
  compose up --build --detach --wait
fi
compose exec -T db psql --username servicedesk_smoke --dbname servicedesk_smoke --file=- < "$root/scripts/browser-test-fixtures.sql"
frontend_id=$(compose ps --quiet frontend)
if [ -z "$frontend_id" ]; then
  echo "The isolated frontend container did not start." >&2
  exit 1
fi

# The browser runs in the frontend's network namespace. It sees the UI on
# localhost, without exposing the temporary application to a host port.
# Copy sources into the disposable runner; only optional reports are persisted.
set -- --network "container:$frontend_id" \
  --mount "type=bind,source=$root/frontend,target=/source,readonly" \
  --workdir /work \
  --env SMOKE_BASE_URL=http://127.0.0.1:5173 \
  --env PLAYWRIGHT_OUTPUT_DIR=/artifacts/test-results \
  --env PLAYWRIGHT_JUNIT_OUTPUT_FILE=/artifacts/junit.xml \
  mcr.microsoft.com/playwright:v1.65.0-noble \
  sh /source/scripts/run-browser-tests.sh "$@"
if [ -n "$artifact_dir" ]; then
  set -- --mount "type=bind,source=$artifact_dir,target=/artifacts" "$@"
fi
docker run --rm "$@"
