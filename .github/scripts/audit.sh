#!/usr/bin/env bash
set -euo pipefail
out=artifacts/security
mkdir -p "$out"
failed=0
for project in frontend .github; do
  report="$out/npm-${project#.}.json"
  npm audit --prefix "$project" --include=dev --audit-level=moderate --json > "$report" || failed=1
  jq -e '.metadata.vulnerabilities | select(.total | type == "number")' "$report" || failed=1
done
exit "$failed"
