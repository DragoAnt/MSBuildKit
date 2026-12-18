#!/bin/sh
# Renames the kit's property and code names in a repository that uses the kit, from one pair of prefixes to
# another: by default from the names before 11.0.0 to the kit's (tools/kit-names); between the kit's and a
# copy's (tools/rebrand-sdk.sh) to switch a repository between them. Usage: see usage() or docs/company-modes.md.
set -eu

usage() {
  cat >&2 <<'EOF'
usage: sh tools/rename-consumer.sh --repo <path> [--dry-run]
         [--from-property-prefix <Name_>] [--from-code-prefix <CODE>]
         [--to-property-prefix <Name_>] [--to-code-prefix <CODE>]
         [--from-sdk <Id> --to-sdk <Id>]

  --repo        the repository to rename in; .git, bin and obj are never read or written
  --dry-run     print every change and write nothing
  --from-*      the prefixes to rename (default: the names before 11.0.0, in tools/kit-names)
  --to-*        the prefixes to rename to (default: the kit's, in tools/kit-names)
  --from-sdk, --to-sdk   an SDK package id to replace in global.json, Sdk="..." and <Sdk Name="...">

Prints each change as file:line: old -> new. A file that ships inside a package (under build/,
buildTransitive/ or buildMultiTargeting/, or packed there by a project) is reported and left alone.
Exit status: 0 done, 3 done except such files, 1 a usage error. A second run finds nothing to do.
EOF
  exit 1
}
die() { echo "rename-consumer: $*" >&2; exit 1; }

here=$(cd "$(dirname "$0")/.." && pwd)
. "$here/tools/kit-names"
repo="" dry=0 fp=$retired_property_prefix fc=$retired_code_prefix tp=$kit_property_prefix tc=$kit_code_prefix fsdk="" tsdk=""
while [ $# -gt 0 ]; do
  case "$1" in
    --dry-run) dry=1; shift; continue ;;
    -h|--help) usage ;;
    --repo|--from-property-prefix|--from-code-prefix|--to-property-prefix|--to-code-prefix|--from-sdk|--to-sdk)
      [ $# -ge 2 ] || die "$1 needs a value" ;;
    *) die "unknown argument '$1' (see --help)" ;;
  esac
  case "$1" in
    --repo) repo=$2 ;;
    --from-property-prefix) fp=$2 ;;
    --from-code-prefix) fc=$2 ;;
    --to-property-prefix) tp=$2 ;;
    --to-code-prefix) tc=$2 ;;
    --from-sdk) fsdk=$2 ;;
    --to-sdk) tsdk=$2 ;;
  esac
  shift 2
done
[ -n "$repo" ] || die "--repo is required (see --help)"
[ -d "$repo" ] || die "--repo '$repo': no such folder"
matches() { printf '%s\n' "$2" | grep -Eq "$1"; }
for v in "$fp" "$tp"; do matches '^[A-Za-z][A-Za-z0-9_]*_$' "$v" || die "property prefix '$v': a letter, then letters, digits or '_', ending with '_'"; done
for v in "$fc" "$tc"; do matches '^[A-Z][A-Z0-9]*$' "$v" || die "code prefix '$v': upper-case letters and digits, starting with a letter"; done
[ -z "$fsdk$tsdk" ] || { [ -n "$fsdk" ] && [ -n "$tsdk" ] && [ "$fsdk" != "$tsdk" ]; } || die "--from-sdk and --to-sdk go together and differ"
for v in "$fsdk" "$tsdk"; do [ -z "$v" ] || matches '^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z0-9_]+)*$' "$v" || die "SDK id '$v': letters, digits, '_' and '.' only"; done
[ "$fp" != "$tp" ] || [ "$fc" != "$tc" ] || [ -n "$fsdk" ] || die "the prefixes to rename from and to are the same"
case "$tp" in "$fp"?*) die "--to-property-prefix '$tp' starts with '$fp'; a second run would rename it again" ;; esac
case "$tc" in "$fc"?*) die "--to-code-prefix '$tc' starts with '$fc'; a second run would rename it again" ;; esac
[ "$fp" != "$tp" ] || { fp="" tp=""; }
[ "$fc" != "$tc" ] || { fc="" tc=""; }

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT INT TERM
cd "$repo"

# Names that carry the property prefix without its '_' (a target or a function), read from the kit.
ks=${kit_property_prefix%_}
fs=${fp%_}
find "$here/kit/msbuild" -type f -exec grep -ohE "[A-Za-z-]+$ks[A-Z][A-Za-z0-9]*" {} + 2> /dev/null \
  | awk -v s="$ks" '{ i = index($0, s); suf = substr($0, i + length(s)); if (suf ~ /[a-z]/) print substr($0, 1, i - 1) "\t" suf }' \
  | LC_ALL=C sort -u > "$work/bare"

find . \( -name .git -o -name bin -o -name obj \) -prune -o -type f -print | sed 's|^\./||' | LC_ALL=C sort > "$work/all"
{ [ -z "$fp" ] || printf '%s\n' "$fs"; [ -z "$fc" ] || printf '%s\n' "$fc" "$(printf '%s' "$fc" | tr '[:upper:]' '[:lower:]')"
  [ -z "$fsdk" ] || printf '%s\n' "$fsdk"; } > "$work/needles"
tr '\n' '\0' < "$work/all" | xargs -0 grep -IlF -f "$work/needles" 2> /dev/null > "$work/files" || true

# Files that ship inside a package: a build folder by path, or packed into one by a project file.
grep -E '(^|/)(build|buildTransitive|buildMultiTargeting)/' "$work/all" > "$work/review" || true
grep -E '\.(csproj|fsproj|vbproj|props|targets|proj)$' "$work/all" | while IFS= read -r p; do
  awk -v dir="$(dirname "$p")" '
    { b = b " " $0 }
    END {
      while (match(b, /<[A-Za-z]+[^>]*PackagePath="(build|buildTransitive|buildMultiTargeting)[\/\\]?[^"]*"[^>]*>/)) {
        el = substr(b, RSTART, RLENGTH); b = substr(b, RSTART + RLENGTH)
        if (!match(el, /[[:space:]]Include="[^"]*"/)) continue
        inc = substr(el, RSTART + 10, RLENGTH - 11); gsub(/\$\(MSBuildThisFileDirectory\)/, "", inc); gsub(/\\/, "/", inc)
        n = split(inc, part, ";")
        for (i = 1; i <= n; i++) { f = part[i]; if (f == "") continue; w = index(f, "*"); if (w) print "P\t" norm(dir "/" substr(f, 1, w - 1)); else print "F\t" norm(dir "/" f) }
      }
    }
    function norm(p,   a, n, i, k, s, o) {
      n = split(p, a, "/"); k = 0
      for (i = 1; i <= n; i++) { if (a[i] == "" || a[i] == ".") continue; if (a[i] == "..") { if (k > 0) k--; continue } s[++k] = a[i] }
      o = ""; for (i = 1; i <= k; i++) o = o (i > 1 ? "/" : "") s[i]
      return o (p ~ /\/$/ && o != "" ? "/" : "")
    }' "$p"
done > "$work/packed"
awk -F'\t' 'FILENAME == ARGV[1] { if ($1 == "F") exact[$2] = 1; else pre[++n] = $2; next }
  { if ($0 in exact) { print; next } for (i = 1; i <= n; i++) if (index($0, pre[i]) == 1) { print; next } }' "$work/packed" "$work/all" >> "$work/review"
LC_ALL=C sort -u -o "$work/review" "$work/review"

if [ -s "$work/files" ]; then
  mkdir "$work/out"
  tr '\n' '\0' < "$work/files" | xargs -0 wc -c > "$work/sizes"
  LC_ALL=C awk -v BINMODE=3 -v fp="$fp" -v tp="$tp" -v fc="$fc" -v tc="$tc" -v fsdk="$fsdk" -v tsdk="$tsdk" -v bare="$work/bare" -v review="$work/review" \
    -v list="$work/files" -v sizes="$work/sizes" -v out="$work/out" -f "$here/tools/rename.awk" < /dev/null > "$work/result"
else
  : > "$work/result"
fi
awk -F'\t' '$1 == "C" { print $2 ($3 == "review" ? " (review: ships in a package, not changed)" : "") }' "$work/result"
changes=$(grep -c '^C	' "$work/result" || true)
held=$(grep -c '	review$' "$work/result" || true)
files=$(grep -c '^W	' "$work/result" || true)
if [ "$dry" -eq 0 ]; then grep '^W	' "$work/result" | while IFS='	' read -r _ n f; do cat "$work/out/$n" > "$f"; done; fi
echo "rename-consumer: $((changes - held)) change(s) in $files file(s)$([ "$dry" -eq 0 ] || echo ' (dry run: nothing written)'); $held in files that ship in a package, left for review"
[ "$held" -eq 0 ] || exit 3
