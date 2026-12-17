# Sdk delivery: packs DragoAnt.MSBuildKit.Sdk from the working tree into a local feed, converts copies
# of the sample and the package-check fixtures to load it from global.json (no .toolkit/msbuild), and
# runs the sample suite, the package checks, the part switches, a company SDK on top of the kit SDK and
# a nested global.json against it. The SDK restores into the run's own packages folder, cold.
# Sourced by tests/run.sh: uses its pass, bad, $out, $here, $kit, $sample, $lib, $fixtures, $clean_env and $ci_env.

sdk_out="$out/sdk"
sdk_feed="$sdk_out/feed"
sdk_version="0.0.0-selftest.$(date +%s)"
sdk_fixture="$here/tests/fixtures/SdkDelivery"
# The SDK resolver keeps results in long-lived MSBuild nodes; every Sdk-delivery command gets fresh ones.
sdk_env="MSBUILDDISABLENODEREUSE=1"
mkdir -p "$sdk_out"

sdk_native() { if command -v cygpath > /dev/null 2>&1; then cygpath -m "$1"; else printf '%s\n' "$1"; fi; }

# sdk_convert <src-dir> <dest-dir> [sdk-id]: copies the tracked files of <src-dir> and switches it to Sdk delivery.
sdk_convert() {
  cv_id="${3:-DragoAnt.MSBuildKit.Sdk}"
  rm -rf "$2"; mkdir -p "$2"
  (cd "$1" && git ls-files) | while read -r cv_f; do mkdir -p "$2/$(dirname "$cv_f")"; cp "$1/$cv_f" "$2/$cv_f"; done
  cv_entry="\"msbuild-sdks\": { \"$cv_id\": \"$sdk_version\" }"
  if [ -f "$2/global.json" ]; then
    awk -v e="$cv_entry" '!done && /\{/ { sub(/\{/, "{\n  " e ","); done = 1 } { print }' "$2/global.json" > "$2/global.json.new" && mv "$2/global.json.new" "$2/global.json"
  else
    printf '{\n  %s\n}\n' "$cv_entry" > "$2/global.json"
  fi
  sed -i.bak "s#<Import Project=\"\$(MSBuildThisFileDirectory).toolkit/msbuild/init.props\" />#<Import Project=\"Sdk.props\" Sdk=\"$cv_id\" />#" "$2/Directory.Build.props"
  sed -i.bak "s#<Import Project=\"\$(MSBuildThisFileDirectory).toolkit/msbuild/init.targets\" />#<Import Project=\"Sdk.targets\" Sdk=\"$cv_id\" />#" "$2/Directory.Build.targets"
  rm -f "$2"/*.bak
  printf '<?xml version="1.0" encoding="utf-8"?>\n<configuration>\n  <packageSources>\n    <clear />\n    <add key="kit" value="%s" />\n    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />\n  </packageSources>\n</configuration>\n' \
    "$(sdk_native "$sdk_feed")" > "$2/nuget.config"
  grep -q "Sdk=\"$cv_id\"" "$2/Directory.Build.props" && grep -q "Sdk=\"$cv_id\"" "$2/Directory.Build.targets" && [ ! -d "$2/.toolkit/msbuild" ]
}

# sdk_props <project> <name>... [-p:...]: prints name=value lines of the evaluated properties.
sdk_props() {
  sp_proj="$1"; shift; sp_args="-getProperty:MSBuildProjectName"
  for sp_a in "$@"; do case "$sp_a" in -*) sp_args="$sp_args $sp_a" ;; *) sp_args="$sp_args -getProperty:$sp_a" ;; esac; done
  # shellcheck disable=SC2086
  $clean_env $sdk_env dotnet msbuild "$sp_proj" -nologo $sp_args 2> "$sdk_out/props.err" | tr -d '\r' \
    | sed -n 's/^ *"\([A-Za-z0-9_]*\)": "\(.*\)",\{0,1\}$/\1=\2/p'
}
# sdk_prop <project> <name> [-p:...]: prints the value of one evaluated property.
sdk_prop() { sp_name="$2"; sdk_props "$@" | sed -n "s/^$sp_name=//p"; }

if sh "$here/tools/pack-sdk.sh" "$sdk_version" "$sdk_feed" > "$sdk_out/pack-sdk.log" 2>&1; then pass "sdk: tools/pack-sdk.sh packs DragoAnt.MSBuildKit.Sdk $sdk_version"
else bad "sdk: tools/pack-sdk.sh (see $sdk_out/pack-sdk.log)"; tail -n 20 "$sdk_out/pack-sdk.log"; fi
sdk_nupkg="$sdk_feed/DragoAnt.MSBuildKit.Sdk.$sdk_version.nupkg"
if [ -f "$sdk_nupkg" ]; then
  unzip -l "$sdk_nupkg" | awk 'NR>3 {print $4}' | grep -v '^$' | sort > "$sdk_out/sdk.files"
  (cd "$kit/.toolkit" && find msbuild res -type f | sed 's#^#Sdk/#' | sort) > "$sdk_out/sdk.expected"
  grep '^Sdk/\(msbuild\|res\)/' "$sdk_out/sdk.files" | cmp -s - "$sdk_out/sdk.expected" \
    && pass "sdk: the package holds kit/.toolkit/msbuild and res file for file" \
    || bad "sdk: the package's Sdk/msbuild and Sdk/res differ from kit/.toolkit (diff $sdk_out/sdk.files $sdk_out/sdk.expected)"
  grep -qx 'Sdk/Sdk.props' "$sdk_out/sdk.files" && grep -qx 'Sdk/Sdk.targets' "$sdk_out/sdk.files" \
    && pass "sdk: the package has Sdk/Sdk.props and Sdk/Sdk.targets" || bad "sdk: the package lacks Sdk/Sdk.props or Sdk/Sdk.targets"
  unzip -p "$sdk_nupkg" DragoAnt.MSBuildKit.Sdk.nuspec | grep -q '<packageType name="MSBuildSdk"' \
    && pass "sdk: the package type is MSBuildSdk" || bad "sdk: the nuspec has no MSBuildSdk package type"
fi

sdk_files_delivery=$(sdk_prop "$lib" MSKit_Delivery)
[ "$sdk_files_delivery" = Files ] && pass "sdk: the sample installed by update.sh reports MSKit_Delivery=Files" || bad "sdk: Files delivery reports MSKit_Delivery='$sdk_files_delivery'"
# Files delivery: the installed folders decide, even over a -p: value.
sdk_files_version=$(sdk_prop "$lib" Version -p:MSKit_Part_Core=false -p:MSKit_Part_Trunk=false)
[ "$sdk_files_version" = 9999.0.0 ] && pass "sdk: Files delivery ignores -p:MSKit_Part_Core=false and -p:MSKit_Part_Trunk=false" \
  || bad "sdk: Files delivery with -p:MSKit_Part_Core=false -p:MSKit_Part_Trunk=false: Version='$sdk_files_version'"

sdk_sample="$sdk_out/sample"
sdk_convert "$sample" "$sdk_sample" && pass "sdk: the sample converts to Sdk delivery" || bad "sdk: the sample did not convert to Sdk delivery"
sdk_lib="$sdk_sample/src/DragoAnt.Samples.MinimalLibrary/DragoAnt.Samples.MinimalLibrary.csproj"
sdk_delivery=$(sdk_prop "$sdk_lib" MSKit_Delivery)
[ "$sdk_delivery" = Sdk ] && pass "sdk: the converted sample reports MSKit_Delivery=Sdk" || bad "sdk: MSKit_Delivery='$sdk_delivery' (see $sdk_out/props.err)"
sdk_root=$(sdk_prop "$sdk_lib" MSKit_SlnFileDirectory)
case "$sdk_root" in */sdk/sample/) pass "sdk: the repository root is the folder of global.json" ;; *) bad "sdk: MSKit_SlnFileDirectory='$sdk_root'" ;; esac
sdk_templates=$(sdk_prop "$sdk_lib" MSKit_Templates)
case "$sdk_templates" in */sdk/sample/.toolkit/.local/) pass "sdk: local files stay under <root>/.toolkit/.local/" ;; *) bad "sdk: MSKit_Templates='$sdk_templates'" ;; esac
sample_suite "$sdk_sample" sdk "$sdk_env MSKit_Part_Vcs_GitLab=true"

sdk_checks="$sdk_out/checks"
sdk_convert "$fixtures" "$sdk_checks" || bad "sdk: the package-check fixtures did not convert to Sdk delivery"
$clean_env $sdk_env dotnet pack "$sdk_checks/PackageChecks.slnx" -c Release -nologo -o "$sdk_out/checks-packages" -p:MSKit_PackageChecksAsErrors=False > "$sdk_out/checks.log" 2>&1 || true
sdk_silent=""
for code in 001 002 003 004 005 006 007 008 009 010 011 012 013 014 015 016 017 018 019; do
  grep -q "warning MSKITPKG$code" "$sdk_out/checks.log" || sdk_silent="$sdk_silent MSKITPKG$code"
done
[ -z "$sdk_silent" ] && pass "sdk: every MSKITPKG check fires on the fixtures" || bad "sdk: checks that did not fire:$sdk_silent (see $sdk_out/checks.log)"

. "$here/tests/sdk-parts.sh"
