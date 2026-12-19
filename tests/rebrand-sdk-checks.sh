# Rebranded SDK, continued: packs the copy tests/rebrand.sh wrote in $rb_a (with its local/ additions) and
# runs a subset of the Sdk-delivery checks against it under the fixture's names: properties, build, tests,
# a CI pack with the package checks, a check firing under its renamed code and help link, a part switch,
# the required-parts error, and GitLab versions with the GitHub part left out.
# Sourced by tests/rebrand.sh.

rb_gl="GITLAB_CI=true CI_PIPELINE_ID=1234567890 CI_PIPELINE_IID=42 CI_COMMIT_SHA=0123456789abcdef0123456789abcdef01234567 CI_PROJECT_URL=https://gitlab.example.com/group/project CI_SERVER_HOST=gitlab.example.com CI_SERVER_URL=https://gitlab.example.com"
rb_nupkg=""
if rb_nupkg=$(sh "$rb_a/gen/pack.sh" "$sdk_version" "$sdk_feed" 2> "$rb_out/pack.log") && [ -f "$rb_nupkg" ]; then
  pass "rebrand: gen/pack.sh packs $rb_id $sdk_version"
else
  bad "rebrand: gen/pack.sh (see $rb_out/pack.log)"; tail -n 20 "$rb_out/pack.log"; rb_nupkg=""
fi
if [ -n "$rb_nupkg" ]; then
  zip_list "$rb_nupkg" | sort > "$rb_out/nupkg.files"
  zip_cat "$rb_nupkg" "$rb_id.nuspec" | tr -d '\r' > "$rb_out/nuspec"
  rb_missing=""
  for f in Sdk/Sdk.props Sdk/Sdk.targets Sdk/kit.parts Sdk/msbuild/init.props Sdk/msbuild/Northwind.Build.Core/init.props \
      Sdk/local/local.props Sdk/local/after.props Sdk/local/before.targets Sdk/local/after.targets Sdk/local/Extra/extra.props README.md package.icon.png THIRD-PARTY-NOTICES.txt; do
    grep -qx "$f" "$rb_out/nupkg.files" || rb_missing="$rb_missing $f"
  done
  [ -z "$rb_missing" ] && pass "rebrand: the package holds Sdk/, the kit renamed, local/, the readme, icon and licence notice" \
    || bad "rebrand: the package lacks:$rb_missing (see $rb_out/nupkg.files)"
  grep -q '<packageType name="MSBuildSdk"' "$rb_out/nuspec" && grep -q '<authors>Northwind</authors>' "$rb_out/nuspec" \
    && ! LC_ALL=C grep -Eiq 'dragoant|msbuildkit|mskit' "$rb_out/nuspec" "$rb_out/nupkg.files" \
    && pass "rebrand: the nuspec is an MSBuildSdk by Northwind, and no entry or nuspec field names the kit" \
    || bad "rebrand: the nuspec or the file list (see $rb_out/nuspec, $rb_out/nupkg.files)"
fi

rb_sample="$rb_out/sample"
sdk_convert "$sample_src" "$rb_sample" "$rb_id" && pass "rebrand: the sample converts to $rb_id" || bad "rebrand: the sample did not convert to $rb_id"
rb_lib="$rb_sample/src/DragoAnt.Samples.MinimalLibrary/DragoAnt.Samples.MinimalLibrary.csproj"
# The copy stops on the kit's names, so the sample moves to the copy's prefixes, as a repository would.
sh "$here/tools/rename-consumer.sh" --repo "$rb_sample" --from-property-prefix "$kit_property_prefix" --from-code-prefix "$kit_code_prefix" \
  --to-property-prefix NWB_ --to-code-prefix NWB > "$rb_out/sample-rename.log" 2>&1 || bad "rebrand: renaming the sample (see $rb_out/sample-rename.log)"
sdk_props "$rb_lib" NWB_Part_Core ManufacturerName Authors NWB_FixtureLocalPart NWB_Trace NWB_Part_Vcs_GitHub DASDK_Part_Core > "$rb_out/sample.props"
grep -qx 'NWB_Part_Core=true' "$rb_out/sample.props" && grep -qx 'ManufacturerName=Northwind' "$rb_out/sample.props" && grep -qx 'Authors=Northwind' "$rb_out/sample.props" \
  && grep -qx 'NWB_Part_Vcs_GitHub=' "$rb_out/sample.props" && grep -qx 'DASDK_Part_Core=' "$rb_out/sample.props" \
  && pass "rebrand: the sample loads the kit as NWB_*, owned by Northwind, with no GitHub part and no DASDK_ property" \
  || bad "rebrand: sample properties: $(tr '\n' ' ' < "$rb_out/sample.props") (see $sdk_out/props.err)"
grep -qx 'NWB_FixtureLocalPart=on' "$rb_out/sample.props" && grep -qx 'NWB_Trace=;org-before-props;org-after-props;org-before-targets;org-after-targets' "$rb_out/sample.props" \
  && pass "rebrand: local/local.props, the part it imports, after.props, before.targets and after.targets load from the package, in order" \
  || bad "rebrand: the local/ additions did not load: $(tr '\n' ' ' < "$rb_out/sample.props")"

$clean_env $sdk_env dotnet build "$rb_sample/MinimalLibrary.slnx" -c Release -nologo > "$rb_out/build.log" 2>&1 \
  && pass "rebrand: the sample builds on $rb_id" || { bad "rebrand: build (see $rb_out/build.log)"; grep -m 3 "error" "$rb_out/build.log"; }
if [ "$run_tests" -eq 1 ]; then
  (cd "$rb_sample" && $clean_env $sdk_env dotnet test --solution MinimalLibrary.slnx -c Release --no-build) > "$rb_out/test.log" 2>&1 \
    && pass "rebrand: the sample tests pass on $rb_id" || { bad "rebrand: tests (see $rb_out/test.log)"; tail -n 20 "$rb_out/test.log"; }
fi

# shellcheck disable=SC2086
if $clean_env $sdk_env NWB_Part_Vcs_GitLab=true $rb_gl CI_COMMIT_REF_NAME=v0.1.0 CI_COMMIT_TAG=v0.1.0 \
    dotnet pack "$rb_sample/MinimalLibrary.slnx" -c Release -nologo -o "$rb_out/packages" > "$rb_out/sample-pack.log" 2>&1; then
  rb_pkg="$rb_out/packages/DragoAnt.Samples.MinimalLibrary.0.1.0.nupkg"
  zip_cat "$rb_pkg" DragoAnt.Samples.MinimalLibrary.nuspec 2> /dev/null | tr -d '\r' > "$rb_out/sample.nuspec" || true
  zip_cat "$rb_pkg" icon.png > "$rb_out/sample-icon.png" 2> /dev/null || true
  grep -qF '<authors>Northwind</authors>' "$rb_out/sample.nuspec" && grep -qF 'Northwind Traders</copyright>' "$rb_out/sample.nuspec" \
    && grep -qF '<releaseNotes>https://gitlab.example.com/group/project/-/releases/v0.1.0</releaseNotes>' "$rb_out/sample.nuspec" \
    && cmp -s "$rb_out/sample-icon.png" "$rb_icon" \
    && pass "rebrand: a GitLab tag build packs 0.1.0 with the checks as errors, Northwind as owner and the --icon" \
    || bad "rebrand: the packed sample (see $rb_out/sample.nuspec)"
else
  bad "rebrand: GitLab tag pack (see $rb_out/sample-pack.log)"; grep -m 3 "error" "$rb_out/sample-pack.log"
fi

rb_checks="$rb_out/checks"
sdk_convert "$fixtures_src" "$rb_checks" "$rb_id" || bad "rebrand: the package-check fixtures did not convert"
sed 's/DASDK_/NWB_/g' "$rb_checks/BadPackage/BadPackage.csproj" > "$rb_checks/BadPackage/BadPackage.csproj.new" && mv "$rb_checks/BadPackage/BadPackage.csproj.new" "$rb_checks/BadPackage/BadPackage.csproj"
$clean_env $sdk_env dotnet pack "$rb_checks/BadPackage/BadPackage.csproj" -c Release -nologo -tl:on -o "$rb_out/checks-packages" \
  -p:NWB_PackageChecksAsErrors=False > "$rb_out/checks.log" 2>&1 || true
grep -qF "]8;;https://build.northwind.example/codes.md#nwbpkg001" "$rb_out/checks.log" && grep -q "NWBPKG001.*Package .BadPackage. has no real Description" "$rb_out/checks.log" \
  && ! grep -q 'DASDKPKG' "$rb_out/checks.log" \
  && pass "rebrand: a package check fires as NWBPKG001, linked to --help-url#nwbpkg001" || bad "rebrand: package checks under NWB (see $rb_out/checks.log)"

rb_ef=$(sdk_prop "$rb_lib" NWB_EFScriptsDir -p:NWB_Part_EF=true)
[ -n "$rb_ef" ] && [ -d "$rb_ef" ] && pass "rebrand: NWB_Part_EF=true loads the EF part" || bad "rebrand: NWB_Part_EF=true: NWB_EFScriptsDir='$rb_ef'"
if $clean_env $sdk_env dotnet build "$rb_lib" -c Release -nologo -p:NWB_Part_Core=false > "$rb_out/required.log" 2>&1; then
  bad "rebrand: NWB_Part_Core=false built; expected NWBCORE002"
else
  grep -q "error NWBCORE002: NWB_Part_Core is set" "$rb_out/required.log" && pass "rebrand: NWB_Part_Core=false fails with NWBCORE002" \
    || { bad "rebrand: NWB_Part_Core=false failed without NWBCORE002 (see $rb_out/required.log)"; grep -m 3 "error" "$rb_out/required.log"; }
fi
rb_env_saved="$sdk_env"
sdk_env="$rb_env_saved NWB_Part_Vcs_GitLab=true $rb_gl CI_COMMIT_REF_NAME=main"
rb_version=$(sdk_prop "$rb_lib" Version)
sdk_env="$rb_env_saved NWB_Part_Vcs_GitLab=true $rb_gl CI_COMMIT_REF_NAME=feat/x CI_MERGE_REQUEST_IID=15"
rb_mr=$(sdk_prop "$rb_lib" Version)
sdk_env="$rb_env_saved"
[ "$rb_version" = 0.1.0-ci.42 ] && [ "$rb_mr" = 0.1.0-pr.15.42 ] && pass "rebrand: GitLab variables without the GitHub part: main -> $rb_version, merge request 15 -> $rb_mr" \
  || bad "rebrand: GitLab versions: main '$rb_version', merge request '$rb_mr' (see $sdk_out/props.err)"

# A repository that sets the kit's public hooks keeps them, and the organisation's files load as well:
# the organisation's before and after files enclose the repository's, in both phases.
mkdir -p "$rb_sample/hooks"
for rb_h in before.props after.props before.targets after.targets; do rb_trace "$rb_sample/hooks/$rb_h" "repo-${rb_h%%.*}-${rb_h#*.}"; done
awk '/<Import Project="Sdk.props"/ { print "  <PropertyGroup>"
       print "    <NWB_BeforeInitProps>$(MSBuildThisFileDirectory)hooks/before.props</NWB_BeforeInitProps>"
       print "    <NWB_AfterInitProps>$(MSBuildThisFileDirectory)hooks/after.props</NWB_AfterInitProps>"
       print "    <NWB_BeforeInitTargets>$(MSBuildThisFileDirectory)hooks/before.targets</NWB_BeforeInitTargets>"
       print "    <NWB_AfterInitTargets>$(MSBuildThisFileDirectory)hooks/after.targets</NWB_AfterInitTargets>"
       print "  </PropertyGroup>" } { print }' "$rb_sample/Directory.Build.props" > "$rb_sample/Directory.Build.props.new" \
  && mv "$rb_sample/Directory.Build.props.new" "$rb_sample/Directory.Build.props"
rb_order=$(sdk_prop "$rb_lib" NWB_Trace)
[ "$rb_order" = ";org-before-props;repo-before-props;repo-after-props;org-after-props;org-before-targets;repo-before-targets;repo-after-targets;org-after-targets" ] \
  && pass "rebrand: with the repository's NWB_Before/AfterInitProps/Targets set, both its files and the organisation's load: org, repo, kit, repo, org" \
  || bad "rebrand: hook order with the repository's hooks: '$rb_order' (see $sdk_out/props.err)"
