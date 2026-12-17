# Sdk delivery, continued: part switches with their requirements, a company SDK that loads the kit SDK
# at a fixed version, and a nested global.json. Sourced by tests/sdk.sh after it converted the sample.

sdk_env_saved="$sdk_env"
sdk_ef=$(sdk_prop "$sdk_lib" MSKit_EFScriptsDir)
[ -z "$sdk_ef" ] && pass "sdk: optional part EF is off by default" || bad "sdk: EF loaded without MSKit_Part_EF (MSKit_EFScriptsDir='$sdk_ef')"
sdk_ef=$(sdk_prop "$sdk_lib" MSKit_EFScriptsDir -p:MSKit_Part_EF=true)
[ -n "$sdk_ef" ] && [ -d "$sdk_ef" ] && pass "sdk: MSKit_Part_EF=true loads the EF part" || bad "sdk: MSKit_Part_EF=true: MSKit_EFScriptsDir='$sdk_ef'"

sdk_tfm=$(sdk_prop "$sdk_lib" IsNET10 -p:TargetFramework=net10.0)
[ "$sdk_tfm" = True ] && pass "sdk: default part TfmConstants is on (IsNET10=True)" || bad "sdk: TfmConstants by default: IsNET10='$sdk_tfm'"
sdk_tfm=$(sdk_prop "$sdk_lib" IsNET10 -p:TargetFramework=net10.0 -p:MSKit_Part_TfmConstants=false)
[ -z "$sdk_tfm" ] && pass "sdk: MSKit_Part_TfmConstants=false switches the default part off" || bad "sdk: MSKit_Part_TfmConstants=false: IsNET10='$sdk_tfm'"

# Testing requires TfmConstants: a repository that switches it off still gets it, and test projects build.
sdk_tests_proj="$sdk_sample/tests/DragoAnt.Samples.MinimalLibrary.Tests/DragoAnt.Samples.MinimalLibrary.Tests.csproj"
sdk_env="$sdk_env_saved MSKit_Part_TfmConstants=false"
sdk_tfm_on=$(sdk_prop "$sdk_tests_proj" MSKit_Part_TfmConstants)
$clean_env $sdk_env dotnet build "$sdk_tests_proj" -c Release -nologo > "$sdk_out/tfm-required.log" 2>&1 && sdk_tfm_build=ok || sdk_tfm_build=failed
sdk_env="$sdk_env_saved"
[ "$sdk_tfm_on" = true ] && [ "$sdk_tfm_build" = ok ] \
  && pass "sdk: MSKit_Part_TfmConstants=false in the repository: Testing turns it back on and the tests build" \
  || { bad "sdk: TfmConstants off: MSKit_Part_TfmConstants='$sdk_tfm_on', tests build $sdk_tfm_build (see $sdk_out/tfm-required.log)"; grep -m 2 "error" "$sdk_out/tfm-required.log"; }

# Core and Trunk cannot be switched off: the build fails with MSKITCORE002 naming the property.
# A part that is merely a default (Vcs.GitHub) still can.
for sdk_req in Core Trunk; do
  if $clean_env $sdk_env dotnet build "$sdk_lib" -c Release -nologo "-p:MSKit_Part_$sdk_req=false" > "$sdk_out/required-$sdk_req.log" 2>&1; then
    bad "sdk: MSKit_Part_$sdk_req=false built; expected MSKITCORE002"
  elif grep -q "error MSKITCORE002: MSKit_Part_$sdk_req is set" "$sdk_out/required-$sdk_req.log"; then
    pass "sdk: MSKit_Part_$sdk_req=false fails with MSKITCORE002 naming the property"
  else
    bad "sdk: MSKit_Part_$sdk_req=false failed without MSKITCORE002 for it (see $sdk_out/required-$sdk_req.log)"; grep -m 3 "error" "$sdk_out/required-$sdk_req.log"
  fi
done
$clean_env $sdk_env dotnet build "$sdk_lib" -c Release -nologo -p:MSKit_Part_Vcs_GitHub=false > "$sdk_out/required-vcs.log" 2>&1 \
  && pass "sdk: MSKit_Part_Vcs_GitHub=false builds: a default part can be switched off" \
  || { bad "sdk: MSKit_Part_Vcs_GitHub=false did not build (see $sdk_out/required-vcs.log)"; grep -m 3 "error" "$sdk_out/required-vcs.log"; }

# Each part that requires others on, its requirements set off: every part it needs, directly or not,
# ends up on. The off values come from the environment, which a project may override; a -p cannot be.
sdk_reqs() {
  awk -v p="$1" '$1==p {for (i=3;i<=NF;i++) print $i}' "$out/parts.list" | while read -r sr_r; do echo "$sr_r"; sdk_reqs "$sr_r"; done
}
awk 'NF>2 {print $1}' "$out/parts.list" > "$sdk_out/parts.requiring"
while read -r sdk_part; do
  sdk_need=$(sdk_reqs "$sdk_part" | sort -u | tr . _ | sed 's/^/MSKit_Part_/' | tr '\n' ' ')
  sdk_env="$sdk_env_saved $(printf '%s\n' $sdk_need | sed 's/$/=false/' | tr '\n' ' ')"
  # shellcheck disable=SC2086
  sdk_off=$(sdk_props "$sdk_lib" $sdk_need "-p:MSKit_Part_$(printf '%s' "$sdk_part" | tr . _)=true" | grep '^MSKit_Part_' | grep -v '=true$' | tr '\n' ' ')
  [ -z "$sdk_off" ] && pass "sdk: MSKit_Part_$(printf '%s' "$sdk_part" | tr . _)=true turns on $sdk_need" \
    || bad "sdk: $sdk_part on, required parts still off: $sdk_off"
done < "$sdk_out/parts.requiring"
sdk_env="$sdk_env_saved"

sdk_company_src="$sdk_out/company-sdk"
rm -rf "$sdk_company_src"; cp -R "$sdk_fixture/CompanySdk" "$sdk_company_src"
for f in "$sdk_company_src"/Sdk/Sdk.props "$sdk_company_src"/Sdk/Sdk.targets; do
  sed "s/@KIT_SDK_VERSION@/$sdk_version/" "$f" > "$f.new" && mv "$f.new" "$f"
done
if $clean_env dotnet pack "$sdk_company_src/DragoAnt.Fixture.CompanySdk.csproj" -nologo -c Release "-p:Version=$sdk_version" -o "$sdk_feed" > "$sdk_out/company-pack.log" 2>&1; then
  sdk_company="$sdk_out/company"
  sdk_convert "$sample" "$sdk_company" DragoAnt.Fixture.CompanySdk || bad "sdk: the company consumer did not convert"
  sdk_company_lib="$sdk_company/src/DragoAnt.Samples.MinimalLibrary/DragoAnt.Samples.MinimalLibrary.csproj"
  sdk_props "$sdk_company_lib" ManufacturerName MSKit_Delivery MSKit_Part_EF > "$sdk_out/company.props"
  grep -qx 'ManufacturerName=FixtureCompany' "$sdk_out/company.props" && grep -qx 'MSKit_Delivery=Sdk' "$sdk_out/company.props" \
    && grep -qx 'MSKit_Part_EF=true' "$sdk_out/company.props" \
    && pass "sdk: a company SDK sets its defaults and imports DragoAnt.MSBuildKit.Sdk with Version" \
    || bad "sdk: company SDK properties: $(tr '\n' ' ' < "$sdk_out/company.props") (see $sdk_out/props.err)"
  $clean_env $sdk_env dotnet build "$sdk_company_lib" -c Release -nologo > "$sdk_out/company-build.log" 2>&1 \
    && pass "sdk: the sample builds on the company SDK" || { bad "sdk: build on the company SDK (see $sdk_out/company-build.log)"; grep -m 3 "error" "$sdk_out/company-build.log"; }
else
  bad "sdk: the company SDK fixture did not pack (see $sdk_out/company-pack.log)"
fi

# A nested global.json makes its folder the root of the projects below it; a MSKit_SlnFileDirectory set
# before the import (here from the environment, as a project-level value) overrides it.
mkdir -p "$sdk_sample/nested/Nested"
cp "$sdk_sample/global.json" "$sdk_sample/nested/global.json"
cp "$sdk_fixture/Nested/Nested.csproj" "$sdk_sample/nested/Nested/Nested.csproj"
sdk_props "$sdk_sample/nested/Nested/Nested.csproj" MSKit_SlnFileDirectory _MSKit_DbpFilePath MSKit_Delivery > "$sdk_out/nested.props"
grep -q '^MSKit_SlnFileDirectory=.*/sdk/sample/nested/$' "$sdk_out/nested.props" \
  && pass "sdk: below a nested global.json the root is that folder" || bad "sdk: nested root: $(tr '\n' ' ' < "$sdk_out/nested.props") (see $sdk_out/props.err)"
grep -q '^_MSKit_DbpFilePath=.*sdk.\{1,2\}sample.\{1,2\}Directory\.Build\.props$' "$sdk_out/nested.props" \
  && pass "sdk: below a nested global.json the shared TargetFrameworks come from the importing Directory.Build.props" \
  || bad "sdk: nested Directory.Build.props lookup: $(grep _MSKit_DbpFilePath "$sdk_out/nested.props")"
sdk_env="$sdk_env_saved MSKit_SlnFileDirectory=$(sdk_native "$sdk_sample")/"
sdk_override=$(sdk_prop "$sdk_sample/nested/Nested/Nested.csproj" MSKit_SlnFileDirectory)
sdk_env="$sdk_env_saved"
case "$sdk_override" in */sdk/sample/) pass "sdk: MSKit_SlnFileDirectory overrides the global.json root" ;; *) bad "sdk: MSKit_SlnFileDirectory override -> '$sdk_override'" ;; esac
