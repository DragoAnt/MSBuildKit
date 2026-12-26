# Target framework constants (Core): IsNETxx follows the TargetFramework a csproj sets, single or multi-targeted.
# Sourced by tests/suite.sh: uses its pass, bad, na, $out, $here, $clean_env, $sdk_major, $sdk_all and $tfm_fixture.

tfm_prop() {
  $clean_env dotnet msbuild "$tfm_fixture/$1/$1.csproj" -nologo "-getProperty:$2" ${3:+"$3"} 2>&1 | tr -d '\r' | tail -n 1
}
tfm_expect() {
  actual=$(tfm_prop "$1" "$2" "${4:-}")
  [ "$actual" = "$3" ] && pass "tfm $1${4:+ $4}: $2='$actual'" || bad "tfm $1${4:+ $4}: $2 expected '$3', got '$actual'"
}
tfm_validate() {
  name="$1"; expect="$2"; shift 2
  if $clean_env dotnet msbuild "$tfm_fixture/$name/$name.csproj" -nologo -t:ValidateXUnitV3TFM "$@" > "$out/tfm-$name.log" 2>&1; then
    [ "$expect" = ok ] && pass "tfm $name passes DASDKTEST005" || bad "tfm $name: expected DASDKTEST005, the check passed"
  elif grep -q "DASDKTEST005" "$out/tfm-$name.log"; then
    [ "$expect" = fail ] && pass "tfm $name fails with DASDKTEST005" || bad "tfm $name: false DASDKTEST005 (see $out/tfm-$name.log)"
  else
    bad "tfm $name: the check failed without DASDKTEST005 (see $out/tfm-$name.log)"
  fi
}

tfm_dir="$kit/DragoAnt.Build.Core"
for tfm_f in props targets; do grep -E '^ *<(IsNET[A-Z0-9_]*|TargetFrameworkVersionMajor)>' "$tfm_dir/Core.$tfm_f" > "$out/tfm-$tfm_f.defs"; done
cmp -s "$out/tfm-props.defs" "$out/tfm-targets.defs" && [ -s "$out/tfm-props.defs" ] \
  && pass "tfm Core.targets defines the same constants as Core.props" \
  || bad "tfm the constants of Core.targets and Core.props differ (diff $out/tfm-props.defs $out/tfm-targets.defs)"

for v in 8 9 10 11; do
  tfm_expect "Net$v.Tests" IsNET8_OR_GREATER True
  tfm_expect "Net$v.Tests" IsNET$v True
  tfm_expect "Net$v.Tests" TargetFrameworkVersionMajor "$v"
  tfm_validate "Net$v.Tests" ok
done
tfm_expect Net8.Tests TestingPlatformDotnetTestSupport True
tfm_expect Net9.Tests TestingPlatformDotnetTestSupport True
tfm_expect Net10.Tests TestingPlatformDotnetTestSupport ""
tfm_expect Net11.Tests TestingPlatformDotnetTestSupport ""
tfm_expect Net11.Tests IsNET11_OR_GREATER True
tfm_expect Net10.Tests IsNET11_OR_GREATER ""

tfm_expect Net6.Tests IsNET8_OR_GREATER ""
tfm_validate Net6.Tests fail

# Multi-targeted: the outer build has no TargetFramework; each inner build gets it as a global
# property, so the constants are right in the props phase too (a csproj property condition).
tfm_expect Multi.Tests IsNET8 ""
tfm_expect Multi.Tests IsNET8 True -p:TargetFramework=net8.0
tfm_expect Multi.Tests FixturePropsPhaseIsNet8 True -p:TargetFramework=net8.0
tfm_expect Multi.Tests IsNET10_OR_GREATER True -p:TargetFramework=net10.0
tfm_expect Multi.Tests IsNET8 "" -p:TargetFramework=net10.0
tfm_expect Multi.Tests IsNET11 True -p:TargetFramework=net11.0
tfm_expect Multi.Tests TargetFrameworkVersionMajor 11 -p:TargetFramework=net11.0
tfm_validate Multi.Tests ok -p:TargetFramework=net8.0

for v in $sdk_all; do
  if [ "$v" -gt "$sdk_major" ]; then na "tfm a single-TFM net$v.0 xunit.v3 test project builds: SDK $sdk_major cannot build net$v.0"; continue; fi
  $clean_env dotnet build "$tfm_fixture/Net$v.Tests/Net$v.Tests.csproj" -c Release -nologo > "$out/tfm-build-$v.log" 2>&1 \
    && pass "tfm a single-TFM net$v.0 xunit.v3 test project builds" \
    || { bad "tfm Net$v.Tests build (see $out/tfm-build-$v.log)"; grep -m 3 "error" "$out/tfm-build-$v.log"; }
done
