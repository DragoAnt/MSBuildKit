#!/bin/sh
# Kit self-test: installs the working-tree kit into the sample and the fixtures with update.sh,
# then checks the version scheme, the sample's build/test/pack output and every package check, in Files
# delivery and, through tests/sdk.sh, in Sdk delivery from a locally packed DragoAnt.MSBuildKit.Sdk.
# Restores into folders of its own and shares third-party packages between runs (tests/nuget-isolation.sh).
# Usage: sh tests/run.sh [--skip-tests] [--no-nuget-fallback]
set -eu

here=$(cd "$(dirname "$0")/.." && pwd)
kit="$here/kit"
sample="$here/samples/MinimalLibrary"
fixtures="$here/tests/fixtures/PackageChecks"
readme_fixture="$here/tests/fixtures/PackageReadme"
tfm_fixture="$here/tests/fixtures/TfmConstants"
icon_fixture="$here/tests/fixtures/PackageIcon"
apphost_fixture="$here/tests/fixtures/AppHost"
out="$here/dist/selftest"
run_tests=1
nuget_fallback=fallback
for arg in "$@"; do
  case "$arg" in
    --skip-tests) run_tests=0 ;;
    --no-nuget-fallback) nuget_fallback=no-fallback ;;
    *) echo "usage: sh tests/run.sh [--skip-tests] [--no-nuget-fallback]" >&2; exit 1 ;;
  esac
done
rm -rf "$out"; mkdir -p "$out"

failures=0
pass() { echo "PASS  $*"; }
bad() { echo "FAIL  $*"; failures=$((failures+1)); }

. "$here/tools/zip.sh"
. "$here/tests/nuget-isolation.sh"
ni_begin selftest "$nuget_fallback"

for root in "$sample" "$fixtures" "$readme_fixture" "$tfm_fixture" "$icon_fixture" "$apphost_fixture"; do
  set -- ; [ "$root" = "$sample" ] && set -- --add Vcs.GitLab
  sh "$kit/.toolkit/update.sh" --source "$kit" --root "$root" "$@" > "$out/install.log" || { cat "$out/install.log"; exit 1; }
done
pass "update.sh installed the kit into the sample and the fixtures"
. "$here/tests/update-self.sh"

lib="$sample/src/DragoAnt.Samples.MinimalLibrary/DragoAnt.Samples.MinimalLibrary.csproj"
clean_env="env -u GITHUB_ACTIONS -u GITHUB_RUN_ID -u GITHUB_RUN_NUMBER -u GITHUB_REF -u GITHUB_REF_NAME -u GITHUB_REF_TYPE -u GITHUB_EVENT_NAME -u GITHUB_HEAD_REF -u GITHUB_SHA -u GITHUB_REPOSITORY -u GITLAB_CI -u CI_PIPELINE_ID -u CI_PIPELINE_IID -u CI_COMMIT_SHA -u CI_COMMIT_REF_NAME -u CI_COMMIT_REF_SLUG -u CI_COMMIT_TAG -u CI_MERGE_REQUEST_IID -u CI_PROJECT_URL -u CI_SERVER_HOST -u CI_SERVER_URL -u MSKit_DeferredVersion -u MSKit_BuildNumber"
ci_env="GITHUB_ACTIONS=true GITHUB_RUN_ID=24000000001 GITHUB_RUN_NUMBER=7"

zip_reader > /dev/null || { echo "self-test: no zip reader: install unzip"; exit 1; }
. "$here/tests/sample.sh"
sample_suite "$sample" ""
. "$here/tests/zip-readers.sh"

$clean_env dotnet pack "$fixtures/PackageChecks.slnx" -c Release -nologo -o "$out/fixtures" -p:MSKit_PackageChecksAsErrors=False > "$out/checks.log" 2>&1 || true
for code in 001 002 003 004 005 006 007 008 009 010 011 012 013 014 015 016 017 018 019; do
  grep -q "warning MSKITPKG$code" "$out/checks.log" && pass "check MSKITPKG$code fires" || bad "check MSKITPKG$code did not fire (see $out/checks.log)"
done
grep -q "<div>" "$out/checks.log" && bad "HTML inside a code fence was reported" || pass "HTML inside a code fence is ignored"

if $clean_env $ci_env GITHUB_EVENT_NAME=push GITHUB_REF_TYPE=branch GITHUB_REF_NAME=main GITHUB_REF=refs/heads/main \
    dotnet pack "$fixtures/BadPackage/BadPackage.csproj" -c Release -nologo -o "$out/fixtures-ci" > "$out/checks-ci.log" 2>&1; then
  bad "the checks did not fail the CI pack"
else
  grep -q "error MSKITPKG001" "$out/checks-ci.log" && pass "checks are errors on CI" || bad "CI pack failed without MSKITPKG errors (see $out/checks-ci.log)"
fi

$clean_env dotnet pack "$fixtures/BadPackage/BadPackage.csproj" -c Release -nologo -o "$out/fixtures-skip" \
  "-p:MSKit_SkipPackageChecks=All" > "$out/checks-skip.log" 2>&1 || true
grep -q "MSKITPKG" "$out/checks-skip.log" && bad "MSKit_SkipPackageChecks=All did not silence the checks" || pass "MSKit_SkipPackageChecks=All silences the checks"

. "$here/tests/parts.sh"
. "$here/tests/sdk.sh"
. "$here/tests/rebrand.sh"
. "$here/tests/ef-init.sh"
. "$here/tests/package-readme.sh"
. "$here/tests/tfm-constants.sh"
. "$here/tests/package-icon.sh"
. "$here/tests/apphost.sh"
. "$here/tests/net11.sh"
. "$here/tests/codes.sh"
. "$here/tests/docs.sh"
if sh "$here/tests/nuget-isolation.test.sh" > "$out/nuget-isolation-unit.log" 2>&1; then pass "nuget isolation: the unit checks pass"
else bad "nuget isolation: the unit checks (see $out/nuget-isolation-unit.log)"; grep "^FAIL" "$out/nuget-isolation-unit.log" || tail -n 5 "$out/nuget-isolation-unit.log"; fi
ni_verify "$out" "$out"

echo
if [ "$failures" -eq 0 ]; then echo "self-test: all checks passed"; else echo "self-test: $failures failure(s)"; exit 1; fi
