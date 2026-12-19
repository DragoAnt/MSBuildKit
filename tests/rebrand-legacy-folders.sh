# Rebranded SDK, legacy folders: .toolkit/.local/ and .mskit/.local/ are folders on disk in repositories of old
# releases, not the kit's brand, so every copy keeps them as they are, with its prefixes kept or replaced.
# Sourced by tests/rebrand.sh after tests/rebrand-sdk-checks.sh: uses $rb_a, $rb_out, $rb_lib, $rb_sample, rb_run.

rb_k="$rb_out/kept-prefixes"
rb_run "$here/tools/rebrand-sdk.sh" "$rb_k" --property-prefix DASDK_ --code-prefix DASDK > "$rb_out/kept-prefixes.log" 2>&1 \
  || { bad "rebrand: a copy with the kit's prefixes kept (see $rb_out/kept-prefixes.log)"; cat "$rb_out/kept-prefixes.log"; }
# rb_legacy <label> <copy> <property prefix>: evaluates the copy's Core props on their own.
rb_legacy() {
  rl_probe="$rb_out/legacy-$1.proj"
  printf '<Project>\n  <Import Project="%s" />\n</Project>\n' "$(sdk_native "$2")/gen/Sdk/msbuild/Northwind.Build.Core/core.locals.props" > "$rl_probe"
  rl_got=$(sdk_props "$rl_probe" "_$3OldToolkitTemplatesDir" "_$3OldKitTemplatesDir" | sed -n 's/^_[A-Za-z]*_\(Old\)/\1/p' | tr '\n' ' ')
  [ "$rl_got" = "OldToolkitTemplatesDir=.toolkit/.local/ OldKitTemplatesDir=.mskit/.local/ " ] \
    && pass "rebrand: a copy with $1 prefixes still looks for .toolkit/.local/ and .mskit/.local/" \
    || bad "rebrand: legacy folders of a copy with $1 prefixes: '$rl_got' (see $sdk_out/props.err)"
  rm -f "$rl_probe"
}
rb_legacy kept "$rb_k" DASDK_
rb_legacy replaced "$rb_a" NWB_

mkdir -p "$rb_sample/.mskit/.local"
if $clean_env $sdk_env dotnet msbuild "$rb_lib" -nologo -t:_NWB_ValidateLocalFilesFolder > "$rb_out/legacy.log" 2>&1; then
  bad "rebrand: a repository with only .mskit/.local/ passed on $rb_id; expected NWBCORE003"
elif grep -q "error NWBCORE003: Local-file templates are in '.*/rebrand/sample/.mskit/.local/'" "$rb_out/legacy.log"; then
  pass "rebrand: a repository with only .mskit/.local/ fails with NWBCORE003 naming .mskit/.local/"
else
  bad "rebrand: only .mskit/.local/ on $rb_id (see $rb_out/legacy.log)"
fi
rm -rf "$rb_sample/.mskit"

# The guard of the names before 11.0.0 comes along, reporting under the copy's names.
if $clean_env $sdk_env dotnet msbuild "$rb_lib" -nologo -t:_NWB_ValidateRetiredNames "-p:${retired_property_prefix}Branch=main" > "$rb_out/retired.log" 2>&1; then
  bad "rebrand: ${retired_property_prefix}Branch passed on $rb_id; expected NWBCORE005"
elif grep -q "error NWBCORE005: .* ${retired_property_prefix}Branch is now NWB_Branch[;.]" "$rb_out/retired.log"; then
  pass "rebrand: a retired name fails with NWBCORE005 naming the copy's NWB_Branch"
else
  bad "rebrand: a retired name on $rb_id (see $rb_out/retired.log)"
fi
