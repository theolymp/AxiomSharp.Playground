#!/usr/bin/env bash
# Verifies the addresses and the offline pieces of a published playground: bash tools/check-offline.sh <publish-dir>/wwwroot
# (dotnet publish src/AxiomPlayground.Web -c Release -o out; then: bash tools/check-offline.sh out/wwwroot)
set -euo pipefail
root="${1:?usage: check-offline.sh <wwwroot of the published playground>}"
manifest="$root/service-worker-assets.js"
fail() { echo "check-offline: $*" >&2; exit 1; }
hash_of() { sha256sum "$root/$1" | cut -c1-10; }

[ -f "$manifest" ] || fail "no service-worker-assets.js in $root"
version=$(sed -n 's/.*"version": *"\([^"]*\)".*/\1/p' "$manifest" | head -1)
[ -n "$version" ] || fail "the manifest has no version"

# the shipped worker is the published one, not the development stub
grep -q "axiom-playground" "$root/service-worker.js" || fail "service-worker.js is not the published worker"
grep -q "Manifest version: $version" "$root/service-worker.js" || fail "service-worker.js does not carry the manifest version $version"
grep -q "name=\"axiom-version\" content=\"$version\"" "$root/index.html" || fail "index.html belongs to another version"
grep -q "service-worker.js" "$root/index.html" || fail "index.html does not register the service worker"

urls=$(sed -n 's/.*"url": *"\([^"]*\)".*/\1/p' "$manifest")
for must in '_framework/dotnet\.[a-f0-9]\{10\}\.js' '_framework/dotnet\.engine\.[a-f0-9]\{10\}\.js' \
    'AxiomPlayground\.Web\.[a-z0-9]*\.wasm' 'AxiomPlayground\.Worker\.[a-z0-9]*\.wasm' 'AxiomSharp\.Core\.[a-z0-9]*\.wasm' \
    'lib/katex/katex\.min\.js?v=' 'js/editor\.js?v=' '^worker/worker\.js?v=' '^worker/docs/index\.json?v='; do
  grep -q "$must" <<< "$urls" || fail "the manifest lists nothing for $must"
done
count=0
while IFS= read -r u; do
  file="${u%%\?*}"
  [ -f "$root/$file" ] || fail "listed but missing in the build output: $u"
  if [[ "$u" == *'?v='* ]]; then
    [ "${u##*=}" = "$(hash_of "$file")" ] || fail "the address of $file has another hash than its content"
  elif ! [[ "$file" =~ \.[a-z0-9]{10}\.[a-z]+$ ]]; then
    fail "an address without a content hash: $u"
  fi
  count=$((count + 1))
done <<< "$urls"
# the style sheets and scripts of index.html all have a hash
if grep -oE '<(script|link)[^>]* (src|href)="[^"]*"' "$root/index.html" | grep -v '?v=' ; then
  fail "index.html asks for a file without a content hash"
fi
[ ! -e "$root/worker/_framework" ] || fail "the engine has a second _framework folder"
echo "check-offline: ok, manifest version $version, $count addresses"
