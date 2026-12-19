# tools/rename-consumer.sh on a fixture repository written from one template: the input under the retired
# names, the expected result under the kit's. Look-alikes stay, files that ship in a package are only
# reported, bin, obj and .git are never touched, a second run changes nothing, and a round trip through a
# copy's prefixes gives the same files back. Sourced by tests/suite.sh: uses pass, bad, $out and $here.

rc_dir="$out/rename-consumer"
rm -rf "$rc_dir"; mkdir -p "$rc_dir"
# rc_write <dir> <property prefix> <code prefix>: the fixture repository under those names.
rc_write() {
  rw_p=$2 rw_c=$3 rw_s=${2%_} rw_l=$(printf '%s' "$3" | tr '[:upper:]' '[:lower:]')
  rw_rp=$retired_property_prefix rw_rc=$retired_code_prefix rw_rl=$(printf '%s' "$retired_code_prefix" | tr '[:upper:]' '[:lower:]')
  mkdir -p "$1/src/Lib" "$1/build" "$1/pack" "$1/bin" "$1/obj" "$1/.git" "$1/docs" "$1/.github/workflows"
  cat > "$1/Directory.Build.props" <<EOF
<Project>
  <PropertyGroup>
    <${rw_p}VersionStrategy>ReleaseTag</${rw_p}VersionStrategy>
    <${rw_p}Part_EF Condition="'\$(${rw_p}Part_EF)'==''">true</${rw_p}Part_EF>
    <NoWarn>\$(NoWarn);${rw_c}PKG001;${rw_c}VER006</NoWarn>
    <Mine>\$(_${rw_p}Private)</Mine>
    <LookAlikes>X${rw_rp}Foo;${rw_rp%_}chen;.${rw_rl}/.local/;${rw_rl}-manager;${rw_rc}PKG0011;X${rw_rc}PKG001;${rw_rc}PKG01;__${rw_rp}Foo</LookAlikes>
  </PropertyGroup>
  <Import Project="Sdk.props" Sdk="Fixture.Sdk" />
</Project>
EOF
  cat > "$1/src/Lib/Lib.csproj" <<EOF
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <${rw_p}RestrictPackageReference Include="Newtonsoft.Json" Type="Error" />
    <None Include="../../pack/shipped.props" Pack="true" PackagePath="buildTransitive/" />
  </ItemGroup>
  <Sdk Name="Fixture.Sdk" />
  <Target Name="Mine" BeforeTargets="Validate${rw_s}TestsDirSet" />
</Project>
EOF
  printf 'build:\n  script: dotnet build -p:%sBranch=main\n  variables:\n    %sDeferredVersion: "true"\n' "$rw_p" "$rw_p" > "$1/.github/workflows/ci.yml"
  printf 'See [%sPKG001](https://example.test/codes.md#%spkg001).\nUses Fixture.Sdk for builds.\n' "$rw_c" "$rw_l" > "$1/docs/README.md"
  printf 'No final newline: %sBranch' "$rw_p" > "$1/docs/no-eol.txt"
  printf 'CRLF: %sBranch\r\nNo final newline: %sPKG001' "$rw_p" "$rw_c" > "$1/docs/crlf-no-eol.txt"
  printf '{\n  "msbuild-sdks": { "Fixture.Sdk": "1.0.0" }\n}\n' > "$1/global.json"
  for rw_f in build/Pkg.targets pack/shipped.props bin/Out.props obj/Out.props .git/config; do
    printf '<Project><PropertyGroup><A>$(%sBranch)</A></PropertyGroup></Project>\n' "$rw_rp" > "$1/$rw_f"
  done
}
rc_tool="$here/tools/rename-consumer.sh"
rc_in="$rc_dir/repo"; rc_want="$rc_dir/want"
rc_write "$rc_in" "$retired_property_prefix" "$retired_code_prefix"
rc_write "$rc_want" "$kit_property_prefix" "$kit_code_prefix"
# The files that ship in a package, and bin, obj and .git, keep the retired names in both.
for f in build/Pkg.targets pack/shipped.props bin/Out.props obj/Out.props .git/config; do cp "$rc_in/$f" "$rc_want/$f"; done
cp -R "$rc_in" "$rc_dir/before"

sh "$rc_tool" --repo "$rc_in" --dry-run > "$rc_dir/dry.log" 2>&1 && rc_rc=0 || rc_rc=$?
[ "$rc_rc" -eq 3 ] && diff -r "$rc_dir/before" "$rc_in" > /dev/null \
  && grep -qx "Directory.Build.props:3: ${retired_property_prefix}VersionStrategy -> ${kit_property_prefix}VersionStrategy" "$rc_dir/dry.log" \
  && pass "rename-consumer: --dry-run prints file:line: old -> new, writes nothing and exits 3 for packed files" \
  || bad "rename-consumer: --dry-run: exit $rc_rc (see $rc_dir/dry.log)"
sh "$rc_tool" --repo "$rc_in" > "$rc_dir/run.log" 2>&1 && rc_rc=0 || rc_rc=$?
if [ "$rc_rc" -eq 3 ] && diff -r "$rc_want" "$rc_in" > "$rc_dir/run.diff" 2>&1; then
  pass "rename-consumer: properties, items, codes, help anchors and a target name are renamed; look-alikes are not"
else
  bad "rename-consumer: the renamed repository differs from the expected one: exit $rc_rc (see $rc_dir/run.diff)"; head -n 20 "$rc_dir/run.diff"
fi
for f in build/Pkg.targets pack/shipped.props; do
  grep -q "^$f:1: ${retired_property_prefix}Branch -> ${kit_property_prefix}Branch (review: ships in a package, not changed)$" "$rc_dir/run.log" \
    && pass "rename-consumer: $f ships in a package: reported for review, not changed" || bad "rename-consumer: $f not reported for review (see $rc_dir/run.log)"
done
grep -q '^\(bin\|obj\|\.git\)/' "$rc_dir/run.log" && bad "rename-consumer: bin, obj or .git was read (see $rc_dir/run.log)" \
  || pass "rename-consumer: bin, obj and .git are never read"
sh "$rc_tool" --repo "$rc_in" > "$rc_dir/again.log" 2>&1 || :
grep -q '^rename-consumer: 0 change(s) in 0 file(s)' "$rc_dir/again.log" && diff -r "$rc_want" "$rc_in" > /dev/null \
  && pass "rename-consumer: a second run changes nothing" || bad "rename-consumer: a second run (see $rc_dir/again.log)"

# Switching modes: the kit's prefixes to a copy's and back, with the SDK id, restores every file.
cp -R "$rc_in" "$rc_dir/kit-mode"
sh "$rc_tool" --repo "$rc_in" --from-property-prefix "$kit_property_prefix" --from-code-prefix "$kit_code_prefix" \
  --to-property-prefix NWB_ --to-code-prefix NWB --from-sdk Fixture.Sdk --to-sdk Northwind.Build.Sdk > "$rc_dir/to-copy.log" 2>&1 || :
rc_copy_ok=0
grep -q '<NWB_VersionStrategy>' "$rc_in/Directory.Build.props" && grep -q 'NWBPKG001;NWBVER006' "$rc_in/Directory.Build.props" \
  && grep -q 'BeforeTargets="ValidateNWBTestsDirSet"' "$rc_in/src/Lib/Lib.csproj" && grep -q '"Northwind.Build.Sdk"' "$rc_in/global.json" \
  && grep -q 'Sdk="Northwind.Build.Sdk"' "$rc_in/Directory.Build.props" \
  && grep -q '<Sdk Name="Northwind.Build.Sdk" />' "$rc_in/src/Lib/Lib.csproj" && grep -q '^Uses Fixture.Sdk for builds.$' "$rc_in/docs/README.md" && rc_copy_ok=1
sh "$rc_tool" --repo "$rc_in" --from-property-prefix NWB_ --from-code-prefix NWB --to-property-prefix "$kit_property_prefix" \
  --to-code-prefix "$kit_code_prefix" --from-sdk Northwind.Build.Sdk --to-sdk Fixture.Sdk > "$rc_dir/to-kit.log" 2>&1 || :
[ "$rc_copy_ok" -eq 1 ] && diff -r "$rc_dir/kit-mode" "$rc_in" > /dev/null \
  && pass "rename-consumer: kit prefixes -> a copy's (NWB_, NWB) -> back gives the same files; the SDK id changes only where an SDK is referenced" \
  || bad "rename-consumer: round trip through a copy's prefixes (see $rc_dir/to-copy.log, $rc_dir/to-kit.log)"

for rc_args in "--to-property-prefix $retired_property_prefix --to-code-prefix $retired_code_prefix" "--to-property-prefix ${retired_property_prefix}X_" \
    "--to-property-prefix Bad --to-code-prefix BAD"; do
  # shellcheck disable=SC2086
  sh "$rc_tool" --repo "$rc_in" $rc_args > "$rc_dir/refused.log" 2>&1 && rc_rc=0 || rc_rc=$?
  [ "$rc_rc" -eq 1 ] && pass "rename-consumer: refuses $rc_args" || bad "rename-consumer: $rc_args: exit $rc_rc (see $rc_dir/refused.log)"
done
rm -rf "$rc_dir"
