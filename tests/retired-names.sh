# Retired names: the kit's own copy guards every public property and item under its spelling before 11.0.0
# (retired-prefix in sdk.conf; da-sdk-gen generate writes the lines), so a name set under it stops the build, from a
# project file, the command line or the environment, naming the new spelling.
# Sourced by tests/suite.sh after tests/sdk.sh: uses its sdk_* helpers, $sdk_out, $sample_src and $clean_env.

rn_rp=$retired_property_prefix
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
  if grep "error ${kit_code_prefix}CORE005: Ignored old names are set" "$sdk_out/retired-$2.log" | grep -F " $3 (now $4)" > /dev/null; then pass "retired names: $1 fails with ${kit_code_prefix}CORE005 naming $4"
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
