# Switching a repository between the two company modes: one company layer (tests/fixtures/CompanyModes) packed
# as an extension SDK that imports this one, and as a copy from da-sdk-gen generate. A consumer built
# on each, with da-sdk-gen rename run between them, evaluates the same values (the prefix aside); the
# same switch without the rename gives different ones, and switching back restores every file.
# Sourced by tests/suite.sh after tests/sdk.sh: uses its sdk_* helpers, $sdk_out, $sdk_feed, $sdk_version,
# $sample_src and $clean_env.

cm="$sdk_out/company-modes"
cm_fixture="$here/tests/fixtures/CompanyModes"
cm_ext=DragoAnt.Fixture.SwitchSdk cm_copy=Switchco.Build.Sdk cm_pp=SWB_ cm_cp=SWB
rm -rf "$cm"; mkdir -p "$cm"
# The properties docs/how-tos/switching-company-modes.md compares, each under the prefix of the mode.
cm_names="Authors Company Copyright NoWarn TargetFrameworks IsPackable @Module_EF @Module_Packaging @Module_GitLab @PrereleasePackagePrefix
  @IsStableBranchRegex @TestsAssertions @VersionStrategy @SlnFileDirectory @Templates @TestingFramework"

cp -R "$cm_fixture/Extension" "$cm/ext-src"; cp "$cm_fixture/layer.props" "$cm/layer.props"
sed "s/@KIT_SDK_VERSION@/$sdk_version/" "$cm_fixture/Extension/Sdk/Sdk.props" > "$cm/ext-src/Sdk/Sdk.props"
sed "s/@KIT_SDK_VERSION@/$sdk_version/" "$cm_fixture/Extension/Sdk/Sdk.targets" > "$cm/ext-src/Sdk/Sdk.targets"
$clean_env dotnet pack "$cm/ext-src/$cm_ext.csproj" -nologo -c Release "-p:Version=$sdk_version" -o "$sdk_feed" > "$cm/ext-pack.log" 2>&1 \
  || bad "company modes: the extension SDK did not pack (see $cm/ext-pack.log)"
# The copy: the same layer, renamed to the copy's prefixes, as its custom file.
mkdir -p "$cm/copy/company"; cp "$cm/layer.props" "$cm/copy/company/layer.props"
sh "$here/tools/da-sdk-gen.sh" rename --repo "$(sdk_native "$cm/copy/company")" --from-property-prefix "$kit_property_prefix" --from-code-prefix "$kit_code_prefix" \
  --to-property-prefix "$cm_pp" --to-code-prefix "$cm_cp" > "$cm/copy-layer.log" 2>&1 || bad "company modes: renaming the layer for the copy (see $cm/copy-layer.log)"
printf 'prefix Switchco.Build\nmanufacturer Switchco\nfull-manufacturer Switchco Ltd\nproperty-prefix %s\ncode-prefix %s\nlicense MIT\nci gitlab\ncustom props-before company/layer.props\n' \
  "$cm_pp" "$cm_cp" > "$cm/copy/sdk.conf"
if sh "$here/tools/da-sdk-gen.sh" generate "$(sdk_native "$cm/copy/sdk.conf")" > "$cm/copy.log" 2>&1; then
  sh "$cm/copy/gen/pack.sh" "$sdk_version" "$sdk_feed" > "$cm/copy-pack.log" 2>&1 || bad "company modes: the copy did not pack (see $cm/copy-pack.log)"
else
  bad "company modes: da-sdk-gen generate (see $cm/copy.log)"
fi

cm_repo="$cm/consumer"
sdk_convert "$sample_src" "$cm_repo" "$cm_ext" || bad "company modes: the consumer did not convert"
cm_lib="$cm_repo/src/DragoAnt.Samples.MinimalLibrary/DragoAnt.Samples.MinimalLibrary.csproj"
sed "s#<PackageTags>#<${kit_property_prefix}TestsAssertions>Shouldly</${kit_property_prefix}TestsAssertions>\n    <NoWarn>\$(NoWarn);${kit_code_prefix}VER007</NoWarn>\n    &#" \
  "$cm_lib" > "$cm_lib.new" && mv "$cm_lib.new" "$cm_lib"
cp -R "$cm_repo" "$cm/consumer-extension"
# cm_eval <label> <property prefix> <code prefix>: the listed properties of the consumer, the prefixes written as P_ and C.
cm_eval() {
  ce_args=""; for ce_n in $cm_names; do case "$ce_n" in @*) ce_args="$ce_args $2${ce_n#@}" ;; *) ce_args="$ce_args $ce_n" ;; esac; done
  # shellcheck disable=SC2086
  sdk_props "$cm_lib" $ce_args | grep -v '^MSBuildProjectName=' | sed "s/$2/P_/g; s/$3/C/g" > "$cm/$1.props"
  cp "$sdk_out/props.err" "$cm/$1.err" 2> /dev/null || :
}
# cm_rename <log> <from pp> <from cp> <to pp> <to cp> <from sdk> <to sdk>
cm_rename() {
  sh "$here/tools/da-sdk-gen.sh" rename --repo "$(sdk_native "$cm_repo")" --from-property-prefix "$2" --from-code-prefix "$3" --to-property-prefix "$4" \
    --to-code-prefix "$5" --from-sdk "$6" --to-sdk "$7" > "$cm/$1.log" 2>&1 || bad "company modes: da-sdk-gen rename (see $cm/$1.log)"
}
cm_eval extension "$kit_property_prefix" "$kit_code_prefix"
grep -qx 'Company=Switchco Ltd' "$cm/extension.props" && grep -qx 'P_TestsAssertions=Shouldly' "$cm/extension.props" \
  && pass "company modes: on the extension SDK the consumer gets the company layer and its own settings" \
  || bad "company modes: extension values: $(tr '\n' ' ' < "$cm/extension.props") (see $cm/extension.err)"

# The switch without renaming the properties: the copy ignores the kit's names, so the values must differ.
cm_rename sdk-only "$kit_property_prefix" "$kit_code_prefix" "$kit_property_prefix" "$kit_code_prefix" "$cm_ext" "$cm_copy"
cm_eval unrenamed "$cm_pp" "$cm_cp"
cmp -s "$cm/extension.props" "$cm/unrenamed.props" \
  && bad "company modes: the comparison did not notice a switch without the rename" \
  || pass "company modes: a switch without the rename changes evaluated values, and the comparison reports it ($(diff "$cm/extension.props" "$cm/unrenamed.props" | grep -c '^>') differ)"
rm -rf "$cm_repo"; cp -R "$cm/consumer-extension" "$cm_repo"

cm_rename to-copy "$kit_property_prefix" "$kit_code_prefix" "$cm_pp" "$cm_cp" "$cm_ext" "$cm_copy"
cm_eval copy "$cm_pp" "$cm_cp"
if [ -s "$cm/copy.props" ] && diff "$cm/extension.props" "$cm/copy.props" > "$cm/switch.diff"; then
  pass "company modes: extension -> copy: the consumer evaluates the same $(grep -c . "$cm/copy.props") properties"
else
  bad "company modes: extension and copy differ (see $cm/switch.diff, $cm/copy.err)"; head -n 10 "$cm/switch.diff"
fi
$clean_env $sdk_env dotnet build "$cm_lib" -c Release -nologo > "$cm/copy-build.log" 2>&1 \
  && pass "company modes: the consumer builds on the copy" || { bad "company modes: build on the copy (see $cm/copy-build.log)"; grep -m 3 error "$cm/copy-build.log"; }
cm_rename to-extension "$cm_pp" "$cm_cp" "$kit_property_prefix" "$kit_code_prefix" "$cm_copy" "$cm_ext"
rm -rf "$cm_repo/src/DragoAnt.Samples.MinimalLibrary/bin" "$cm_repo/src/DragoAnt.Samples.MinimalLibrary/obj" "$cm_repo/.msbuild"
diff -r "$cm/consumer-extension" "$cm_repo" > "$cm/back.diff" 2>&1 \
  && pass "company modes: copy -> extension gives every file of the consumer back" || bad "company modes: switching back (see $cm/back.diff)"
cm_eval back "$kit_property_prefix" "$kit_code_prefix"
cmp -s "$cm/extension.props" "$cm/back.props" && pass "company modes: back on the extension SDK the values are as before" \
  || bad "company modes: values after switching back differ (diff $cm/extension.props $cm/back.props)"
rm -rf "$cm"
