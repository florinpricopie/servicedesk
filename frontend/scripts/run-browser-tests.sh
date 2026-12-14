#!/bin/sh
# Runs in the disposable Playwright container.
set -eu

tar -C /source --exclude=node_modules --exclude=dist --exclude=test-results --exclude=playwright-report --exclude=".env*" -cf - . | tar -xf -
npm ci --no-audit --no-fund
if [ "${1:-}" = "--check-isolation" ]; then
  # Run the three writers separately in reverse order against one database.
  for scenario in "client and agent complete" "a late join" "reconnects, reconciles"; do
    npm run test:smoke -- --grep "$scenario" --workers=1
  done
else
  npm run test:smoke -- --reporter=line,junit "$@"
fi
