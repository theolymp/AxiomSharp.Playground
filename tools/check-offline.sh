#!/usr/bin/env bash
# Verifies the offline pieces of a published playground: bash tools/check-offline.sh <publish-dir>/wwwroot
# (dotnet publish src/AxiomPlayground.Web -c Release -o out; then: bash tools/check-offline.sh out/wwwroot)
set -euo pipefail
root="${1:?usage: check-offline.sh <wwwroot of the published playground>}"
manifest="$root/service-worker-assets.js"
fail() { echo "check-offline: $*" >&2; exit 1; }

[ -f "$manifest" ] || fail "no service-worker-assets.js in $root"
version=$(sed -n 's/.*"version": *"\([^"]*\)".*/\1/p' "$manifest" | head -1)
[ -n "$version" ] || fail "the manifest has no version"

# the shipped worker is the published one (offline cache, versioned), not the development stub
grep -q "offline-cache-" "$root/service-worker.js" || fail "service-worker.js is not the published worker"
grep -q "Manifest version: $version" "$root/service-worker.js" || fail "service-worker.js does not carry the manifest version $version"
grep -q "service-worker.js" "$root/index.html" || fail "index.html does not register the service worker"

urls=$(sed -n 's/.*"url": *"\([^"]*\)".*/\1/p' "$manifest")
for must in index.html '_framework/dotnet\.js\|_framework/dotnet\.[a-z0-9]*\.js' 'AxiomPlayground\.Web\.[a-z0-9]*\.wasm' 'AxiomSharp\.Core\.[a-z0-9]*\.wasm' 'lib/katex/katex\.min\.js' 'js/editor\.js'; do
  grep -q "$must" <<< "$urls" || fail "the manifest lists nothing for $must"
done
count=0
while IFS= read -r u; do
  [ -f "$root/$u" ] || fail "listed but missing in the build output: $u"
  count=$((count + 1))
done <<< "$urls"
# the engine worker (publish copies it to worker/ and lists its files in worker/assets.txt)
workers="$root/worker/assets.txt"
[ -f "$workers" ] || fail "no worker/assets.txt: the engine worker was not published"
[ -f "$root/worker/worker.js" ] || fail "no worker/worker.js"
wcount=0
while IFS= read -r u; do
  [ -z "$u" ] && continue
  [ -f "$root/$u" ] || fail "worker file listed but missing: $u"
  wcount=$((wcount + 1))
done < "$workers"
grep -q "_framework/dotnet.js" "$workers" || fail "the worker list has no _framework/dotnet.js"
echo "check-offline: ok, manifest version $version, $count assets, $wcount worker files"
