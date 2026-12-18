# Retired names: every public property and item has a line in the Core part's guard, and a name set under
# its spelling before 11.0.0 (tools/kit-names) stops the build with DASDKCORE005, from a project file,
# the command line or the environment, naming the new spelling.
# Sourced by tests/suite.sh after tests/sdk.sh: uses its sdk_* helpers, $sdk_out, $sample_src and $clean_env.

rn_guard="$here/kit/msbuild/DragoAnt.MSBuildKit.Core/renamed.properties.targets"
rn_rp=$retired_property_prefix
# rn_drift <guard file>: prints "missing <set> <name>" for a public name without a guard line in that set, "extra
# <set> <name>" for a guard line without a public name; the sets are "retired" (the names before 11.0.0) and
# "kit" (the kit's names, read by a copy with prefixes of its own), and "kit-prefix" when the kit's prefix the
# guard writes with a character reference is not the one in tools/kit-names.
rn_drift() {
  { sh "$here/tools/docs-check.sh" --list properties; sh "$here/tools/docs-check.sh" --list items; } | cut -f1 \
    | sed -n "s/^$kit_property_prefix//p" | LC_ALL=C sort -u > "$sdk_out/retired-public"
  rd_enc=$(sed -n "s#.*<_${kit_property_prefix}KitPrefix>\\(.*\\)</_${kit_property_prefix}KitPrefix>.*#\\1#p" "$1")
  rd_dec=$(printf '%s' "$rd_enc" | awk '{ while (match($0, /&#[0-9]+;/)) $0 = substr($0, 1, RSTART - 1) sprintf("%c", substr($0, RSTART + 2, RLENGTH - 3) + 0) substr($0, RSTART + RLENGTH); print }')
  [ -n "$rd_enc" ] && [ "$rd_dec" = "$kit_property_prefix" ] && [ "$rd_enc" != "$rd_dec" ] || echo "kit-prefix $rd_enc"
  for rd_set in retired:RetiredPrefix:"$retired_property_prefix" kit:KitPrefix:"$rd_enc"; do
    rd_name=${rd_set%%:*}; rd_rest=${rd_set#*:}; rd_was=${rd_rest%%:*}; rd_pre=${rd_rest#*:}
    awk -v was="Was=\"\$(_${kit_property_prefix}$rd_was)\"" -v pre="$rd_pre" 'index($0, was) && match($0, /Include="[^"]*"/) {
        n = substr($0, RSTART + 9, RLENGTH - 10); if (index($0, "(" pre n ")")) print n }' "$1" | LC_ALL=C sort -u > "$sdk_out/retired-guarded"
    LC_ALL=C comm -23 "$sdk_out/retired-public" "$sdk_out/retired-guarded" | sed "s/^/missing $rd_name /"
    LC_ALL=C comm -13 "$sdk_out/retired-public" "$sdk_out/retired-guarded" | sed "s/^/extra $rd_name /"
  done
}
rn_left=$(rn_drift "$rn_guard")
[ -z "$rn_left" ] && pass "retired names: the guard has a line per public property and item under the retired and the kit's prefix ($(grep -c . "$sdk_out/retired-public") each)" \
  || bad "retired names: the guard and the public names differ: $(echo $rn_left)"
grep -v 'Include="VersionStrategy"' "$rn_guard" > "$sdk_out/retired-guard-dropped.targets"
[ "$(rn_drift "$sdk_out/retired-guard-dropped.targets" | tr '\n' ' ')" = "missing retired VersionStrategy missing kit VersionStrategy " ] \
  && pass "retired names: the drift check reports a public property the guard lacks" || bad "retired names: the drift check missed a dropped line"
awk -v rp="$rn_rp" '/Include="Branch"/ { o = $0; gsub(/Branch/, "NoSuchName", o); print o } { print }' "$rn_guard" > "$sdk_out/retired-guard-extra.targets"
[ "$(rn_drift "$sdk_out/retired-guard-extra.targets" | tr '\n' ' ')" = "extra retired NoSuchName extra kit NoSuchName " ] \
  && pass "retired names: the drift check reports a guard line for a name the kit lacks" || bad "retired names: the drift check missed an extra line"
sed "s#<_${kit_property_prefix}KitPrefix>[^<]*<#<_${kit_property_prefix}KitPrefix>\&\#88;X_<#" "$rn_guard" > "$sdk_out/retired-guard-prefix.targets"
rn_drift "$sdk_out/retired-guard-prefix.targets" | grep -q '^kit-prefix ' \
  && pass "retired names: the drift check reports a kit prefix that tools/kit-names no longer has" || bad "retired names: the drift check missed a stale kit prefix"

rn_repo="$sdk_out/retired"
sdk_convert "$sample_src" "$rn_repo" || bad "retired names: the sample did not convert"
rn_lib="$rn_repo/src/DragoAnt.Samples.MinimalLibrary/DragoAnt.Samples.MinimalLibrary.csproj"
# rn_check <label> <log> [env...] -- [msbuild args...]: runs the guard target alone.
rn_check() {
  rc_label="$1"; rc_log="$sdk_out/retired-$2.log"; shift 2; rc_env=""
  while [ $# -gt 0 ] && [ "$1" != -- ]; do rc_env="$rc_env $1"; shift; done; shift
  # shellcheck disable=SC2086
  $clean_env $sdk_env $rc_env dotnet msbuild "$rn_lib" -nologo "-t:_${kit_property_prefix}ValidateRetiredNames" "$@" > "$rc_log" 2>&1
}
rn_check clean clean -- && pass "retired names: a repository with the new names passes the guard" \
  || { bad "retired names: the guard failed a clean repository (see $sdk_out/retired-clean.log)"; grep -m 3 error "$sdk_out/retired-clean.log"; }
# rn_expect <label> <log> <retired name> <new name>: the guard named both.
rn_expect() {
  if grep "error ${kit_code_prefix}CORE005: Set under names this SDK does not read" "$sdk_out/retired-$2.log" | grep -q "[:;] $3 is now $4[;.]"; then pass "retired names: $1 fails with ${kit_code_prefix}CORE005 naming $4"
  else bad "retired names: $1: no ${kit_code_prefix}CORE005 for $3 (see $sdk_out/retired-$2.log)"; grep -m 3 error "$sdk_out/retired-$2.log"; fi
}
rn_check "-p:" cmdline -- "-p:${rn_rp}Branch=main" || :
rn_expect "-p:${rn_rp}Branch" cmdline "${rn_rp}Branch" "${kit_property_prefix}Branch"
rn_upper=$(printf '%sBuildNumber' "$rn_rp" | tr '[:lower:]' '[:upper:]')
rn_check env env "$rn_upper=5" -- || :
rn_expect "the environment variable $rn_upper" env "${rn_rp}BuildNumber" "${kit_property_prefix}BuildNumber"
cp "$rn_lib" "$sdk_out/retired-lib.csproj"
awk -v rp="$rn_rp" '{ print } /<PropertyGroup>/ && !done { print "    <" rp "VersionStrategy>Manual</" rp "VersionStrategy>"; done = 1 }
  /^<\/Project>/ { exit }' "$sdk_out/retired-lib.csproj" | sed '$d' > "$rn_lib"
printf '  <ItemGroup>\n    <%sRestrictPackageReference Include="Newtonsoft.Json" Type="Error" />\n  </ItemGroup>\n</Project>\n' "$rn_rp" >> "$rn_lib"
rn_check "a project file" project -- || :
rn_expect "a property in the project file" project "${rn_rp}VersionStrategy" "${kit_property_prefix}VersionStrategy"
rn_expect "an item in the project file" project "${rn_rp}RestrictPackageReference" "${kit_property_prefix}RestrictPackageReference"
rm -rf "$rn_repo"
