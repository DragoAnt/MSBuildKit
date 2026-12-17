# The sample's version scheme, build, tests and packed nuspec, for one delivery of the kit.
# Sourced by tests/run.sh and tests/sdk.sh: uses their pass, bad, $out, $run_tests, $clean_env and $ci_env.
# sample_suite <sample-dir> <label> [env-assignment...]: <label> prefixes every result line ("" for none);
# the assignments are added to the environment of every dotnet call.

sample_suite() {
  sc_dir="$1"; sc_label="$2"; shift 2
  sc_env="$clean_env $*"
  sc_out="$out${sc_label:+/$sc_label}"; mkdir -p "$sc_out"
  sc_p="${sc_label:+$sc_label: }"
  sc_lib="$sc_dir/src/DragoAnt.Samples.MinimalLibrary/DragoAnt.Samples.MinimalLibrary.csproj"

  sc_local=$($sc_env dotnet msbuild "$sc_lib" -nologo -getProperty:Version 2>&1 | tr -d '\r' | tail -n 1)
  [ "$sc_local" = "9999.0.0" ] && pass "${sc_p}version local -> $sc_local" || bad "${sc_p}version local: expected 9999.0.0, got '$sc_local'"
  sample_version "branch main" "0.1.0-ci.7" GITHUB_EVENT_NAME=push GITHUB_REF_TYPE=branch GITHUB_REF_NAME=main GITHUB_REF=refs/heads/main
  sample_version "branch feature" "0.1.0-ci.7" GITHUB_EVENT_NAME=push GITHUB_REF_TYPE=branch GITHUB_REF_NAME=feat/x GITHUB_REF=refs/heads/feat/x
  sample_version "pull request 15" "0.1.0-pr.15.7" GITHUB_EVENT_NAME=pull_request GITHUB_REF_TYPE=branch GITHUB_REF_NAME=15/merge GITHUB_REF=refs/pull/15/merge GITHUB_HEAD_REF=feat/x
  sample_version "tag v2.0.0" "2.0.0" GITHUB_EVENT_NAME=release GITHUB_REF_TYPE=tag GITHUB_REF_NAME=v2.0.0 GITHUB_REF=refs/tags/v2.0.0
  sample_version "tag 2.0.0" "2.0.0" GITHUB_EVENT_NAME=release GITHUB_REF_TYPE=tag GITHUB_REF_NAME=2.0.0 GITHUB_REF=refs/tags/2.0.0
  sample_version "tag v2.1.0-beta.1" "2.1.0-beta.1" GITHUB_EVENT_NAME=release GITHUB_REF_TYPE=tag GITHUB_REF_NAME=v2.1.0-beta.1 GITHUB_REF=refs/tags/v2.1.0-beta.1
  sc_explicit=$($sc_env $ci_env GITHUB_EVENT_NAME=release GITHUB_REF_TYPE=tag GITHUB_REF_NAME=v9.9.9 GITHUB_REF=refs/tags/v9.9.9 dotnet msbuild "$sc_lib" -nologo -p:Version=3.4.5 -getProperty:Version 2>&1 | tr -d '\r' | tail -n 1)
  [ "$sc_explicit" = "3.4.5" ] && pass "${sc_p}version -p:Version=3.4.5 on a tag build -> $sc_explicit (caller wins)" || bad "${sc_p}explicit -p:Version: expected 3.4.5, got '$sc_explicit'"

  . "$here/tests/sample-gitlab.sh"

  if $sc_env $ci_env GITHUB_EVENT_NAME=release GITHUB_REF_TYPE=tag GITHUB_REF_NAME=release-x GITHUB_REF=refs/tags/release-x \
      dotnet restore "$sc_lib" -nologo > "$sc_out/invalid-tag.log" 2>&1; then
    bad "${sc_p}tag release-x: restore succeeded, expected MSKITVER006"
  elif grep -q "MSKITVER006" "$sc_out/invalid-tag.log"; then
    pass "${sc_p}tag release-x -> restore fails with MSKITVER006"
  else
    bad "${sc_p}tag release-x: restore failed without MSKITVER006 (see $sc_out/invalid-tag.log)"
  fi

  $sc_env dotnet build "$sc_dir/MinimalLibrary.slnx" -c Release -nologo > "$sc_out/build.log" 2>&1 && pass "${sc_p}sample builds" || { bad "${sc_p}sample build (see $sc_out/build.log)"; tail -n 30 "$sc_out/build.log"; }

  if [ "$run_tests" -eq 1 ]; then
    if (cd "$sc_dir" && $sc_env dotnet test --solution MinimalLibrary.slnx -c Release --no-build \
        --coverage --coverage-output-format cobertura --report-trx --report-xunit-junit --results-directory "$sc_out/TestResults") > "$sc_out/test.log" 2>&1; then
      pass "${sc_p}sample tests pass"
    else
      bad "${sc_p}sample tests (see $sc_out/test.log)"; tail -n 30 "$sc_out/test.log"
    fi
    for sc_tfm in net8.0 net10.0 net11.0; do
      grep -q "($sc_tfm|[^)]*) passed" "$sc_out/test.log" && pass "${sc_p}sample tests ran and passed on $sc_tfm" || bad "${sc_p}no passing $sc_tfm test run in $sc_out/test.log"
    done
    ls "$sc_out/TestResults"/*.trx > /dev/null 2>&1 && pass "${sc_p}TRX written" || bad "${sc_p}no TRX in $sc_out/TestResults"
    find "$sc_out/TestResults" -iname "*junit*" | grep -q . && pass "${sc_p}JUnit written" || bad "${sc_p}no JUnit report in $sc_out/TestResults"
    find "$sc_out/TestResults" -name '*.cobertura.xml' | grep -q . && pass "${sc_p}cobertura coverage written" || bad "${sc_p}no cobertura report in $sc_out/TestResults"
  fi

  $sc_env $ci_env GITHUB_EVENT_NAME=release GITHUB_REF_TYPE=tag GITHUB_REF_NAME=v0.1.0 GITHUB_REF=refs/tags/v0.1.0 GITHUB_REPOSITORY=DragoAnt/MSBuildKit GITHUB_SERVER_URL=https://github.com \
    dotnet pack "$sc_dir/MinimalLibrary.slnx" -c Release -nologo -o "$sc_out/packages" > "$sc_out/pack.log" 2>&1 \
    && pass "${sc_p}sample packs on a CI tag build with the checks as errors" || { bad "${sc_p}sample pack (see $sc_out/pack.log)"; tail -n 30 "$sc_out/pack.log"; }

  sc_nupkg="$sc_out/packages/DragoAnt.Samples.MinimalLibrary.0.1.0.nupkg"
  if [ -f "$sc_nupkg" ]; then
    unzip -p "$sc_nupkg" DragoAnt.Samples.MinimalLibrary.nuspec | tr -d '\r' > "$sc_out/sample.nuspec"
    unzip -l "$sc_nupkg" | awk 'NR>3 {print $4}' | grep -v '^$' > "$sc_out/sample.files"
    for needle in '<version>0.1.0</version>' '<license type="expression">MIT</license>' '<icon>icon.png</icon>' '<readme>readme.md</readme>' \
        '<projectUrl>https://github.com/DragoAnt/MSBuildKit</projectUrl>' '<releaseNotes>https://github.com/DragoAnt/MSBuildKit/releases/tag/v0.1.0</releaseNotes>' \
        '<copyright>Copyright (c) ' '<tags>sample msbuild nuget packaging</tags>' 'repository type="git" url="https://github.com/DragoAnt/MSBuildKit' 'commit="'; do
      grep -qF "$needle" "$sc_out/sample.nuspec" && pass "${sc_p}nuspec has $needle" || bad "${sc_p}nuspec lacks $needle"
    done
    for f in icon.png readme.md; do grep -qx "$f" "$sc_out/sample.files" && pass "${sc_p}nupkg contains $f" || bad "${sc_p}nupkg lacks $f"; done
    for sc_tfm in net8.0 net10.0 net11.0; do
      grep -qx "lib/$sc_tfm/DragoAnt.Samples.MinimalLibrary.dll" "$sc_out/sample.files" && pass "${sc_p}nupkg carries lib/$sc_tfm" || bad "${sc_p}nupkg lacks lib/$sc_tfm"
    done
    grep -q '^lib/[^/]*/DragoAnt\.Samples\.MinimalLibrary\.xml$' "$sc_out/sample.files" && pass "${sc_p}nupkg contains the XML documentation" || bad "${sc_p}nupkg lacks the XML documentation"
    [ -f "$sc_out/packages/DragoAnt.Samples.MinimalLibrary.0.1.0.snupkg" ] && pass "${sc_p}snupkg produced" || bad "${sc_p}no snupkg"
  else
    bad "${sc_p}no $sc_nupkg"
  fi
}

sample_version() {
  sv_name="$1"; sv_expected="$2"; shift 2
  sv_actual=$($sc_env $ci_env "$@" dotnet msbuild "$sc_lib" -nologo -getProperty:Version 2>&1 | tr -d '\r' | tail -n 1)
  if [ "$sv_actual" = "$sv_expected" ]; then pass "${sc_p}version $sv_name -> $sv_actual"; else bad "${sc_p}version $sv_name: expected '$sv_expected', got '$sv_actual'"; fi
}
