# Module switches, the old part switches (DASDKCORE007), a company SDK that loads the kit SDK at a fixed
# version, and a nested global.json. Sourced by tests/suite.sh after tests/sdk.sh.

sdk_env_saved="$sdk_env"
sdk_ef=$(sdk_prop "$sdk_lib" DASDK_EFScriptsDir)
[ -z "$sdk_ef" ] && pass "sdk: optional module EF is off by default" || bad "sdk: EF loaded without DASDK_Module_EF (DASDK_EFScriptsDir='$sdk_ef')"
sdk_ef=$(sdk_prop "$sdk_lib" DASDK_EFScriptsDir -p:DASDK_Module_EF=true)
[ -n "$sdk_ef" ] && [ -f "$sdk_ef/add-migration.ps1" ] && pass "sdk: DASDK_Module_EF=true loads the EF module and its scripts" || bad "sdk: DASDK_Module_EF=true: DASDK_EFScriptsDir='$sdk_ef'"

sdk_tests_proj="$sdk_sample/tests/DragoAnt.Samples.MinimalLibrary.Tests/DragoAnt.Samples.MinimalLibrary.Tests.csproj"
sdk_tst=$(sdk_props "$sdk_tests_proj" IsTestsProject UseMicrosoftTestingPlatformRunner | tr '\n' ' ')
[ "$sdk_tst" = "MSBuildProjectName=DragoAnt.Samples.MinimalLibrary.Tests IsTestsProject=True UseMicrosoftTestingPlatformRunner=true " ] \
  && pass "sdk: default module Testing is on (a test project on xUnit v3 and Microsoft.Testing.Platform)" || bad "sdk: Testing by default: $sdk_tst"
sdk_tst=$(sdk_props "$sdk_tests_proj" IsTestsProject -p:DASDK_Module_Testing=false | tr '\n' ' ')
[ "$sdk_tst" = "MSBuildProjectName=DragoAnt.Samples.MinimalLibrary.Tests IsTestsProject= " ] \
  && pass "sdk: DASDK_Module_Testing=false switches the default module off" || bad "sdk: DASDK_Module_Testing=false: $sdk_tst"
sdk_tfm=$(sdk_prop "$sdk_lib" IsNET10 -p:TargetFramework=net10.0)
[ "$sdk_tfm" = True ] && pass "sdk: Core sets the target framework constants (IsNET10=True)" || bad "sdk: IsNET10='$sdk_tfm'"

$clean_env $sdk_env dotnet build "$sdk_lib" -c Release -nologo -p:DASDK_Module_GitHub=false > "$sdk_out/module-github.log" 2>&1 \
  && pass "sdk: DASDK_Module_GitHub=false builds: a default module can be switched off" \
  || { bad "sdk: DASDK_Module_GitHub=false did not build (see $sdk_out/module-github.log)"; grep -m 3 "error" "$sdk_out/module-github.log"; }

# A part switch of the releases before modules stops the build with DASDKCORE007 naming what replaced it.
for sdk_old in "DASDK_Part_Vcs_GitLab:DASDK_Module_GitLab" "DASDK_Part_Testing_XUnit_v3:DASDK_Module_Testing" "DASDK_Part_Core:nothing: Core cannot be switched off"; do
  sdk_o=${sdk_old%%:*}; sdk_n=${sdk_old#*:}
  if $clean_env $sdk_env dotnet build "$sdk_lib" -c Release -nologo "-p:$sdk_o=true" > "$sdk_out/old-part.log" 2>&1; then
    bad "sdk: $sdk_o=true built; expected DASDKCORE007"
  elif grep -qF "error DASDKCORE007: Old part switches are set and ignored: $sdk_o (now $sdk_n)" "$sdk_out/old-part.log"; then
    pass "sdk: $sdk_o=true fails with DASDKCORE007 naming $sdk_n"
  else
    bad "sdk: $sdk_o=true failed without DASDKCORE007 for it (see $sdk_out/old-part.log)"; grep -m 3 "error" "$sdk_out/old-part.log"
  fi
done
rm -f "$sdk_out/old-part.log"

sdk_company_src="$sdk_out/company-sdk"
rm -rf "$sdk_company_src"; cp -R "$sdk_fixture/CompanySdk" "$sdk_company_src"
for f in "$sdk_company_src"/Sdk/Sdk.props "$sdk_company_src"/Sdk/Sdk.targets; do
  sed "s/@KIT_SDK_VERSION@/$sdk_version/" "$f" > "$f.new" && mv "$f.new" "$f"
done
if $clean_env dotnet pack "$sdk_company_src/DragoAnt.Fixture.CompanySdk.csproj" -nologo -c Release "-p:Version=$sdk_version" -o "$sdk_feed" > "$sdk_out/company-pack.log" 2>&1; then
  sdk_company="$sdk_out/company"
  sdk_convert "$sample_src" "$sdk_company" DragoAnt.Fixture.CompanySdk || bad "sdk: the company consumer did not convert"
  sdk_company_lib="$sdk_company/src/DragoAnt.Samples.MinimalLibrary/DragoAnt.Samples.MinimalLibrary.csproj"
  sdk_props "$sdk_company_lib" ManufacturerName DASDK_Module_EF > "$sdk_out/company.props"
  grep -qx 'ManufacturerName=FixtureCompany' "$sdk_out/company.props" \
    && grep -qx 'DASDK_Module_EF=true' "$sdk_out/company.props" \
    && pass "sdk: a company SDK sets its defaults and imports DragoAnt.Build.Sdk with Version" \
    || bad "sdk: company SDK properties: $(tr '\n' ' ' < "$sdk_out/company.props") (see $sdk_out/props.err)"
  $clean_env $sdk_env dotnet build "$sdk_company_lib" -c Release -nologo > "$sdk_out/company-build.log" 2>&1 \
    && pass "sdk: the sample builds on the company SDK" || { bad "sdk: build on the company SDK (see $sdk_out/company-build.log)"; grep -m 3 "error" "$sdk_out/company-build.log"; }
else
  bad "sdk: the company SDK fixture did not pack (see $sdk_out/company-pack.log)"
fi

# A nested global.json makes its folder the root of the projects below it; a DASDK_SlnFileDirectory set
# before the import (here from the environment, as a project-level value) overrides it.
mkdir -p "$sdk_sample/nested/Nested"
cp "$sdk_sample/global.json" "$sdk_sample/nested/global.json"
cp "$sdk_fixture/Nested/Nested.csproj" "$sdk_sample/nested/Nested/Nested.csproj"
sdk_props "$sdk_sample/nested/Nested/Nested.csproj" DASDK_SlnFileDirectory _DASDK_DbpFilePath > "$sdk_out/nested.props"
grep -q '^DASDK_SlnFileDirectory=.*/sdk/sample/nested/$' "$sdk_out/nested.props" \
  && pass "sdk: below a nested global.json the root is that folder" || bad "sdk: nested root: $(tr '\n' ' ' < "$sdk_out/nested.props") (see $sdk_out/props.err)"
grep -q '^_DASDK_DbpFilePath=.*sdk.\{1,2\}sample.\{1,2\}Directory\.Build\.props$' "$sdk_out/nested.props" \
  && pass "sdk: below a nested global.json the shared TargetFrameworks come from the importing Directory.Build.props" \
  || bad "sdk: nested Directory.Build.props lookup: $(grep _DASDK_DbpFilePath "$sdk_out/nested.props")"
sdk_env="$sdk_env_saved DASDK_SlnFileDirectory=$(sdk_native "$sdk_sample")/"
sdk_override=$(sdk_prop "$sdk_sample/nested/Nested/Nested.csproj" DASDK_SlnFileDirectory)
sdk_env="$sdk_env_saved"
case "$sdk_override" in */sdk/sample/) pass "sdk: DASDK_SlnFileDirectory overrides the global.json root" ;; *) bad "sdk: DASDK_SlnFileDirectory override -> '$sdk_override'" ;; esac
