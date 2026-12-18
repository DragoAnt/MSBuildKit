#!/bin/sh
# Writes an independent copy of the kit's MSBuild SDK package project under your own names.
# Usage: see usage() below or docs/rebrand-sdk.md.
set -eu

usage() {
  cat >&2 <<'EOF'
usage: sh tools/rebrand-sdk.sh --out <dir> --package-id <Id> --prefix <Prefix>
         --manufacturer <name> --full-manufacturer <name>
         [--property-prefix <Name_>] [--code-prefix <CODE>] [--help-url <url>]
         [--without <Part>]... [--icon <file.png>] [--omit-notice] [--force]

  --out                the project folder; the tool writes <out>/gen/ and creates <out>/local/local.props once
  --package-id         the SDK package id, e.g. Contoso.Build.Sdk
  --prefix             replaces the part-folder prefix, e.g. Contoso.Build
  --manufacturer       default ManufacturerName (Authors); --full-manufacturer: FullManufacturerName
  --property-prefix    replaces the property prefix (default: unchanged)
  --code-prefix        replaces the warning/error code prefix (default: unchanged)
  --help-url           base URL the code help links point at (default: none)
  --without            leaves a part out; repeat for more
  --icon               a 128x128 PNG for the default package icon (default: the kit's)
  --omit-notice        leave out the licence notice (THIRD-PARTY-NOTICES.txt); the MIT licence requires it
                       in every copy unless the copyright holder granted otherwise, which the tool cannot check
  --force              regenerate gen/ even if files in it were changed
EOF
  exit 1
}
die() { echo "rebrand-sdk: $*" >&2; exit 1; }
cannot() { echo "rebrand-sdk: cannot rename mechanically: $*" >&2; exit 2; }

here=$(cd "$(dirname "$0")/.." && pwd)
[ -f "$here/tools/kit-names" ] || die "run the copy of this script inside a kit checkout"
. "$here/tools/kit-names"
old_ns=DragoAnt.MSBuildKit
old_owner=DragoAnt
old_pp=$kit_property_prefix
old_cp=$kit_code_prefix
out="" id="" prefix="" mfr="" fullmfr="" pp=$old_pp cp=$old_cp helpurl="" icon="" without="" force=0 omit_notice=0
while [ $# -gt 0 ]; do
  case "$1" in
    --force) force=1; shift; continue ;;
    --omit-notice) omit_notice=1; shift; continue ;;
    -h|--help) usage ;;
    --out|--package-id|--prefix|--manufacturer|--full-manufacturer|--property-prefix|--code-prefix|--help-url|--without|--icon)
      [ $# -ge 2 ] || die "$1 needs a value" ;;
    *) die "unknown argument '$1' (see --help)" ;;
  esac
  case "$1" in
    --out) out=$2 ;;
    --package-id) id=$2 ;;
    --prefix) prefix=$2 ;;
    --manufacturer) mfr=$2 ;;
    --full-manufacturer) fullmfr=$2 ;;
    --property-prefix) pp=$2 ;;
    --code-prefix) cp=$2 ;;
    --help-url) helpurl=$2 ;;
    --without) without="$without $2" ;;
    --icon) icon=$2 ;;
  esac
  shift 2
done

for req in out:"$out" package-id:"$id" prefix:"$prefix" manufacturer:"$mfr" full-manufacturer:"$fullmfr"; do
  [ -n "${req#*:}" ] || die "--${req%%:*} is required (see --help)"
done
matches() { printf '%s\n' "$2" | grep -Eq "$1"; }
matches '^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z0-9_]+)*$' "$id" || die "--package-id '$id': letters, digits, '_' and '.' only"
matches '^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z0-9_]+)*$' "$prefix" || die "--prefix '$prefix': letters, digits, '_' and '.' only"
for v in "$mfr" "$fullmfr"; do
  matches '^[A-Za-z0-9][A-Za-z0-9 .,()-]*$' "$v" || die "manufacturer '$v': letters, digits, spaces and . , ( ) - only"
done
matches '^[A-Za-z][A-Za-z0-9_]*_$' "$pp" || die "--property-prefix '$pp': a letter, then letters, digits or '_', ending with '_'"
matches '^[A-Z][A-Z0-9]*$' "$cp" || die "--code-prefix '$cp': upper-case letters and digits, starting with a letter"
[ -z "$helpurl" ] || matches '^https?://[^ "<>&#'"'"']+$' "$helpurl" || die "--help-url '$helpurl': an http(s) URL without spaces, quotes, '&', '<', '>' or '#'"
printf '%s\n' "$id" "$prefix" "$mfr" "$fullmfr" "$helpurl" | grep -Eiq 'dragoant|msbuildkit' && die "the new names must not contain the old ones"
# holds <text> <name>...: <text> contains one of the names, in any case.
holds() { h_t=$(printf '%s' "$1" | tr '[:upper:]' '[:lower:]'); shift
  for h_n in "$@"; do case "$h_t" in *"$(printf '%s' "$h_n" | tr '[:upper:]' '[:lower:]')"*) return 0 ;; esac; done; return 1; }
! holds "$pp" "${retired_property_prefix%_}" || die "--property-prefix must not contain the retired prefix ${retired_property_prefix%_}"
! holds "$cp" "$retired_code_prefix" || die "--code-prefix must not contain the retired prefix $retired_code_prefix"
[ "$pp" = "$old_pp" ] || ! holds "$pp" "${old_pp%_}" "$old_cp" || die "--property-prefix must not contain the kit's prefixes ${old_pp%_}, $old_cp"
[ "$cp" = "$old_cp" ] || ! holds "$cp" "${old_pp%_}" "$old_cp" || die "--code-prefix must not contain the kit's prefixes ${old_pp%_}, $old_cp"

kit="$here/kit"
[ -f "$kit/kit.parts" ] && [ -f "$here/sdk/Sdk/Sdk.props" ] && [ -f "$here/LICENSE" ] || die "run the copy of this script inside a kit checkout"

if command -v sha256sum > /dev/null 2>&1; then hashall=sha256sum; else hashall="shasum -a 256"; fi
hash() { $hashall "$1" | cut -d' ' -f1; }

if [ -n "$icon" ]; then
  [ -f "$icon" ] || die "--icon '$icon': no such file"
  [ "$(od -An -tx1 -N8 "$icon" | tr -d ' \n')" = 89504e470d0a1a0a ] || die "--icon '$icon': not a PNG file"
  ! LC_ALL=C grep -aEiq 'dragoant|msbuildkit' "$icon" || cannot "--icon '$icon' carries the old name in its bytes"
fi

# Parts: kit.parts lines "<name> <default|optional> [requires...]".
parts=$(tr -d '\r' < "$kit/kit.parts" | grep -v '^[[:space:]]*#' | grep -v '^[[:space:]]*$')
without=$(printf '%s\n' $without | LC_ALL=C sort -u | tr '\n' ' ')
for w in $without; do
  printf '%s\n' "$parts" | awk -v p="$w" '$1 == p { f = 1 } END { exit !f }' || die "--without $w: no such part; parts: $(printf '%s\n' "$parts" | awk '{printf "%s ", $1}')"
  case "$w" in Core|Trunk) die "--without $w: the kit cannot work without $w" ;; esac
  needer=$(printf '%s\n' "$parts" | awk -v p="$w" -v gone=" $without " '
    index(gone, " " $1 " ") == 0 { for (i = 3; i <= NF; i++) if ($i == p) printf "%s ", $1 }')
  [ -z "$needer" ] || die "--without $w: still required by ${needer% }; leave that out too"
done

case "$out" in /*|[A-Za-z]:*) ;; *) out="$PWD/$out" ;; esac
mkdir -p "$out"
out=$(cd "$out" && pwd)
case "$out/" in "$here/kit/"*|"$here/sdk/"*) die "--out must not be inside the kit's own source tree" ;; esac
gen="$out/gen"
stage="$out/.gen.new"
work=$(mktemp -d)
trap 'rm -rf "$work" "$stage"' EXIT INT TERM

manifest() {
  (cd "$1" && find . -type f ! -path ./.manifest ! -path './bin/*' ! -path './obj/*' -exec $hashall {} +) |
    sed 's/^\([0-9a-f]*\) [ *]\.\//\1  /' | LC_ALL=C sort -k 2
}

# Re-run rule: gen/ belongs to the tool; a file changed, added or removed there since it was written stops the run.
if [ -d "$gen" ] && [ "$force" -eq 0 ]; then
  [ -f "$gen/.manifest" ] || die "$gen exists but was not written by this tool (no gen/.manifest); move it away or pass --force"
  manifest "$gen" > "$work/now"
  awk 'FILENAME == ARGV[1] { was[$2] = $1; next }
       { if (!($2 in was)) print "  added    gen/" $2; else if (was[$2] != $1) print "  changed  gen/" $2; seen[$2] = 1 }
       END { for (f in was) if (!(f in seen)) print "  removed  gen/" f }' "$gen/.manifest" "$work/now" | LC_ALL=C sort > "$work/edits"
  if [ -s "$work/edits" ]; then
    {
      echo "rebrand-sdk: gen/ was changed since it was generated; nothing was written:"
      cat "$work/edits"
      echo "rebrand-sdk: gen/ is regenerated on every run. Move your changes to local/ (see local/local.props), or pass --force to discard them."
    } >&2
    exit 3
  fi
fi

# What it was generated from.
src_commit=$(git -C "$here" rev-parse HEAD 2> /dev/null || echo unknown)
src_describe=$(git -C "$here" describe --tags --always 2> /dev/null || echo unknown)
src_dirty=false
[ -z "$(git -C "$here" status --porcelain -- kit sdk LICENSE tools/rebrand-sdk.sh 2> /dev/null)" ] || src_dirty=true
src_version=""
[ ! -f "$kit/kit.version" ] || src_version=$(tr -d '\r\n' < "$kit/kit.version")

root=${prefix%%.*}
stem=${pp%_}
lcp=$(printf '%s' "$cp" | tr '[:upper:]' '[:lower:]')
esc_old=$(printf '%s' "$old_ns" | sed 's/\./\\./g')
esc_new=$(printf '%s' "$prefix" | sed 's/\./\\./g')
old_codes_url="https://github.com/$old_owner/MSBuildKit/blob/main/docs/reference/codes.md"

# Replacements, in order. Stage A runs before the guard against upstream links, stage B after it.
{
  printf 'A\t%s\t%s\n' "$esc_old" "$esc_new"
  printf 'A\t%s\t%s\n' "$old_ns.Sdk" "$id"
  printf 'A\t%s\t%s\n' "$old_ns" "$prefix"
  printf 'A\t%s\t%s\n' "$old_codes_url" "$helpurl"
  printf 'A\t%s\t%s\n' ">$old_owner</ManufacturerName>" ">$mfr</ManufacturerName>"
  printf 'A\t%s\t%s\n' ">$old_owner</FullManufacturerName>" ">$fullmfr</FullManufacturerName>"
  printf 'A\t%s\t%s\n' ">$old_owner.</${old_pp}PrereleasePackagePrefix>" ">$root.</${old_pp}PrereleasePackagePrefix>"
  printf 'B\t%s\t%s\n' "$old_owner" "$root"
} > "$work/table"

# The kit's names after stage B: <stem>_<Name> properties, <stem> inside a target name, <CODE><FAMILY><nnn> codes
# and <code><family><nnn> help anchors. The stem and the code prefix may be one string, so each occurrence is
# classified first: nkind() returns c, p, a or s (or "" for none) and sets klen to the length it covers.
names_awk='
  function nkind(s, i,   m) {
    if (substr(s, i, length(ocp)) == ocp) { m = substr(s, i + length(ocp))
      if (match(m, /^[A-Z]+/) && substr(m, RLENGTH + 1, 1) !~ /[a-z]/) { klen = length(ocp) + RLENGTH; return "c" } }
    if (substr(s, i, length(ostem) + 1) == ostem "_") { klen = length(ostem) + 1; return "p" }
    if (substr(s, i, length(locp)) == locp) { m = substr(s, i + length(locp))
      if (match(m, /^[a-z]+[0-9][0-9][0-9]/)) { klen = length(locp) + RLENGTH; return "a" } }
    if (substr(s, i, length(ostem)) == ostem) { klen = length(ostem); return "s" }
    klen = 1; return "" }
  function names(s,   o, i, k) {
    if (!index(s, ostem) && !index(s, ocp) && !index(s, locp)) return s
    for (i = 1; i <= length(s); i += klen) {
      k = nkind(s, i)
      if (k == "c") o = o ncp substr(s, i + length(ocp), klen - length(ocp))
      else if (k == "p") o = o nstem "_"
      else if (k == "a") o = o lncp substr(s, i + length(locp), klen - length(locp))
      else if (k == "s") o = o nstem
      else o = o substr(s, i, 1) }
    return o }'
names_vars="-v ostem=${old_pp%_} -v ocp=$old_cp -v locp=$(printf '%s' "$old_cp" | tr '[:upper:]' '[:lower:]') -v nstem=$stem -v ncp=$cp -v lncp=$lcp"

# Lines of the entry points and kit.parts that name a part left out.
for w in $without; do
  printf '%s\t%s\t%s\n' "$w" "$old_ns.$w" "${old_pp}Part_$(printf '%s' "$w" | tr . _)"
done > "$work/drops"

# Source -> destination map (paths relative to the checkout), and the files to transform.
rm -rf "$stage"; mkdir -p "$stage/Sdk"
(cd "$here" && find kit/msbuild kit/res -type f | LC_ALL=C sort) > "$work/files"
for w in $without; do
  grep -v "^kit/msbuild/$(printf '%s' "$old_ns.$w" | sed 's/\./\\./g')/" "$work/files" > "$work/files.new" || true
  mv "$work/files.new" "$work/files"
done
{
  sed -e "s#^kit/msbuild/$esc_old#msbuild/$prefix#" -e 's#^kit/##' "$work/files" | paste "$work/files" - | while IFS='	' read -r m_src m_rel; do
    case "$m_rel" in res/package.icon.png) k=icon ;; *.png|*.jpg|*.ico) k=binary ;; *) k=text ;; esac
    printf '%s\t%s\t%s\n' "$m_src" "$stage/Sdk/$m_rel" "$k"
  done
  printf '%s\t%s\ttext\n' "kit/kit.parts" "$stage/Sdk/kit.parts"
  printf '%s\t%s\tprops\n' "sdk/Sdk/Sdk.props" "$stage/Sdk/Sdk.props"
  printf '%s\t%s\ttargets\n' "sdk/Sdk/Sdk.targets" "$stage/Sdk/Sdk.targets"
} > "$work/map"
cut -f2 "$work/map" | sed 's:/[^/]*$::' | LC_ALL=C sort -u | while IFS= read -r d; do mkdir -p "$d"; done

awk -F'\t' '$3 == "binary" || $3 == "icon"' "$work/map" | while IFS='	' read -r b_src b_dest b_kind; do
  if [ "$b_kind" = icon ] && [ -n "$icon" ]; then cp "$icon" "$b_dest"; else cp "$here/$b_src" "$b_dest"; fi
done
awk -F'\t' '$3 != "binary" && $3 != "icon" { print $1 }' "$work/map" > "$work/text"

# The organisation's hooks: fixed file names under local/, imported around the kit and around the consumer hooks.
for f in local.props after.props before.targets after.targets; do
  printf '  <Import Project="$(MSBuildThisFileDirectory)local/%s" Condition="Exists(\047$(MSBuildThisFileDirectory)local/%s\047)" />\n' "$f" "$f"
done > "$work/inserts"

legacy=".$(printf '%s' "$retired_code_prefix" | tr '[:upper:]' '[:lower:]')/"
(cd "$here" && awk $names_vars -v legacy="$legacy" -v table="$work/table" -v map="$work/map" -v drops="$work/drops" -v inserts="$work/inserts" -v list="$work/text" "$names_awk"'
  function rep(s, a, b,    o, i) { if (a == "") return s; o = ""; while ((i = index(s, a)) > 0) { o = o substr(s, 1, i - 1) b; s = substr(s, i + length(a)) } return o s }
  function token(s, t,    i, c) {
    while ((i = index(s, t)) > 0) { c = substr(s, i + length(t), 1); if (c !~ /[A-Za-z0-9_]/) return 1; s = substr(s, i + length(t)) }
    return 0 }
  function dropped(f, l,    i, w) {
    if (f == "kit/kit.parts") { split(l, w, /[ \t]+/); for (i = 1; i <= nd; i++) if (w[1] == dpart[i]) return 1; return 0 }
    if (f !~ /^kit\/msbuild\/init\.(props|targets|parts\.props)$/) return 0
    for (i = 1; i <= nd; i++) if (index(l, ddir[i] "/") || index(l, ddir[i] "\047") || token(l, dprop[i])) return 1
    return 0 }
  BEGIN {
    while ((getline l < table) > 0) { split(l, p, "\t"); n++; st[n] = p[1]; from[n] = p[2]; to[n] = p[3] }
    while ((getline l < map) > 0) { split(l, p, "\t"); dest[p[1]] = p[2]; kind[p[1]] = p[3] }
    while ((getline l < drops) > 0) { split(l, p, "\t"); nd++; dpart[nd] = p[1]; ddir[nd] = p[2]; dprop[nd] = p[3] }
    getline props_before < inserts; getline props_after < inserts; getline targets_before < inserts; getline targets_after < inserts
    while ((getline l < list) > 0) ARGV[ARGC++] = l
  }
  FNR == 1 { if (cur != "") close(cur); cur = dest[FILENAME]; k = kind[FILENAME] }
  {
    sub(/\r$/, "")
    if (dropped(FILENAME, $0)) next
    if (index(tolower($0), legacy)) err = err FILENAME ":" FNR ": the folder name " legacy " is on disk in repositories of old releases; a rename would name a folder that never existed: " $0 "\n"
    l = $0
    for (i = 1; i <= n; i++) if (st[i] == "A") l = rep(l, from[i], to[i])
    if (tolower(l) ~ /dragoant/ && l ~ /:\/\//) err = err FILENAME ":" FNR ": a link to the upstream project: " $0 "\n"
    for (i = 1; i <= n; i++) if (st[i] == "B") l = rep(l, from[i], to[i])
    l = names(l)
    if (k == "props" && index($0, "msbuild/init.props\" />")) { print props_before > cur; print l > cur; print props_after > cur; seenp = 1; next }
    if (k == "targets" && index($0, "msbuild/init.targets\" />")) { print targets_before > cur; print l > cur; print targets_after > cur; seent = 1; next }
    print l > cur
  }
  END {
    if (!seenp) err = err "sdk/Sdk/Sdk.props: no import of msbuild/init.props to put the local imports around\n"
    if (!seent) err = err "sdk/Sdk/Sdk.targets: no import of msbuild/init.targets to put the local imports around\n"
    if (err != "") { printf "%s", err > "/dev/stderr"; exit 2 }
  }') || cannot "see the lines above"

notice_item=";THIRD-PARTY-NOTICES.txt" notice_json=""
notice_readme=" Parts of the kit are under the MIT licence; see \`THIRD-PARTY-NOTICES.txt\`."
if [ "$omit_notice" -eq 1 ]; then
  notice_item="" notice_readme=""
  notice_json=$(printf '\n  "notice": { "omitted": true },')
fi

tfm=$(sed -n 's:.*<TargetFramework>\(.*\)</TargetFramework>.*:\1:p' "$here/sdk/$old_ns.Sdk.csproj" | head -n 1)
[ -n "$tfm" ] || cannot "sdk/$old_ns.Sdk.csproj has no TargetFramework"

cat > "$stage/$id.csproj" <<EOF
<Project Sdk="Microsoft.NET.Sdk">

  <!-- Generated: gen/ is rewritten on every run. Package settings of your own go into ../local/package.props. -->
  <PropertyGroup>
    <TargetFramework>$tfm</TargetFramework>
    <PackageId>$id</PackageId>
    <PackageType>MSBuildSdk</PackageType>
    <Version Condition="'\$(Version)'==''">0.0.0-local</Version>
    <Authors>$mfr</Authors>
    <Company>$fullmfr</Company>
    <Description>MSBuild SDK with the build defaults of $fullmfr.</Description>
    <PackageTags>msbuild sdk</PackageTags>
    <PackageLicenseExpression>MIT</PackageLicenseExpression>
    <IncludeBuildOutput>false</IncludeBuildOutput>
    <SuppressDependenciesWhenPacking>true</SuppressDependenciesWhenPacking>
    <EnableDefaultItems>false</EnableDefaultItems>
    <NoDefaultExcludes>true</NoDefaultExcludes>
    <PackageReadmeFile>README.md</PackageReadmeFile>
    <PackageIcon>package.icon.png</PackageIcon>
    <NoWarn>\$(NoWarn);NU5128;NU5107;NU5110;NU5111</NoWarn>
    <LocalDir>\$(MSBuildThisFileDirectory)../local/</LocalDir>
  </PropertyGroup>

  <ItemGroup>
    <None Include="Sdk/**" Pack="true" PackagePath="Sdk/" />
    <None Include="\$(LocalDir)**" Exclude="\$(LocalDir)README.md;\$(LocalDir)package.props" Pack="true" PackagePath="Sdk/local/" />
    <None Include="README.md" Condition="!Exists('\$(LocalDir)README.md')" Pack="true" PackagePath="/" />
    <None Include="\$(LocalDir)README.md" Condition="Exists('\$(LocalDir)README.md')" Pack="true" PackagePath="/" />
    <None Include="Sdk/res/package.icon.png$notice_item" Pack="true" PackagePath="/" />
  </ItemGroup>

  <Import Project="\$(LocalDir)package.props" Condition="Exists('\$(LocalDir)package.props')" />

</Project>
EOF

cat > "$stage/pack.sh" <<EOF
#!/bin/sh
# Builds <out>/$id.<version>.nupkg (default out: the folder above gen/, dist/).
# Usage: sh gen/pack.sh <version> [out-dir]
set -eu

[ \$# -ge 1 ] || { echo "usage: sh gen/pack.sh <version> [out-dir]" >&2; exit 1; }
version="\${1#v}"
here=\$(cd "\$(dirname "\$0")" && pwd)
out="\${2:-\$here/../dist}"
mkdir -p "\$out"
out=\$(cd "\$out" && pwd)

obj=\$(mktemp -d)
trap 'rm -rf "\$obj"' EXIT INT TERM
rm -f "\$out/$id.\$version.nupkg"
dotnet pack "\$here/$id.csproj" -nologo -c Release "-p:Version=\$version" -o "\$out" \\
  "-p:BaseIntermediateOutputPath=\$obj/obj/" "-p:BaseOutputPath=\$obj/bin/" >&2
[ -f "\$out/$id.\$version.nupkg" ] || { echo "pack: no package produced" >&2; exit 1; }
echo "\$out/$id.\$version.nupkg"
EOF

cat > "$stage/README.md" <<EOF
# $id

An MSBuild project SDK with the build defaults of $fullmfr: versioning, packaging checks, testing defaults and local files for every project of a repository.

\`global.json\`:

\`\`\`json
{
  "msbuild-sdks": { "$id": "<version>" }
}
\`\`\`

\`Directory.Build.props\` and \`Directory.Build.targets\`:

\`\`\`xml
<Import Project="Sdk.props" Sdk="$id" />
<Import Project="Sdk.targets" Sdk="$id" />
\`\`\`

Parts switch with \`${pp}Part_<Name>\` properties; \`Sdk/kit.parts\` lists them.$notice_readme
EOF

[ "$omit_notice" -eq 1 ] || cp "$here/LICENSE" "$stage/THIRD-PARTY-NOTICES.txt"

json_list() { printf '['; j_sep=""; for j in "$@"; do printf '%s"%s"' "$j_sep" "$j"; j_sep=", "; done; printf ']'; }
icon_sha=""; [ -z "$icon" ] || icon_sha=$(hash "$icon")
cmd="sh tools/rebrand-sdk.sh --out <dir> --package-id $id --prefix $prefix --manufacturer '$mfr' --full-manufacturer '$fullmfr'"
[ "$pp" = "$old_pp" ] || cmd="$cmd --property-prefix $pp"
[ "$cp" = "$old_cp" ] || cmd="$cmd --code-prefix $cp"
[ -z "$helpurl" ] || cmd="$cmd --help-url $helpurl"
for w in $without; do cmd="$cmd --without $w"; done
[ -z "$icon" ] || cmd="$cmd --icon <file>"
[ "$omit_notice" -eq 0 ] || cmd="$cmd --omit-notice"
# shellcheck disable=SC2086
cat > "$stage/REBRAND.json" <<EOF
{
  "format": 1,
  "source": { "commit": "$src_commit", "describe": "$src_describe", "dirty": $src_dirty, "kitVersion": "$src_version" },$notice_json
  "arguments": {
    "packageId": "$id",
    "prefix": "$prefix",
    "manufacturer": "$mfr",
    "fullManufacturer": "$fullmfr",
    "propertyPrefix": "$pp",
    "codePrefix": "$cp",
    "helpUrl": "$helpurl",
    "without": $(json_list $without),
    "iconSha256": "$icon_sha"
  },
  "command": "$cmd"
}
EOF

# Every trace of the old names must be gone. The licence notice keeps its copyright line, which the licence
# requires, unless --omit-notice left the notice out; then nothing is exempt.
exempt='^\./THIRD-PARTY-NOTICES\.txt:'
[ "$omit_notice" -eq 0 ] || exempt='^$'
(cd "$stage" && LC_ALL=C grep -raEino 'dragoant|msbuildkit' . | grep -v "$exempt") > "$work/left" || true
(cd "$stage" && find . | LC_ALL=C grep -Ei 'dragoant|msbuildkit') >> "$work/left" || true
# The retired names only in the Core part's guard, which reports them under the copy's names; the kit's
# own names only as the kinds that were kept: properties and target names, or codes and help anchors.
printf '%s\n' "${retired_property_prefix%_}" "$retired_code_prefix" > "$work/names"
(cd "$stage" && LC_ALL=C grep -raFino -f "$work/names" . | grep -v "$exempt") | awk -F: -v names="$(head -n 2 "$work/names")" '
  BEGIN { split(tolower(names), r, "\n") }
  !($1 ~ /^\.\/Sdk\/msbuild\/[^\/]*\.Core\/renamed\.properties\.targets$/ && (tolower($3) == r[1] || tolower($3) == r[2]))' >> "$work/left" || true
(cd "$stage" && find . | LC_ALL=C grep -iF -f "$work/names") >> "$work/left" || true
(cd "$stage" && find . > "$work/paths" && { LC_ALL=C grep -rIil -e "${old_pp%_}" -e "$old_cp" . || :; } > "$work/kitnames" \
  && LC_ALL=C awk $names_vars -v pchg="$([ "$pp" = "$old_pp" ] && echo 0 || echo 1)" -v cchg="$([ "$cp" = "$old_cp" ] && echo 0 || echo 1)" \
    -v list="$work/kitnames" -v paths="$work/paths" -v notice="$([ "$omit_notice" -eq 1 ] || echo ./THIRD-PARTY-NOTICES.txt)" "$names_awk"'
  BEGIN { lo = tolower(ostem); lc = tolower(ocp); while ((getline l < list) > 0) ARGV[ARGC++] = l; ARGV[ARGC++] = paths }
  FILENAME == notice || FILENAME == "./REBRAND.json" { next }
  { s = $0; t = tolower(s)
    for (i = 1; (a = index(substr(t, i), lo)) + (b = index(substr(t, i), lc)) > 0; i = j + klen) {
      j = i - 1 + (a && (!b || a < b) ? a : b); k = nkind(s, j)
      if (k == "" || (pchg && (k == "p" || k == "s")) || (cchg && (k == "c" || k == "a")))
        print (FILENAME == paths ? s : FILENAME ":" FNR ":" substr(s, j, k == "" ? length(lo) : klen))
    } }' < /dev/null) >> "$work/left"
if [ -s "$work/left" ]; then sed 's/^/  /' "$work/left" >&2; cannot "the old names above are left in the output"; fi
for w in $without; do
  wp="${pp}Part_$(printf '%s' "$w" | tr . _)"
  (cd "$stage" && grep -rnE -e "$(printf '%s' "$prefix.$w/" | sed 's/\./\\./g')" -e "$wp([^A-Za-z0-9_]|\$)" .) > "$work/still" || true
  [ ! -s "$work/still" ] || { sed 's/^/  /' "$work/still" >&2; cannot "the part $w is still referenced above; it cannot be left out"; }
done

manifest "$stage" > "$work/manifest"
mv "$work/manifest" "$stage/.manifest"
rm -rf "$gen"
mv "$stage" "$gen"
echo "rebrand-sdk: wrote $gen ($(grep -c . "$gen/.manifest") files) from $src_describe"

mkdir -p "$out/local"
if [ -f "$out/local/local.props" ]; then
  echo "rebrand-sdk: kept $out/local/"
else
  cat > "$out/local/local.props" <<EOF
<Project>

  <!-- Yours: created once and never rewritten. Sdk/Sdk.props imports it before the kit, so a value set here
       with a condition is a default that a repository can still override. Put parts of your own in folders
       next to this file and import them here. after.props, before.targets and after.targets next to it are
       imported too when they exist: after the kit's props, before and after the kit's targets. -->
  <PropertyGroup>
  </PropertyGroup>

</Project>
EOF
  echo "rebrand-sdk: created $out/local/local.props"
fi
