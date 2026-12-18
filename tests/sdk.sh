# The SDK package: packs DragoAnt.MSBuildKit.Sdk from the working tree into a local feed and copies the
# sample and every fixture to $out/sdk, each pinned to that build and to the run's .NET SDK line in its
# global.json, with a nuget.config for the feed. A copy targets only the frameworks of its source that the
# line can build (net11.0 drops out on SDK 10). Every later check builds those copies, so the SDK restores
# into the run's own packages folder, cold. Then checks the package's content and the repository root.
# Sourced by tests/suite.sh first: sets $sample, $lib, $fixtures, $readme_fixture, $tfm_fixture, $icon_fixture
# and $apphost_fixture to the copies and $sample_tfms to the sample copy's frameworks, space-separated; uses
# its pass, bad, $out, $here, $kit, $clean_env, $sdk_major, $sdk_pin and the *_src folders.

sdk_out="$out/sdk"
sdk_feed="$sdk_out/feed"
sdk_version="0.0.0-selftest.$(date +%s)"
sdk_fixture="$here/tests/fixtures/SdkDelivery"
sdk_id=DragoAnt.MSBuildKit.Sdk
# The SDK resolver keeps results in long-lived MSBuild nodes; every command gets fresh ones.
MSBUILDDISABLENODEREUSE=1; export MSBUILDDISABLENODEREUSE
sdk_env=""
mkdir -p "$sdk_out"

sdk_native() { if command -v cygpath > /dev/null 2>&1; then cygpath -m "$1"; else printf '%s\n' "$1"; fi; }

# sdk_consumer <dir> [sdk-id]: pins <dir> to the SDK package built by this run and to the run's .NET SDK
# line, in global.json and nuget.config.
sdk_consumer() {
  cc_id="${2:-$sdk_id}"
  cc_entry="\"msbuild-sdks\": { \"$cc_id\": \"$sdk_version\" }"
  if [ -f "$1/global.json" ] && grep -q "\"$sdk_id\"" "$1/global.json"; then
    sed "s#\"$sdk_id\": \"[^\"]*\"#\"$cc_id\": \"$sdk_version\"#" "$1/global.json" > "$1/global.json.new" && mv "$1/global.json.new" "$1/global.json"
  elif [ -f "$1/global.json" ]; then
    awk -v e="$cc_entry" '!done && /\{/ { sub(/\{/, "{\n  " e ","); done = 1 } { print }' "$1/global.json" > "$1/global.json.new" && mv "$1/global.json.new" "$1/global.json"
  else
    printf '{\n  %s\n}\n' "$cc_entry" > "$1/global.json"
  fi
  if grep -q '"sdk"' "$1/global.json"; then
    sed "s#\"version\": \"[^\"]*\"#\"version\": \"$sdk_pin\"#" "$1/global.json" > "$1/global.json.new" && mv "$1/global.json.new" "$1/global.json"
  else
    awk -v e="\"sdk\": { \"version\": \"$sdk_pin\", \"rollForward\": \"latestFeature\" }" '!done && /\{/ { sub(/\{/, "{\n  " e ","); done = 1 } { print }' \
      "$1/global.json" > "$1/global.json.new" && mv "$1/global.json.new" "$1/global.json"
  fi
  printf '<?xml version="1.0" encoding="utf-8"?>\n<configuration>\n  <packageSources>\n    <clear />\n    <add key="kit" value="%s" />\n    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />\n  </packageSources>\n</configuration>\n' \
    "$(sdk_native "$sdk_feed")" > "$1/nuget.config"
}

# sdk_convert <src-dir> <dest-dir> [sdk-id]: copies the tracked files of <src-dir>, pins the copy to this
# run's SDK package and SDK line, and drops from every <TargetFrameworks> the frameworks above that line;
# another sdk-id replaces DragoAnt.MSBuildKit.Sdk in the Directory.Build imports too.
sdk_convert() {
  cv_id="${3:-$sdk_id}"
  rm -rf "$2"; mkdir -p "$2"
  (cd "$1" && git ls-files) | while read -r cv_f; do
    mkdir -p "$2/$(dirname "$cv_f")"; cp "$1/$cv_f" "$2/$cv_f"
    case "$cv_f" in *.props|*.csproj) ;; *) continue ;; esac
    cv_tfms=$(sed -n 's#.*<TargetFrameworks>\(.*\)</TargetFrameworks>.*#\1#p' "$2/$cv_f")
    [ -n "$cv_tfms" ] || continue
    cv_keep=$(sdk_tfms_upto "$sdk_major" "$cv_tfms")
    sed "s#<TargetFrameworks>.*</TargetFrameworks>#<TargetFrameworks>$cv_keep</TargetFrameworks>#" "$2/$cv_f" > "$2/$cv_f.new" && mv "$2/$cv_f.new" "$2/$cv_f"
  done
  for cv_f in "$2/Directory.Build.props" "$2/Directory.Build.targets"; do
    sed "s#Sdk=\"$sdk_id\"#Sdk=\"$cv_id\"#" "$cv_f" > "$cv_f.new" && mv "$cv_f.new" "$cv_f"
  done
  sdk_consumer "$2" "$cv_id"
  grep -q "Sdk=\"$cv_id\"" "$2/Directory.Build.props" && grep -q "Sdk=\"$cv_id\"" "$2/Directory.Build.targets" \
    && grep -q "\"$cv_id\": \"$sdk_version\"" "$2/global.json"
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
  zip_list "$sdk_nupkg" | sort > "$sdk_out/sdk.files"
  (cd "$kit" && find msbuild res -type f | sed 's#^#Sdk/#' | sort) > "$sdk_out/sdk.expected"
  grep '^Sdk/\(msbuild\|res\)/' "$sdk_out/sdk.files" | cmp -s - "$sdk_out/sdk.expected" \
    && pass "sdk: the package holds kit/msbuild and res file for file" \
    || bad "sdk: the package's Sdk/msbuild and Sdk/res differ from kit (diff $sdk_out/sdk.files $sdk_out/sdk.expected)"
  grep -qx 'Sdk/Sdk.props' "$sdk_out/sdk.files" && grep -qx 'Sdk/Sdk.targets' "$sdk_out/sdk.files" \
    && pass "sdk: the package has Sdk/Sdk.props and Sdk/Sdk.targets" || bad "sdk: the package lacks Sdk/Sdk.props or Sdk/Sdk.targets"
  zip_cat "$sdk_nupkg" DragoAnt.MSBuildKit.Sdk.nuspec | grep -q '<packageType name="MSBuildSdk"' \
    && pass "sdk: the package type is MSBuildSdk" || bad "sdk: the nuspec has no MSBuildSdk package type"
  zip_cat "$sdk_nupkg" README.md > "$sdk_out/sdk.readme"
  ! grep -q '](\./' "$sdk_out/sdk.readme" && grep -q '](https://github.com/DragoAnt/MSBuildKit/blob/' "$sdk_out/sdk.readme" \
    && pass "sdk: the package README links into the repository by absolute URLs, so they work on nuget.org" \
    || bad "sdk: the package README has relative links, or none into the repository (see $sdk_out/sdk.readme)"
fi
if sdk_meta=$(sh "$here/tools/pack-sdk.sh" "$sdk_version+build.7" "$sdk_out/meta" 2> "$sdk_out/pack-meta.log") \
    && [ "$sdk_meta" = "$sdk_out/meta/DragoAnt.MSBuildKit.Sdk.$sdk_version.nupkg" ] && [ -f "$sdk_meta" ]; then
  pass "sdk: tools/pack-sdk.sh names a version with build metadata the way NuGet writes it (without +...)"
else
  bad "sdk: tools/pack-sdk.sh $sdk_version+build.7 gave '${sdk_meta:-}' (see $sdk_out/pack-meta.log)"
fi
rm -rf "$sdk_out/meta"

sdk_convert "$sample_src" "$sdk_out/sample" && pass "sdk: the sample pins the SDK built by this run in global.json" || bad "sdk: the sample did not convert"
for sdk_f in checks:fixtures readme:readme_fixture tfm:tfm_fixture icon:icon_fixture apphost:apphost_fixture; do
  sdk_name=${sdk_f%%:*}; sdk_var=${sdk_f#*:}
  eval "sdk_src=\$${sdk_var}_src"
  sdk_convert "$sdk_src" "$sdk_out/$sdk_name" || bad "sdk: the $sdk_name fixture did not convert"
  eval "$sdk_var=\$sdk_out/\$sdk_name"
done
sample="$sdk_out/sample"
sdk_sample="$sample"
sample_tfms=$(sed -n 's#.*<TargetFrameworks>\(.*\)</TargetFrameworks>.*#\1#p' "$sample/Directory.Build.props" | tr ';' ' ')
[ -n "$sample_tfms" ] && pass "sdk: the sample targets $sample_tfms on SDK $sdk_major" || bad "sdk: the sample copy has no TargetFrameworks"
lib="$sample/src/DragoAnt.Samples.MinimalLibrary/DragoAnt.Samples.MinimalLibrary.csproj"
sdk_lib="$lib"

sdk_root=$(sdk_prop "$lib" DASDK_SlnFileDirectory)
case "$sdk_root" in */sdk/sample/) pass "sdk: the repository root is the folder of global.json" ;; *) bad "sdk: DASDK_SlnFileDirectory='$sdk_root'" ;; esac
