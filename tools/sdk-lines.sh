#!/bin/sh
# Reads tools/sdk-lines, the .NET SDK lines the kit supports.
# Usage: sh tools/sdk-lines.sh [--oldest | --newest | --json | --install <major>]
#   no option   the lines, one per line, oldest first
#   --json      the lines as a JSON array of strings, for a GitHub Actions matrix
#   --install   the setup-dotnet versions a self-test on that line needs, one per line: the SDK itself, an SDK
#               of every runtime the sample's frameworks up to it need, and on the oldest line the SDK below it
#               for the unsupported-SDK check
# Sourced, it defines sdk_lines (the lines, space-separated) and sdk_tfms_upto <major> <tfm;tfm...>, which
# keeps the netX.Y frameworks with X up to <major> and every other framework.
set -eu

sl_root=$(cd "$(dirname "${sl_self:-$0}")/.." && pwd)

sdk_lines() {
  sed -e 's/#.*//' -e 's/[[:space:]]//g' "$sl_root/tools/sdk-lines" | grep -v '^$' | tr '\n' ' ' | sed 's/ $//'
}

sdk_tfms_upto() {
  printf '%s\n' "$2" | tr ';' '\n' | awk -v max="$1" '
    /^net[0-9]+\.[0-9]+$/ { m = substr($0, 4); sub(/\..*/, "", m); if (m + 0 > max + 0) next }
    NF { out = out (out == "" ? "" : ";") $0 } END { print out }'
}

sl_main() {
  sl_all=$(sdk_lines)
  for sl_l in $sl_all; do
    case "$sl_l" in *[!0-9]*) echo "sdk-lines: '$sl_l' in tools/sdk-lines is not a major version" >&2; exit 2 ;; esac
  done
  [ -n "$sl_all" ] || { echo "sdk-lines: tools/sdk-lines lists no SDK line" >&2; exit 2; }
  case "${1:-}" in
    "") printf '%s\n' $sl_all ;;
    --oldest) printf '%s\n' "${sl_all%% *}" ;;
    --newest) printf '%s\n' "${sl_all##* }" ;;
    --json) printf '%s\n' "$sl_all" | awk '{ s = "["; for (i = 1; i <= NF; i++) s = s (i > 1 ? "," : "") "\"" $i "\""; print s "]" }' ;;
    --install)
      [ $# -ge 2 ] || { echo "sdk-lines: --install needs a major version" >&2; exit 2; }
      case " $sl_all " in *" $2 "*) ;; *) echo "sdk-lines: $2 is not a supported line ($sl_all)" >&2; exit 2 ;; esac
      sl_tfms=$(sed -n 's#.*<TargetFrameworks>\(.*\)</TargetFrameworks>.*#\1#p' "$sl_root/samples/MinimalLibrary/Directory.Build.props")
      { sdk_tfms_upto "$2" "$sl_tfms" | tr ';' '\n' | sed -n 's/^net\([0-9]*\)\..*/\1/p'
        echo "$2"
        [ "$2" != "${sl_all%% *}" ] || echo $(( $2 - 1 ))
      } | sort -n -u | sed 's/$/.0.x/' ;;
    *) echo "usage: sh tools/sdk-lines.sh [--oldest | --newest | --json | --install <major>]" >&2; exit 2 ;;
  esac
}

case "${sl_self:-$0}" in *sdk-lines.sh) [ -n "${sl_self:-}" ] || sl_main "$@" ;; esac
