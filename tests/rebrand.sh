# Rebranded SDK: tools/rebrand-sdk.sh writes an independent copy of the SDK under a fixture identity with
# every option used. The copy must carry no trace of the kit's names, come out byte-identical from a
# second run, keep what an organisation adds in local/, refuse to overwrite an edit inside gen/, and pass
# a subset of the Sdk-delivery checks under its own names.
# Sourced by tests/suite.sh after tests/sdk.sh: uses its sdk_* helpers, $sdk_feed, $sdk_version and $sdk_env.

rb_out="$out/rebrand"
rb_icon="$here/tests/fixtures/Rebrand/icon.png"
rb_id=Northwind.Build.Sdk
rm -rf "$rb_out"; mkdir -p "$rb_out"

# rb_run <tool> <out-dir> [more args...]: the tool with the fixture identity.
rb_run() {
  rr_tool="$1"; rr_dir="$2"; shift 2
  sh "$rr_tool" --out "$rr_dir" --package-id "$rb_id" --prefix Northwind.Build --manufacturer Northwind \
    --full-manufacturer "Northwind Traders" --property-prefix NWB_ --code-prefix NWB \
    --help-url https://build.northwind.example/codes.md --without Vcs.GitHub --icon "$rb_icon" "$@"
}
# rb_scan <dir> [strict]: every path, and every file holding, any case of the kit's names and prefixes; the
# licence notice aside, unless strict, and the retired prefix in the guard that reports it. A missing
# directory is reported, so it never reads as a clean scan.
rb_scan() {
  rs_keep='^\./gen/THIRD-PARTY-NOTICES\.txt$'; [ "${2:-}" != strict ] || rs_keep='^$'
  [ -d "$1" ] || { echo "rb_scan: no such directory: $1"; return 0; }
  # Under set -e a subshell stops at the first failing command, so a file-name search with no match must not end it.
  rs_names="dragoant|msbuildkit|${kit_code_prefix}|${kit_property_prefix%_}" rs_old=${retired_property_prefix%_}
  (cd "$1" && { find . | LC_ALL=C grep -Ei "$rs_names|$rs_old" || :
    LC_ALL=C grep -raEil "$rs_names" . | grep -v "$rs_keep" || :
    LC_ALL=C grep -raEil "$rs_old" . | grep -v "$rs_keep" | grep -v '/Northwind\.Build\.Core/renamed\.properties\.targets$' || :; }) | LC_ALL=C sort -u
}

rb_a="$rb_out/a"; rb_b="$rb_out/b"
rb_t0=$(date +%s)
if rb_run "$here/tools/rebrand-sdk.sh" "$rb_a" > "$rb_out/a.log" 2>&1 && rb_run "$here/tools/rebrand-sdk.sh" "$rb_b" > "$rb_out/b.log" 2>&1; then
  pass "rebrand: tools/rebrand-sdk.sh writes $rb_id with every option, twice ($(( $(date +%s) - rb_t0 ))s)"
else
  bad "rebrand: tools/rebrand-sdk.sh failed (see $rb_out/a.log, $rb_out/b.log)"; cat "$rb_out/a.log" "$rb_out/b.log"
fi
diff -r "$rb_a" "$rb_b" > "$rb_out/determinism.diff" 2>&1 && pass "rebrand: two runs write byte-identical output" \
  || { bad "rebrand: two runs differ (see $rb_out/determinism.diff)"; head -n 10 "$rb_out/determinism.diff"; }

rb_left=$(rb_scan "$rb_a")
[ -z "$rb_left" ] && pass "rebrand: no file name or file content holds dragoant, msbuildkit, $kit_property_prefix or $kit_code_prefix in any case, nor the retired prefix outside its guard" \
  || bad "rebrand: the old names are left in: $(echo $rb_left)"
cmp -s "$rb_a/gen/THIRD-PARTY-NOTICES.txt" "$here/LICENSE" && pass "rebrand: the licence notice ships verbatim" \
  || bad "rebrand: gen/THIRD-PARTY-NOTICES.txt is not the kit's LICENSE"
cmp -s "$rb_a/gen/Sdk/res/package.icon.png" "$rb_icon" && pass "rebrand: --icon replaces the default package icon" || bad "rebrand: the icon is not the --icon file"
# The scan must be able to fail: a name in a file name and a case variant in a file's content.
rb_bad="$rb_out/scan-proof"
cp -R "$rb_a" "$rb_bad"; printf 'see MsBuildKit\n' >> "$rb_bad/gen/README.md"
rb_left=$(rb_scan "$rb_bad")
[ "$rb_left" = "./gen/README.md" ] && pass "rebrand: the scan reports a name in a file's content when no file name matches" \
  || bad "rebrand: the scan missed a name in content only: '$(echo $rb_left)'"
: > "$rb_bad/local/notes.DRAGOANT.txt"
[ "$(rb_scan "$rb_bad" | tr '\n' ' ')" = "./gen/README.md ./local/notes.DRAGOANT.txt " ] \
  && pass "rebrand: the scan reports a planted MsBuildKit and DRAGOANT" || bad "rebrand: the scan missed a planted name: $(rb_scan "$rb_bad" | tr '\n' ' ')"
printf '# %sX\n' "$(printf '%s' "$kit_property_prefix" | tr '[:upper:]' '[:lower:]')" >> "$rb_bad/gen/Sdk/kit.parts"
printf '# %sBranch\n' "$retired_property_prefix" >> "$rb_bad/gen/pack.sh"
[ "$(rb_scan "$rb_bad" | tr '\n' ' ')" = "./gen/README.md ./gen/Sdk/kit.parts ./gen/pack.sh ./local/notes.DRAGOANT.txt " ] \
  && pass "rebrand: the scan reports the kit's prefix in any case and the retired one outside its guard" || bad "rebrand: the scan missed a planted prefix: $(rb_scan "$rb_bad" | tr '\n' ' ')"
rm -rf "$rb_bad"

# The tool refuses what it cannot rename: a link to the upstream project, and a stray name.
rb_src="$rb_out/src"
mkdir -p "$rb_src/tools" "$rb_src/kit" "$rb_src/sdk"
cp "$here/tools/rebrand-sdk.sh" "$here/tools/kit-names" "$rb_src/tools/"; cp "$here/LICENSE" "$rb_src/"; cp -R "$here/sdk/." "$rb_src/sdk/"
cp -R "$here/kit/msbuild" "$here/kit/res" "$here/kit/kit.parts" "$rb_src/kit/"
rb_core="$rb_src/kit/msbuild/DragoAnt.MSBuildKit.Core/core.common.props"
cp "$rb_core" "$rb_out/core.common.props"
rb_plant() { awk -v c="$1" '{ print } NR == 1 { print c }' "$rb_out/core.common.props" > "$rb_core"; }
rb_plant '  <!-- Issues: https://github.com/DragoAnt/MSBuildKit/issues -->'
rb_run "$rb_src/tools/rebrand-sdk.sh" "$rb_out/refused-link" > "$rb_out/refused-link.log" 2>&1 && rb_rc=0 || rb_rc=$?
[ "$rb_rc" -eq 2 ] && grep -q 'core.common.props:2: a link to the upstream project' "$rb_out/refused-link.log" && [ ! -d "$rb_out/refused-link/gen" ] \
  && pass "rebrand: a link to the upstream project fails the run (exit 2) and writes no gen/" \
  || bad "rebrand: a planted upstream link: exit $rb_rc (see $rb_out/refused-link.log)"
rb_plant '  <!-- Built with MSBuildKit. -->'
rb_run "$rb_src/tools/rebrand-sdk.sh" "$rb_out/refused-name" > "$rb_out/refused-name.log" 2>&1 && rb_rc=0 || rb_rc=$?
[ "$rb_rc" -eq 2 ] && grep -q 'core.common.props:2:MSBuildKit' "$rb_out/refused-name.log" && [ ! -d "$rb_out/refused-name/gen" ] \
  && pass "rebrand: a name it cannot rename fails the run (exit 2), naming the file and line" \
  || bad "rebrand: a planted MSBuildKit: exit $rb_rc (see $rb_out/refused-name.log)"
rb_plant '  <!-- Templates used to live in .mskit/.local/. -->'
rb_run "$rb_src/tools/rebrand-sdk.sh" "$rb_out/refused-legacy" > "$rb_out/refused-legacy.log" 2>&1 && rb_rc=0 || rb_rc=$?
[ "$rb_rc" -eq 2 ] && grep -q 'core.common.props:2: the folder name .mskit/ is on disk' "$rb_out/refused-legacy.log" && [ ! -d "$rb_out/refused-legacy/gen" ] \
  && pass "rebrand: a literal legacy folder name fails the run (exit 2) instead of being renamed" \
  || bad "rebrand: a planted .mskit/.local/: exit $rb_rc (see $rb_out/refused-legacy.log)"
cp "$rb_out/core.common.props" "$rb_core"
printf 'x\n' > "$(dirname "$rb_core")/notes.dragoant.txt"
rb_run "$rb_src/tools/rebrand-sdk.sh" "$rb_out/refused-file" > "$rb_out/refused-file.log" 2>&1 && rb_rc=0 || rb_rc=$?
[ "$rb_rc" -eq 2 ] && grep -q 'Northwind.Build.Core/notes.dragoant.txt' "$rb_out/refused-file.log" && [ ! -d "$rb_out/refused-file/gen" ] \
  && pass "rebrand: a file name it cannot rename fails the run (exit 2), naming the file" \
  || bad "rebrand: a planted notes.dragoant.txt: exit $rb_rc (see $rb_out/refused-file.log)"
rm -rf "$rb_src"

# Re-run rule: local/ is the organisation's and stays as it is; gen/ is the tool's, and an edit there is
# reported and left alone until --force.
mkdir -p "$rb_a/local/Extra"
printf '<Project>\n  <PropertyGroup>\n    <NWB_FixtureLocalPart>on</NWB_FixtureLocalPart>\n  </PropertyGroup>\n</Project>\n' > "$rb_a/local/Extra/extra.props"
# rb_trace <file> <label> [import]: a file that appends <label> to NWB_Trace, so the import order can be read back.
rb_trace() {
  { printf '<Project>\n  <PropertyGroup>\n    <NWB_Trace>$(NWB_Trace);%s</NWB_Trace>\n  </PropertyGroup>\n' "$2"
    [ -z "${3:-}" ] || printf '  <Import Project="$(MSBuildThisFileDirectory)%s" />\n' "$3"
    printf '</Project>\n'; } > "$1"
}
rb_trace "$rb_a/local/local.props" org-before-props Extra/extra.props
rb_trace "$rb_a/local/after.props" org-after-props
rb_trace "$rb_a/local/before.targets" org-before-targets
rb_trace "$rb_a/local/after.targets" org-after-targets
cp -R "$rb_a/local" "$rb_out/local.saved"
if rb_run "$here/tools/rebrand-sdk.sh" "$rb_a" > "$rb_out/rerun.log" 2>&1 && diff -r "$rb_out/local.saved" "$rb_a/local" > /dev/null && diff -r "$rb_b/gen" "$rb_a/gen" > /dev/null; then
  pass "rebrand: a re-run keeps an added part and an edited local/local.props, and rewrites gen/ the same"
else
  bad "rebrand: re-run with local changes (see $rb_out/rerun.log)"
fi
printf '<!-- local edit -->\n' >> "$rb_a/gen/Sdk/msbuild/init.props"
rb_run "$here/tools/rebrand-sdk.sh" "$rb_a" > "$rb_out/rerun-edited.log" 2>&1 && rb_rc=0 || rb_rc=$?
[ "$rb_rc" -eq 3 ] && grep -q 'changed  gen/Sdk/msbuild/init.props' "$rb_out/rerun-edited.log" && tail -n 1 "$rb_a/gen/Sdk/msbuild/init.props" | grep -q 'local edit' \
  && pass "rebrand: an edit inside gen/ is reported (exit 3) and left in place" || bad "rebrand: an edit inside gen/: exit $rb_rc (see $rb_out/rerun-edited.log)"
rb_run "$here/tools/rebrand-sdk.sh" "$rb_a" --force > "$rb_out/rerun-force.log" 2>&1 && diff -r "$rb_b/gen" "$rb_a/gen" > /dev/null \
  && pass "rebrand: --force regenerates gen/ over the edit" || bad "rebrand: --force (see $rb_out/rerun-force.log)"
rm -rf "$rb_b" "$rb_out/local.saved"

. "$here/tests/rebrand-omit-notice.sh"
. "$here/tests/rebrand-sdk-checks.sh"
. "$here/tests/rebrand-legacy-folders.sh"
. "$here/tests/rebrand-kit-names.sh"
. "$here/tests/rebrand-prefixes.sh"
