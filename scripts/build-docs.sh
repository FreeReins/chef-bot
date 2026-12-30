#!/usr/bin/env bash
# Builds the documentation (docs/, mkdocs.yml) into site/ without downloading anything, so a build can't fail because
# another site is down. The scripts Zensical would fetch from unpkg.com are kept in scripts/docs-assets/, in the form
# its privacy plugin caches them. The build fails when it needs one that isn't there, so the pull request that needs it
# fails, not the release after it.
#
#   scripts/build-docs.sh             the website; SITE_URL= builds /help, SITE_URL= OFFLINE=true the zip to read offline
#   scripts/build-docs.sh --refresh   downloads scripts/docs-assets/ again, after a Zensical update needs other files
#
# Needs docs/requirements.txt installed, with zensical on the PATH.
set -euo pipefail
cd "$(dirname "$0")/.."

assets=scripts/docs-assets
cache=.cache/plugin/privacy

if [[ "${1:-}" == "--refresh" ]]; then
  rm -rf .cache site
  # The offline build needs every file the others do, and one more for its search.
  SITE_URL='' OFFLINE=true zensical build --strict
  rm -rf "$assets"
  cp -R "$cache" "$assets"
  echo "Updated $assets."
  exit
fi

rm -rf .cache site
mkdir -p "$cache"
cp -R "$assets/." "$cache/"

log=$(mktemp)
trap 'rm -f "$log"' EXIT
status=0
zensical build --strict 2>&1 | tee "$log" || status=$?
if grep -q 'Downloading external file' "$log"; then
  echo "The documentation needs a file that isn't in $assets (see \"Downloading\" above)." >&2
  echo "Run scripts/build-docs.sh --refresh and commit the result, or remove the outside file from the page." >&2
  exit 1
fi
exit "$status"
