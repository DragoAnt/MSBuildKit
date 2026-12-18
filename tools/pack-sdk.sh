#!/bin/sh
# Builds the MSBuild SDK package of the kit: <out>/DragoAnt.MSBuildKit.Sdk.<version>.nupkg, build metadata
# (+...) left out of the file name as NuGet does. The package README is the repository's README.md with its
# relative links made absolute, pinned to the commit, so they resolve on nuget.org.
# Usage: sh tools/pack-sdk.sh <version> [out-dir]
set -eu

[ $# -ge 1 ] || { echo "usage: sh tools/pack-sdk.sh <version> [out-dir]" >&2; exit 1; }
version="${1#v}"
here=$(cd "$(dirname "$0")/.." && pwd)
out="${2:-$here/dist}"
mkdir -p "$out"
out=$(cd "$out" && pwd)
nupkg="$out/DragoAnt.MSBuildKit.Sdk.${version%%+*}.nupkg"

obj=$(mktemp -d)
trap 'rm -rf "$obj"' EXIT INT TERM
repo=$(sed -n 's:.*<RepositoryUrl>\(.*\)</RepositoryUrl>.*:\1:p' "$here/sdk/DragoAnt.MSBuildKit.Sdk.csproj" | head -n 1)
ref=$(git -C "$here" rev-parse HEAD 2> /dev/null || echo main)
mkdir -p "$obj/readme"
sed "s#](\./#]($repo/blob/$ref/#g" "$here/README.md" > "$obj/readme/README.md"
! grep -q '](\./' "$obj/readme/README.md" || { echo "pack-sdk: README.md keeps a relative link" >&2; exit 1; }
readme=$obj/readme/README.md
! command -v cygpath > /dev/null 2>&1 || readme=$(cygpath -m "$readme")
rm -f "$nupkg"
dotnet pack "$here/sdk/DragoAnt.MSBuildKit.Sdk.csproj" -nologo -c Release "-p:Version=$version" -o "$out" \
  "-p:BaseIntermediateOutputPath=$obj/obj/" "-p:BaseOutputPath=$obj/bin/" "-p:SdkPackageReadme=$readme" >&2
[ -f "$nupkg" ] || { echo "pack-sdk: no package produced" >&2; exit 1; }
echo "$nupkg"
