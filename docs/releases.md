# Release downloads

Choose a version on [GitHub Releases](https://github.com/florinpricopie/servicedesk/releases). If no release is listed, use the [source quick start](../README.md#run-locally). All options run a local demo with fictional accounts. Docker Compose pulls PostgreSQL separately.

## Choose a download

Download `SHA256SUMS` and **one** archive into an empty directory. Use a separate directory for each demo database. Stop any previous demo using ports 5173 and 8080.

| Archive suffix | Use it when |
| --- | --- |
| `-compose.tar.gz` | You want a small download and can pull both application images from GHCR. |
| `-linux-amd64.tar.gz` | You want bundled application images for an Intel or AMD machine. |
| `-linux-arm64.tar.gz` | You want bundled application images for ARM64, including Apple Silicon with Docker Desktop. |

## Run a release

Set the version and suffix to match the download. With Docker Compose and `shasum` installed, run the following in a POSIX shell.

```sh
version=v1.0.0
suffix=compose
archive="servicedesk-$version-$suffix.tar.gz"
grep -F "  $archive" SHA256SUMS | shasum -a 256 -c - &&
  tar -xzf "$archive" &&
  if [ "$suffix" != compose ]; then
    docker load -i backend.tar && docker load -i frontend.tar
  fi &&
  docker compose up -d --wait --no-build
```

Open [ServiceDesk](http://localhost:5173) and try the [two-session walkthrough](../README.md#run-locally). Stop with `docker compose down`. The database volume persists until removed.

## Upgrade notes

The first versioned release uses the same database schema as the [previous public snapshot](https://github.com/florinpricopie/servicedesk/commit/6e2bc9fe95eb1acf4b052d5078add1b4a4b813c8). Back up any data you want to keep before switching versions. The API applies pending migrations at startup. See [database compatibility tests](development.md#database) for the upgrade and recovery checks.

## How releases are verified

A manual [release rehearsal](../.github/workflows/release.yml) builds, scans and tests both architectures. Separate runners load the archives and exercise sign-in and ticket creation. The workflow compares the Compose configurations and generates checksums. Rehearsals end with a downloadable artifact.

Only a new stable version tag on the current main commit in the official public repository can publish. The package job checks for an existing release, publishes the tested images and verifies anonymous pulls for both platforms. A separate job creates the GitHub Release with the archives and image digests. The workflow does not deploy a hosted application.
