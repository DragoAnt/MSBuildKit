# Rebranded SDK, the kit's own names: a copy with a prefix of its own stops on a public property set under the
# kit's prefix, naming the copy's spelling; a copy that keeps the kit's prefix reads those names as its own.
# Neither copy holds the kit's prefix as a literal. Sourced by tests/rebrand.sh after
# tests/rebrand-legacy-folders.sh: uses $rb_a, $rb_k, $rb_out, $rb_lib, $rb_sample and $rb_id.

rk_name="${kit_property_prefix}Part_EF"
rk_dbp="$rb_sample/Directory.Build.props"
cp "$rk_dbp" "$rb_out/kit-names.dbp"
sed "s#<PropertyGroup>#&\n    <$rk_name>true</$rk_name>#" "$rb_out/kit-names.dbp" > "$rk_dbp"
if $clean_env $sdk_env dotnet msbuild "$rb_lib" -nologo -t:_NWB_ValidateRetiredNames > "$rb_out/kit-names.log" 2>&1; then
  bad "rebrand: $rk_name in a consumer passed on $rb_id; expected NWBCORE005"
elif grep "error NWBCORE005: " "$rb_out/kit-names.log" | grep -q "[:;] $rk_name is now NWB_Part_EF[;.]"; then
  pass "rebrand: $rk_name in a consumer of a NWB_ copy fails with NWBCORE005 naming NWB_Part_EF"
else
  bad "rebrand: $rk_name on $rb_id (see $rb_out/kit-names.log)"; grep -m 2 error "$rb_out/kit-names.log"
fi
cp "$rb_out/kit-names.dbp" "$rk_dbp"

# The kept-prefix copy, its guard evaluated on its own: the kit's names are its names.
rk_probe="$rb_out/kit-names-kept.proj"
printf '<Project>\n  <PropertyGroup>\n    <%s>true</%s>\n  </PropertyGroup>\n  <Import Project="%s" />\n  <Target Name="Probe" />\n</Project>\n' \
  "$rk_name" "$rk_name" "$(sdk_native "$rb_k")/gen/Sdk/msbuild/Northwind.Build.Core/renamed.properties.targets" > "$rk_probe"
$clean_env dotnet msbuild "$rk_probe" -nologo -t:Probe > "$rb_out/kit-names-kept.log" 2>&1 \
  && pass "rebrand: a copy that keeps the kit's prefix reads $rk_name without an error" \
  || { bad "rebrand: $rk_name on a kept-prefix copy (see $rb_out/kit-names-kept.log)"; grep -m 2 error "$rb_out/kit-names-kept.log"; }
rm -f "$rk_probe"

rk_lit=$(cd "$rb_a" && LC_ALL=C grep -rliF "${kit_property_prefix%_}" . || :)
[ -z "$rk_lit" ] && pass "rebrand: the NWB_ copy holds the kit's prefix nowhere, its guard included" \
  || bad "rebrand: the kit's prefix is a literal in the NWB_ copy: $(echo $rk_lit)"
rm -rf "$rb_k"
