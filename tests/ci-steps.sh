# The steps of the kit's own workflows that decide something (tools/ci.sh): which release tags are published, and which
# self-test cells an event runs.
# Sourced by tests/suite.sh: uses its pass, bad and $here.

# cs_ok <tag> <pre-release> <what it publishes: id version, and the versions of the SDK and of the tool it packs>
cs_ok() { cs_v=$(GITHUB_OUTPUT='' sh "$here/tools/ci.sh" release-version "$1" "$2" 7 2>&1 | sed 's/^[a-z]*=//' | tr '\n' ' '); [ "$cs_v" = "$3 " ] || { bad "release tag: $1 (pre-release $2) gives '$cs_v', expected $3"; cs_all=1; }; }
cs_no() {
  cs_rc=0; cs_v=$(GITHUB_OUTPUT='' sh "$here/tools/ci.sh" release-version "$1" "$2" 7 2>&1) || cs_rc=$?
  case "$cs_rc/$cs_v" in 0/*) bad "release tag: $1 (pre-release $2) is accepted: $cs_v"; cs_all=1 ;; *"$3"*) ;; *) bad "release tag: $1 (pre-release $2) says '$cs_v', not '$3'"; cs_all=1 ;; esac
}
cs_all=0
cs_sdk=DragoAnt.Build.Sdk; cs_major=$(sh "$here/tools/sdk-lines.sh" --newest); cs_tool=$(sed -n 's#.*>\([0-9.]*\)-local</Version>.*#\1#p' "$here/tool/$cs_sdk.Tool/$cs_sdk.Tool.csproj")
for cs_t in v V ""; do cs_ok "$cs_t$cs_major.2.3" false "$cs_sdk $cs_major.2.3 $cs_major.2.3 $cs_tool-ci.7"; done
cs_ok "v$cs_major.0.0-rc.0a" true "$cs_sdk $cs_major.0.0-rc.0a $cs_major.0.0-rc.0a $cs_tool-ci.7"
cs_ok "tool-v$cs_tool" false "$cs_sdk.Tool $cs_tool 0.0.0-ci.7 $cs_tool"; cs_ok "tool-v$cs_tool-beta.1" true "$cs_sdk.Tool $cs_tool-beta.1 0.0.0-ci.7 $cs_tool-beta.1"
cs_no v1.0.0-beta.1 true "a tag of the tool is tool-v"; cs_no tool-v99.0.0 false "the tool's project says $cs_tool"
cs_no v1.2.3-beta.1 false "tick 'Set as a pre-release'"; cs_no v1.2.3 true "has no -suffix"
cs_no v9999.0.0 false "never published"; cs_no v9999.1.0-beta.1 true "never published"
cs_no v1.2.3+7 false "build metadata"; cs_no v1.2.3-beta+7 true "build metadata"
for cs_t in v1.2 tool-1.0.0 v1.2.3.4 v01.2.3 vv1.2.3 release-1 v1.2.3- v1.2.3-beta..1 v1.2.3-beta.01; do cs_no "$cs_t" true "is not a SemVer"; done
cs_no v1.2.3 '' "true or false"
[ "$cs_all" -ne 0 ] || pass "release tag: v is dropped, the pre-release tick and the suffix agree, 9999.x, build metadata and a tag that is no version are refused; tool-v is the tool at its project's version, any other tag the SDK on the newest .NET line"

cs_git=$(mktemp -d); cs_g() { git -C "$cs_git" -c user.name=t -c user.email=t@example.test "$@" > /dev/null 2>&1; }
cs_g init; cs_g commit --allow-empty -m one; cs_g update-ref refs/remotes/origin/main HEAD
cs_on=$(cd "$cs_git" && sh "$here/tools/ci.sh" release-branch refs/remotes/origin/main 2>&1) && cs_rc=0 || cs_rc=1
cs_g commit --allow-empty -m two
cs_off=$(cd "$cs_git" && sh "$here/tools/ci.sh" release-branch refs/remotes/origin/main 2>&1) && cs_rc=$cs_rc/0 || cs_rc=$cs_rc/1
rm -rf "${cs_git:?}"
case "$cs_rc/$cs_off" in 0/1/*"is not on main"*) pass "release branch: a stable tag off the default branch stops" ;; *) bad "release branch: $cs_rc, '$cs_on' then '$cs_off'" ;; esac

cs_cells() { GITHUB_OUTPUT='' sh "$here/tools/ci.sh" cells "$1" | grep -o '"os":"[a-z]*-latest","sdk":"[0-9]*","group":"[a-z]*"' | sed 's/"os":"\([a-z]*\)-latest","sdk":"\([0-9]*\)","group":"\([a-z]*\)"/\1 \2 \3/'; }
cs_lines=$(sh "$here/tools/sdk-lines.sh"); cs_new=$(sh "$here/tools/sdk-lines.sh" --newest); cs_groups=$(sh "$here/tests/suite.sh" --groups)
cs_want() {
  for cs_o in ubuntu windows; do
    for cs_l in $cs_lines; do
      if [ "$1" = few ] && [ "$cs_o" = windows ] && [ "$cs_l" != "$cs_new" ]; then continue; fi
      for cs_g in $cs_groups; do echo "$cs_o $cs_l $cs_g"; done
    done
  done
}
if [ "$(cs_cells push)" = "$(cs_want few)" ] && [ "$(cs_cells pull_request)" = "$(cs_want few)" ] \
  && [ "$(cs_cells release)" = "$(cs_want all)" ] && [ "$(cs_cells workflow_dispatch)" = "$(cs_want all)" ]; then
  pass "CI cells: a push and a pull request run every SDK line on Linux and the newest on Windows, a release every line on both, each in the groups of the suite"
else bad "CI cells: push gives '$(cs_cells push)', release gives '$(cs_cells release)'"; fi

cs_git=$(mktemp -d); cs_g init; cs_g commit --allow-empty -m one; cs_g update-ref refs/remotes/origin/main HEAD; cs_g commit --allow-empty -m two
printf '#!/bin/sh\necho "$CS_RUNS"\n' > "$cs_git/gh"; chmod +x "$cs_git/gh"
cs_tested() { (cd "$cs_git" && CS_RUNS=$1 GITHUB_OUTPUT='' GITHUB_REPOSITORY=o/r PATH="$cs_git:$PATH" sh "$here/tools/ci.sh" tested "$(git rev-parse "$2")" "$3") 2>&1 | sed -n 's/^tested=//p'; }
cs_v="$(cs_tested 1 HEAD refs/remotes/origin/main)/$(cs_tested 0 HEAD refs/remotes/origin/main)/$(cs_tested 1 HEAD~1 HEAD)"
rm -rf "${cs_git:?}"
[ "$cs_v" = true/false/false ] && pass "release preflight: a commit CI has passed is not tested twice; one without a run, or behind the default branch, is" || bad "release preflight: tested gives $cs_v"

# gh is a stub here: the release has no notes yet, and an edit prints the file it would send.
cs_gh=$(mktemp -d)
printf '#!/bin/sh\ncase "$*" in *--notes-file*) for f; do :; done; cat "$f" ;; esac\n' > "$cs_gh/gh"; chmod +x "$cs_gh/gh"
cs_v=$(PATH="$cs_gh:$PATH" sh "$here/tools/ci.sh" release-notes DragoAnt.Build.Sdk 99.0.0-beta.1 v99.0.0-beta.1 2>&1 || true)
cs_rc=0; cs_n=$(PATH="$cs_gh:$PATH" sh "$here/tools/ci.sh" release-notes DragoAnt.Build.Sdk.Tool 99.0.0 tool-v99.0.0 2>&1) || cs_rc=$?
mkdir "$cs_gh/none" "$cs_gh/one"; : > "$cs_gh/one/$cs_sdk.Tool.$cs_tool-beta.1.nupkg"
cs_ready() { cs_rc=0; sh "$here/tools/ci.sh" release-ready "$@" > "$cs_gh/log" 2>&1 || cs_rc=$?; echo "$cs_rc $(tr '\n' ' ' < "$cs_gh/log")"; }
case "$(cs_ready $cs_sdk 99.0.0 "$cs_gh/one")/$(cs_ready $cs_sdk.Tool 99.0.0)/$(cs_ready $cs_sdk 99.0.0-beta.1 "$cs_gh/none")/$(cs_ready $cs_sdk 99.0.0-beta.1 "$cs_gh/one")/$(cs_ready $cs_sdk.Tool 99.0.0-beta.1)" in
  1*"no '## [99.0.0]' section"*/1*"no '## [tool 99.0.0]' section"*/1*"publish the tool first"*/0*"finds the tool"*/"0 ") pass "release preflight: the changelog section and the tool a content needs are there before anything is packed" ;;
  *) bad "release preflight: $(cs_ready $cs_sdk 99.0.0 "$cs_gh/one") $(cs_ready $cs_sdk 99.0.0-beta.1 "$cs_gh/none") $(cs_ready $cs_sdk 99.0.0-beta.1 "$cs_gh/one")" ;;
esac
rm -rf "${cs_gh:?}"
case "$cs_rc/$cs_n/$cs_v" in
  1/*"no '## [tool 99.0.0]' section"*/*"Package: https://www.nuget.org/packages/DragoAnt.Build.Sdk/99.0.0-beta.1"*) pass "release notes: a pre-release takes the Unreleased section, a release needs its own" ;;
  *) bad "release notes: 99.0.0 exits $cs_rc with '$cs_n', 99.0.0-beta.1 gives '$cs_v'" ;;
esac
