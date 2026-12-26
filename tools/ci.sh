#!/bin/sh
# The steps of the kit's workflows (.github/workflows), one function each, so no workflow holds shell of its own.
# No pipe here closes before its writer ends (grep without -q, no head): a step runs under `set -o pipefail`.
# Usage: sh tools/ci.sh <step> [args...]
#   cells <event>                   the self-test cells for a GitHub event, as a JSON array (cells): a push or pull
#                                   request runs every SDK line on Linux and the newest on Windows, any other event
#                                   (a release, a manual run) every line on both; each line once per group of tests/suite.sh
#   sdk-install <major>             the SDK versions of a line, as a multi-line step output (versions)
#   shell-syntax                    sh -n on every script of tools/ and tests/
#   step-summary <major> <group>    the self-test totals and the coverage summary into the step summary
#   versions <run>                  the versions a CI run packs at, as step outputs: sdk, and tool, whose first part is the project's
#   pack <sdk> <tool> <dir>         pack both, the SDK at one version and the tool at the other
#   check-packages <sdk> <tool> <dir>
#                                   the SDK package's files, type, tag, readme links and pin, and the tool without the content
#   tool-first-user <sdk> <tool> <dir>
#                                   use the packed tool and content from <dir> as a repository does (tools/tool-first-user.sh)
#   sample-manifest <out>           generate samples/CompanyCopy with the checkout and write the file hashes of its lock to <out>
#   same-manifests <a> <b>          fail unless the two manifests (two OSes) are byte for byte the same
#   release-version <tag> <pre> <run>
#                                   what a release tag publishes, or an error: v11.0.0 the SDK, tool-v1.0.0 the tool, as step
#                                   outputs id and version, and the two versions to pack at (sdk, tool); <pre> is the
#                                   release's pre-release tick, true or false, which must agree with the tag's suffix
#   release-branch <ref>            fail unless the commit checked out is on it; only a pre-release may be tagged elsewhere
#   tested <commit> <default branch>
#                                   step output tested=true when CI has passed on exactly this commit
#   release-ready <id> <version> [<folder of packages>]
#                                   before anything is packed: the changelog has the release's section, and a tool the content
#                                   needs is on nuget.org
#   push-package <id> <version> <dir>
#                                   push it to nuget.org ($NUGET_API_KEY)
#   release-notes <id> <version> <tag>
#                                   the changelog section as the release's notes, unless it has notes already;
#                                   a pre-release without a section of its own takes Unreleased
set -eu

here=$(cd "$(dirname "$0")/.." && pwd)
fail() { echo "::error::$*"; exit 1; }
out() { if [ -n "${GITHUB_OUTPUT:-}" ]; then printf '%s\n' "$1" >> "$GITHUB_OUTPUT"; else printf '%s\n' "$1"; fi; }
# What the next release of the tool is: its project's version without the suffix.
tool_version() { sed -n 's#.*>\([0-9.]*\)-local</Version>.*#\1#p' "$here/tool/DragoAnt.Build.Sdk.Tool/DragoAnt.Build.Sdk.Tool.csproj"; }
# The changelog section of a release; a pre-release without one of its own takes Unreleased.
changelog_section() {
  case "$1" in *.Tool) heading="tool $2" ;; *) heading=$2 ;; esac
  section=$heading
  case "$2" in *-*) grep -F "## [$heading]" "$here/CHANGELOG.md" > /dev/null || section=Unreleased ;; esac
  text=$(awk -v v="$section" 'index($0, "## [" v "]") == 1 { on = 1; next } on && /^## \[/ { on = 0 } on' "$here/CHANGELOG.md")
  [ -n "$text" ] || fail "CHANGELOG.md has no '## [$section]' section." >&2
  printf '%s\n' "$text"
}

step=${1:-}; [ $# -gt 0 ] && shift
case "$step" in
  cells)
    lines=$(sh "$here/tools/sdk-lines.sh"); newest=$(sh "$here/tools/sdk-lines.sh" --newest); json=""; groups=$(sh "$here/tests/suite.sh" --groups)
    for os in ubuntu-latest windows-latest; do
      for l in $lines; do
        case "$1/$os" in push/windows-*|pull_request/windows-*) [ "$l" = "$newest" ] || continue ;; esac
        for g in $groups; do json="$json${json:+,}{\"os\":\"$os\",\"sdk\":\"$l\",\"group\":\"$g\"}"; done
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
    { echo "### SDK $1, $2"; cat "$here/dist/selftest/summary.txt" 2> /dev/null || true; } >> "$summary"
    if [ -f "$here/dist/coverage/SummaryGithub.md" ]; then cat "$here/dist/coverage/SummaryGithub.md" >> "$summary"; fi ;;
  versions) out "sdk=0.0.0-ci.$1"; out "tool=$(tool_version)-ci.$1" ;;
  pack) sh "$here/tools/pack-sdk.sh" "$1" "$3"; sh "$here/tools/pack-sdk.sh" "$2" "$3" --tool ;;
  check-packages)
    version=$1; dir=$3
    . "$here/tools/zip.sh"
    nupkg="$dir/DragoAnt.Build.Sdk.$version.nupkg"
    [ -f "$nupkg" ] || { ls -l "$dir"; fail "no $nupkg"; }
    zip_list "$nupkg" > "$dir/files.txt"
    for f in Sdk/Sdk.props Sdk/Sdk.targets Sdk/DragoAnt.Build.Core/Core.props company/owner.icon.png \
        template/kit.modules template/__N__.Core/Core.props sdk.yml migration.yml LICENSE docs/reference/properties.md; do
      grep -x "$f" "$dir/files.txt" > /dev/null || fail "the package lacks $f"
    done
    zip_cat "$nupkg" DragoAnt.Build.Sdk.nuspec > "$dir/nuspec.xml"
    grep '<packageType name="MSBuildSdk"' "$dir/nuspec.xml" > /dev/null || fail "the package type is not MSBuildSdk"
    grep "da-sdk-tool-$(tr -d '\r' < "$here/template/tool-version")[ <]" "$dir/nuspec.xml" > /dev/null || fail "the package has no tag da-sdk-tool-<version>"
    zip_cat "$nupkg" README.md > "$dir/readme.md"
    ! grep '](\./' "$dir/readme.md" > /dev/null || fail "the package README has relative links"
    pins=$(grep -o '"DragoAnt\.Build\.Sdk": "[^"]*"' "$dir/readme.md" | sort -u)
    [ "$pins" = "\"DragoAnt.Build.Sdk\": \"$version\"" ] || fail "the package README pins ${pins:-no version}, not $version"
    zip_list "$dir/DragoAnt.Build.Sdk.Tool.$2.nupkg" > "$dir/tool-files.txt"
    ! grep 'kit\.modules' "$dir/tool-files.txt" > /dev/null || fail "the tool package carries the content" ;;
  tool-first-user) sh "$here/tools/tool-first-user.sh" "$1" "$2" "$3" || fail "the packed tool does not work as a repository uses it" ;;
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
    cmp "$1" "$2" > /dev/null || { diff "$1" "$2" || :; fail "Sdk/ of the sample differs between the OSes"; } ;;
  release-version)
    tag=$1; pre=$2
    case "$tag" in tool-v*) id=DragoAnt.Build.Sdk.Tool; version=${tag#tool-v} ;; *) id=DragoAnt.Build.Sdk; version=${tag#[vV]} ;; esac
    case "$version" in *+*) fail "Release tag '$tag' has build metadata; NuGet drops '+...' from the package." ;; esac
    part='(0|[1-9][0-9]*|[0-9]*[A-Za-z-][0-9A-Za-z-]*)'
    printf '%s\n' "$version" | grep -E "^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(-$part(\.$part)*)?\$" > /dev/null \
      || fail "Release tag '$tag' is not a SemVer 2.0 version without build metadata (for example v1.2.0 or v1.2.0-beta.1)."
    case "$version" in 9999.*) fail "Release tag '$tag': 9999.x is the version of a developer machine and is never published." ;; esac
    case "$pre/$version" in
      true/*-*) ;;
      true/*) fail "The release is marked as a pre-release, but its tag '$tag' has no -suffix: untick 'Set as a pre-release', or tag it like $tag-beta.1." ;;
      false/*-*) fail "'$tag' is a pre-release version: tick 'Set as a pre-release' on the release." ;;
      false/*) ;;
      *) fail "release-version: the second argument is the release's pre-release tick, true or false, not '$pre'." ;;
    esac
    if [ "$id" = DragoAnt.Build.Sdk ]; then
      newest=$(sh "$here/tools/sdk-lines.sh" --newest)
      [ "${version%%.*}" = "$newest" ] || fail "Release tag '$tag': the SDK's major version is the newest .NET SDK line, $newest (tools/sdk-lines); a tag of the tool is tool-v<version>."
      sdk=$version; tool=$(tool_version)-ci.$3
    else
      [ "${version%%-*}" = "$(tool_version)" ] || fail "Release tag '$tag': the tool's project says $(tool_version); change its Version first."
      sdk=0.0.0-ci.$3; tool=$version
    fi
    out "id=$id"; out "version=$version"; out "sdk=$sdk"; out "tool=$tool" ;;
  release-branch)
    git merge-base --is-ancestor HEAD "$1" || fail "the commit of the tag is not on ${1#refs/remotes/origin/}; only a pre-release may be tagged elsewhere." ;;
  tested)
    # A pull request's run tests its merge with the default branch: the same files only while that branch is behind the commit.
    runs=0
    if git merge-base --is-ancestor "$2" "$1"; then
      runs=$(gh api "repos/$GITHUB_REPOSITORY/actions/workflows/ci.yml/runs?head_sha=$1&status=success&per_page=1" --jq .total_count)
    fi
    if [ "$runs" -gt 0 ]; then echo "CI passed on $1"; out "tested=true"; else echo "no finished CI run of $1: the self-test runs"; out "tested=false"; fi ;;
  release-ready)
    changelog_section "$1" "$2" > /dev/null
    case "$1" in *.Tool) ;; *) sh "$here/tools/compat.sh" needs "$2" ${3:+"$3"} || fail "no tool for this content" ;; esac ;;
  push-package) dotnet nuget push "$3/$1.$2.nupkg" --api-key "$NUGET_API_KEY" --source https://api.nuget.org/v3/index.json --skip-duplicate ;;
  release-notes)
    id=$1; version=$2; tag=$3
    body=$(gh release view "$tag" --json body --jq .body)
    if [ -n "$body" ]; then echo "The release already has notes; left as they are."; exit 0; fi
    mkdir -p "$here/dist"
    changelog_section "$id" "$version" > "$here/dist/release-notes.md"
    printf '\nPackage: https://www.nuget.org/packages/%s/%s\n' "$id" "$version" >> "$here/dist/release-notes.md"
    gh release edit "$tag" --notes-file "$here/dist/release-notes.md" ;;
  *) echo "usage: sh tools/ci.sh <step> [args...] (see the head of tools/ci.sh)" >&2; exit 2 ;;
esac
