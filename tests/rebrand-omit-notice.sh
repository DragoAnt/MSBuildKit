# Rebranded SDK without the notice: --omit-notice leaves the licence notice out, so the copy and its
# package must hold the kit's names nowhere, with no file exempt, and REBRAND.json records only that the
# notice is omitted. The flag takes no value.
# Sourced by tests/rebrand.sh: uses its rb_run, rb_scan, $rb_a and $rb_out.

rb_g="$rb_out/omit"; rb_g2="$rb_out/omit2"
if rb_run "$here/tools/rebrand-sdk.sh" "$rb_g" --omit-notice > "$rb_out/omit.log" 2>&1 \
    && rb_run "$here/tools/rebrand-sdk.sh" "$rb_g2" --omit-notice > "$rb_out/omit2.log" 2>&1; then
  diff -r "$rb_g" "$rb_g2" > "$rb_out/omit.diff" 2>&1 && pass "rebrand: --omit-notice writes byte-identical output twice" \
    || bad "rebrand: two --omit-notice runs differ (see $rb_out/omit.diff)"
else
  bad "rebrand: --omit-notice failed (see $rb_out/omit.log, $rb_out/omit2.log)"; cat "$rb_out/omit.log"
fi
rm -rf "$rb_g2"
[ ! -e "$rb_g/gen/THIRD-PARTY-NOTICES.txt" ] && ! grep -q 'THIRD-PARTY-NOTICES' "$rb_g/gen/$rb_id.csproj" "$rb_g/gen/README.md" \
  && pass "rebrand: --omit-notice writes no notices file and neither the project nor the readme names one" \
  || bad "rebrand: --omit-notice still writes or names THIRD-PARTY-NOTICES.txt"
rb_left=$(rb_scan "$rb_g" strict)
[ -z "$rb_left" ] && pass "rebrand: under --omit-notice no file is exempt and none holds the kit's names" \
  || bad "rebrand: under --omit-notice the old names are left in: $(echo $rb_left)"
# The strict scan must be able to fail: the default copy keeps the notice, and only the notice.
[ "$(rb_scan "$rb_a" strict | tr '\n' ' ')" = "./gen/THIRD-PARTY-NOTICES.txt " ] \
  && pass "rebrand: the strict scan reports the notice of a default copy, and nothing else" \
  || bad "rebrand: the strict scan of the default copy: '$(rb_scan "$rb_a" strict | tr '\n' ' ')'"
rb_notice=$(grep '"notice"' "$rb_g/gen/REBRAND.json")
[ "$rb_notice" = '  "notice": { "omitted": true },' ] && grep -qF -- '--omit-notice"' "$rb_g/gen/REBRAND.json" \
  && pass "rebrand: REBRAND.json records only that the notice is omitted, and its command repeats --omit-notice" \
  || bad "rebrand: REBRAND.json notice entry '$rb_notice' (see $rb_g/gen/REBRAND.json)"
grep -q '"notice"' "$rb_a/gen/REBRAND.json" && bad "rebrand: a default copy records a notice entry" \
  || pass "rebrand: a default copy's REBRAND.json has no notice entry"

if rb_gpkg=$(sh "$rb_g/gen/pack.sh" "$sdk_version" "$rb_out/omit-feed" 2> "$rb_out/omit-pack.log"); then
  rm -rf "$rb_out/omit-unpacked"; mkdir -p "$rb_out/omit-unpacked"
  (cd "$rb_out/omit-unpacked" && unzip -q "$rb_gpkg")
  rb_left=$(rb_scan "$rb_out/omit-unpacked" strict)
  [ ! -e "$rb_out/omit-unpacked/THIRD-PARTY-NOTICES.txt" ] && [ -f "$rb_out/omit-unpacked/Sdk/Sdk.props" ] && [ -z "$rb_left" ] \
    && pass "rebrand: the package of a --omit-notice copy has no notices file and no entry holds the kit's names" \
    || bad "rebrand: the --omit-notice package: $(echo $rb_left) (see $rb_out/omit-unpacked)"
  rm -rf "$rb_out/omit-unpacked" "$rb_out/omit-feed"
else
  bad "rebrand: the --omit-notice copy did not pack (see $rb_out/omit-pack.log)"
fi

# rb_refused <name> <expected message> <args...>: the tool must stop with exit 1 and that message, and write nothing.
rb_refused() {
  rf_name="$1"; rf_msg="$2"; shift 2
  rb_run "$here/tools/rebrand-sdk.sh" "$rb_out/refused-$rf_name" "$@" > "$rb_out/refused-$rf_name.log" 2>&1 && rf_rc=0 || rf_rc=$?
  [ "$rf_rc" -eq 1 ] && grep -qF -- "$rf_msg" "$rb_out/refused-$rf_name.log" && [ ! -d "$rb_out/refused-$rf_name" ] \
    && pass "rebrand: $rf_name is refused: $rf_msg" \
    || bad "rebrand: $rf_name: exit $rf_rc (see $rb_out/refused-$rf_name.log)"
}
rb_refused "--omit-notice with a value" "unknown argument 'Agreement 7'" --omit-notice "Agreement 7"
rb_refused "--separate-licence, removed" "unknown argument '--separate-licence'" --separate-licence "Agreement 7"
rm -rf "$rb_g"
