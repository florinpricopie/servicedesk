#!/bin/sh
set -eu

# Build in the disposable container so Linux bin/obj files never replace local
# SDK artifacts. Only the migrations directory is mounted writable in /work.
tar -C /source --exclude=bin --exclude=obj --exclude=TestResults \
  --exclude='.env*' --exclude='./ServiceDesk.Infrastructure/Persistence/Migrations' \
  -cf - . | tar -C /work -xf -

cd /work
dotnet tool restore
# EF 10 reads resolved package assets before building the project metadata.
dotnet restore ServiceDesk.Infrastructure
exec dotnet ef "$@" \
  --project ServiceDesk.Infrastructure \
  --startup-project ServiceDesk.Infrastructure
