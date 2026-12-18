# tools/rebrand-sdk.sh changes the property prefix and the code prefix independently, although the kit's two
# share one stem: each kind of name (property, target name, code, help anchor) takes the prefix given for it.
# Sourced by tests/rebrand.sh: uses pass, bad, $out and $here.

rp_out="$out/rebrand-prefixes"
rm -rf "$rp_out"; mkdir -p "$rp_out"
rp_kp=$kit_property_prefix rp_kc=$kit_code_prefix
# rp_has <dir> <property prefix> <code prefix>: the four kinds of name under those prefixes, as grep patterns.
rp_has() {
  rh_s=${2%_} rh_l=$(printf '%s' "$3" | tr '[:upper:]' '[:lower:]')
  for rh_p in "<${2}Part_EF[ >]" "\"Validate${rh_s}TestsDirSet\"" "\"${3}CORE004\"" "#${rh_l}core004"; do
    LC_ALL=C grep -rqE -e "$rh_p" "$1" || { echo "missing $rh_p"; return 1; }
  done
}
# rp_left <dir> <pattern>...: the first pattern still found, if any.
rp_left() { rl_d=$1; shift; for rl_p in "$@"; do LC_ALL=C grep -rqE -e "$rl_p" "$rl_d" && { echo "$rl_p"; return 0; }; done; return 1; }
rp_kl=$(printf '%s' "$rp_kc" | tr '[:upper:]' '[:lower:]')
for rp_case in "neither||" "property-only|Acme_|" "code-only||ACME" "both|Acme_|ACME"; do
  rp_name=${rp_case%%|*} rp_rest=${rp_case#*|}; rp_pp=${rp_rest%|*} rp_cp=${rp_rest#*|}
  set -- --out "$rp_out/$rp_name" --package-id Contoso.Build.Sdk --prefix Contoso.Build --manufacturer Contoso --full-manufacturer "Contoso Ltd"
  [ -z "$rp_pp" ] || set -- "$@" --property-prefix "$rp_pp"
  [ -z "$rp_cp" ] || set -- "$@" --code-prefix "$rp_cp"
  rp_wp=${rp_pp:-$rp_kp} rp_wc=${rp_cp:-$rp_kc}
  if ! sh "$here/tools/rebrand-sdk.sh" "$@" > "$rp_out/$rp_name.log" 2>&1; then
    bad "rebrand prefixes: $rp_name: the tool failed (see $rp_out/$rp_name.log)"; tail -n 3 "$rp_out/$rp_name.log"
  elif ! rp_why=$(rp_has "$rp_out/$rp_name/gen/Sdk" "$rp_wp" "$rp_wc"); then
    bad "rebrand prefixes: $rp_name: $rp_why under $rp_wp / $rp_wc"
  elif rp_why=$(set --; [ -z "$rp_pp" ] || set -- "<${rp_kp}Part_EF[ >]" "\"Validate${rp_kp%_}TestsDirSet\""
      [ -z "$rp_cp" ] || set -- "$@" "\"${rp_kc}CORE004\"" "#${rp_kl}core004"; [ $# -gt 0 ] && rp_left "$rp_out/$rp_name/gen/Sdk" "$@"); then
    bad "rebrand prefixes: $rp_name: $rp_why is still under the kit's prefix"
  else
    pass "rebrand prefixes: $rp_name: properties and target names under $rp_wp, codes and help anchors under $rp_wc"
  fi
done
rm -rf "$rp_out"
