#!/bin/sh
# Runs da-sdk-gen (tool/DragoAnt.Build.Sdk.Gen) from this checkout, on the kit of this checkout: builds it into
# dist/tool (tool/Directory.Build.props) when a source of it is newer than the build or one was added or deleted, then runs it with --kit <this checkout> unless the
# arguments name another kit. Usage: sh tools/da-sdk-gen.sh <command> [args...]   (see sh tools/da-sdk-gen.sh --help)
set -eu

here=$(cd "$(dirname "$0")/.." && pwd)
out="$here/dist/tool"
dll="$out/bin/DragoAnt.Build.Sdk.Gen/Release/net10.0/da-sdk-gen.dll"
src="$here/tool/DragoAnt.Build.Sdk.Gen"
if [ ! -f "$dll" ] || [ -n "$(find "$src" "$here/tool/Directory.Build.props" -newer "$dll" \( -name '*.cs' -o -name '*.csproj' -o -name '*.props' -o -type d \) -print | sed -n '1,1p')" ]; then
  mkdir -p "$out"
  dotnet build "$src/DragoAnt.Build.Sdk.Gen.csproj" -nologo -c Release > "$out/build.log" 2>&1 \
    || { cat "$out/build.log" >&2; echo "da-sdk-gen: the tool did not build (see $out/build.log)" >&2; exit 1; }
fi
kit=""
case " $* " in *" --kit "*|*" --help "*|*" --version "*) ;; *) [ $# -eq 0 ] || kit=$here ;; esac
root=$here
! command -v cygpath > /dev/null 2>&1 || { dll=$(cygpath -m "$dll"); root=$(cygpath -m "$here"); }
if [ -n "$kit" ]; then exec dotnet "$dll" "$@" --kit "$root"; else exec dotnet "$dll" "$@"; fi
