# SDK lines: the run uses the .NET SDK line it was started for; a consumer on that line's newest framework
# alone builds, tests and packs, and restore gets the apphost pack for it; the kit's DASDK_MinimumNetSdk is the
# oldest line of tools/sdk-lines; on the oldest line's run, a consumer on the SDK below it stops with DASDKCORE004.
# Sourced by tests/suite.sh after tests/apphost.sh: uses its pass, bad, na, $out, $sample, $lib, $clean_env,
# $ci_env, $sdk_major, $sdk_oldest, $apphost_fixture, $ah_host, ah_downloads, ni_native and sdk_prop.

sv_used=$(dotnet --version | tr -d '\r')
case "$sv_used" in
  "$sdk_major".*) pass "sdk lines: the run uses SDK $sv_used" ;;
  *) bad "sdk lines: the run uses SDK $sv_used, expected $sdk_major.x (see $out/global.json)" ;;
esac
sv_sample=$(cd "$sample" && dotnet --version | tr -d '\r')
case "$sv_sample" in
  "$sdk_major".*) pass "sdk lines: the sample copy uses SDK $sv_sample" ;;
  *) bad "sdk lines: the sample copy uses SDK $sv_sample, expected $sdk_major.x (see $sample/global.json)" ;;
esac

sv_min=$(sdk_prop "$lib" DASDK_MinimumNetSdk)
[ "$sv_min" = "$sdk_oldest" ] && pass "sdk lines: DASDK_MinimumNetSdk is $sv_min, the oldest line of tools/sdk-lines" \
  || bad "sdk lines: DASDK_MinimumNetSdk is '$sv_min', tools/sdk-lines starts at $sdk_oldest"

# sv_copy <consumer> <copy> <file with TargetFrameworks, relative> <tfms>
sv_copy() {
  rm -rf "$2"; mkdir -p "$2"
  (cd "$1" && tar -cf - --exclude=bin --exclude=obj --exclude=nested --exclude=TestResults .) | tar -xf - -C "$2"
  sed "s#<TargetFrameworks>.*</TargetFrameworks>#<TargetFrameworks>$4</TargetFrameworks>#" "$2/$3" > "$2/$3.new"
  mv "$2/$3.new" "$2/$3"
}

# The sample on the line's newest framework alone builds, tests and packs.
sv_tfm="net$sdk_major.0"
sv_dir="$out/sdk-lines-$sv_tfm"
sv_copy "$sample" "$sv_dir" Directory.Build.props "$sv_tfm"
if (cd "$sv_dir" && $clean_env dotnet build MinimalLibrary.slnx -c Release -nologo) > "$sv_dir-build.log" 2>&1; then
  pass "sdk lines: a $sv_tfm-only consumer builds"
  if (cd "$sv_dir" && $clean_env dotnet test --solution MinimalLibrary.slnx -c Release --no-build --report-trx \
      --results-directory "$sv_dir/TestResults") > "$sv_dir-test.log" 2>&1 && grep -q "($sv_tfm|[^)]*) passed" "$sv_dir-test.log"; then
    pass "sdk lines: a $sv_tfm-only consumer's tests pass on $sv_tfm"
  else
    bad "sdk lines: $sv_tfm-only tests (see $sv_dir-test.log)"
  fi
  if (cd "$sv_dir" && $clean_env $ci_env GITHUB_EVENT_NAME=release GITHUB_REF_TYPE=tag GITHUB_REF_NAME=v0.1.0 GITHUB_REF=refs/tags/v0.1.0 \
      GITHUB_REPOSITORY=DragoAnt/MSBuildKit GITHUB_SERVER_URL=https://github.com \
      dotnet pack MinimalLibrary.slnx -c Release -nologo -o "$sv_dir/packages") > "$sv_dir-pack.log" 2>&1 \
      && zip_list "$sv_dir/packages/DragoAnt.Samples.MinimalLibrary.0.1.0.nupkg" 2>/dev/null | grep -qx "lib/$sv_tfm/DragoAnt\.Samples\.MinimalLibrary\.dll"; then
    pass "sdk lines: a $sv_tfm-only consumer packs lib/$sv_tfm with the checks as errors"
  else
    bad "sdk lines: $sv_tfm-only pack (see $sv_dir-pack.log)"; grep -m 5 "error" "$sv_dir-pack.log" || true
  fi
else
  bad "sdk lines: $sv_tfm-only build (see $sv_dir-build.log)"; grep -m 5 "error" "$sv_dir-build.log" || true
fi

# Restore of a test project that adds the line's newest framework downloads its apphost pack too.
if grep -q "<TargetFrameworks>.*$sv_tfm" "$apphost_fixture/AppHost.Tests/AppHost.Tests.csproj"; then
  na "sdk lines: the apphost pack for $sv_tfm: the AppHost fixture targets it already (tests/apphost.sh)"
else
  sv_ah="$out/sdk-lines-apphost"
  sv_copy "$apphost_fixture" "$sv_ah" AppHost.Tests/AppHost.Tests.csproj "net8.0;net10.0;$sv_tfm"
  mkdir -p "$out/sdk-lines-apphost-packs"
  sv_ah_props="-p:NetCoreTargetingPackRoot=$(ni_native "$out/sdk-lines-apphost-packs") -p:AllowMissingPrunePackageData=true -p:DisableTransitiveFrameworkReferenceDownloads=true"
  # shellcheck disable=SC2086
  if $clean_env dotnet restore "$sv_ah/AppHost.Tests/AppHost.Tests.csproj" -nologo $sv_ah_props > "$sv_ah-restore.log" 2>&1; then
    ah_downloads "$sv_ah/AppHost.Tests/obj/project.assets.json" > "$sv_ah-downloads.txt"
    grep -qx "$sv_tfm $ah_host" "$sv_ah-downloads.txt" \
      && pass "sdk lines: restore downloads $ah_host for $sv_tfm" \
      || bad "sdk lines: restore does not download $ah_host for $sv_tfm (see $sv_ah-downloads.txt)"
  else
    bad "sdk lines: apphost restore (see $sv_ah-restore.log)"
  fi
  # shellcheck disable=SC2086
  if $clean_env dotnet build "$sv_ah/AppHost.Tests/AppHost.Tests.csproj" -c Release -nologo --no-restore $sv_ah_props > "$sv_ah-build.log" 2>&1; then
    ls "$sv_ah/AppHost.Tests/obj/Release/$sv_tfm"/apphost* > /dev/null 2>&1 \
      && pass "sdk lines: $sv_tfm has an apphost" || bad "sdk lines: $sv_tfm has no apphost in obj/Release/$sv_tfm"
  else
    bad "sdk lines: apphost build (see $sv_ah-build.log)"
  fi
fi

# Below the oldest line the kit stops at once with DASDKCORE004.
sv_old=$((sdk_oldest - 1))
if [ "$sdk_major" != "$sdk_oldest" ]; then
  na "sdk lines: a consumer on SDK $sv_old: checked in the SDK $sdk_oldest run"
elif ! dotnet --list-sdks | tr -d '\r' | grep -q "^$sv_old\."; then
  na "sdk lines: a consumer on SDK $sv_old: no .NET SDK $sv_old installed (CI installs it for this line)"
else
  sv_od="$out/sdk-lines-sdk$sv_old"
  sv_copy "$sample" "$sv_od" Directory.Build.props "net8.0"
  sed "s#\"version\": \"[^\"]*\"#\"version\": \"$sv_old.0.100\"#" "$sv_od/global.json" > "$sv_od/global.json.new" && mv "$sv_od/global.json.new" "$sv_od/global.json"
  sv_oused=$(cd "$sv_od" && dotnet --version | tr -d '\r')
  if (cd "$sv_od" && $clean_env dotnet build MinimalLibrary.slnx -c Release -nologo) > "$sv_od-build.log" 2>&1; then
    bad "sdk lines: a consumer on SDK $sv_oused built; expected DASDKCORE004"
  elif grep -q "error DASDKCORE004: .*needs the \.NET SDK $sdk_oldest or later.*$sv_oused" "$sv_od-build.log"; then
    pass "sdk lines: a consumer on SDK $sv_oused stops with DASDKCORE004"
  else
    bad "sdk lines: a consumer on SDK $sv_oused failed without DASDKCORE004 (see $sv_od-build.log)"; grep -m 3 "error" "$sv_od-build.log" || true
  fi
fi
