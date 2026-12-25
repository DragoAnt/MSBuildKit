#!/bin/sh
# Builds the kit's packages: the MSBuild SDK, generated from sdk.conf like any copy (da-sdk-gen generate), and the
# da-sdk-gen tool, at one version: <out>/DragoAnt.Build.Sdk.<version>.nupkg and
# <out>/DragoAnt.Build.Sdk.Gen.<version>.nupkg, build metadata (+...) left out of the file names as NuGet does.
# The SDK's package README is the repository's README.md with its relative links made absolute, pinned to the
# commit, so they resolve on nuget.org. Prints the SDK package's path; --tool also packs the tool and prints its path.
# Usage: sh tools/pack-sdk.sh <version> [out-dir] [--tool]
set -eu

tool=0
case " $* " in *" --tool "*) tool=1 ;; esac
set -- $(printf '%s\n' "$@" | grep -v '^--tool$' || :)
[ $# -ge 1 ] || { echo "usage: sh tools/pack-sdk.sh <version> [out-dir] [--tool]" >&2; exit 1; }
version="${1#v}"
here=$(cd "$(dirname "$0")/.." && pwd)
out="${2:-$here/dist}"
mkdir -p "$out"
out=$(cd "$out" && pwd)
id=$(tr -d '\r' < "$here/sdk.conf" | awk '$1 == "prefix" && !d { print $2 ".Sdk"; d = 1 }')
nupkg="$out/$id.${version%%+*}.nupkg"

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT INT TERM
# The configuration in a folder of its own, so gen/ is written there and not into the checkout.
cp "$here/sdk.conf" "$work/sdk.conf"
cp -R "$here/company" "$work/company"
repo=$(sed -n 's:^package-url[[:space:]]*\([^[:space:]]*\).*:\1:p' "$here/sdk.conf" | sed -n '1,1p')
ref=$(git -C "$here" rev-parse HEAD 2> /dev/null || echo main)
sed "s#](\./#]($repo/blob/$ref/#g" "$here/README.md" > "$work/README.md"
! grep -q '](\./' "$work/README.md" || { echo "pack-sdk: README.md keeps a relative link" >&2; exit 1; }
conf=$work/sdk.conf
! command -v cygpath > /dev/null 2>&1 || conf=$(cygpath -m "$conf")
sh "$here/tools/da-sdk-gen.sh" generate "$conf" >&2
rm -f "$nupkg"
sh "$work/gen/pack.sh" "$version" "$out" > /dev/null
[ -f "$nupkg" ] || { echo "pack-sdk: no SDK package produced" >&2; exit 1; }
echo "$nupkg"
if [ "$tool" -eq 1 ]; then
  tnupkg="$out/DragoAnt.Build.Sdk.Gen.${version%%+*}.nupkg"
  rm -f "$tnupkg"
  dotnet pack "$here/tool/DragoAnt.Build.Sdk.Gen/DragoAnt.Build.Sdk.Gen.csproj" -nologo -c Release "-p:Version=$version" -o "$out" >&2
  [ -f "$tnupkg" ] || { echo "pack-sdk: no tool package produced" >&2; exit 1; }
  echo "$tnupkg"
fi
