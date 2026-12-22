#!/usr/bin/env bash
set -euo pipefail

version=${GITHUB_REF_NAME:?Missing tag}
repo=${GITHUB_REPOSITORY:?Missing repository}
[[ $GITHUB_ACTIONS == true && $GITHUB_EVENT_NAME == push && $GITHUB_REF_TYPE == tag &&
   $repo == florinpricopie/servicedesk && $version =~ ^v(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$ ]] || exit 1

# Fail closed on an API error or a tag change before any registry writes.
[[ $(gh api "repos/$repo" --jq .visibility) == public ]] || exit 1
for ref in main "$version"; do
  [[ $(gh api "repos/$repo/commits/$ref" --jq .sha) == "$GITHUB_SHA" ]] || exit 1
done
existing=$(gh api --paginate "repos/$repo/releases" --jq '.[].tag_name')
if grep -Fxq "$version" <<< "$existing"; then
  echo "Release $version already exists. Use a new version." >&2
  exit 1
fi

cd "${1:?Release directory required}"
archives=("servicedesk-$version-"{compose,linux-amd64,linux-arm64}.tar.gz)
shasum -a 256 "${archives[@]}" | cmp - SHA256SUMS
for arch in amd64 arm64; do
  for service in backend frontend; do
    tar -xOzf "servicedesk-$version-linux-$arch.tar.gz" "$service.tar" | docker load
    docker image inspect "servicedesk-ci/$service:$version-$arch" |
      jq -e --arg revision "$GITHUB_SHA" --arg version "$version" --arg arch "$arch" \
        --arg src "https://github.com/$repo" '
        .[0] | .Architecture == $arch and .Os == "linux" and
          (.Config.Labels | .["org.opencontainers.image.revision"] == $revision and
            .["org.opencontainers.image.source"] == $src and .["org.opencontainers.image.version"] == $version)'
  done
done

config=$(mktemp -d)
export DOCKER_CONFIG="$config"
trap 'rm -rf "$config"' EXIT
echo "$GH_TOKEN" | docker login ghcr.io -u "$GITHUB_ACTOR" --password-stdin
for service in backend frontend; do
  target="ghcr.io/$repo/$service:$version"
  for arch in amd64 arm64; do
    docker tag "servicedesk-ci/$service:$version-$arch" "$target-$arch"
    docker push --platform "linux/$arch" "$target-$arch"
  done
  docker buildx imagetools create --tag "$target" "$target-amd64" "$target-arm64"
done
docker logout ghcr.io

# Use an empty configuration to prove both platforms are anonymously accessible.
mkdir "$config/anonymous"
export DOCKER_CONFIG="$config/anonymous"
for service in backend frontend; do
  target="ghcr.io/$repo/$service:$version"
  docker buildx imagetools inspect --raw "$target" |
    jq -e '[.manifests[].platform | select(.os=="linux") | .architecture] | sort == ["amd64","arm64"]'
  for arch in amd64 arm64; do
    docker pull --platform "linux/$arch" "$target"
  done
  digest=$(docker buildx imagetools inspect "$target" --format '{{.Manifest.Digest}}')
  [[ "$digest" =~ ^sha256:[a-f0-9]{64}$ ]] || exit 1
  echo "$service=ghcr.io/$repo/$service@$digest" >> "$GITHUB_OUTPUT"
done
