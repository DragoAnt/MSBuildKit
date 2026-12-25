# A generated copy at work: da-sdk-gen generate writes the company copy of samples/CompanyCopy/sdk.conf (with a fixture
# icon), gen/pack.sh packs it, and a subset of the Sdk-delivery checks runs against it under its own names: the
# package, the sample's properties (owner, modules, renamed property, families, Microsoft versions, the order of the
# custom files), build, tests, a GitLab tag pack, and the guards. The generator's own cases: tool/*.Tests.
# Sourced by tests/suite.sh after tests/sdk.sh: uses its sdk_* helpers, $sdk_feed and $sdk_version.

gn_out="$out/company-copy"
gn_id=Contoso.Build.Sdk
gn_a="$gn_out/a"
rm -rf "$gn_out"; mkdir -p "$gn_a"
cp "$here/samples/CompanyCopy/sdk.conf" "$gn_a/"; cp -R "$here/samples/CompanyCopy/company" "$gn_a/"
cp "$here/tests/fixtures/Generate/icon.png" "$gn_a/company/icon.png"
for gc_h in props-before props-after targets-before targets-after; do
  gc_ext=${gc_h%-*}
  printf '<Project>\n  <PropertyGroup>\n    <CTSDK_Trace>$(CTSDK_Trace);org-%s</CTSDK_Trace>\n  </PropertyGroup>\n</Project>\n' "$gc_h" > "$gn_a/company/trace-$gc_h.$gc_ext"
  printf 'custom %s company/trace-%s.%s\n' "$gc_h" "$gc_h" "$gc_ext" >> "$gn_a/sdk.conf"
done
printf 'icon company/icon.png\n' >> "$gn_a/sdk.conf"
if sh "$here/tools/da-sdk-gen.sh" generate "$(sdk_native "$gn_a/sdk.conf")" > "$gn_out/generate.log" 2>&1; then
  pass "company copy: da-sdk-gen generate writes $gn_id from samples/CompanyCopy/sdk.conf"
else bad "company copy: da-sdk-gen generate (see $gn_out/generate.log)"; cat "$gn_out/generate.log"; fi
if sh "$here/tools/da-sdk-gen.sh" generate "$(sdk_native "$gn_a/sdk.conf")" --check > "$gn_out/check.log" 2>&1 && grep -q 'no change' "$gn_out/check.log"; then
  pass "company copy: da-sdk-gen generate --check on the unchanged copy says no change"
else bad "company copy: --check on an unchanged copy (see $gn_out/check.log)"; fi
gn_gl="GITLAB_CI=true CI_PIPELINE_ID=1234567890 CI_PIPELINE_IID=42 CI_COMMIT_SHA=0123456789abcdef0123456789abcdef01234567 CI_PROJECT_URL=https://gitlab.example.com/group/project CI_SERVER_HOST=gitlab.example.com CI_SERVER_URL=https://gitlab.example.com"
gn_nupkg=""
if gn_nupkg=$(sh "$gn_a/gen/pack.sh" "$sdk_version" "$sdk_feed" 2> "$gn_out/pack.log") && [ -f "$gn_nupkg" ]; then
  pass "company copy: gen/pack.sh packs $gn_id $sdk_version"
else
  bad "company copy: gen/pack.sh (see $gn_out/pack.log)"; tail -n 20 "$gn_out/pack.log"; gn_nupkg=""
fi
if [ -n "$gn_nupkg" ]; then
  zip_list "$gn_nupkg" | sort > "$gn_out/nupkg.files"
  zip_cat "$gn_nupkg" "$gn_id.nuspec" | tr -d '\r' > "$gn_out/nuspec"
  gn_missing=""
  for f in Sdk/Sdk.props Sdk/Sdk.targets Sdk/msbuild/Contoso.Build.Core/Core.props \
      Sdk/msbuild/Contoso.Build.Families/Families.targets Sdk/custom/company/defaults.props Sdk/res/icon.png README.md THIRD-PARTY-NOTICES.txt; do
    [ "$(grep -cx "$f" "$gn_out/nupkg.files")" = 1 ] || gn_missing="$gn_missing $f"
  done
  [ -z "$gn_missing" ] && [ "$(grep -c '\.png$' "$gn_out/nupkg.files")" = 1 ] && [ "$(grep -c 'defaults\.props$' "$gn_out/nupkg.files")" = 1 ] \
    && pass "company copy: the package holds Sdk/ with the modules, each company file, the readme and licence notice once, and the company icon once" \
    || bad "company copy: the package lacks, or holds twice:$gn_missing (see $gn_out/nupkg.files)"
  gn_top=$(cd "$gn_a/gen" && ls -A | tr '\n' ' ')
  case " $gn_top" in *" Sdk "*|*" custom "*|*" msbuild "*|*" company "*|*".png "*) bad "company copy: gen/ is not flat or holds a company file: $gn_top" ;;
    *) pass "company copy: gen/ is flat (Sdk.props, Sdk.targets, a folder per module) and holds no company file, icon or readme" ;; esac
  grep -q '<packageType name="MSBuildSdk"' "$gn_out/nuspec" && grep -q '<authors>Contoso</authors>' "$gn_out/nuspec" \
    && ! LC_ALL=C grep -Eiq 'dragoant|msbuildkit|mskit|da-sdk-gen' "$gn_out/nuspec" "$gn_out/nupkg.files" \
    && pass "company copy: the nuspec is an MSBuildSdk by Contoso, and no entry or nuspec field names the kit" \
    || bad "company copy: the nuspec or the file list (see $gn_out/nuspec, $gn_out/nupkg.files)"
  ! grep -Eq '(^|/)(modules\.txt|\.features|\.manifest|GENERATED\.json)$' "$gn_out/nupkg.files" \
    && pass "company copy: the package carries nothing a consumer does not read (modules.txt, .features, .manifest)" \
    || bad "company copy: the package carries generator files (see $gn_out/nupkg.files)"
fi

gn_sample="$gn_out/sample"
sdk_convert "$sample_src" "$gn_sample" "$gn_id" && pass "company copy: the sample converts to $gn_id" || bad "company copy: the sample did not convert to $gn_id"
gn_lib="$gn_sample/src/DragoAnt.Samples.MinimalLibrary/DragoAnt.Samples.MinimalLibrary.csproj"
# The copy stops on the kit's names, so the sample moves to the copy's prefixes, as a repository would.
sh "$here/tools/da-sdk-gen.sh" rename --repo "$(sdk_native "$gn_sample")" --from-property-prefix "$kit_property_prefix" --from-code-prefix "$kit_code_prefix" \
  --to-property-prefix CTSDK_ --to-code-prefix CTSDK > "$gn_out/sample-rename.log" 2>&1 || bad "company copy: renaming the sample (see $gn_out/sample-rename.log)"
sdk_props "$gn_lib" ManufacturerName Authors CTSDK_Module_GitLab CTSDK_Module_GitHub CTSDK_StableBranchRegex CTSDK_IsStableBranchRegex CTSDK_Trace DASDK_Module_GitLab > "$gn_out/sample.props"
gn_want="ManufacturerName=Contoso Authors=Contoso CTSDK_Module_GitLab=true CTSDK_Module_GitHub= CTSDK_StableBranchRegex=^(main|release/.+)$ CTSDK_IsStableBranchRegex= CTSDK_Trace=;org-props-before;org-props-after;org-targets-before;org-targets-after DASDK_Module_GitLab="
[ "$(grep -v '^MSBuildProjectName=' "$gn_out/sample.props" | sed 's/\\u002B/+/g' | tr '\n' ' ')" = "$gn_want " ] \
  && pass "company copy: the sample loads the copy owned by Contoso, GitLab on, GitHub left out, the renamed property set by a custom file, the custom files in hook order" \
  || bad "company copy: sample properties: $(tr '\n' ' ' < "$gn_out/sample.props") (see $sdk_out/props.err)"
# The company layer of the three (neutral and the owner's: tests/direct-use.sh): what sdk.conf says, nothing of the kit's owner.
sdk_props "$gn_lib" TreatWarningsAsErrors IsPackable CTSDK_VersionStrategy CTSDK_PrereleasePackagePrefix PackageLicenseExpression NoWarn -p:CTSDK_IsDevEnv=False > "$gn_out/layer.props"
gn_want="TreatWarningsAsErrors=true IsPackable=true CTSDK_VersionStrategy=ReleaseTag CTSDK_PrereleasePackagePrefix= PackageLicenseExpression=MIT NoWarn=1701;1702 "
[ "$(grep -v '^MSBuildProjectName=' "$gn_out/layer.props" | tr '\n' ' ')" = "$gn_want" ] \
  && pass "company copy: warnings are errors, packing and the version strategy are the configuration's, and no prefix or NoWarn of the kit's owner" \
  || bad "company copy: the layer: $(tr '\n' ' ' < "$gn_out/layer.props"), expected $gn_want"
gn_items=$($clean_env $sdk_env dotnet msbuild "$gn_lib" -nologo -p:TargetFramework=net8.0 -getItem:PackageVersion 2> /dev/null | tr -d '\r' | tr -d ' \n')
# One item per line, its metadata in any order (the order differs between SDK lines).
gn_item() { printf '%s' "$gn_items" | tr '{' '\n' | grep -F "\"Identity\":\"$1\"" | grep -F "$2" | grep -F "$3" > /dev/null; }
gn_item Contoso.Platform.Abstractions '"Version":"2.4.0"' '"ControlledBy":"Contoso.Build.Families"' && gn_f=1 || gn_f=0
gn_item Contoso.Toolkit.Shared '"Identity"' '"Identity"' && gn_t=1 || gn_t=0
gn_item Microsoft.AspNetCore.Authentication.JwtBearer '"Version":"8.0.' '"Identity"' && gn_m=1 || gn_m=0
[ "$gn_f$gn_t$gn_m" = 101 ] && pass "company copy: a family with a default gives its versions, one without waits for its property, and the Microsoft module gives net8.0 the 8.0 line" \
  || bad "company copy: package versions (family $gn_f, family without default $gn_t, Microsoft $gn_m)"

$clean_env $sdk_env dotnet build "$gn_sample/MinimalLibrary.slnx" -c Release -nologo > "$gn_out/build.log" 2>&1 \
  && pass "company copy: the sample builds on $gn_id" || { bad "company copy: build (see $gn_out/build.log)"; grep -m 3 "error" "$gn_out/build.log"; }
if [ "$run_tests" -eq 1 ]; then
  (cd "$gn_sample" && $clean_env $sdk_env dotnet test --solution MinimalLibrary.slnx -c Release --no-build) > "$gn_out/test.log" 2>&1 \
    && pass "company copy: the sample tests pass on $gn_id" || { bad "company copy: tests (see $gn_out/test.log)"; tail -n 20 "$gn_out/test.log"; }
fi
# shellcheck disable=SC2086
if $clean_env $sdk_env $gn_gl CI_COMMIT_REF_NAME=v0.1.0 CI_COMMIT_TAG=v0.1.0 \
    dotnet pack "$gn_sample/MinimalLibrary.slnx" -c Release -nologo -o "$gn_out/packages" > "$gn_out/sample-pack.log" 2>&1; then
  gn_pkg="$gn_out/packages/DragoAnt.Samples.MinimalLibrary.0.1.0.nupkg"
  zip_cat "$gn_pkg" DragoAnt.Samples.MinimalLibrary.nuspec 2> /dev/null | tr -d '\r' > "$gn_out/sample.nuspec" || true
  zip_cat "$gn_pkg" icon.png > "$gn_out/sample-icon.png" 2> /dev/null || true
  grep -qF '<authors>Contoso</authors>' "$gn_out/sample.nuspec" && grep -qF 'Contoso Ltd</copyright>' "$gn_out/sample.nuspec" \
    && grep -qF 'contoso</tags>' "$gn_out/sample.nuspec" && grep -qF 'commit="0123456789abcdef0123456789abcdef01234567"' "$gn_out/sample.nuspec" \
    && grep -qF '<projectUrl>https://contoso.example/packages</projectUrl>' "$gn_out/sample.nuspec" && ! grep -q '<releaseNotes>' "$gn_out/sample.nuspec" \
    && cmp -s "$gn_out/sample-icon.png" "$here/tests/fixtures/Generate/icon.png" \
    && pass "company copy: a GitLab tag build packs 0.1.0 with Contoso as owner, the custom tag and project URL (so no GitLab release link), the CI commit and the icon" \
    || bad "company copy: the packed sample (see $gn_out/sample.nuspec)"
else
  bad "company copy: GitLab tag pack (see $gn_out/sample-pack.log)"; grep -m 3 "error" "$gn_out/sample-pack.log"
fi

# The guards under the copy's names: the company's retired and renamed names, and the old part switches it refuses.
# gn_guard <label> <target> <expected text> [msbuild args...]
gn_guard() {
  gg_label=$1 gg_target=$2 gg_want=$3; shift 3
  if $clean_env $sdk_env dotnet msbuild "$gn_lib" -nologo "-t:$gg_target" "$@" > "$gn_out/guard.log" 2>&1; then bad "company copy: $gg_label passed; expected: $gg_want"
  elif grep -qF "$gg_want" "$gn_out/guard.log"; then pass "company copy: $gg_label fails: $gg_want"
  else bad "company copy: $gg_label failed without '$gg_want' (see $gn_out/guard.log)"; grep -m 2 error "$gn_out/guard.log"; fi
}
gn_guard "the company's retired CT_PackageGitLabel" _CTSDK_ValidateRetiredNames "CT_PackageGitLabel (now CTSDK_PackageGitLabel)" -p:CT_PackageGitLabel=x
gn_guard "CTSDK_IsStableBranchRegex (renamed)" _CTSDK_ValidateRetiredNames "CTSDK_IsStableBranchRegex (now CTSDK_StableBranchRegex)" "-p:CTSDK_IsStableBranchRegex=x"
gn_guard "CTSDK_Part_Vcs_GitLab" _CTSDK_ValidateModuleSwitches "CTSDK_Part_Vcs_GitLab (now CTSDK_Module_GitLab)" -p:CTSDK_Part_Vcs_GitLab=true
mkdir -p "$gn_sample/.mskit/.local"
gn_guard "a repository with only .mskit/.local/" _CTSDK_ValidateLocalFilesFolder "error CTSDKCORE003: Local-file templates are in"
rm -rf "$gn_sample/.mskit"

# The package as a consumer receives it, checked against the configuration; the docs site of the copy.
if [ -n "$gn_nupkg" ]; then
  if sh "$here/tools/da-sdk-gen.sh" verify "$(sdk_native "$gn_nupkg")" --config "$(sdk_native "$gn_a/sdk.conf")" --expect-version "$sdk_version" > "$gn_out/verify.log" 2>&1; then
    pass "company copy: da-sdk-gen verify passes every check on the package ($(grep -c '^ok:' "$gn_out/verify.log"))"
  else bad "company copy: da-sdk-gen verify (see $gn_out/verify.log)"; grep -A2 '^FAIL' "$gn_out/verify.log" | sed -n '1,12p'; fi
  # A company file edited: gen/ does not change, and the next package carries the edit.
  printf '<!-- edited by the company -->\n' >> "$gn_a/company/packaging.targets"
  gn_edit="$gn_out/edited"; mkdir -p "$gn_edit"
  if sh "$here/tools/da-sdk-gen.sh" generate "$(sdk_native "$gn_a/sdk.conf")" --check > "$gn_out/check-edit.log" 2>&1 && grep -q 'no change' "$gn_out/check-edit.log" \
      && gn_ed=$(sh "$gn_a/gen/pack.sh" "$sdk_version-edit" "$gn_edit" 2> "$gn_out/pack-edit.log") \
      && zip_cat "$gn_ed" Sdk/custom/company/packaging.targets | grep 'edited by the company' > /dev/null; then
    pass "company copy: an edited company file needs no generate (--check: no change), and the next package carries the edit"
  else bad "company copy: an edited company file (see $gn_out/check-edit.log, $gn_out/pack-edit.log)"; fi
fi
if sh "$here/tools/da-sdk-gen.sh" docs "$(sdk_native "$gn_a/sdk.conf")" --out "$(sdk_native "$gn_out/site")" > "$gn_out/docs.log" 2>&1 \
    && grep -q 'id="ctsdkcore005"' "$gn_out/site/codes.html" && grep -q 'id="ctsdkstablebranchregex"' "$gn_out/site/custom.html" \
    && [ -f "$gn_out/site/pages/using.html" ] && ! LC_ALL=C grep -Eiq 'dragoant|msbuildkit|mskit|dasdk' "$gn_out/site"/*.html "$gn_out/site/pages"/*.html; then
  pass "company copy: da-sdk-gen docs writes the site: codes, properties, company files and pages, no name of the kit"
else bad "company copy: da-sdk-gen docs (see $gn_out/docs.log)"; tail -n 5 "$gn_out/docs.log"; fi
