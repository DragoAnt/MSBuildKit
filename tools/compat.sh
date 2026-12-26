#!/bin/sh
# What tool and content promise each other (CONTRIBUTING.md, "The tool and the content"), checked against what is published:
#   tool      the oldest released tool this content's template/tool-version admits and the newest one generate from this
#             checkout the files this checkout's tool generates, for the kit's own copy, the sample and
#             tests/fixtures/LargeCopy; else template/tool-version has to be higher than that tool
#   content   this checkout's tool generates from the last published content of every major the Sdk/ its package holds
#   needs     a tool this checkout's content needs is published, a prerelease only for a prerelease of the content
# Only releases count, a tool from 1.0 on and a content with a template/tool-version. None yet: it says so and passes.
# Usage: sh tools/compat.sh tool|content [<folder of packages>]   (default: nuget.org)
#        sh tools/compat.sh needs <version of the content> [<folder of packages>]
set -eu

here=$(cd "$(dirname "$0")/.." && pwd)
mode=${1:-}; content=""
[ "$mode" != needs ] || { content=${2:?compat needs: name the version of the content}; shift; }
feed=${2:-}
. "$here/tools/zip.sh"
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT INT TERM
native() { if command -v cygpath > /dev/null 2>&1; then cygpath -m "$1"; else printf '%s\n' "$1"; fi; }
nuget=https://api.nuget.org/v3-flatcontainer

needs=$(tr -d '\r' < "$here/template/tool-version")

# versions <id>: every published version. Only a 404 says there is none; nuget.org out of reach is a failure.
versions() {
  if [ -n "$feed" ]; then
    [ -d "$feed" ] || { echo "compat: no folder $feed" >&2; return 1; }
    ls "$feed" | sed -n "s/^$1\.\([0-9].*\)\.nupkg\$/\1/p"
    return
  fi
  ve_url="$nuget/$(printf '%s' "$1" | tr '[:upper:]' '[:lower:]')/index.json"
  ve_code=$(curl -sSL --retry 3 -o "$work/index.json" -w '%{http_code}' "$ve_url") || ve_code="no answer"
  case "$ve_code" in
    404) return ;;
    200) if grep '"versions"' "$work/index.json" > /dev/null; then tr ',' '\n' < "$work/index.json" | sed -n 's/.*"\([0-9][^"]*\)".*/\1/p'; return; fi ;;
  esac
  echo "compat: $ve_url cannot be read ($ve_code)" >&2; return 1
}
# releases <id>: its released versions from 1.0 on, oldest first.
releases() { re_all=$(versions "$1") || return 1; printf '%s\n' "$re_all" | grep -E '^[1-9][0-9]*\.[0-9]+\.[0-9]+$' | sort -t. -k1,1n -k2,2n -k3,3n || true; }
# admitted: the tool versions of the input that read this checkout's content.
admitted() { awk -F'[.-]' -v needs="$needs" 'BEGIN { split(needs, n, ".") } NF > 2 && ($1 + 0 > n[1] + 0 || $1 + 0 == n[1] + 0 && $2 + 0 >= n[2] + 0)'; }
# unpack <id> <version> <dir>
unpack() {
  if [ -n "$feed" ]; then up_file="$feed/$1.$2.nupkg"
  else
    up_id=$(printf '%s' "$1" | tr '[:upper:]' '[:lower:]'); up_file="$work/$up_id.$2.nupkg"
    curl -fsSL "$nuget/$up_id/$2/$up_id.$2.nupkg" -o "$up_file"
  fi
  zip_extract "$up_file" "$3"
}
# copy <configuration's folder> <dir>: the configuration, its readme and its company files.
copy() { mkdir -p "$2"; cp "$1/sdk.yml" "$2/"; [ ! -f "$1/README.md" ] || cp "$1/README.md" "$2/"; cp -R "$1/company" "$2/company"; }

case "$mode" in
  tool)
    released=$(releases DragoAnt.Build.Sdk.Tool)
    [ -n "$released" ] || { echo "compat tool: no tool from 1.0 on is released yet"; exit 0; }
    olds=$(printf '%s\n' "$released" | admitted | sed -n '1p;$p' | uniq)
    [ -n "$olds" ] || { echo "compat tool: this content needs the tool $needs, newer than the released $(printf '%s\n' "$released" | tail -n 1)"; exit 0; }
    for c in own:. sample:samples/CompanyCopy large:tests/fixtures/LargeCopy; do
      copy "$here/${c#*:}" "$work/${c%%:*}/new"
      sh "$here/tools/da-sdk.sh" generate "$(native "$work/${c%%:*}/new/sdk.yml")" > "$work/log" 2>&1 || { cat "$work/log"; exit 1; }
      rm -f "$work/${c%%:*}/new/sdk.lock"
    done
    differ=""
    for old in $olds; do
      unpack DragoAnt.Build.Sdk.Tool "$old" "$work/tool-$old"
      dll=$(native "$(find "$work/tool-$old" -name da-sdk.dll | sed -n 1p)")
      for c in own:. sample:samples/CompanyCopy large:tests/fixtures/LargeCopy; do
        name=${c%%:*}
        copy "$here/${c#*:}" "$work/$name/$old"
        dotnet "$dll" generate "$(native "$work/$name/$old/sdk.yml")" --kit "$(native "$here")" > "$work/log" 2>&1 || { cat "$work/log"; differ="$differ, $old: $name"; continue; }
        rm -f "$work/$name/$old/sdk.lock"
        diff -r "$work/$name/$old" "$work/$name/new" || differ="$differ, $old: $name"
      done
    done
    [ -z "$differ" ] || { echo "compat tool: a released tool and this one generate other files from this content (${differ#, }): put the next minor version of the tool, or the next major one, into template/tool-version and the tool's project" >&2; exit 1; }
    echo "compat tool: the released $(echo $olds) generates the same files from this content" ;;
  needs)
    published=$(versions DragoAnt.Build.Sdk.Tool)
    # The betas that still had the SDK's version carry a content of their own and read no other.
    published=$(printf '%s\n' "$published" | grep -v '^11\.0\.0-beta\.[1-4]$' || true)
    case "$content" in *-*) kind="" ;; *) kind="released "; published=$(printf '%s\n' "$published" | grep -v -e - || true) ;; esac
    tool=$(printf '%s\n' "$published" | admitted | tail -n 1)
    [ -n "$tool" ] || { echo "compat needs: DragoAnt.Build.Sdk $content needs a ${kind}tool $needs or later, and none is published: publish the tool first (tag tool-v...)" >&2; exit 1; }
    echo "compat needs: DragoAnt.Build.Sdk $content finds the tool $tool" ;;
  content)
    bad=0; seen=""
    all=$(releases DragoAnt.Build.Sdk)
    for major in $(printf '%s\n' "$all" | cut -d. -f1 | uniq); do
      v=$(printf '%s\n' "$all" | grep "^$major\." | tail -n 1)
      unpack DragoAnt.Build.Sdk "$v" "$work/$v"
      [ -f "$work/$v/template/tool-version" ] || continue
      seen="$seen $v"
      copy "$work/$v" "$work/copy-$v"
      sh "$here/tools/da-sdk.sh" generate "$(native "$work/copy-$v/sdk.yml")" --kit "$(native "$work/$v")" > "$work/log" 2>&1 || { cat "$work/log"; bad=1; continue; }
      mkdir "$work/sdk-$v"; cp -R "$work/copy-$v"/Sdk/Sdk.* "$work/copy-$v"/Sdk/*/ "$work/sdk-$v/"; rm -r "$work/sdk-$v/docs"
      diff -r "$work/$v/Sdk" "$work/sdk-$v" || bad=1
    done
    [ -n "$seen" ] || { echo "compat content: no content with a template/tool-version is released yet"; exit 0; }
    [ "$bad" -eq 0 ] || { echo "compat content: this tool does not generate what the released contents hold ($(echo $seen)); it has to read every older content" >&2; exit 1; }
    echo "compat content: this tool generates the Sdk/ of the released$seen" ;;
  *) echo "usage: sh tools/compat.sh tool|content [<folder of packages>] | needs <version> [<folder of packages>]" >&2; exit 2 ;;
esac
