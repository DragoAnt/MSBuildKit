#!/bin/sh
# The steps of the kit's workflows (.github/workflows), one function each, so no workflow holds shell of its own.
# No pipe here closes before its writer ends (grep without -q, no head): a step runs under `set -o pipefail`.
# Usage: sh tools/ci.sh <step> [args...]
#   cells <event>                   the self-test cells for a GitHub event, as a JSON array (cells): a push or pull
#                                   request runs every SDK line on Linux and the newest on Windows, any other event
#                                   (a release, a manual run) every line on both; "packages" marks the newest line
#   sdk-install <major>             the SDK versions of a line, as a multi-line step output (versions)
#   shell-syntax                    sh -n on every script of tools/ and tests/
#   step-summary <major>            the self-test totals and the coverage summary into the step summary
#   tool-tests                      build the da-sdk tool and run its tests
#   check-packages <version> <dir>  the SDK package's files, type, readme links and pin, and the kit inside the tool
#   tool-first-user <version> <dir> use the packed tool from <dir> as a repository does (tools/tool-first-user.sh)
#   sample-manifest <out>           generate samples/CompanyCopy with the checkout and write the file hashes of its lock to <out>
#   same-manifests <a> <b>          fail unless the two manifests (two OSes) are byte for byte the same
#   release-version <tag> <pre>     the release tag as a version (step output version), or an error; <pre> is the
#                                   release's pre-release tick, true or false, which must agree with the tag's suffix
#   nuget-key                       fails when the publishing key ($NUGET_API_KEY) is not set
#   push-packages <version> <dir>   push the SDK and tool packages to nuget.org ($NUGET_API_KEY)
#   release-notes <version> <tag>   the changelog section as the release's notes, unless it has notes already;
#                                   a pre-release without a section of its own takes Unreleased
set -eu

here=$(cd "$(dirname "$0")/.." && pwd)
fail() { echo "::error::$*"; exit 1; }
out() { if [ -n "${GITHUB_OUTPUT:-}" ]; then printf '%s\n' "$1" >> "$GITHUB_OUTPUT"; else printf '%s\n' "$1"; fi; }

step=${1:-}; [ $# -gt 0 ] && shift
case "$step" in
  cells)
    lines=$(sh "$here/tools/sdk-lines.sh"); newest=$(sh "$here/tools/sdk-lines.sh" --newest); json=""
    for os in ubuntu-latest windows-latest; do
      for l in $lines; do
        case "$1/$os" in push/windows-*|pull_request/windows-*) [ "$l" = "$newest" ] || continue ;; esac
        packages=false; [ "$l" != "$newest" ] || packages=true
        json="$json${json:+,}{\"os\":\"$os\",\"sdk\":\"$l\",\"packages\":$packages}"
      done
    done
    out "cells=[$json]" ;;
  sdk-install)
    versions=$(sh "$here/tools/sdk-lines.sh" --install "$1")
    out 'versions<<EOF'; out "$versions"; out EOF ;;
  shell-syntax)
    for f in "$here"/tools/*.sh "$here"/tests/*.sh; do sh -n "$f"; done ;;
  step-summary)
    summary=${GITHUB_STEP_SUMMARY:-/dev/stdout}
    { echo "### SDK $1"; cat "$here/dist/selftest/summary.txt" 2> /dev/null || true; } >> "$summary"
    if [ -f "$here/dist/coverage/SummaryGithub.md" ]; then cat "$here/dist/coverage/SummaryGithub.md" >> "$summary"; fi ;;
  tool-tests)
    dotnet build "$here/tool/da-sdk.slnx" -nologo -c Release
    dotnet "$here/dist/tool/bin/DragoAnt.Build.Sdk.Tool.Tests/Release/net10.0/DragoAnt.Build.Sdk.Tool.Tests.dll" ;;
  check-packages)
    version=$1; dir=$2
    . "$here/tools/zip.sh"
    nupkg="$dir/DragoAnt.Build.Sdk.$version.nupkg"
    [ -f "$nupkg" ] || { ls -l "$dir"; fail "no $nupkg"; }
    zip_list "$nupkg" > "$dir/files.txt"
    for f in Sdk/Sdk.props Sdk/Sdk.targets Sdk/msbuild/DragoAnt.Build.Core/Core.props Sdk/res/package.icon.png; do
      grep -x "$f" "$dir/files.txt" > /dev/null || fail "the package lacks $f"
    done
    zip_cat "$nupkg" DragoAnt.Build.Sdk.nuspec > "$dir/nuspec.xml"
    grep '<packageType name="MSBuildSdk"' "$dir/nuspec.xml" > /dev/null || fail "the package type is not MSBuildSdk"
    zip_cat "$nupkg" README.md > "$dir/readme.md"
    ! grep '](\./' "$dir/readme.md" > /dev/null || fail "the package README has relative links"
    pins=$(grep -o '"DragoAnt\.Build\.Sdk": "[^"]*"' "$dir/readme.md" | sort -u)
    [ "$pins" = "\"DragoAnt.Build.Sdk\": \"$version\"" ] || fail "the package README pins ${pins:-no version}, not $version"
    zip_list "$dir/DragoAnt.Build.Sdk.Tool.$version.nupkg" > "$dir/tool-files.txt"
    grep 'tools/net10.0/any/kitroot/kit/kit.modules' "$dir/tool-files.txt" > /dev/null || fail "the tool package does not carry the kit" ;;
  tool-first-user) sh "$here/tools/tool-first-user.sh" "$1" "$2" || fail "the packed tool does not work as a repository uses it" ;;
  sample-manifest)
    out=$1
    work=$(mktemp -d); trap 'rm -rf "$work"' EXIT INT TERM
    cp "$here/samples/CompanyCopy/sdk.yml" "$work/"; cp -R "$here/samples/CompanyCopy/company" "$work/company"
    conf=$work/sdk.yml
    ! command -v cygpath > /dev/null 2>&1 || conf=$(cygpath -m "$conf")
    sh "$here/tools/da-sdk.sh" generate "$conf" > "$work/generate.log" 2>&1 || { cat "$work/generate.log"; fail "the sample copy does not generate"; }
    mkdir -p "$(dirname "$out")"; sed -n '/^files:/,$p' "$work/sdk.lock" > "$out"
    ! grep -q "$(printf '\r')" "$out" || fail "the sample manifest has CR line ends" ;;
  same-manifests)
    cmp "$1" "$2" > /dev/null || { diff "$1" "$2" || :; fail "gen/ of the sample differs between the OSes"; } ;;
  release-version)
    tag=$1; pre=$2; version=${tag#[vV]}
    case "$version" in *+*) fail "Release tag '$tag' has build metadata; NuGet drops '+...' from the package." ;; esac
    id='(0|[1-9][0-9]*|[0-9]*[A-Za-z-][0-9A-Za-z-]*)'
    printf '%s\n' "$version" | grep -E "^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(-$id(\.$id)*)?\$" > /dev/null \
      || fail "Release tag '$tag' is not a SemVer 2.0 version without build metadata (for example v1.2.0 or v1.2.0-beta.1)."
    case "$version" in 9999.*) fail "Release tag '$tag': 9999.x is the version of a developer machine and is never published." ;; esac
    case "$pre/$version" in
      true/*-*) ;;
      true/*) fail "The release is marked as a pre-release, but its tag '$tag' has no -suffix: untick 'Set as a pre-release', or tag it like $tag-beta.1." ;;
      false/*-*) fail "'$tag' is a pre-release version: tick 'Set as a pre-release' on the release." ;;
      false/*) ;;
      *) fail "release-version: the second argument is the release's pre-release tick, true or false, not '$pre'." ;;
    esac
    out "version=$version" ;;
  nuget-key)
    [ -n "${NUGET_API_KEY:-}" ] || fail "The secret NUGET_ORG_API_KEY is not set for this repository, so nothing could be published. Give the repository access to the organisation secret (organisation Settings > Secrets and variables > Actions), then re-run this workflow." ;;
  push-packages)
    for id in DragoAnt.Build.Sdk DragoAnt.Build.Sdk.Tool; do
      dotnet nuget push "$2/$id.$1.nupkg" --api-key "$NUGET_API_KEY" --source https://api.nuget.org/v3/index.json --skip-duplicate
    done ;;
  release-notes)
    version=$1; tag=$2
    body=$(gh release view "$tag" --json body --jq .body)
    if [ -n "$body" ]; then echo "The release already has notes; left as they are."; exit 0; fi
    mkdir -p "$here/dist"
    section=$version
    case "$version" in *-*) grep -F "## [$version]" "$here/CHANGELOG.md" > /dev/null || section=Unreleased ;; esac
    awk -v v="$section" 'index($0, "## [" v "]") == 1 { on = 1; next } on && /^## \[/ { on = 0 } on' "$here/CHANGELOG.md" > "$here/dist/release-notes.md"
    [ -s "$here/dist/release-notes.md" ] || fail "CHANGELOG.md has no '## [$section]' section."
    printf '\nPackage: https://www.nuget.org/packages/DragoAnt.Build.Sdk/%s\n' "$version" >> "$here/dist/release-notes.md"
    gh release edit "$tag" --notes-file "$here/dist/release-notes.md" ;;
  *) echo "usage: sh tools/ci.sh <step> [args...] (see the head of tools/ci.sh)" >&2; exit 2 ;;
esac
