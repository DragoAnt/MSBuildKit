# GitLab CI and deferred versions for the sample, driven by the environment GitLab sets (the Vcs.GitLab
# part is on). Sourced by sample_suite in tests/sample.sh: uses its sc_env, sc_lib, sc_dir, sc_out and sc_p.

gl_env="GITLAB_CI=true CI_PIPELINE_ID=1234567890 CI_PIPELINE_IID=42 CI_COMMIT_SHA=0123456789abcdef0123456789abcdef01234567 CI_PROJECT_URL=https://gitlab.example.com/group/project CI_SERVER_HOST=gitlab.example.com CI_SERVER_URL=https://gitlab.example.com"
# gl_version <name> <expected> [assignments...]: the sample library's Version under those variables.
gl_version() {
  gv_name="$1"; gv_expected="$2"; shift 2
  gv_actual=$($sc_env "$@" dotnet msbuild "$sc_lib" -nologo -getProperty:Version 2>&1 | tr -d '\r' | tail -n 1)
  [ "$gv_actual" = "$gv_expected" ] && pass "${sc_p}version $gv_name -> $gv_actual" || bad "${sc_p}version $gv_name: expected '$gv_expected', got '$gv_actual'"
}
# shellcheck disable=SC2086
gl_version "GitLab stable branch main" "0.1.0-ci.42" $gl_env CI_COMMIT_REF_NAME=main
# shellcheck disable=SC2086
gl_version "GitLab feature branch" "0.1.0-ci.42" $gl_env CI_COMMIT_REF_NAME=feat/x
# shellcheck disable=SC2086
gl_version "GitLab merge request 15" "0.1.0-pr.15.42" $gl_env CI_COMMIT_REF_NAME=feat/x CI_MERGE_REQUEST_IID=15
# shellcheck disable=SC2086
gl_version "GitLab tag v2.0.0" "2.0.0" $gl_env CI_COMMIT_REF_NAME=v2.0.0 CI_COMMIT_TAG=v2.0.0

# shellcheck disable=SC2086
$sc_env $gl_env CI_COMMIT_REF_NAME=main dotnet msbuild "$sc_lib" -nologo -getProperty:MSKit_IsStableBranch -getProperty:MSKit_IsDevEnv \
  -getProperty:MSKit_CommitSha -getProperty:RepositoryUrl -getProperty:MSKit_VcsProvider -getItem:SourceLinkGitLabHost 2>&1 | tr -d '\r' > "$sc_out/gitlab.json"
gl_missing=""
for gl_needle in '"MSKit_IsStableBranch": "true"' '"MSKit_IsDevEnv": "False"' '"MSKit_CommitSha": "0123456789abcdef0123456789abcdef01234567"' \
    '"RepositoryUrl": "https://gitlab.example.com/group/project"' '"MSKit_VcsProvider": "GitLab"' '"Identity": "gitlab.example.com"' '"ContentUrl": "https://gitlab.example.com"'; do
  grep -qF "$gl_needle" "$sc_out/gitlab.json" || gl_missing="$gl_missing $gl_needle"
done
[ -z "$gl_missing" ] && pass "${sc_p}GitLab CI: stable branch, CI mode, commit, repository URL, provider and the self-hosted Source Link host" \
  || bad "${sc_p}GitLab CI properties lack:$gl_missing (see $sc_out/gitlab.json)"

gl_version "deferred, no run number" "0.1.0-ci.0" MSKit_DeferredVersion=true
gl_version "deferred, MSKit_BuildNumber=42" "0.1.0-ci.42" MSKit_DeferredVersion=true MSKit_BuildNumber=42
# shellcheck disable=SC2086
gl_version "deferred, GitLab run number" "0.1.0-ci.42" MSKit_DeferredVersion=true $gl_env CI_COMMIT_REF_NAME=main

if $sc_env MSKit_DeferredVersion=true dotnet pack "$sc_lib" -c Release -nologo -o "$sc_out/deferred-none" > "$sc_out/deferred-none.log" 2>&1; then
  bad "${sc_p}deferred pack without a run number succeeded; expected MSKITVER008"
elif grep -q "error MSKITVER008" "$sc_out/deferred-none.log"; then
  find "$sc_out/deferred-none" -name '*.nupkg' 2> /dev/null | grep -q . && bad "${sc_p}deferred pack failed but left a package" \
    || pass "${sc_p}deferred pack without a run number fails with MSKITVER008 and writes no package"
else
  bad "${sc_p}deferred pack failed without MSKITVER008 (see $sc_out/deferred-none.log)"
fi
# shellcheck disable=SC2086
$sc_env MSKit_DeferredVersion=true $gl_env CI_COMMIT_REF_NAME=v0.1.0 CI_COMMIT_TAG=v0.1.0 dotnet pack "$sc_lib" -c Release -nologo -o "$sc_out/gitlab-packages" > "$sc_out/gitlab-pack.log" 2>&1 || true
gl_nupkg="$sc_out/gitlab-packages/DragoAnt.Samples.MinimalLibrary.0.1.0.nupkg"
if [ -f "$gl_nupkg" ]; then
  unzip -p "$gl_nupkg" DragoAnt.Samples.MinimalLibrary.nuspec | tr -d '\r' > "$sc_out/gitlab.nuspec"
  grep -qF '<releaseNotes>https://gitlab.example.com/group/project/-/releases/v0.1.0</releaseNotes>' "$sc_out/gitlab.nuspec" \
    && grep -qF 'repository type="git" url="https://gitlab.example.com/group/project"' "$sc_out/gitlab.nuspec" \
    && pass "${sc_p}a deferred GitLab tag build packs 0.1.0 with GitLab release notes and repository" \
    || bad "${sc_p}GitLab nuspec lacks the GitLab release notes or repository (see $sc_out/gitlab.nuspec)"
else
  bad "${sc_p}a deferred GitLab tag build did not pack (see $sc_out/gitlab-pack.log)"; grep -m 3 "error" "$sc_out/gitlab-pack.log"
fi
