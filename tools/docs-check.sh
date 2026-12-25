#!/bin/sh
# Keeps the documentation honest against the kit, read as the kit's own copy (the markers of kit/ replaced
# with the names of sdk.conf, as da-sdk-gen generate does): every property and item the kit defines has a row
# in docs/reference/properties.md, every code it reports a section headed by the code id in
# docs/reference/codes.md, every <Warning>/<Error> a HelpLink to that section, every name and code with
# the kit's prefixes (tools/kit-names) the docs mention exists in the kit, no file spells a retired name
# outside the history, every link resolves, and every module of kit/kit.modules is a folder that holds only
# <name>.props, <name>.targets and res/ and is described on its doc page, and kit/ spells no name but as a marker.
# Usage: sh tools/docs-check.sh [--root DIR] [--list properties|items|codes|diagnostics|modules|features]
set -eu

root=$(cd "$(dirname "$0")/.." && pwd)
list=""
while [ $# -gt 0 ]; do
  case "$1" in
    --root) [ $# -ge 2 ] || { echo "docs-check: --root needs a value" >&2; exit 2; }; root=$(cd "$2" && pwd); shift 2 ;;
    --list) [ $# -ge 2 ] || { echo "docs-check: --list needs a value" >&2; exit 2; }; list="$2"; shift 2 ;;
    -h|--help) sed -n '2,8p' "$0" | sed 's/^# \{0,1\}//'; exit 0 ;;
    *) echo "docs-check: unknown argument '$1'" >&2; exit 2 ;;
  esac
done
case "$list" in ""|properties|items|codes|diagnostics|modules|features) ;; *) echo "docs-check: --list takes properties, items, codes, diagnostics, modules or features" >&2; exit 2 ;; esac

[ -d "$root/kit/msbuild" ] || { echo "docs-check: no kit at $root/kit/msbuild" >&2; exit 2; }
. "$root/tools/kit-names"
conf() { tr -d '\r' < "$root/sdk.conf" | awk -v k="$1" '$1 == k && !d { print $2; d = 1 }'; }
pp=$(conf property-prefix) cp=$(conf code-prefix) ns=$(conf prefix) helpurl=$(conf help-url)
[ "$pp" = "$kit_property_prefix" ] && [ "$cp" = "$kit_code_prefix" ] \
  || { echo "docs-check: sdk.conf ($pp, $cp) and tools/kit-names ($kit_property_prefix, $kit_code_prefix) name different prefixes" >&2; exit 2; }
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT INT TERM
cd "$root"
lcp=$(printf '%s' "$cp" | tr '[:upper:]' '[:lower:]')
# The kit's own copy, as plain text: the markers replaced, module folders renamed; every module and feature kept.
mkdir -p "$work/src"
cp -R kit "$work/src/kit"
# The kit's own layer (company/ of its configuration) defines and reads names too.
[ -d company ] && cp -R company "$work/src/company" || mkdir "$work/src/company"
for d in "$work"/src/kit/msbuild/__N__.*; do [ -d "$d" ] && mv "$d" "$work/src/kit/msbuild/$ns.${d##*/__N__.}"; done
find "$work/src/kit" -type f \( -name '*.props' -o -name '*.targets' -o -name '*.ps1' \) | while IFS= read -r f; do
  sed -e "s#___P__#_$pp#g; s#__P__#$pp#g; s#__C__#$cp#g; s#__c__#$lcp#g; s#__N__#$ns#g; s#__HELP_URL__#$helpurl#g" "$f" > "$f.new" && mv "$f.new" "$f"
done

# Kit inventory with XML comments removed, one process for every file:
# "P <name> <where>" property set, "I" item, "R" property read, "C" diagnostic code,
# "W <where> <Code> <HelpLink>" a <Warning> or <Error> task ("-" for a missing attribute).
# Tab-separated, for the diagnostic catalog: "T <where> <Warning|Error> <Code> <Text>" the same task,
# "B <where> <code> <Title> <MessageFormat> <Description> <Category> <DefaultSeverity> <HelpLink>" a
# BuildDiagnosticDescriptor item, "F <where> <item> <code> <metadata> <value>" an item named after a
# code (what a task with a computed Code reports), "X <where> <Project>" an import and
# "Q <file> <name> <value>" a one-line private property (a task text kept in one).
(cd "$work/src" && find kit company -type f \( -name '*.props' -o -name '*.targets' \) -exec awk -v pp="$pp" -v cp="$cp" '
  FNR == 1 { incomment = 0; pg = 0; ig = 0; inel = 0 }
  { sub(/\r$/, "") }
  FILENAME ~ /\.cs\.txt$/ {
    rest = $0
    while (match(rest, "\"" cp "[A-Z]+[0-9][0-9][0-9]\"")) { print "C", substr(rest, RSTART + 1, RLENGTH - 2), FILENAME ":" FNR; rest = substr(rest, RSTART + RLENGTH) }
    next
  }
  {
    line = $0; out = ""
    while (line != "") {
      if (incomment) { e = index(line, "-->"); if (e == 0) break; line = substr(line, e + 3); incomment = 0 }
      else { s = index(line, "<!--"); if (s == 0) { out = out line; break }; out = out substr(line, 1, s - 1); line = substr(line, s + 4); incomment = 1 }
    }
    rest = out
    while (match(rest, /<\/?[A-Za-z_][A-Za-z0-9_.]*/)) {
      tag = substr(rest, RSTART + 1, RLENGTH - 1); rest = substr(rest, RSTART + RLENGTH)
      if (tag == "PropertyGroup") pg++
      else if (tag == "/PropertyGroup") pg--
      else if (tag == "ItemGroup") ig++
      else if (tag == "/ItemGroup") ig--
      else if (substr(tag, 1, 1) != "/" && pg > 0) print "P", tag, FILENAME ":" FNR
      else if (substr(tag, 1, 1) != "/" && ig > 0 && (index(tag, pp) == 1 || tag == "BuildDiagnosticDescriptor")) print "I", tag, FILENAME ":" FNR
    }
    rest = out
    while (match(rest, "\\$\\(" pp "[A-Za-z0-9_]+")) { print "R", substr(rest, RSTART + 2, RLENGTH - 2), FILENAME ":" FNR; rest = substr(rest, RSTART + RLENGTH) }
    rest = out
    while (match(rest, "@\\(" pp "[A-Za-z0-9_]+")) { print "I", substr(rest, RSTART + 2, RLENGTH - 2), FILENAME ":" FNR; rest = substr(rest, RSTART + RLENGTH) }
    rest = out
    while (FILENAME !~ /diagnostic\.descriptors\.props$/ && match(rest, cp "[A-Z]+[0-9][0-9][0-9]")) { print "C", substr(rest, RSTART, RLENGTH), FILENAME ":" FNR; rest = substr(rest, RSTART + RLENGTH) }
    if (match(out, "<_" pp "[A-Za-z0-9_]+>[^<]+</_" pp "[A-Za-z0-9_]+>")) {
      q = substr(out, RSTART + 1, RLENGTH - 1); name = substr(q, 1, index(q, ">") - 1); q = substr(q, index(q, ">") + 1); sub(/<\/.*$/, "", q)
      print "Q	" FILENAME "	" name "	" q
    }
    rest = out
    if (inel) { el = el " " rest; rest = "" }
    while (1) {
      if (!inel) { if (!match(rest, /<[A-Za-z_][A-Za-z0-9_.]*/)) break; el = substr(rest, RSTART); rest = ""; elat = FILENAME ":" FNR; inel = 1 }
      e = closed(el); if (!e) break
      rest = substr(el, e + 1); el = substr(el, 1, e); inel = 0; element(el, elat)
    }
  }
  function element(el, at,   tag, code, a, name) {
    match(el, /^<[A-Za-z_][A-Za-z0-9_.]*/); tag = substr(el, 2, RLENGTH - 1); code = attr(el, "Include")
    if (tag == "Warning" || tag == "Error") {
      print "W", at, attr(el, "Code"), attr(el, "HelpLink")
      print "T	" at "	" tag "	" attr(el, "Code") "	" attr(el, "Text")
    }
    else if (tag == "BuildDiagnosticDescriptor")
      print "B	" at "	" code "	" attr(el, "Title") "	" attr(el, "MessageFormat") "	" attr(el, "Description") "	" attr(el, "Category") "	" attr(el, "DefaultSeverity") "	" attr(el, "HelpLink")
    else if (tag == "Import") print "X	" at "	" attr(el, "Project")
    else if (code ~ ("^" cp "[A-Z]+[0-9][0-9][0-9]$"))
      while (match(el, /[[:space:]][A-Za-z_][A-Za-z0-9_]*="[^"]*"/)) {
        a = substr(el, RSTART + 1, RLENGTH - 2); el = substr(el, RSTART + RLENGTH); name = substr(a, 1, index(a, "=") - 1)
        print "F	" at "	" tag "	" code "	" name "	" substr(a, index(a, "=") + 2)
      }
  }
  function closed(s,   at, q, e) {
    at = 0
    while (1) {
      q = index(s, "\""); e = index(s, ">")
      if (!e) return 0
      if (!q || e < q) return at + e
      at += q; s = substr(s, q + 1); q = index(s, "\""); if (!q) return 0
      at += q; s = substr(s, q + 1)
    }
  }
  function attr(s, name,   v) {
    if (!match(s, "[[:space:]]" name "=\"[^\"]*\"")) return "-"
    v = substr(s, RSTART, RLENGTH); sub(/^[[:space:]]*[A-Za-z]+="/, "", v); sub(/"$/, "", v)
    return v == "" ? "-" : v
  }' {} +) | sed "s#kit/msbuild/$(printf '%s' "$ns" | sed 's/\./\\./g')\\.#kit/msbuild/__N__.#g" > "$work/raw"
# The module switches the generator writes into Sdk.props.
tr -d '\r' < kit/kit.modules | sed 's/#.*//' | awk -v pp="$pp" 'NF && $1 != "feature" && $2 != "required" { print "P", pp "Module_" $1, "kit/kit.modules:" NR }' >> "$work/raw"
# The check lint (tools/check-lint.sh): every check of the kit in the one shape of kit/kit.checks.
sh "$root/tools/check-lint.sh" --root "$root" > "$work/lint" 2>&1 || true
# The codes the EF scripts print, by their __CHECK:<code>__ messages.
find kit -type f -name '*.ps1' -exec awk -v cp="$cp" 'match($0, /__CHECK:[A-Z]+[0-9][0-9][0-9]__/) { print "C", cp substr($0, RSTART + 8, RLENGTH - 10), FILENAME ":" FNR }' {} + >> "$work/raw"
# A code only the generator writes (from a configuration's lines): the heading comment of a target whose body is a
# generator placeholder, <!-- __C__<CODE>: ... --> within three lines above <!-- generator:<name> -->.
find kit -type f \( -name '*.props' -o -name '*.targets' \) -exec awk -v cp="$cp" '
  FNR == 1 { head = ""; at = 0 }
  match($0, /<!-- __C__[A-Z]+[0-9][0-9][0-9]:/) { head = substr($0, RSTART + 10, RLENGTH - 11); at = FNR; next }
  /<!-- generator:/ && head != "" && FNR - at <= 3 { print "C", cp head, FILENAME ":" at; head = "" }' {} + >> "$work/raw"

# Public names: <property prefix>* (set or read) and Is* (set); never the kit's own _-prefixed state.
# Each is listed with the first place that sets it, else the first place that reads it.
awk -v dir="$work" -v pp="$pp" '
  function better(a, b,   fa, fb, la, lb) {
    if (b == "") return 1
    fa = a; sub(/:[0-9]+$/, "", fa); fb = b; sub(/:[0-9]+$/, "", fb)
    la = a; sub(/^.*:/, "", la); lb = b; sub(/^.*:/, "", lb)
    return fa < fb || (fa == fb && la + 0 < lb + 0)
  }
  /^[TBFXQ]\t/ { print > (dir "/elements"); next }
  $1 == "W" { print $2 "\t" $3 "\t" $4 > (dir "/diagnostics"); next }
  $1 == "C" { if (better($3, c[$2])) c[$2] = $3; next }
  $1 == "I" { if (better($3, i[$2])) i[$2] = $3; next }
  $1 == "P" && (index($2, pp) == 1 || $2 ~ /^Is[A-Z]/) { if (better($3, set[$2])) set[$2] = $3; next }
  # The part switches of the releases before modules are read only by the guard that reports them.
  $1 == "R" && index($2, pp "Part_") == 1 { next }
  $1 == "R" { if (better($3, read[$2])) read[$2] = $3 }
  END {
    for (n in c) print n "\t" c[n] > (dir "/codes")
    for (n in i) print n "\t" i[n] > (dir "/items")
    for (n in set) print n "\t" set[n] "\t" (n in read ? "set, read" : "set") > (dir "/properties")
    for (n in read) if (!(n in set)) print n "\t" read[n] "\tread" > (dir "/properties")
  }' "$work/raw"
touch "$work/elements"
# Modules (kit/kit.modules): "<name> <required|default|optional> <doc page>".
[ -f kit/kit.modules ] && tr -d '\r' < kit/kit.modules | sed 's/#.*//' | awk 'NF && $1 != "feature" { print $1 "\t" $2 "\t" $3 "\t" $4 }' > "$work/modules"
# Features: "feature <Module>.<Feature> <doc page>" lines of kit/kit.modules.
[ -f kit/kit.modules ] && tr -d '\r' < kit/kit.modules | sed 's/#.*//' | awk '$1 == "feature" { print $2 "\t" $3 }' > "$work/features"
for k in properties items codes diagnostics modules features; do touch "$work/$k"; sort -o "$work/$k" "$work/$k"; done

if [ -n "$list" ]; then cat "$work/$list"; exit 0; fi

# Retired names (retired_* in tools/kit-names: the names of the releases before 11.0.0) and a code spelled
# with an underscore after a prefix appear only in the history: released changelog sections, the
# "(formerly ...)" list of a code-reference section, the bare retired prefixes in Markdown, the Core
# part's guard that reports them, and, on the migration page, names the kit has under no prefix any more.
if [ -e .git ]; then git ls-files -co --exclude-standard
else find . \( -name .git -o -name bin -o -name obj -o -name dist -o -name .claude -o -name node_modules \) -prune \
  -o -type f -print | sed 's|^\./||'; fi | grep -v -e '^tools/kit-names$' > "$work/files"
released=$(grep -n '^## \[[0-9]' CHANGELOG.md 2>/dev/null | sed -n '1,1p' | cut -d: -f1)
rstem=${retired_property_prefix%_}
lrcp=$(printf '%s' "$retired_code_prefix" | tr '[:upper:]' '[:lower:]')
tr '\n' '\0' < "$work/files" | xargs -0 grep -nIF -e "$rstem" -e "$retired_code_prefix" -e "$lrcp" -e "${cp}_" /dev/null 2>/dev/null \
  | awk -v released="${released:-0}" -v rpp="$retired_property_prefix" -v rcp="$retired_code_prefix" -v cp="$cp" '
      { sub(/\r$/, ""); p = index($0, ":"); f = substr($0, 1, p - 1); rest = substr($0, p + 1); p = index(rest, ":"); ln = substr(rest, 1, p - 1); text = substr(rest, p + 1) }
      f == "CHANGELOG.md" && released > 0 && ln + 0 >= released { next }
      f == "docs/reference/codes.md" { gsub(/\(formerly [^)]*\)/, "", text) }
      f ~ /\.md$/ { gsub(rpp "[^A-Za-z0-9_]", "", text); gsub(rcp "[^A-Za-z0-9_]", "", text) }
      { lc = tolower(rcp); rstem = rpp; sub(/_$/, "", rstem)
        while (match(text, "_?" rstem "[A-Za-z0-9_]*|" rcp "[A-Za-z0-9_]*|" lc "[a-z]+[0-9][0-9][0-9]|" cp "_[A-Z]+[0-9]*")) {
          t = substr(text, RSTART, RLENGTH); text = substr(text, RSTART + RLENGTH)
          # A code or family after an underscore, not a property that starts with the same letters.
          if (index(t, cp "_") == 1 && substr(text, 1, 1) ~ /[A-Za-z0-9_]/) continue
          print f ":" ln "\t" t "\t" f } }' > "$work/oldspelling" || true

# Every Markdown file a reader sees, and every path in the repository for the link check.
{ for f in README.md CONTRIBUTING.md SECURITY.md; do [ -f "$f" ] && echo "$f"; done
  [ -d docs ] && find docs -type f -name '*.md' | sort; } > "$work/docs.lst"
find . \( -name .git -o -name bin -o -name obj -o -name dist -o -name .claude -o -name node_modules \) -prune -o -print \
  | sed 's|^\./||' > "$work/paths"
find . \( -name .git -o -name bin -o -name obj -o -name dist -o -name .claude -o -name node_modules \) -prune -o -type d -print \
  | sed 's|^\./||' > "$work/dirs"
# A real name in the kit's source: it is written as a marker (__N__, __P__, __C__, __c__) there.
grep -rnIF -e "$ns" -e "${pp%_}" -e "$cp" -e "$lcp" kit 2> /dev/null | while IFS= read -r rn_line; do
  echo "docs-check: ${rn_line%%:*}:$(printf '%s' "${rn_line#*:}" | cut -d: -f1): a real name in the kit's source; write it as a marker (CONTRIBUTING.md)"
done > "$work/realnames" || true

# One pass over the docs: reference rows, mentions, headings and links.
awk -v dir="$work" -v pp="$pp" -v cp="$cp" '
  FNR == 1 { fence = 0; f = FILENAME; d = f; if (!sub(/\/[^\/]*$/, "", d)) d = "" }
  { sub(/\r$/, "") }
  /^[[:space:]]*(```|~~~)/ { fence = !fence; mention(); next }
  { mention() }
  fence { next }
  /^#+[[:space:]]/ { h = $0; sub(/^#+[[:space:]]+/, "", h); sub(/[[:space:]]+#+[[:space:]]*$/, "", h); h = tolower(h); gsub(/[^a-z0-9 _-]/, "", h); gsub(/ /, "-", h); print "S\t" f "\t" h }
  f == "docs/reference/properties.md" && /^\|/ {
    split($0, cell, "|"); c = cell[2]
    while (match(c, /`[^`]+`/)) { print "D\t" f "\t" substr(c, RSTART + 1, RLENGTH - 2); c = substr(c, RSTART + RLENGTH) }
  }
  f == "docs/reference/codes.md" && /^##[[:space:]]/ { family = $0; sub(/^##[[:space:]]+/, "", family); section = "" }
  f == "docs/reference/codes.md" && $0 ~ ("^#+[[:space:]]+`?" cp "_?[A-Z]+[0-9][0-9][0-9]") {
    match($0, cp "_?[A-Z]+[0-9][0-9][0-9]"); c = substr($0, RSTART, RLENGTH)
    print (index(c, cp "_") == 1 ? "U\t" f ":" FNR "\t" c : "D\t" f "\t" c)
    section = c; print "K\t" c "\tfamily\t" family
  }
  f == "docs/reference/codes.md" && section != "" && /^\*\*.*\*\*$/ && !((section, "title") in sectionhas) {
    sectionhas[section, "title"] = 1; t = substr($0, 3, length($0) - 4); gsub(/`/, "", t); print "K\t" section "\ttitle\t" t
  }
  f == "docs/reference/codes.md" && section != "" && index($0, "`" section "`") == 1 && !((section, "lead") in sectionhas) {
    sectionhas[section, "lead"] = 1; print "K\t" section "\tlead\t" $0
  }
  { line = $0; gsub(/`[^`]*`/, "", line)
    while (match(line, /\]\([^) ]+\)/)) { print "L\t" f "\t" FNR "\t" d "\t" substr(line, RSTART + 2, RLENGTH - 3); line = substr(line, RSTART + RLENGTH) } }
  function mention(   rest, t) {
    if (f == "CHANGELOG.md") return
    rest = $0
    # The migration page names properties of the plain-files releases that 11.0 dropped.
    while (f != "docs/how-tos/migrating-to-sdk.md" && match(rest, pp "[A-Za-z0-9_]+[*<]?")) { t = substr(rest, RSTART, RLENGTH); rest = substr(rest, RSTART + RLENGTH); if (t !~ /[*<]$/) print "N\t" f ":" FNR "\t" t }
    rest = $0
    while (match(rest, cp "[A-Z]+[0-9][0-9][0-9]")) { t = substr(rest, RSTART, RLENGTH); rest = substr(rest, RSTART + RLENGTH); print "M\t" f ":" FNR "\t" t }
  }' $(cat "$work/docs.lst") > "$work/docs.tsv"

# A name the docs write with character references (M&#83;Kit_) decodes to a prefix of the kit's: the retired one or its
# own, so an example copied into a configuration guards what it says.
cat $(cat "$work/docs.lst") CHANGELOG.md 2> /dev/null | awk -v rp="$retired_property_prefix" -v pp="$pp" '
  { line = $0
    while (match(line, /[A-Za-z0-9_]*(&#[0-9]+;[A-Za-z0-9_]*)+/)) {
      t = substr(line, RSTART, RLENGTH); line = substr(line, RSTART + RLENGTH); d = t
      while (match(d, /&#[0-9]+;/)) d = substr(d, 1, RSTART - 1) sprintf("%c", substr(d, RSTART + 2, RLENGTH - 3) + 0) substr(d, RSTART + RLENGTH)
      if (index(d, "_") && index(d, rp) != 1 && index(d, pp) != 1) print "docs-check: the example " t " decodes to " d ", which is no prefix of the kit (" rp ", " pp ")" } }' > "$work/charrefs"

# The supported .NET SDK lines (tools/sdk-lines): the table under "Supported .NET SDKs" in docs/concepts/sdk.md lists
# exactly them, newest first, each from the sample's oldest framework to its own, and the README names them.
sdk_problems=0
sdk_problem() { echo "docs-check: $*"; sdk_problems=$((sdk_problems + 1)); }
while IFS= read -r cl_line; do [ -n "$cl_line" ] && sdk_problem "$cl_line"; done < "$work/lint"
if [ -f tools/sdk-lines ]; then
  sdk_desc=$(sed -e 's/#.*//' -e 's/[[:space:]]//g' tools/sdk-lines | grep -v '^$' | sort -rn | tr '\n' ' ')
  sdk_floor=$(sed -n 's#.*<TargetFrameworks>\(.*\)</TargetFrameworks>.*#\1#p' samples/MinimalLibrary/Directory.Build.props | tr ';' '\n' | sort -t. -k1.4n | sed -n '1,1p')
  sdk_rows=$(tr -d '\r' < docs/concepts/sdk.md | awk '/^### Supported \.NET SDKs$/ && !done { on = 1; next } on && /^#/ { on = 0; done = 1 }
    on && /^\| `[0-9]+` \|/ { v = $2; gsub(/[`| ]/, "", v); printf "%s ", v; print v "\t" $0 > "/dev/stderr" }' 2> "$work/sdk-rows")
  [ "$sdk_rows" = "$sdk_desc" ] \
    || sdk_problem "docs/concepts/sdk.md: the Supported .NET SDKs table lists '${sdk_rows% }'; tools/sdk-lines, newest first, is '${sdk_desc% }'"
  while IFS="$(printf '\t')" read -r sdk_v sdk_row; do
    [ "$sdk_row" = "| \`$sdk_v\` | \`$sdk_floor\` to \`net$sdk_v.0\` |" ] \
      || sdk_problem "docs/concepts/sdk.md: the row of SDK $sdk_v should read '| \`$sdk_v\` | \`$sdk_floor\` to \`net$sdk_v.0\` |'"
  done < "$work/sdk-rows"
  sdk_named=$(printf '%s\n' $sdk_desc | awk '{ a[NR] = $0 } END { for (i = 1; i <= NR; i++) s = s (i == 1 ? "" : i == NR ? " and " : ", ") a[i]; print s }')
  grep -qF "supports the .NET SDK $sdk_named " README.md || sdk_problem "README.md: no line says the kit 'supports the .NET SDK $sdk_named'"
fi

# Scripts and workflows: a workflow step calls a script (no multi-line run: block), and no pipe closes before its
# writer ends (grep -q, head): under pipefail the writer's SIGPIPE fails the step ("tr: write error: Broken pipe").
for sp_f in .github/workflows/*.yml tools/*.sh tests/*.sh; do
  [ -f "$sp_f" ] || continue
  grep -nE '[|][[:space:]]*(grep[[:space:]]+-[A-Za-z]*q|head([[:space:]]|$))' "$sp_f" > "$work/pipes" || true
  while IFS= read -r sp_l; do sdk_problem "$sp_f:${sp_l%%:*}: a pipe into grep -q or head ends before its writer; read the whole stream (grep ... > /dev/null, sed -n '1,Np')"; done < "$work/pipes"
  case "$sp_f" in
    *.yml) grep -nE '^[[:space:]]*(-[[:space:]]+)?run:[[:space:]]*[|>]' "$sp_f" > "$work/runs" || true
           while IFS= read -r sp_l; do sdk_problem "$sp_f:${sp_l%%:*}: a multi-line run: block; put the shell in tools/ci.sh and call it"; done < "$work/runs" ;;
  esac
done

# Features: each declared feature names a module of kit.modules, has a region (<!--#if (Feature_<Module>_<Feature>) -->
# to its <!--#endif -->, every #if closed (an expression of several symbols included), a feature never inside another) in the kit's files, and is named on its doc
# page as `<Module>.<Feature>`; every region is declared.
find kit -type f \( -name '*.props' -o -name '*.targets' \) -exec awk '
  FNR == 1 { if (n > 0) print "U\t" prev "\t" stack[n]; n = 0; feat = 0 } { prev = FILENAME }
  match($0, /<!--#if \([^)]*\) -->/) {
    m = substr($0, RSTART + 9, RLENGTH - 14); stack[++n] = m
    if (m ~ /^Feature_[A-Za-z0-9_]+$/) { if (feat) print "N\t" FILENAME ":" FNR "\t" m; feat++; print "R\t" FILENAME "\t" m }
    next }
  /<!--#endif -->/ { if (n == 0) { print "E\t" FILENAME ":" FNR "\t#endif"; next } if (stack[n] ~ /^Feature_[A-Za-z0-9_]+$/) feat--; n--; next }
  END { if (n > 0) print "U\t" prev "\t" stack[n] }' {} + > "$work/regions"
while IFS="$(printf '\t')" read -r fr_kind fr_where fr_name; do
  case "$fr_kind" in
    N) sdk_problem "$fr_where: feature $fr_name begins inside another feature" ;;
    E) sdk_problem "$fr_where: an #endif without its #if" ;;
    U) sdk_problem "$fr_where: #if ($fr_name) is not closed" ;;
    R) awk -v f="$fr_name" -F'\t' '{ s = "Feature_" $1; gsub(/\./, "_", s) } s == f { found = 1 } END { exit !found }' "$work/features" \
         || sdk_problem "$fr_where: a region of feature $fr_name, which kit/kit.modules does not declare" ;;
  esac
done < "$work/regions"
while IFS="$(printf '\t')" read -r fd_name fd_doc; do
  awk -v m="${fd_name%%.*}" -F'\t' '$1 == m { found = 1 } END { exit !found }' "$work/modules" || sdk_problem "kit/kit.modules: feature $fd_name names no module"
  grep -q "	Feature_$(printf '%s' "$fd_name" | tr . _)\$" "$work/regions" || sdk_problem "kit/kit.modules: feature $fd_name has no region in the kit's files"
  if [ -z "$fd_doc" ] || [ ! -f "$fd_doc" ]; then sdk_problem "kit/kit.modules: feature $fd_name has no doc page ('$fd_doc')"
  elif ! grep -qF "\`$fd_name\`" "$fd_doc"; then sdk_problem "$fd_doc: does not name feature \`$fd_name\`"; fi
done < "$work/features"

awk -v dir="$work" -v problems="$sdk_problems" -v pp="$pp" -v cp="$cp" -v rpp="$retired_property_prefix" -v ns="__N__" -F'\t' '
  BEGIN { nsre = ns }
  function norm(p,   n, a, i, out, k, s) {
    n = split(p, a, "/"); k = 0
    for (i = 1; i <= n; i++) {
      if (a[i] == "" || a[i] == ".") continue
      if (a[i] == "..") { if (k > 0) k--; else return "/outside" } else s[++k] = a[i]
    }
    out = ""; for (i = 1; i <= k; i++) out = out (i > 1 ? "/" : "") s[i]
    return out
  }
  function problem(m) { print "docs-check: " m; problems++ }
  function fileof(w) { sub(/:[0-9]+$/, "", w); return w }
  function partof(w) { sub(/^kit\/msbuild\//, "", w); return sub(/\/.*$/, "", w) ? w : "" }
  function unxml(t) { gsub(/&lt;/, "<", t); gsub(/&gt;/, ">", t); gsub(/&quot;/, "\"", t); gsub(/&apos;/, "\047", t); gsub(/&amp;/, "\\&", t); return t }
  function squeeze(t) { gsub(/[[:space:]]+/, " ", t); sub(/^ /, "", t); sub(/ $/, "", t); return t }
  # A task text with every MSBuild expression as {}, and a message format with every {n} as {}.
  function skeleton(t,   res, ch, depth) {
    res = ""
    while (match(t, /[$@%]\(/)) {
      res = res substr(t, 1, RSTART - 1) "{}"; t = substr(t, RSTART + 1); depth = 0
      while (match(t, /[()]/)) { ch = substr(t, RSTART, 1); t = substr(t, RSTART + 1); if (ch == "(") depth++; else if (--depth == 0) break }
      if (depth) t = ""
    }
    return squeeze(unxml(res t))
  }
  function formatskeleton(t) { gsub(/[{][0-9]+[}]/, "\001", t); gsub(/[{][{]/, "{", t); gsub(/[}][}]/, "}", t); gsub(/\001/, "{}", t); return squeeze(unxml(t)) }
  # Markdown as the plain text a descriptor carries: no code ticks, no bold, a link as its text.
  function plain(t,   label) {
    gsub(/`/, "", t); gsub(/\*\*/, "", t)
    while (match(t, /\[[^]]*\]\([^)]*\)/)) { label = substr(t, RSTART + 1, RLENGTH - 1); label = substr(label, 1, index(label, "](") - 1); t = substr(t, 1, RSTART - 1) label substr(t, RSTART + RLENGTH) }
    return squeeze(t)
  }
  function unescape(t) { gsub(/%24/, "$", t); gsub(/%40/, "@", t); gsub(/%3[Bb]/, ";", t); gsub(/%25/, "%", t); return t }
  function reports(code, w, kind, text,   f) {
    f = fileof(w)
    if (!(code in rpart)) { rcode[++nr] = code; rwhere[code] = w }
    rpart[code] = rpart[code] "|" partof(f) "|"; rkind[code] = rkind[code] "|" kind "|"
    if (text ~ ("^\\$\\(_" pp "[A-Za-z0-9_]+\\)$") && ((f, substr(text, 3, length(text) - 3)) in private)) text = private[f, substr(text, 3, length(text) - 3)]
    rtext[code, ++rtexts[code]] = skeleton(text)
  }
  FILENAME == dir "/elements" {
    if ($1 == "T") { twhere[++nt] = $2; tkind[nt] = $3; tcode[nt] = $4; ttext[nt] = $5 }
    else if ($1 == "B") { bwhere[++nb] = $2; bcode[nb] = $3; btitle[nb] = $4; bformat[nb] = $5; bdescription[nb] = $6; bcategory[nb] = $7; bseverity[nb] = $8; blink[nb] = $9 }
    else if ($1 == "F") { finding[fileof($2), $3, $4, $5] = $6; if (!((fileof($2), $3, $4) in findingseen)) { findingseen[fileof($2), $3, $4] = 1; findingcodes[fileof($2), $3] = findingcodes[fileof($2), $3] " " $4 } }
    else if ($1 == "X") imports[fileof($2)] = imports[fileof($2)] "|" $3 "|"
    else if ($1 == "Q") private[$2, $3] = $4
    next
  }
  FILENAME == dir "/properties" || FILENAME == dir "/items" { known[$1] = $2; what[$1] = (FILENAME == dir "/items" ? "item" : "property"); order[++n] = $1; next }
  FILENAME == dir "/codes" { code[$1] = $2; corder[++nc] = $1; next }
  FILENAME == dir "/diagnostics" { dwhere[++nd] = $1; dcode[nd] = $2; dlink[nd] = $3; next }
  FILENAME == dir "/oldspelling" { old[++nold] = $0; next }
  FILENAME == dir "/paths" { exists[$0] = 1; next }
  FILENAME == dir "/dirs" { isdir[$0] = 1; next }
  FILENAME == dir "/modules" { mname[++nm] = $1; mstate[nm] = $2; mdoc[nm] = $3; mimports[nm] = $4; next }
  FILENAME == dir "/realnames" { print; problems++; next }
  FILENAME == dir "/charrefs" { print; problems++; next }
  $1 == "S" { slug[$2 "#" $3] = 1; split($3, hw, "-"); headword[$2 "#" hw[1]] = 1; next }
  $1 == "D" { if ($2 == "docs/reference/properties.md") documented[$3] = 1; else documentedCode[$3] = 1; next }
  $1 == "N" { if (!($3 in known)) problem($2 " mentions " $3 ", which the kit does not define or read"); next }
  $1 == "M" { if (!($3 in code)) problem($2 " mentions " $3 ", which the kit never reports"); next }
  $1 == "U" { problem($2 ": write the heading as " gensub_id($3) " so its anchor is the code id without the underscore"); next }
  function gensub_id(c) { sub(/_/, "", c); return c }
  $1 == "L" { links[++nl] = $0; next }
  $1 == "K" { doc[$2, $3] = $4; next }
  END {
    for (i = 1; i <= nold; i++) {
      split(old[i], o, "\t")
      if ((o[3] == "docs/how-tos/migrating-to-sdk.md" || o[3] == "CHANGELOG.md") && index(o[2], rpp) == 1 && !((pp substr(o[2], length(rpp) + 1)) in known)) continue
      problem(o[1] ": " o[2] " is a retired or old spelling; use the kit'"'"'s names (tools/kit-names)")
    }
    # Every check message names at least one property, file or argument to change, so one line is enough to fix it;
    # a message of kit/kit.checks (__CHECK__) is checked by tools/check-lint.sh.
    for (i = 1; i <= nt; i++) {
      t = ttext[i]
      if (t == "-" || t ~ /^\$\(_/ || t ~ /^__CHECK/) continue
      if (t !~ (pp "[A-Za-z]") && t !~ /\.props|\.targets|csproj|MSBuildProjectFile|-p:|Directory\.|global\.json/)
        problem(twhere[i] ": the message of " tcode[i] " names no property or file to change: " substr(t, 1, 80))
    }
    for (i = 1; i <= n; i++) if (!(order[i] in documented)) problem(what[order[i]] " " order[i] " (" known[order[i]] ") has no row in docs/reference/properties.md")
    for (i = 1; i <= nc; i++) if (!(corder[i] in documentedCode)) problem("code " corder[i] " (" code[corder[i]] ") has no section in docs/reference/codes.md")
    for (i = 1; i <= nd; i++) {
      c = dcode[i]; h = dlink[i]
      if (c == "-") { problem(dwhere[i] ": a <Warning>/<Error> without a Code"); continue }
      if (c ~ ("^" cp "[A-Z]+[0-9][0-9][0-9]$")) { want = "$(" pp "CodesHelpBaseUrl)#" tolower(c); anchor = tolower(c) }
      else if (c ~ /^%\([A-Za-z_][A-Za-z0-9_.]*\)$/) { want = "$(" pp "CodesHelpBaseUrl)#$([System.String]::Copy(\047" c "\047).ToLowerInvariant())"; anchor = "" }
      else continue
      if (h == "-") problem(dwhere[i] ": " c " has no HelpLink; set HelpLink=\"" want "\"")
      else if (h != want) problem(dwhere[i] ": " c " has HelpLink=\"" h "\"; expected \"" want "\"")
      if (anchor != "" && !(("docs/reference/codes.md#" anchor) in slug)) problem(dwhere[i] ": HelpLink anchor #" anchor " has no heading in docs/reference/codes.md")
    }
    # Modules: a folder per kit/kit.modules line and no other, only <name>.props, <name>.targets and res/
    # in it, a switch in the entry points with the listed default, and a doc page with a heading that starts with its name.
    if (nm == 0) problem("kit/kit.modules lists no module")
    for (i = 1; i <= nm; i++) {
      m = mname[i]; d = "kit/msbuild/" ns "." m
      if (!(d in exists)) { problem("kit/kit.modules: module " m " has no folder " d); continue }
      if (!((d "/" m ".props") in exists) && !((d "/" m ".targets") in exists)) problem(d ": module " m " has neither " m ".props nor " m ".targets")
      if (mstate[i] !~ /^(required|default|optional)$/) problem("kit/kit.modules: module " m " is \047" mstate[i] "\047; use required, default or optional")
      if (mimports[i] !~ /^(props|targets|props\+targets)$/) problem("kit/kit.modules: module " m " imports \047" mimports[i] "\047; use props, targets or props+targets")
      if (mimports[i] ~ /props/ && !((d "/" m ".props") in exists)) problem("kit/kit.modules: module " m " imports props, but " d " has no " m ".props")
      if (mimports[i] ~ /targets/ && !((d "/" m ".targets") in exists)) problem("kit/kit.modules: module " m " imports targets, but " d " has no " m ".targets")
      if (mdoc[i] == "" || !(mdoc[i] in exists)) problem("kit/kit.modules: module " m " has no doc page (\047" mdoc[i] "\047)")
      else if (!((mdoc[i] "#" tolower(m)) in headword)) problem(mdoc[i] ": no heading starts with the name of module " m)
      listed[m] = 1
    }
    for (k in exists) if (k ~ ("^kit/msbuild/" nsre "\\.[^/]+/")) {
      split(substr(k, length("kit/msbuild/") + 1), seg, "/"); m = substr(seg[1], length(ns) + 2)
      if (!(m in listed)) { if (!(seg[1] in reported)) problem("kit/msbuild/" seg[1] ": a module folder kit/kit.modules does not list"); reported[seg[1]] = 1; continue }
      if (seg[2] == "res" || (seg[3] == "" && (seg[2] == m ".props" || seg[2] == m ".targets"))) continue
      if (seg[3] == "" && !(k in isdir)) problem(k ": a module holds only " m ".props, " m ".targets and res/")
    }
    for (k in exists) if (k ~ "^kit/msbuild/[^/]+$" && !(k in isdir)) problem(k ": kit/msbuild holds the module folders only")
    for (k in exists) if (k ~ "^kit/[^/]+$" && k !~ /^kit\/(Sdk\.props|Sdk\.targets|kit\.modules|kit\.renames|kit\.oldparts|kit\.checks|msbuild|res)$/) problem(k ": kit/ holds Sdk.props, Sdk.targets, kit.modules, kit.renames, kit.oldparts, kit.checks, msbuild/ and res/ only")
    relative = 0
    for (i = 1; i <= nl; i++) {
      split(links[i], l, "\t"); src = l[2]; ln = l[3]; base = l[4]; target = l[5]
      if (target ~ /^(https?|mailto):/) continue
      relative++
      path = target; anchor = ""
      if (index(target, "#")) { path = substr(target, 1, index(target, "#") - 1); anchor = substr(target, index(target, "#") + 1) }
      if (path == "") dest = src
      else {
        if (path !~ /^\.\.?\//) problem(src ":" ln ": link " target " must start with ./ or ../")
        dest = norm((base == "" ? "" : base "/") path)
        if (!(dest in exists)) { problem(src ":" ln ": link " target " points at a missing file"); continue }
      }
      if (anchor != "" && dest ~ /\.md$/ && !((dest "#" anchor) in slug)) problem(src ":" ln ": link " target " names a heading that does not exist")
    }
    if (problems) { print "docs-check: " problems " problem(s)"; exit 1 }
    printf "docs-check: %d properties and items, %d codes documented, %d diagnostics with a HelpLink, %d modules; %d relative links resolve\n", n, nc, nd, nm, relative
  }' "$work/properties" "$work/items" "$work/codes" "$work/diagnostics" "$work/elements" "$work/oldspelling" "$work/paths" "$work/dirs" "$work/modules" "$work/realnames" "$work/charrefs" "$work/docs.tsv"
