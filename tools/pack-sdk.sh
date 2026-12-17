#!/bin/sh
# Builds the MSBuild SDK package of the kit: <out>/DragoAnt.MSBuildKit.Sdk.<version>.nupkg.
# Usage: sh tools/pack-sdk.sh <version> [out-dir]
set -eu

[ $# -ge 1 ] || { echo "usage: sh tools/pack-sdk.sh <version> [out-dir]" >&2; exit 1; }
version="${1#v}"
here=$(cd "$(dirname "$0")/.." && pwd)
out="${2:-$here/dist}"
mkdir -p "$out"
out=$(cd "$out" && pwd)

obj=$(mktemp -d)
trap 'rm -rf "$obj"' EXIT INT TERM
rm -f "$out/DragoAnt.MSBuildKit.Sdk.$version.nupkg"
dotnet pack "$here/sdk/DragoAnt.MSBuildKit.Sdk.csproj" -nologo -c Release "-p:Version=$version" -o "$out" \
  "-p:BaseIntermediateOutputPath=$obj/obj/" "-p:BaseOutputPath=$obj/bin/" >&2
[ -f "$out/DragoAnt.MSBuildKit.Sdk.$version.nupkg" ] || { echo "pack-sdk: no package produced" >&2; exit 1; }
echo "$out/DragoAnt.MSBuildKit.Sdk.$version.nupkg"
