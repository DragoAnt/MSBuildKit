#!/bin/sh
# Builds the kit's packages: the MSBuild SDK, generated from sdk.yml like any copy (da-sdk generate), and the
# da-sdk tool, at one version: <out>/DragoAnt.Build.Sdk.<version>.nupkg and
# <out>/DragoAnt.Build.Sdk.Tool.<version>.nupkg, build metadata (+...) left out of the file names as NuGet does.
# The SDK's package README is the repository's README.md with its relative links made absolute, pinned to the
# commit, so they resolve on nuget.org, and its global.json pin naming the packed version. Prints the SDK package's
# path; --tool also packs the tool and prints its path.
# Usage: sh tools/pack-sdk.sh <version> [out-dir] [--tool]
set -eu

tool=0
for a in "$@"; do shift; if [ "$a" = --tool ]; then tool=1; else set -- "$@" "$a"; fi; done
[ $# -ge 1 ] || { echo "usage: sh tools/pack-sdk.sh <version> [out-dir] [--tool]" >&2; exit 1; }
version="${1#v}"
here=$(cd "$(dirname "$0")/.." && pwd)
out="${2:-$here/dist}"
mkdir -p "$out"
out=$(cd "$out" && pwd)
id=$(tr -d '\r' < "$here/sdk.yml" | awk '$1 == "prefix:" && !d { print $2 ".Sdk"; d = 1 }')
nupkg="$out/$id.${version%%+*}.nupkg"

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT INT TERM
# The configuration in a folder of its own, so gen/ is written there and not into the checkout.
cp "$here/sdk.yml" "$work/sdk.yml"
cp -R "$here/company" "$work/company"
repo=$(tr -d '\r' < "$here/sdk.yml" | awk '$1 == "package-url:" && !d { print $2; d = 1 }')
ref=$(git -C "$here" rev-parse HEAD 2> /dev/null || echo main)
pin="\"$id\": \"${version%%+*}\""
sed -e "s#](\./#]($repo/blob/$ref/#g" -e "s#\"$id\": \"[^\"]*\"#$pin#" "$here/README.md" > "$work/README.md"
grep -qF "$pin" "$work/README.md" || { echo "pack-sdk: README.md pins no version of $id" >&2; exit 1; }
! grep -q '](\./' "$work/README.md" || { echo "pack-sdk: README.md keeps a relative link" >&2; exit 1; }
conf=$work/sdk.yml
! command -v cygpath > /dev/null 2>&1 || conf=$(cygpath -m "$conf")
sh "$here/tools/da-sdk.sh" generate "$conf" >&2
rm -f "$nupkg"
nout=$out
! command -v cygpath > /dev/null 2>&1 || nout=$(cygpath -m "$out")
sh "$here/tools/da-sdk.sh" pack "$conf" "$version" --out "$nout" > /dev/null
[ -f "$nupkg" ] || { echo "pack-sdk: no SDK package produced" >&2; exit 1; }
echo "$nupkg"
if [ "$tool" -eq 1 ]; then
  tnupkg="$out/DragoAnt.Build.Sdk.Tool.${version%%+*}.nupkg"
  rm -f "$tnupkg"
  dotnet pack "$here/tool/DragoAnt.Build.Sdk.Tool/DragoAnt.Build.Sdk.Tool.csproj" -nologo -c Release "-p:Version=$version" -o "$out" >&2
  [ -f "$tnupkg" ] || { echo "pack-sdk: no tool package produced" >&2; exit 1; }
  echo "$tnupkg"
fi
