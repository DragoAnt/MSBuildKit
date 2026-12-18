#!/bin/sh
# The kit's self-test on one .NET SDK line: packs DragoAnt.MSBuildKit.Sdk from the working tree, pins copies of
# the sample and the fixtures to it and to that SDK (tests/sdk.sh), then checks the version scheme, the sample's
# build/test/pack output, every package check, the part switches and the rest against those copies.
# Restores into folders of its own and shares third-party packages between runs (tests/nuget-isolation.sh).
# Prints PASS, FAIL and N/A lines (a check that cannot apply on this line, with the reason).
# Run it through tests/run.sh, which runs it once per supported line.
# Usage: sh tests/suite.sh --sdk <major> [--skip-tests] [--no-nuget-fallback]
set -eu

here=$(cd "$(dirname "$0")/.." && pwd)
kit="$here/kit"
sample_src="$here/samples/MinimalLibrary"
fixtures_src="$here/tests/fixtures/PackageChecks"
readme_fixture_src="$here/tests/fixtures/PackageReadme"
tfm_fixture_src="$here/tests/fixtures/TfmConstants"
icon_fixture_src="$here/tests/fixtures/PackageIcon"
apphost_fixture_src="$here/tests/fixtures/AppHost"
run_tests=1
nuget_fallback=fallback
sdk_major=""
usage="usage: sh tests/suite.sh --sdk <major> [--skip-tests] [--no-nuget-fallback]"
while [ $# -gt 0 ]; do
  case "$1" in
    --sdk) [ $# -ge 2 ] || { echo "$usage" >&2; exit 1; }; sdk_major="$2"; shift ;;
    --skip-tests) run_tests=0 ;;
    --no-nuget-fallback) nuget_fallback=no-fallback ;;
    *) echo "$usage" >&2; exit 1 ;;
  esac
  shift
done
sl_self="$here/tools/sdk-lines.sh"; . "$sl_self"
. "$here/tools/kit-names"
sdk_all=$(sdk_lines); sdk_oldest=${sdk_all%% *}; sdk_newest=${sdk_all##* }
case " $sdk_all " in *" $sdk_major "*) ;; *) echo "suite: --sdk '$sdk_major' is not a supported line ($sdk_all, tools/sdk-lines)" >&2; exit 1 ;; esac
out="$here/dist/selftest/sdk$sdk_major"
rm -rf "$out"; mkdir -p "$out"
# The SDK is chosen by the global.json of the working directory: every command runs from $out or below it.
sdk_pin="$sdk_major.0.100"
printf '{\n  "sdk": { "version": "%s", "rollForward": "latestFeature" }\n}\n' "$sdk_pin" > "$out/global.json"
cd "$out"

failures=0
pass() { echo "PASS  $*"; }
bad() { echo "FAIL  $*"; failures=$((failures+1)); }
na() { echo "N/A   $*"; }

. "$here/tools/zip.sh"
. "$here/tests/nuget-isolation.sh"
ni_begin selftest "$nuget_fallback"

clean_env="env -u GITHUB_ACTIONS -u GITHUB_RUN_ID -u GITHUB_RUN_NUMBER -u GITHUB_REF -u GITHUB_REF_NAME -u GITHUB_REF_TYPE -u GITHUB_EVENT_NAME -u GITHUB_HEAD_REF -u GITHUB_SHA -u GITHUB_REPOSITORY -u GITLAB_CI -u CI_PIPELINE_ID -u CI_PIPELINE_IID -u CI_COMMIT_SHA -u CI_COMMIT_REF_NAME -u CI_COMMIT_REF_SLUG -u CI_COMMIT_TAG -u CI_MERGE_REQUEST_IID -u CI_PROJECT_URL -u CI_SERVER_HOST -u CI_SERVER_URL -u DASDK_DeferredVersion -u DASDK_BuildNumber"
ci_env="GITHUB_ACTIONS=true GITHUB_RUN_ID=24000000001 GITHUB_RUN_NUMBER=7"

zip_reader > /dev/null || { echo "self-test: no zip reader: install unzip"; exit 1; }
. "$here/tests/sdk.sh"
. "$here/tests/sample.sh"
sample_suite "$sample" ""
. "$here/tests/zip-readers.sh"
. "$here/tests/package-defaults.sh"

$clean_env dotnet pack "$fixtures/PackageChecks.slnx" -c Release -nologo -o "$out/fixtures" -p:DASDK_PackageChecksAsErrors=False > "$out/checks.log" 2>&1 || true
for code in 001 002 003 004 005 006 007 008 009 010 011 012 013 014 015 016 017 018 019; do
  grep -q "warning DASDKPKG$code" "$out/checks.log" && pass "check DASDKPKG$code fires" || bad "check DASDKPKG$code did not fire (see $out/checks.log)"
done
grep -q "<div>" "$out/checks.log" && bad "HTML inside a code fence was reported" || pass "HTML inside a code fence is ignored"

if $clean_env $ci_env GITHUB_EVENT_NAME=push GITHUB_REF_TYPE=branch GITHUB_REF_NAME=main GITHUB_REF=refs/heads/main \
    dotnet pack "$fixtures/BadPackage/BadPackage.csproj" -c Release -nologo -o "$out/fixtures-ci" > "$out/checks-ci.log" 2>&1; then
  bad "the checks did not fail the CI pack"
else
  grep -q "error DASDKPKG001" "$out/checks-ci.log" && pass "checks are errors on CI" || bad "CI pack failed without DASDKPKG errors (see $out/checks-ci.log)"
fi

$clean_env dotnet pack "$fixtures/BadPackage/BadPackage.csproj" -c Release -nologo -o "$out/fixtures-skip" \
  "-p:DASDK_SkipPackageChecks=All" > "$out/checks-skip.log" 2>&1 || true
grep -q "DASDKPKG" "$out/checks-skip.log" && bad "DASDK_SkipPackageChecks=All did not silence the checks" || pass "DASDK_SkipPackageChecks=All silences the checks"

. "$here/tests/parts.sh"
. "$here/tests/sdk-parts.sh"
. "$here/tests/local-files.sh"
. "$here/tests/retired-names.sh"
. "$here/tests/rename-consumer.sh"
. "$here/tests/rename-batches.sh"
. "$here/tests/rebrand.sh"
. "$here/tests/company-modes.sh"
. "$here/tests/ef-init.sh"
. "$here/tests/package-readme.sh"
. "$here/tests/tfm-constants.sh"
. "$here/tests/package-icon.sh"
. "$here/tests/apphost.sh"
. "$here/tests/sdk-line-checks.sh"
. "$here/tests/codes.sh"
. "$here/tests/docs.sh"
if sh "$here/tests/nuget-isolation.test.sh" > "$out/nuget-isolation-unit.log" 2>&1; then pass "nuget isolation: the unit checks pass"
else bad "nuget isolation: the unit checks (see $out/nuget-isolation-unit.log)"; grep "^FAIL" "$out/nuget-isolation-unit.log" || tail -n 5 "$out/nuget-isolation-unit.log"; fi
ni_verify "$out" "$out"

echo
if [ "$failures" -eq 0 ]; then echo "self-test: all checks passed"; else echo "self-test: $failures failure(s)"; exit 1; fi
