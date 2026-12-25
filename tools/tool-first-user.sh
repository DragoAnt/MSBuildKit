#!/bin/sh
# The packed tool, used as a repository uses it, in a .NET home and package folder of its own: it generates the
# kit's configuration and verifies the packed SDK package, then generates the sample company copy and runs the
# script lines of the CI job it wrote. At a version that is not 0.0.0-* the tool is a released one: generate then
# writes the tool manifest, and generate --check refuses a gen/ whose recorded tool content differs.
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
cp "$here/sdk.conf" "$here/README.md" .; cp -R "$here/company" company
dotnet new tool-manifest > /dev/null
dotnet tool install DragoAnt.Build.Sdk.Gen --version "$version" --add-source "$feed"
dotnet tool run da-sdk-gen generate sdk.conf || fail "the packed tool does not generate the kit's configuration"
dotnet tool run da-sdk-gen verify "$feed/DragoAnt.Build.Sdk.$version.nupkg" --config sdk.conf --expect-version "$version" \
  || fail "the packed tool does not verify the kit's own SDK package"
[ "$(find . -name dotnet-tools.json | wc -l)" -eq 1 ] || fail "generate wrote a second tool manifest beside the one dotnet new tool-manifest made"

mkdir "$work/copy"; cd "$work/copy"
cp "$here/samples/CompanyCopy/sdk.conf" .; cp -R "$here/samples/CompanyCopy/company" company
printf '<configuration>\n  <packageSources>\n    <add key="packed" value="%s" />\n  </packageSources>\n</configuration>\n' "$feed" > nuget.config
dotnet tool install DragoAnt.Build.Sdk.Gen --version "$version" --add-source "$feed" --tool-path "$(native "$work/tools")" > /dev/null
"$work/tools/da-sdk-gen" generate sdk.conf || fail "the packed tool does not generate the sample copy"
case "$version" in
  0.0.0*)
    [ ! -e .config/dotnet-tools.json ] || fail "a local build of the tool wrote itself into the tool manifest"
    dotnet new tool-manifest > /dev/null
    dotnet tool install DragoAnt.Build.Sdk.Gen --version "$version" --add-source "$feed" > /dev/null
    dotnet tool run da-sdk-gen generate sdk.conf ;;
  *)
    grep "\"version\": \"$version\"" .config/dotnet-tools.json > /dev/null || fail "generate did not write the tool at $version into .config/dotnet-tools.json" ;;
esac

awk '/^  script:/ { on = 1; next } on && !/^    - / { exit } on { sub(/^    - /, ""); print }' gen/ci/gitlab-ci.yml > "$work/job.sh"
[ "$(wc -l < "$work/job.sh")" -eq 4 ] || { cat gen/ci/gitlab-ci.yml; fail "the generated job does not restore, check, pack and verify"; }
CI_PIPELINE_IID=1 sh -eu "$work/job.sh" || fail "the generated CI job fails on a fresh copy"

case "$version" in 0.0.0*) exit 0 ;; esac
sed '/"tool"/,/}/s/"sha256": "[0-9a-f]*"/"sha256": "0000000000000000000000000000000000000000000000000000000000000000"/' gen/GENERATED.json > "$work/generated.json"
cp "$work/generated.json" gen/GENERATED.json
! "$work/tools/da-sdk-gen" generate sdk.conf --check > "$work/check.log" 2>&1 || fail "--check accepts a gen/ written by another build of the tool's version"
grep "whose content differs from this one" "$work/check.log" > /dev/null || { cat "$work/check.log"; fail "--check does not name the tool mismatch"; }
echo "tool-first-user: the released paths hold at $version: manifest written, generated job green, tool mismatch refused"
