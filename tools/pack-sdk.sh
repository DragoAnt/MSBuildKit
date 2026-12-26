#!/bin/sh
# Builds one of the two packages and prints its path. The SDK, <out>/DragoAnt.Build.Sdk.<version>.nupkg: generated from
# sdk.yml like any copy (da-sdk generate), with the template beside it, so it is the content da-sdk generates copies from.
# Its README is the repository's with the relative links made absolute, pinned to the commit, so they resolve on nuget.org,
# and its global.json pin naming the packed version. With --tool the tool, <out>/DragoAnt.Build.Sdk.Tool.<version>.nupkg.
# Build metadata (+...) is left out of the file names as NuGet does.
# Usage: sh tools/pack-sdk.sh <version> [out-dir] [--tool]
set -eu

id=DragoAnt.Build.Sdk
for a in "$@"; do shift; if [ "$a" = --tool ]; then id=DragoAnt.Build.Sdk.Tool; else set -- "$@" "$a"; fi; done
[ $# -ge 1 ] || { echo "usage: sh tools/pack-sdk.sh <version> [out-dir] [--tool]" >&2; exit 1; }
version="${1#v}"
here=$(cd "$(dirname "$0")/.." && pwd)
out="${2:-$here/dist}"
mkdir -p "$out"
out=$(cd "$out" && pwd)
nupkg="$out/$id.${version%%+*}.nupkg"
rm -f "$nupkg"

if [ "$id" = DragoAnt.Build.Sdk.Tool ]; then
  dotnet pack "$here/tool/$id/$id.csproj" -nologo -c Release "-p:Version=$version" -o "$out" >&2
else
  work=$(mktemp -d)
  trap 'rm -rf "$work"' EXIT INT TERM
  # In a folder of its own, so Sdk/ is written there and not into the checkout.
  mkdir -p "$work/docs/reference"
  cp -R "$here/company" "$here/template" "$here/sdk.yml" "$here/migration.yml" "$here/LICENSE" "$work/"
  cp "$here/docs/reference/properties.md" "$work/docs/reference/"
  . "$here/template/kit-names"
  ref=$(git -C "$here" rev-parse HEAD 2> /dev/null || echo main)
  pin="\"$id\": \"${version%%+*}\""
  sed -e "s#](\./#]($kit_repository/blob/$ref/#g" -e "s#\"$id\": \"[^\"]*\"#$pin#" "$here/README.md" > "$work/README.md"
  grep -qF "$pin" "$work/README.md" || { echo "pack-sdk: README.md pins no version of $id" >&2; exit 1; }
  ! grep -q '](\./' "$work/README.md" || { echo "pack-sdk: README.md keeps a relative link" >&2; exit 1; }
  conf=$work/sdk.yml; nout=$out
  ! command -v cygpath > /dev/null 2>&1 || { conf=$(cygpath -m "$conf"); nout=$(cygpath -m "$out"); }
  sh "$here/tools/da-sdk.sh" generate "$conf" >&2
  RepositoryUrl=$kit_repository sh "$here/tools/da-sdk.sh" pack "$conf" "$version" --out "$nout" > /dev/null
fi
[ -f "$nupkg" ] || { echo "pack-sdk: no package produced" >&2; exit 1; }
echo "$nupkg"
