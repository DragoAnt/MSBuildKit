# The steps of the kit's own workflows that decide something (tools/ci.sh): which release tags are published, and which
# self-test cells an event runs.
# Sourced by tests/suite.sh: uses its pass, bad and $here.

cs_ok() { cs_v=$(GITHUB_OUTPUT='' sh "$here/tools/ci.sh" release-version "$1" "$2" 2>&1 || true); [ "$cs_v" = "version=$3" ] || { bad "release tag: $1 (pre-release $2) gives '$cs_v', expected $3"; cs_all=1; }; }
cs_no() {
  cs_rc=0; cs_v=$(GITHUB_OUTPUT='' sh "$here/tools/ci.sh" release-version "$1" "$2" 2>&1) || cs_rc=$?
  case "$cs_rc/$cs_v" in 0/*) bad "release tag: $1 (pre-release $2) is accepted: $cs_v"; cs_all=1 ;; *"$3"*) ;; *) bad "release tag: $1 (pre-release $2) says '$cs_v', not '$3'"; cs_all=1 ;; esac
}
cs_all=0
cs_ok v1.2.3 false 1.2.3; cs_ok V1.2.3 false 1.2.3; cs_ok 1.2.3 false 1.2.3; cs_ok v1.2.3-beta.1 true 1.2.3-beta.1; cs_ok v11.0.0-rc.0a true 11.0.0-rc.0a
cs_no v1.2.3-beta.1 false "tick 'Set as a pre-release'"; cs_no v1.2.3 true "has no -suffix"
cs_no v9999.0.0 false "never published"; cs_no v9999.1.0-beta.1 true "never published"
cs_no v1.2.3+7 false "build metadata"; cs_no v1.2.3-beta+7 true "build metadata"
for cs_t in v1.2 v1.2.3.4 v01.2.3 vv1.2.3 release-1 v1.2.3- v1.2.3-beta..1 v1.2.3-beta.01; do cs_no "$cs_t" true "is not a SemVer"; done
cs_no v1.2.3 '' "true or false"
[ "$cs_all" -ne 0 ] || pass "release tag: v is dropped, the pre-release tick and the suffix agree, 9999.x, build metadata and a tag that is no version are refused"

cs_cells() { GITHUB_OUTPUT='' sh "$here/tools/ci.sh" cells "$1" | grep -o '"os":"[a-z]*-latest","sdk":"[0-9]*","packages":[a-z]*' | sed 's/"os":"\([a-z]*\)-latest","sdk":"\([0-9]*\)","packages":/\1 \2 /'; }
cs_lines=$(sh "$here/tools/sdk-lines.sh"); cs_new=$(sh "$here/tools/sdk-lines.sh" --newest)
cs_want() {
  for cs_o in ubuntu windows; do
    for cs_l in $cs_lines; do
      if [ "$1" = few ] && [ "$cs_o" = windows ] && [ "$cs_l" != "$cs_new" ]; then continue; fi
      cs_p=false; [ "$cs_l" != "$cs_new" ] || cs_p=true
      echo "$cs_o $cs_l $cs_p"
    done
  done
}
if [ "$(cs_cells push)" = "$(cs_want few)" ] && [ "$(cs_cells pull_request)" = "$(cs_want few)" ] \
  && [ "$(cs_cells release)" = "$(cs_want all)" ] && [ "$(cs_cells workflow_dispatch)" = "$(cs_want all)" ]; then
  pass "CI cells: a push and a pull request run every SDK line on Linux and the newest on Windows, a release every line on both"
else bad "CI cells: push gives '$(cs_cells push)', release gives '$(cs_cells release)'"; fi

cs_v=$(NUGET_API_KEY='' sh "$here/tools/ci.sh" nuget-key 2>&1) && cs_rc=0 || cs_rc=$?
case "$cs_rc/$cs_v" in 1/*NUGET_ORG_API_KEY*) cs_set=1 ;; *) cs_set=0 ;; esac
[ "$cs_set" -eq 1 ] && NUGET_API_KEY=x sh "$here/tools/ci.sh" nuget-key > /dev/null 2>&1 \
  && pass "release: a missing publishing key stops the workflow by name, before the self-test" || bad "release: nuget-key without the key: exit $cs_rc, '$cs_v'"
