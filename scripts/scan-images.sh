#!/usr/bin/env bash
set -euo pipefail

# Scan the same archives that the release workflow loads, without a Docker socket.
directory=$(cd "${1:?Pass the image archive directory}" && pwd)
scanner=aquasec/trivy:0.77.0@sha256:6c905f47039ccead7e05e9c452b9a880e02d5a410d7eb6b70fa71fd9f7f54a36
cache=${TRIVY_CACHE_DIR:-$(mktemp -d)}
if [[ -z "${TRIVY_CACHE_DIR:-}" ]]; then trap 'rm -rf "$cache"' EXIT; fi
reports=${SCAN_REPORTS:-artifacts/security}
mkdir -p "$reports"
scan() {
  docker run --rm --user "$(id -u):$(id -g)" -e HOME=/tmp -e TRIVY_CACHE_DIR=/tmp/trivy \
    -v "$directory:/images:ro" -v "$cache:/tmp/trivy" \
    "$scanner" image --no-progress --scanners vuln --severity HIGH,CRITICAL \
    --ignore-unfixed --exit-code 1 --format json --input "/images/$1.tar" > "$reports/$1.json"
}
failed=0
for service in backend frontend; do
  scan "$service" || failed=1
  jq -e 'select(.ArtifactType == "container_image" and (.Results | length > 0)) |
    {image: .ArtifactName, blocking: [.Results[]?.Vulnerabilities[]?.VulnerabilityID]}' "$reports/$service.json" || failed=1
done
exit "$failed"
