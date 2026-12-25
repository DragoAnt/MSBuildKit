#!/bin/sh
# The packed tool, used as a repository uses it, in a .NET home and package folder of its own: installed as a local
# tool it generates and tests the kit's configuration with the packed SDK package; installed by path it
# generates the sample company copy, and --check passes on it.
# Usage: sh tools/tool-first-user.sh <version> <folder with both packages>
set -eu

[ $# -eq 2 ] || { echo "usage: sh tools/tool-first-user.sh <version> <folder with both packages>" >&2; exit 1; }
here=$(cd "$(dirname "$0")/.." && pwd)
version=$1; dir=$(cd "$2" && pwd)
native() { if command -v cygpath > /dev/null 2>&1; then cygpath -m "$1"; else printf '%s\n' "$1"; fi; }
fail() { echo "tool-first-user: $1" >&2; exit 1; }
feed=$(native "$dir")
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT INT TERM
# The .NET home holds the resolver cache of local tools, which outlives the package folder it points into.
DOTNET_CLI_HOME=$(native "$work/home"); NUGET_PACKAGES=$(native "$work/packages"); DOTNET_NOLOGO=1
export DOTNET_CLI_HOME NUGET_PACKAGES DOTNET_NOLOGO
mkdir -p "$work/home"

mkdir "$work/kit"; cd "$work/kit"
cp "$here/sdk.yml" "$here/README.md" .; cp -R "$here/company" company
dotnet new tool-manifest > /dev/null
dotnet tool install DragoAnt.Build.Sdk.Gen --version "$version" --add-source "$feed"
dotnet tool run da-sdk-gen generate sdk.yml || fail "the packed tool does not generate the kit's configuration"
# The package has the checkout's README with absolute links, so its own copy is what the tool tests.
dotnet tool run da-sdk-gen test sdk.yml --package "$feed/DragoAnt.Build.Sdk.$version.nupkg" || fail "the kit's own SDK package fails the tool's test"

mkdir "$work/copy"; cd "$work/copy"
cp "$here/samples/CompanyCopy/sdk.yml" .; cp -R "$here/samples/CompanyCopy/company" company
dotnet tool install DragoAnt.Build.Sdk.Gen --version "$version" --add-source "$feed" --tool-path "$(native "$work/tools")" > /dev/null
"$work/tools/da-sdk-gen" generate sdk.yml || fail "the packed tool does not generate the sample copy"
"$work/tools/da-sdk-gen" generate sdk.yml --check || fail "--check fails on a fresh copy"
"$work/tools/da-sdk-gen" pack sdk.yml "$version" || fail "the packed tool does not pack the sample copy"
echo "tool-first-user: the packed tool generates, checks, packs and tests at $version"
