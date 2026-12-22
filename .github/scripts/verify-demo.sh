#!/usr/bin/env bash
set -euo pipefail
archive=${1:?Archive required}
version=${2:?Version required}
arch=${3:?Architecture required}
work=$(mktemp -d)
project="sdverify-$RANDOM-$$"
compose() {
  docker compose --env-file /dev/null -p "$project" -f "$work/compose.yaml" "$@"
}
cleanup() {
  compose down -v --remove-orphans || true
  rm -rf "$work"
}
trap cleanup EXIT
tar -xzf "$archive" -C "$work" compose.yaml backend.tar frontend.tar
for service in backend frontend; do
  docker load -i "$work/$service.tar"
  image="servicedesk-ci/$service:$version-$arch"
  docker image inspect "$image" | jq -e --arg arch "$arch" --arg revision "$GITHUB_SHA" \
    --arg src "$GITHUB_SERVER_URL/$GITHUB_REPOSITORY" --arg version "$version" '
    .[0] | .Architecture == $arch and .Os == "linux" and
      (.Config.Labels | .["org.opencontainers.image.revision"] == $revision and
        .["org.opencontainers.image.source"] == $src and .["org.opencontainers.image.version"] == $version)'
  compose config --images | grep -Fx "$image"
done
compose up --wait --wait-timeout 120 --no-build -d
curl -fsS http://127.0.0.1:5173/requests | grep -q 'id="root"'
api=http://127.0.0.1:5173/api
token=$(curl -fsS "$api/auth/login" -H 'Content-Type: application/json' \
  -d '{"email":"client@example.com","password":"Client123!"}' | jq -er '.token')
id=$(curl -fsS "$api/tickets" -H "Authorization: Bearer $token" -H 'Content-Type: application/json' \
  -d '{"title":"Demo verification","description":"Archive startup test","priority":"Medium","category":"General"}' | jq -er '.id')
curl -fsS "$api/tickets/$id" -H "Authorization: Bearer $token" | jq -e '.title == "Demo verification"'
