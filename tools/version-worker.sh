#!/usr/bin/env bash
# Gives the published engine worker a folder name with a content hash and writes the name into index.html and
# service-worker.js: bash tools/version-worker.sh <publish-dir>/wwwroot (called by the publish of AxiomPlayground.Web).
# With a fixed name a new page could start the previous engine from the HTTP cache or from the offline cache.
set -euo pipefail
root="${1:?usage: version-worker.sh <wwwroot of the published playground>}"
cd "$root"
rm -rf worker-*
hash=$(find worker -type f ! -name assets.txt -print0 | LC_ALL=C sort -z | xargs -0 sha256sum | sha256sum | cut -c1-12)
folder="worker-$hash"
mv worker "$folder"
sed -i "s#^worker/#$folder/#" "$folder/assets.txt"
sed -i "s#\(name=\"engine-worker\" content=\"\)[^\"]*#\1$folder#" index.html
sed -i "s#const engineWorker = '[^']*'#const engineWorker = '$folder'#" service-worker.js
# compressed copies of the changed files would still name the old folder
rm -f index.html.br index.html.gz service-worker.js.br service-worker.js.gz
