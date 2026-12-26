#!/bin/sh
# The kit's self-test on one .NET SDK line: packs DragoAnt.Build.Sdk from the working tree, pins copies of
# the sample and the fixtures to it and to that SDK (tests/sdk.sh), then checks the version scheme, the sample's
# build/test/pack output, the module switches, the generated company copy and the rest against those copies.
# Restores into folders of its own and shares third-party packages between runs (tests/nuget-isolation.sh).
# Prints PASS, FAIL and N/A lines (a check that cannot apply on this line, with the reason).
# Run it through tests/run.sh, which runs it once per supported line. Each part belongs to one group (the first word of its
# line below), and CI runs the groups on machines of their own; without --group all of them run, in this order.
# Usage: sh tests/suite.sh --sdk <major> [--group <name>] [--skip-tests] [--no-nuget-fallback]
#        sh tests/suite.sh --groups          prints the groups
set -eu

here=$(cd "$(dirname "$0")/.." && pwd)
kit="$here/template"
sample_src="$here/samples/MinimalLibrary"
tfm_fixture_src="$here/tests/fixtures/TfmConstants"
icon_fixture_src="$here/tests/fixtures/PackageIcon"
apphost_fixture_src="$here/tests/fixtures/AppHost"
run_tests=1
nuget_fallback=fallback
sdk_major=""
group=""
usage="usage: sh tests/suite.sh --sdk <major> [--group <name>] [--skip-tests] [--no-nuget-fallback]"
while [ $# -gt 0 ]; do
  case "$1" in
    --sdk) [ $# -ge 2 ] || { echo "$usage" >&2; exit 1; }; sdk_major="$2"; shift ;;
    --group) [ $# -ge 2 ] || { echo "$usage" >&2; exit 1; }; group="$2"; shift ;;
    --groups) sed -n "s/^part \([a-z]*\) .*/\1/p" "$0" | awk "!seen[\$0]++"; exit ;;
    --skip-tests) run_tests=0 ;;
    --no-nuget-fallback) nuget_fallback=no-fallback ;;
    *) echo "$usage" >&2; exit 1 ;;
  esac
  shift
done
sl_self="$here/tools/sdk-lines.sh"; . "$sl_self"
. "$here/template/kit-names"
sdk_all=$(sdk_lines); sdk_oldest=${sdk_all%% *}; sdk_newest=${sdk_all##* }
case " $sdk_all " in *" $sdk_major "*) ;; *) echo "suite: --sdk '$sdk_major' is not a supported line ($sdk_all, tools/sdk-lines)" >&2; exit 1 ;; esac
groups=$(sh "$0" --groups | tr '\n' ' ')
case " all $groups" in *" ${group:-all} "*) ;; *) echo "suite: --group '$group' is none of: $groups" >&2; exit 1 ;; esac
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

clean_env="env -u CI -u GITHUB_ACTIONS -u GITHUB_RUN_ID -u GITHUB_RUN_NUMBER -u GITHUB_REF -u GITHUB_REF_NAME -u GITHUB_REF_TYPE -u GITHUB_EVENT_NAME -u GITHUB_HEAD_REF -u GITHUB_SHA -u GITHUB_REPOSITORY -u GITLAB_CI -u CI_PIPELINE_ID -u CI_PIPELINE_IID -u CI_COMMIT_SHA -u CI_COMMIT_REF_NAME -u CI_COMMIT_REF_SLUG -u CI_COMMIT_TAG -u CI_MERGE_REQUEST_IID -u CI_PROJECT_URL -u CI_SERVER_HOST -u CI_SERVER_URL -u DASDK_DeferredVersion -u DASDK_BuildNumber"
ci_env="GITHUB_ACTIONS=true GITHUB_RUN_ID=24000000001 GITHUB_RUN_NUMBER=7"

# No build of the suite touches the user secrets of the machine it runs on.
secrets_store="$out/user-secrets"; mkdir -p "$secrets_store"
secrets_root="$(if command -v cygpath > /dev/null 2>&1; then cygpath -m "$secrets_store"; else printf '%s' "$secrets_store"; fi)/"
export DASDK_LocalSecretsBaseDirectory="$secrets_root" CTSDK_LocalSecretsBaseDirectory="$secrets_root"

zip_reader > /dev/null || { echo "self-test: no zip reader: install unzip"; exit 1; }
# part <group> <file>: runs tests/<file>.sh when its group is asked for, and prints how long it took.
part() {
  [ "$1" = "${group:-$1}" ] || return 0
  part_t=$(date +%s); . "$here/tests/$2.sh"; echo "TIME  $1 $2 $(($(date +%s) - part_t))s"
}
# The groups of the tool need no packed SDK; every other one builds copies pinned to it.
case "$group" in tool*) ;; *) . "$here/tests/sdk.sh" ;; esac
part repository direct-use
part repository release-by-hand
part sample sample
part sample zip-readers
part sample package-defaults
part content modules
part content sdk-modules
part repository parity
part repository local-files
part repository retired-names
part tool tool
part toolbuilds tool
part content compat
part content company-copy
part content company-modes
part content ef-init
part repository tfm-constants
part repository package-icon
part repository apphost
part repository sdk-line-checks
part sample codes
part tool ci-steps
part tool docs
part tool nuget-isolation-unit
ni_verify "$out" "$out"

echo
if [ "$failures" -eq 0 ]; then echo "self-test: all checks passed"; else echo "self-test: $failures failure(s)"; exit 1; fi
