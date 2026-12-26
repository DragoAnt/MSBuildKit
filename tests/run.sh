#!/bin/sh
# Kit self-test: runs tests/suite.sh, the whole suite, once for every .NET SDK line in tools/sdk-lines, each in
# its own dist/selftest/sdk<major>/ with that SDK selected by global.json, then prints the totals per line.
# Every supported line must be installed; --sdk <major> (repeatable) restricts the run to the named lines, --group to one group of the suite's parts.
# Restores into folders of its own and shares third-party packages between runs (tests/nuget-isolation.sh).
# Usage: sh tests/run.sh [--sdk <major>]... [--group <name>] [--skip-tests] [--no-nuget-fallback]
set -eu

here=$(cd "$(dirname "$0")/.." && pwd)
sl_self="$here/tools/sdk-lines.sh"; . "$sl_self"
usage="usage: sh tests/run.sh [--sdk <major>]... [--group <name>] [--skip-tests] [--no-nuget-fallback]"
sdk_all=$(sdk_lines)
selected=""
pass_on=""
while [ $# -gt 0 ]; do
  case "$1" in
    --sdk)
      [ $# -ge 2 ] || { echo "$usage" >&2; exit 1; }
      case " $sdk_all " in *" $2 "*) ;; *) echo "self-test: --sdk $2 is not a supported .NET SDK line; tools/sdk-lines lists: $sdk_all" >&2; exit 1 ;; esac
      case " $selected " in *" $2 "*) ;; *) selected="${selected:+$selected }$2" ;; esac
      shift ;;
    --group) [ $# -ge 2 ] || { echo "$usage" >&2; exit 1; }; pass_on="$pass_on $1 $2"; shift ;;
    --skip-tests|--no-nuget-fallback) pass_on="$pass_on $1" ;;
    *) echo "$usage" >&2; exit 1 ;;
  esac
  shift
done
lines=${selected:-$sdk_all}

installed=$(dotnet --list-sdks | tr -d '\r' | sed -n 's/^\([0-9][0-9]*\)\..*/\1/p' | sort -u | tr '\n' ' ')
missing=""
for l in $lines; do case " $installed" in *" $l "*) ;; *) missing="${missing:+$missing }$l" ;; esac; done
if [ -n "$missing" ]; then
  echo "self-test: the .NET SDK $missing is not installed, but tools/sdk-lines makes it a supported line (installed: ${installed% })."
  echo "Install it (https://dotnet.microsoft.com/download/dotnet/$missing.0), or restrict the run to the installed lines, for example: sh tests/run.sh --sdk ${sdk_all##* }"
  exit 1
fi

rm -rf "$here/dist/selftest"; mkdir -p "$here/dist/selftest"
summary="$here/dist/selftest/summary.txt"; : > "$summary"
status=0
for l in $lines; do
  log="$here/dist/selftest/sdk$l.log"
  echo "== .NET SDK $l: sh tests/suite.sh --sdk $l$pass_on"
  t0=$(date +%s)
  # shellcheck disable=SC2086
  if sh "$here/tests/suite.sh" --sdk "$l"$pass_on > "$log" 2>&1; then rc=0; else rc=$?; fi
  t=$(( $(date +%s) - t0 ))
  cat "$log"
  p=$(grep -c '^PASS ' "$log" || true); f=$(grep -c '^FAIL ' "$log" || true); n=$(grep -c '^N/A ' "$log" || true)
  [ "$rc" -eq 0 ] && [ "$f" -eq 0 ] || status=1
  [ "$rc" -eq 0 ] || [ "$f" -gt 0 ] || f="the suite stopped (exit $rc)"
  printf 'SDK %s: %s passed, %s failed, %s not applicable, %dm %02ds\n' "$l" "$p" "$f" "$n" $((t / 60)) $((t % 60)) >> "$summary"
done

echo
echo "self-test totals:"
cat "$summary"
for l in $lines; do sed -n "s#^N/A   #  SDK $l, not applicable: #p" "$here/dist/selftest/sdk$l.log"; done
if [ "$lines" != "$sdk_all" ]; then echo "self-test: restricted to SDK $lines; tools/sdk-lines lists $sdk_all"; fi
if [ "$status" -eq 0 ]; then echo "self-test: all checks passed on SDK $lines"; else echo "self-test: failures (see the FAIL lines and dist/selftest/sdk<major>.log)"; exit 1; fi
