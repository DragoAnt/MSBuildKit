# The SDK package: packs DragoAnt.Build.Sdk from the working tree into a local feed and copies the
# sample and every fixture to $out/sdk, each pinned to that build and to the run's .NET SDK line in its
# global.json, with a nuget.config for the feed. A copy targets only the frameworks of its source that the
# line can build (net11.0 drops out on SDK 10). Every later check builds those copies, so the SDK restores
# into the run's own packages folder, cold. Then checks the package's content and the repository root.
# Sourced by tests/suite.sh first: sets $sample, $lib, $tfm_fixture, $icon_fixture
# and $apphost_fixture to the copies and $sample_tfms to the sample copy's frameworks, space-separated; uses
# its pass, bad, $out, $here, $kit, $clean_env, $sdk_major, $sdk_pin and the *_src folders.

sdk_out="$out/sdk"
sdk_feed="$sdk_out/feed"
sdk_version="0.0.0-selftest.$(date +%s)"
sdk_fixture="$here/tests/fixtures/SdkDelivery"
sdk_id=DragoAnt.Build.Sdk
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

# sdk_reprefix <folder> <from property prefix> <from code prefix> <to property prefix> <to code prefix> [<from SDK id> <to SDK id>]:
# the names of one SDK to those of another, in a folder's MSBuild files and global.json.
sdk_reprefix() {
  find "$1" \( -name bin -o -name obj -o -name .git \) -prune -o -type f \( -name '*.props' -o -name '*.targets' -o -name '*.csproj' -o -name global.json \) -print | while IFS= read -r sr_f; do
    sed "s#$2#$4#g; s#$3\([A-Z][A-Z]*[0-9][0-9][0-9]\)#$5\1#g${6:+; s#\"$6\"#\"$7\"#g}" "$sr_f" > "$sr_f.new" && mv "$sr_f.new" "$sr_f"
  done
}

# sdk_convert <src-dir> <dest-dir> [sdk-id]: copies the tracked files of <src-dir>, pins the copy to this
# run's SDK package and SDK line, and drops from every <TargetFrameworks> the frameworks above that line;
# another sdk-id replaces DragoAnt.Build.Sdk in the Directory.Build imports too, and the switch of the kit's owner goes.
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
  [ "$cv_id" = "$sdk_id" ] || { sed '/<DASDK_OwnerDefaults>/d' "$2/Directory.Build.props" > "$2/Directory.Build.props.new" && mv "$2/Directory.Build.props.new" "$2/Directory.Build.props"; }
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

# The kit's own copy, generated from sdk.yml as tools/pack-sdk.sh does: the files every later check reads.
sdk_kitconf="$sdk_out/kitconf"
mkdir -p "$sdk_kitconf"
cp "$here/sdk.yml" "$here/README.md" "$sdk_kitconf/"; cp -R "$here/company" "$sdk_kitconf/company"
if sh "$here/tools/da-sdk.sh" generate "$(sdk_native "$sdk_kitconf/sdk.yml")" > "$sdk_out/da-sdk.log" 2>&1; then
  pass "sdk: da-sdk generate writes the kit's own SDK from sdk.yml"
else bad "sdk: da-sdk generate sdk.yml (see $sdk_out/da-sdk.log)"; tail -n 20 "$sdk_out/da-sdk.log"; fi
# The package's Sdk/ as gen/ maps to it (the module folders under msbuild/, res/, the company's files under custom/):
# what every later check reads, and what the packed package must hold file for file.
kit="$sdk_kitconf/view/Sdk"
mkdir -p "$kit/msbuild"
cp "$sdk_kitconf/gen/Sdk.props" "$sdk_kitconf/gen/Sdk.targets" "$kit/"
for sv_m in "$sdk_kitconf"/gen/DragoAnt.Build.*/; do cp -R "${sv_m%/}" "$kit/msbuild/"; done
[ ! -d "$sdk_kitconf/gen/res" ] || cp -R "$sdk_kitconf/gen/res" "$kit/res"
mkdir -p "$kit/custom"; cp -R "$sdk_kitconf/company" "$kit/custom/company"
if sh "$here/tools/pack-sdk.sh" "$sdk_version" "$sdk_feed" > "$sdk_out/pack-sdk.log" 2>&1; then pass "sdk: tools/pack-sdk.sh packs DragoAnt.Build.Sdk $sdk_version"
else bad "sdk: tools/pack-sdk.sh (see $sdk_out/pack-sdk.log)"; tail -n 20 "$sdk_out/pack-sdk.log"; fi
sdk_nupkg="$sdk_feed/DragoAnt.Build.Sdk.$sdk_version.nupkg"
if [ -f "$sdk_nupkg" ]; then
  zip_list "$sdk_nupkg" | sort > "$sdk_out/sdk.files"
  (cd "$kit" && find . -type f | sed 's#^\./#Sdk/#' | sort) > "$sdk_out/sdk.expected"
  grep '^Sdk/' "$sdk_out/sdk.files" | cmp -s - "$sdk_out/sdk.expected" \
    && pass "sdk: the package holds the generated Sdk/ file for file" \
    || bad "sdk: the package's Sdk/ differs from the generated copy (diff $sdk_out/sdk.files $sdk_out/sdk.expected)"
  grep -qx 'Sdk/Sdk.props' "$sdk_out/sdk.files" && grep -qx 'Sdk/Sdk.targets' "$sdk_out/sdk.files" \
    && pass "sdk: the package has Sdk/Sdk.props and Sdk/Sdk.targets" || bad "sdk: the package lacks Sdk/Sdk.props or Sdk/Sdk.targets"
  zip_cat "$sdk_nupkg" DragoAnt.Build.Sdk.nuspec | grep '<packageType name="MSBuildSdk"' > /dev/null \
    && pass "sdk: the package type is MSBuildSdk" || bad "sdk: the nuspec has no MSBuildSdk package type"
  zip_cat "$sdk_nupkg" README.md > "$sdk_out/sdk.readme"
  ! grep -q '](\./' "$sdk_out/sdk.readme" && grep -q '](https://github.com/DragoAnt/MSBuildKit/blob/' "$sdk_out/sdk.readme" \
    && pass "sdk: the package README links into the repository by absolute URLs, so they work on nuget.org" \
    || bad "sdk: the package README has relative links, or none into the repository (see $sdk_out/sdk.readme)"
fi
if sdk_meta=$(sh "$here/tools/pack-sdk.sh" "$sdk_version+build.7" "$sdk_out/meta" 2> "$sdk_out/pack-meta.log") \
    && [ "$sdk_meta" = "$sdk_out/meta/DragoAnt.Build.Sdk.$sdk_version.nupkg" ] && [ -f "$sdk_meta" ]; then
  pass "sdk: tools/pack-sdk.sh names a version with build metadata the way NuGet writes it (without +...)"
  zip_cat "$sdk_meta" README.md | grep -F "\"DragoAnt.Build.Sdk\": \"$sdk_version\"" > /dev/null \
    && pass "sdk: the package README pins the packed version, without build metadata" || bad "sdk: the package README does not pin $sdk_version"
else
  bad "sdk: tools/pack-sdk.sh $sdk_version+build.7 gave '${sdk_meta:-}' (see $sdk_out/pack-meta.log)"
fi
rm -rf "$sdk_out/meta"

sdk_convert "$sample_src" "$sdk_out/sample" && pass "sdk: the sample pins the SDK built by this run in global.json" || bad "sdk: the sample did not convert"
for sdk_f in tfm:tfm_fixture icon:icon_fixture apphost:apphost_fixture; do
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

# A build of the suite that reaches the machine's own user secrets stops the run before any other build starts.
sdk_secrets=$(sdk_prop "$lib" LocalSecrets -p:UserSecretsId=suite-probe)
case "$sdk_secrets" in
  "$secrets_root"suite-probe/secrets.json) pass "sdk: the suite's builds keep their user secrets under $secrets_root" ;;
  *) bad "sdk: LocalSecrets='$sdk_secrets', outside $secrets_root: the run stops here"; exit 1 ;;
esac

sdk_root=$(sdk_prop "$lib" DASDK_SlnFileDirectory)
case "$sdk_root" in */sdk/sample/) pass "sdk: the repository root is the folder of global.json" ;; *) bad "sdk: DASDK_SlnFileDirectory='$sdk_root'" ;; esac
