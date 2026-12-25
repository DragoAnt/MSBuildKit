#!/bin/sh
# What tool and content promise each other (CONTRIBUTING.md, "The tool and the content"), checked against what is published:
#   tool      the last published tool generates from this checkout the files this checkout's tool generates, for the kit's
#             own copy, the sample and tests/fixtures/LargeCopy; else template/tool-version has to be higher than that tool
#   content   this checkout's tool generates from the last published content of every major the Sdk/ its package holds
# Only releases count, a tool from 1.0 on and a content with a template/tool-version. None yet: it says so and passes.
# Usage: sh tools/compat.sh tool|content [<folder of packages>]   (default: nuget.org)
set -eu

here=$(cd "$(dirname "$0")/.." && pwd)
feed=${2:-}
. "$here/tools/zip.sh"
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT INT TERM
native() { if command -v cygpath > /dev/null 2>&1; then cygpath -m "$1"; else printf '%s\n' "$1"; fi; }
nuget=https://api.nuget.org/v3-flatcontainer

# releases <id>: its released versions from 1.0 on, oldest first.
releases() {
  if [ -n "$feed" ]; then ls "$feed" | sed -n "s/^$1\.\([0-9]*\.[0-9]*\.[0-9]*\)\.nupkg\$/\1/p"
  else curl -fsSL "$nuget/$(printf '%s' "$1" | tr '[:upper:]' '[:lower:]')/index.json" | tr ',' '\n' | sed -n 's/.*"\([0-9]*\.[0-9]*\.[0-9]*\)".*/\1/p'; fi |
    grep -v '^0\.' | sort -t. -k1,1n -k2,2n -k3,3n || true
}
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

case "${1:-}" in
  tool)
    old=$(releases DragoAnt.Build.Sdk.Tool | tail -n 1)
    [ -n "$old" ] || { echo "compat tool: no tool from 1.0 on is released yet"; exit 0; }
    needs=$(tr -d '\r' < "$here/template/tool-version")
    if [ "$(printf '%s\n' "$needs.0" "$old" | sort -t. -k1,1n -k2,2n -k3,3n | tail -n 1)" != "$old" ]; then
      echo "compat tool: this content needs the tool $needs, newer than the released $old"; exit 0
    fi
    unpack DragoAnt.Build.Sdk.Tool "$old" "$work/tool"
    dll=$(native "$(find "$work/tool" -name da-sdk.dll | sed -n 1p)")
    differ=""
    for c in own:. sample:samples/CompanyCopy large:tests/fixtures/LargeCopy; do
      name=${c%%:*}
      copy "$here/${c#*:}" "$work/$name/old"; copy "$here/${c#*:}" "$work/$name/new"
      sh "$here/tools/da-sdk.sh" generate "$(native "$work/$name/new/sdk.yml")" > "$work/log" 2>&1 || { cat "$work/log"; exit 1; }
      dotnet "$dll" generate "$(native "$work/$name/old/sdk.yml")" --kit "$(native "$here")" > "$work/log" 2>&1 || { cat "$work/log"; differ="$differ $name"; continue; }
      rm -f "$work/$name"/*/sdk.lock
      diff -r "$work/$name/old" "$work/$name/new" || differ="$differ $name"
    done
    [ -z "$differ" ] || { echo "compat tool: the released tool $old and this one generate other files from this content ($(echo $differ)): put the next minor version of the tool, or the next major one, into template/tool-version and the tool's project" >&2; exit 1; }
    echo "compat tool: the released tool $old generates the same files from this content" ;;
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
      mkdir "$work/sdk-$v"; cp -R "$work/copy-$v"/gen/Sdk.* "$work/copy-$v"/gen/*/ "$work/sdk-$v/"
      diff -r "$work/$v/Sdk" "$work/sdk-$v" || bad=1
    done
    [ -n "$seen" ] || { echo "compat content: no content with a template/tool-version is released yet"; exit 0; }
    [ "$bad" -eq 0 ] || { echo "compat content: this tool does not generate what the released contents hold ($(echo $seen)); it has to read every older content" >&2; exit 1; }
    echo "compat content: this tool generates the Sdk/ of the released$seen" ;;
  *) echo "usage: sh tools/compat.sh tool|content [<folder of packages>]" >&2; exit 2 ;;
esac
