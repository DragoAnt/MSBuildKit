#!/bin/sh
# Renames the kit's own sources to the prefixes in tools/kit-names: edit a value there, then run this.
# Usage: sh tools/rename-kit.sh [--dry-run]
# Reads the prefixes the kit has now from the Core part, renames every tracked text file, and keeps the
# history as written: released changelog sections and the "(formerly ...)" lists of the code reference,
# where each renamed code adds its previous spelling.
set -eu

dry=0
case "${1:-}" in --dry-run) dry=1 ;; "") ;; *) echo "usage: sh tools/rename-kit.sh [--dry-run]" >&2; exit 1 ;; esac
here=$(cd "$(dirname "$0")/.." && pwd)
. "$here/tools/kit-names"
cd "$here"

probe=kit/msbuild/DragoAnt.MSBuildKit.Core/required.sdk.targets
now_pp=$(sed -n 's#.*<\([A-Za-z][A-Za-z0-9_]*_\)MinimumNetSdk Condition=.*#\1#p' "$probe" | head -n 1)
now_cp=$(sed -n 's#.*Code="\([A-Z][A-Z0-9]*\)CORE004".*#\1#p' "$probe" | head -n 1)
[ -n "$now_pp" ] && [ -n "$now_cp" ] || { echo "rename-kit: cannot read the current prefixes from $probe" >&2; exit 1; }

overlap() { printf '%s\n%s\n' "$1" "$2" | awk 'NR == 1 { a = tolower($0) } NR == 2 { b = tolower($0); exit !(index(a, b) || index(b, a)) }'; }
for v in "$kit_property_prefix:$retired_property_prefix" "$kit_code_prefix:$retired_code_prefix"; do
  ! overlap "${v%%:*}" "${v#*:}" || { echo "rename-kit: '${v%%:*}' and the retired '${v#*:}' must not contain each other" >&2; exit 1; }
done
fp="" tp="" fc="" tc=""
if [ "$now_pp" != "$kit_property_prefix" ]; then
  ! overlap "$now_pp" "$kit_property_prefix" || { echo "rename-kit: '$now_pp' and '$kit_property_prefix' must not contain each other" >&2; exit 1; }
  fp=$now_pp tp=$kit_property_prefix
fi
if [ "$now_cp" != "$kit_code_prefix" ]; then
  ! overlap "$now_cp" "$kit_code_prefix" || { echo "rename-kit: '$now_cp' and '$kit_code_prefix' must not contain each other" >&2; exit 1; }
  fc=$now_cp tc=$kit_code_prefix
fi
[ -n "$fp$fc" ] || { echo "rename-kit: the kit already uses $kit_property_prefix and $kit_code_prefix"; exit 0; }

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT INT TERM
{ [ -z "$fp" ] || printf '%s\n' "${fp%_}"; [ -z "$fc" ] || printf '%s\n' "$fc" "$(printf '%s' "$fc" | tr '[:upper:]' '[:lower:]')"; } > "$work/needles"
git ls-files -co --exclude-standard | grep -v '^tools/kit-names$' | tr '\n' '\0' | xargs -0 grep -IlF -f "$work/needles" > "$work/files" 2> /dev/null || true
[ -s "$work/files" ] || { echo "rename-kit: nothing to rename"; exit 0; }
mkdir "$work/out"
tr '\n' '\0' < "$work/files" | xargs -0 wc -c > "$work/sizes"
LC_ALL=C awk -v BINMODE=3 -v kit=1 -v fp="$fp" -v tp="$tp" -v fc="$fc" -v tc="$tc" -v list="$work/files" -v sizes="$work/sizes" -v out="$work/out" \
  -f "$here/tools/rename.awk" < /dev/null > "$work/result"
grep '^C	' "$work/result" | cut -f2-
echo "rename-kit: $(grep -c '^C	' "$work/result" || true) change(s) in $(grep -c '^W	' "$work/result" || true) file(s): ${fp:-$now_pp} -> ${tp:-$now_pp}, ${fc:-$now_cp} -> ${tc:-$now_cp}"
[ "$dry" -eq 0 ] || exit 0
grep '^W	' "$work/result" | while IFS='	' read -r _ n f; do cat "$work/out/$n" > "$f"; done
git ls-files | grep -E "${fp:+${fp%_}}${fp:+|}${fc:-@@}" | while IFS= read -r f; do
  echo "rename-kit: the file name $f carries an old prefix; rename it by hand" >&2
done
