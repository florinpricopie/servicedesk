#!/bin/sh
# Compare the previous app and the current app against the same disposable DB.
set -eu

root=$(CDPATH='' cd -- "$(dirname -- "$0")/.." && pwd)
baseline=${UPGRADE_BASELINE_REF:?Set UPGRADE_BASELINE_REF to a previous application commit or tag available locally}
rollback_target=${UPGRADE_ROLLBACK_TARGET:-InitialSchema}
if ! git -C "$root" cat-file -e "$baseline^{commit}" 2>/dev/null; then
  printf 'Baseline commit or tag is unavailable locally (%s).\n' "$baseline" >&2
  exit 1
fi
temp_dir=$(mktemp -d "${TMPDIR:-/tmp}/servicedesk-upgrade-XXXXXXXX")
project=$(basename "$temp_dir" | tr '[:upper:]' '[:lower:]')
env_file="$temp_dir/empty.env"
old_container="$project-old"
new_container="$project-new"
old_image="$project-baseline:latest"
new_image="$project-current:latest"
: > "$env_file"

compose() {
  COMPOSE_PROFILES='' docker compose --project-name "$project" --env-file "$env_file" \
    -f "$root/docker-compose.yml" -f "$root/docker-compose.smoke.yml" "$@"
}

cleanup() {
  status=$?
  trap - EXIT HUP INT TERM
  if [ "$status" -ne 0 ]; then
    docker logs "$new_container" 2>/dev/null || true
    docker logs "$old_container" 2>/dev/null || true
    compose logs --no-color --tail 100 2>/dev/null || true
  fi
  docker rm -f "$old_container" "$new_container" >/dev/null 2>&1 || true
  if ! compose down --volumes --remove-orphans; then
    echo "Could not clean up the temporary Compose project: $project" >&2
    if [ "$status" -eq 0 ]; then status=1; fi
  fi
  docker image rm "$old_image" "$new_image" >/dev/null 2>&1 || true
  rm -rf "$temp_dir"
  exit "$status"
}
trap cleanup EXIT
trap 'exit 130' HUP INT TERM

mkdir "$temp_dir/baseline"
git -C "$root" archive "$baseline" backend | tar -x -C "$temp_dir/baseline"
docker build -t "$old_image" "$temp_dir/baseline/backend"
docker build -t "$new_image" "$root/backend"
compose up --detach --wait db

start_api() {
  docker run --detach --name "$1" --network "${project}_default" \
    --env ASPNETCORE_ENVIRONMENT=Development \
    --env ASPNETCORE_URLS=http://+:8080 \
    --env "ConnectionStrings__Default=Host=db;Port=5432;Database=${3:-servicedesk_smoke};Username=servicedesk_smoke;Password=servicedesk_smoke" \
    --env Jwt__Key=smoke-test-only-signing-key-at-least-32-bytes \
    --env SeedDemoData=true \
    "$2" >/dev/null
}

start_api "$old_container" "$old_image"
docker run --rm --network "container:$old_container" \
  --mount "type=bind,source=$root/scripts/upgrade-compatibility.mjs,target=/check.mjs,readonly" \
  node:22-alpine node /check.mjs seed > "$temp_dir/snapshot.json"
docker rm -f "$old_container" >/dev/null

start_api "$new_container" "$new_image"
docker run --rm --interactive --network "container:$new_container" \
  --mount "type=bind,source=$root/scripts/upgrade-compatibility.mjs,target=/check.mjs,readonly" \
  node:22-alpine node /check.mjs verify < "$temp_dir/snapshot.json"

# A second startup exercises normal EF migration-history idempotence.
docker restart "$new_container" >/dev/null
docker run --rm --interactive --network "container:$new_container" \
  --mount "type=bind,source=$root/scripts/upgrade-compatibility.mjs,target=/check.mjs,readonly" \
  node:22-alpine node /check.mjs verify < "$temp_dir/snapshot.json"

# Rehearse recovery into a different database, retaining the original for rollback.
docker rm -f "$new_container" >/dev/null
compose exec -T db pg_dump -U servicedesk_smoke -d servicedesk_smoke \
  --format=custom --no-owner --no-privileges > "$temp_dir/backup.dump"
compose exec -T db createdb -U servicedesk_smoke --template=template0 servicedesk_restored
compose exec -T db pg_restore -U servicedesk_smoke -d servicedesk_restored \
  --no-owner --no-privileges --single-transaction --exit-on-error < "$temp_dir/backup.dump"
for database in servicedesk_smoke servicedesk_restored; do
  compose exec -T db psql -U servicedesk_smoke -d "$database" -v ON_ERROR_STOP=1 -Atc \
    'SELECT "MigrationId", "ProductVersion" FROM "__EFMigrationsHistory" ORDER BY "MigrationId";
     SELECT schemaname, sequencename, last_value FROM pg_sequences WHERE schemaname = '\''public'\'' ORDER BY sequencename' > "$temp_dir/$database.metadata"
done
cmp "$temp_dir/servicedesk_smoke.metadata" "$temp_dir/servicedesk_restored.metadata"
start_api "$new_container" "$new_image" servicedesk_restored
docker run --rm --interactive --network "container:$new_container" \
  --mount "type=bind,source=$root/scripts/upgrade-compatibility.mjs,target=/check.mjs,readonly" \
  node:22-alpine node /check.mjs verify < "$temp_dir/snapshot.json"
echo "Backup restored into a separate database; migration history, sequences, data and sessions were preserved."
docker rm -f "$new_container" >/dev/null

# Roll back through EF's normal migrator, then validate the previous application.
compose run --rm ef database update "$rollback_target"
start_api "$old_container" "$old_image"
docker run --rm --interactive --network "container:$old_container" \
  --mount "type=bind,source=$root/scripts/upgrade-compatibility.mjs,target=/check.mjs,readonly" \
  node:22-alpine node /check.mjs verify-legacy < "$temp_dir/snapshot.json"
