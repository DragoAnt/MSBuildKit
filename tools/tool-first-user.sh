#!/bin/sh
# The two packages, used as a company's repository uses them, in a .NET home and package folder of its own: the tool,
# installed as a local tool, finds the content through the repository's nuget.config. It tests the kit's own configuration
# with the SDK package, and generates, checks and packs the sample company copy.
# Usage: sh tools/tool-first-user.sh <SDK version> <tool version> <folder with both packages>
set -eu

[ $# -eq 3 ] || { echo "usage: sh tools/tool-first-user.sh <SDK version> <tool version> <folder with both packages>" >&2; exit 1; }
here=$(cd "$(dirname "$0")/.." && pwd)
sdk=$1; tool=$2; dir=$(cd "$3" && pwd)
native() { if command -v cygpath > /dev/null 2>&1; then cygpath -m "$1"; else printf '%s\n' "$1"; fi; }
fail() { echo "tool-first-user: $1" >&2; exit 1; }
feed=$(native "$dir")
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT INT TERM
# The .NET home holds the resolver cache of local tools, which outlives the package folder it points into.
DOTNET_CLI_HOME=$(native "$work/home"); NUGET_PACKAGES=$(native "$work/packages"); DOTNET_NOLOGO=1
export DOTNET_CLI_HOME NUGET_PACKAGES DOTNET_NOLOGO
mkdir -p "$work/home" "$work/repo/own" "$work/repo/copy"; cd "$work/repo"
printf '<configuration>\n  <packageSources>\n    <clear />\n    <add key="packages" value="%s" />\n  </packageSources>\n</configuration>\n' "$feed" > nuget.config
dotnet new tool-manifest > /dev/null
dotnet tool install DragoAnt.Build.Sdk.Tool --version "$tool"

{ echo "sdk: $sdk"; cat "$here/sdk.yml"; } > own/sdk.yml; mkdir -p own/docs/reference; cp -R "$here/README.md" "$here/LICENSE" "$here/migration.yml" "$here/company" "$here/template" own/
cp "$here/docs/reference/properties.md" own/docs/reference/
dotnet tool run da-sdk generate own/sdk.yml || fail "the packed tool does not generate the kit's configuration"
# The package has the checkout's README with absolute links, so its own copy is what the tool tests.
dotnet tool run da-sdk test own/sdk.yml --package "$feed/DragoAnt.Build.Sdk.$sdk.nupkg" || fail "the kit's own SDK package fails the tool's test"

sed "s/^sdk: .*/sdk: $sdk/" "$here/samples/CompanyCopy/sdk.yml" > copy/sdk.yml; cp -R "$here/samples/CompanyCopy/company" copy/company
dotnet tool run da-sdk generate copy/sdk.yml || fail "the packed tool does not generate the sample copy"
dotnet tool run da-sdk generate copy/sdk.yml --check || fail "--check fails on a fresh copy"
dotnet tool run da-sdk pack copy/sdk.yml 1.0.0 || fail "the packed tool does not pack the sample copy"
echo "tool-first-user: the tool $tool generates, checks, packs and tests with the content $sdk"
