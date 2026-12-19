# Local files: the templates folder defaults to <root>/.msbuild/.local/, and a repository that still has the
# .toolkit/.local/ or .mskit/.local/ of releases before 11.0 (and no .msbuild/.local/) fails with DASDKCORE003
# instead of building without its templates. Sourced by tests/suite.sh after tests/sdk.sh: uses its sdk_* helpers.

lf_dir="$sdk_out/local-files"
sdk_convert "$sample_src" "$lf_dir" || bad "local files: the sample did not convert"
lf_lib="$lf_dir/src/DragoAnt.Samples.MinimalLibrary/DragoAnt.Samples.MinimalLibrary.csproj"
lf_templates=$(sdk_prop "$lf_lib" DASDK_Templates)
case "$lf_templates" in */sdk/local-files/.msbuild/.local/) pass "local files: templates live under <root>/.msbuild/.local/" ;; *) bad "local files: DASDK_Templates='$lf_templates'" ;; esac

# lf_check <name> <fail|ok> [-p:...]: runs only the folder check, which InitialTargets would run first anyway.
lf_check() {
  lc_name="$1"; lc_expect="$2"; shift 2
  lc_log="$sdk_out/local-files-$(printf '%s' "$lc_name" | tr -c 'A-Za-z0-9' '-').log"
  if $clean_env dotnet msbuild "$lf_lib" -nologo -t:_DASDK_ValidateLocalFilesFolder "$@" > "$lc_log" 2>&1; then
    [ "$lc_expect" = ok ] && pass "local files: $lc_name passes" || bad "local files: $lc_name: expected DASDKCORE003, the check passed"
  elif grep -q "error DASDKCORE003" "$lc_log"; then
    [ "$lc_expect" = fail ] && pass "local files: $lc_name fails with DASDKCORE003" || bad "local files: $lc_name: false DASDKCORE003 (see $lc_log)"
  else
    bad "local files: $lc_name failed without DASDKCORE003 (see $lc_log)"
  fi
}

lf_check "no local folder" ok
mkdir -p "$lf_dir/.mskit/.local"
lf_check "only .mskit/.local/" fail
rmdir "$lf_dir/.mskit/.local" "$lf_dir/.mskit"
mkdir -p "$lf_dir/.toolkit/.local"
lf_check "only .toolkit/.local/" fail
lf_check "only .toolkit/.local/, DASDK_Templates set" ok "-p:DASDK_Templates=$(sdk_native "$lf_dir")/.toolkit/.local/"
lf_check "only .toolkit/.local/, the Locals parts off" ok -p:DASDK_Part_Locals_Compile=false -p:DASDK_Part_Locals_Secrets=false -p:DASDK_Part_Locals_DirectorySecrets=false
if $clean_env dotnet build "$lf_lib" -c Release -nologo > "$sdk_out/local-files-build.log" 2>&1; then
  bad "local files: a build with only .toolkit/.local/ succeeded; expected DASDKCORE003"
elif grep -q "error DASDKCORE003: Local-file templates are in '.*/local-files/.toolkit/.local/', but the kit reads them from '.*/local-files/.msbuild/.local/' now" "$sdk_out/local-files-build.log"; then
  pass "local files: a build with only .toolkit/.local/ fails with DASDKCORE003 naming both folders"
else
  bad "local files: the build failed without the expected DASDKCORE003 (see $sdk_out/local-files-build.log)"; grep -m 3 "error" "$sdk_out/local-files-build.log"
fi
mkdir -p "$lf_dir/.msbuild/.local"
lf_check "both folders" ok
rm -rf "$lf_dir/.msbuild" "$lf_dir/.toolkit"

# DASDKCORE003 decides before any Locals part writes: with user secrets, directory secrets or local compile, an
# old folder holding a real template must stop the build with nothing created under .msbuild/.local/.
lf_proj="$lf_dir/src/LocalFiles/LocalFiles.csproj"
mkdir -p "$lf_dir/src/LocalFiles"
cat > "$lf_proj" <<'XML'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFrameworks>net10.0</TargetFrameworks>
  </PropertyGroup>
  <ItemGroup Condition="'$(LfLocalCompile)'=='true'">
    <LocalCompile Include="LocalSettings.cs" />
  </ItemGroup>
</Project>
XML
lf_store="$sdk_out/local-files-store"
for lf_old in .toolkit .mskit; do
  for lf_part in secrets directory-secrets compile; do
    rm -rf "$lf_dir/.msbuild" "$lf_dir/.toolkit" "$lf_dir/.mskit" "$lf_store"
    lf_tpl="$lf_dir/$lf_old/.local"
    case "$lf_part" in
      secrets) lf_file=lf-secrets.secrets.json; lf_args="-p:UserSecretsId=lf-secrets" ;;
      directory-secrets) lf_file=Directory.Secrets.props; lf_args="-p:DASDK_SlnSecretsId=lf-dir -p:DASDK_UseSlnSecretsProps=True" ;;
      compile) lf_file=LocalCompile/LocalSettings.cs; lf_args="-p:UserSecretsId=lf-compile -p:LfLocalCompile=true -p:DASDK_Part_Locals_Secrets=false" ;;
    esac
    mkdir -p "$(dirname "$lf_tpl/$lf_file")"; printf 'old template\n' > "$lf_tpl/$lf_file"
    lf_name="$lf_part with only $lf_old/.local/"
    lf_log="$sdk_out/local-files-order-$lf_part$lf_old.log"
    # shellcheck disable=SC2086
    if $clean_env dotnet msbuild "$lf_proj" -nologo -t:GetTargetFrameworks $lf_args \
        "-p:DASDK_LocalSecretsBaseDirectory=$(sdk_native "$lf_store")/" > "$lf_log" 2>&1; then
      bad "local files: $lf_name: expected DASDKCORE003, the build passed (see $lf_log)"
    elif grep -q "error DASDKCORE003: Local-file templates are in '.*/local-files/$lf_old/.local/'" "$lf_log"; then
      pass "local files: $lf_name fails with DASDKCORE003 naming $lf_old/.local/"
    else
      bad "local files: $lf_name failed without DASDKCORE003 naming $lf_old/.local/ (see $lf_log)"
    fi
    [ ! -e "$lf_dir/.msbuild" ] && [ ! -e "$lf_store" ] \
      && pass "local files: $lf_name writes nothing before DASDKCORE003" \
      || bad "local files: $lf_name: the build wrote $(cd "$lf_dir" && find .msbuild -type f 2> /dev/null | tr '\n' ' ')$( [ -e "$lf_store" ] && echo "and the local secrets folder")"
    mkdir -p "$lf_dir/.msbuild/.local"
    # shellcheck disable=SC2086
    $clean_env dotnet msbuild "$lf_proj" -nologo -t:GetTargetFrameworks $lf_args \
        "-p:DASDK_LocalSecretsBaseDirectory=$(sdk_native "$lf_store")/" > "$lf_log.ok" 2>&1 && [ -e "$lf_store" ] \
      && pass "local files: $lf_part with $lf_old/.local/ and .msbuild/.local/ builds and writes its local files" \
      || bad "local files: $lf_part with $lf_old/.local/ and .msbuild/.local/ (see $lf_log.ok)"
  done
done

rm -rf "$lf_dir/.msbuild" "$lf_dir/.mskit" "$lf_store"
mkdir -p "$lf_dir/.toolkit/.local"; printf '{ "Key": "old" }\n' > "$lf_dir/.toolkit/.local/lf-build.secrets.json"
if $clean_env dotnet build "$lf_proj" -nologo -p:UserSecretsId=lf-build "-p:DASDK_LocalSecretsBaseDirectory=$(sdk_native "$lf_store")/" \
    > "$sdk_out/local-files-secrets-build.log" 2>&1; then
  bad "local files: a build with user secrets and only .toolkit/.local/ succeeded; expected DASDKCORE003"
elif grep -q "error DASDKCORE003" "$sdk_out/local-files-secrets-build.log" && [ ! -e "$lf_dir/.msbuild" ]; then
  pass "local files: a build with user secrets and only .toolkit/.local/ fails with DASDKCORE003 and no .msbuild/.local/"
else
  bad "local files: a build with user secrets and only .toolkit/.local/ (see $sdk_out/local-files-secrets-build.log)"
fi
rm -rf "$lf_dir/.msbuild" "$lf_dir/.toolkit" "$lf_store" "$lf_dir/src/LocalFiles"
