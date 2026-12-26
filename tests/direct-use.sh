# Direct use: a repository outside the kit with exactly the files of docs/how-tos/direct-use.md, taken from the page, on the
# packed package: build, test, pack and the real nuspec, with no git repository, with git but no remote, and with
# central package management; every module switched off or on alone; then the owner's switch.
# Sourced by tests/suite.sh after tests/sdk.sh: uses its sdk_* helpers, $sdk_out, $clean_env, $run_tests, zip_cat.

du_out="$sdk_out/direct-use"; rm -rf "$du_out"; mkdir -p "$du_out"
du_tmp=$(mktemp -d); du="$du_tmp/tiny"; mkdir "$du"
# du_page <dir>: writes the page's files there; a line "`<path>`:" names the file that the next fenced block holds.
du_page() {
  tr -d '\r' < "$here/docs/how-tos/direct-use.md" | awk -v root="$1" '
    /^`[^`]+`:$/ { path = $0; sub(/^`/, "", path); sub(/`:$/, "", path); next }
    /^```/ { if (inside) { close(file); inside = 0; path = "" } else if (path != "") { file = root "/" path; dir = file; sub(/\/[^\/]*$/, "", dir); system("mkdir -p \"" dir "\""); inside = 1 } ; next }
    inside { print > file }'
}
du_page "$du"
[ -f "$du/tests/Tiny.Tests/AdderTests.cs" ] && [ -f "$du/Directory.Build.targets" ] && pass "direct use: docs/how-tos/direct-use.md holds the whole repository" \
  || bad "direct use: docs/how-tos/direct-use.md does not name its files"
sdk_consumer "$du"
du_props="$du/Directory.Build.props"; cp "$du_props" "$du_out/page.props"
du_run() { (cd "$du" && $clean_env $sdk_env "$@"); }
# du_pack <label>: builds and packs; the package's nuspec goes to $du_out/<label>.nuspec.
du_pack() {
  rm -rf "$du/artifacts"
  du_run dotnet build Tiny.slnx -c Release -nologo > "$du_out/$1.log" 2>&1 && du_run dotnet pack Tiny.slnx -c Release -nologo -o artifacts >> "$du_out/$1.log" 2>&1 \
    && [ "$(ls "$du/artifacts"/*.nupkg | wc -l)" -eq 1 ] && ! grep -q ': warning ' "$du_out/$1.log" \
    && zip_cat "$(ls "$du/artifacts"/*.nupkg)" Tiny.nuspec | tr -d '\r' > "$du_out/$1.nuspec"
}
# du_stranger <label>: the package is Jane Doe's and nothing else.
du_stranger() {
  if du_pack "$1" && grep -q '<authors>Jane Doe</authors>' "$du_out/$1.nuspec" && grep -q '<license type="expression">Apache-2.0</license>' "$du_out/$1.nuspec" \
      && grep -q "<copyright>Copyright (c) $(date -u +%Y) Jane Doe</copyright>" "$du_out/$1.nuspec" && ! grep -Eiq 'dragoant|<icon|>MIT<' "$du_out/$1.nuspec"; then
    pass "direct use: $2: builds and packs without a warning, and the package names only its author"
  else bad "direct use: $2 (see $du_out/$1.log, $du_out/$1.nuspec)"; grep -m 5 -E 'error|warning' "$du_out/$1.log" || true; fi
}
du_stranger no-git "no git repository, no Directory.Packages.props"
if [ "$run_tests" -eq 1 ]; then
  du_run dotnet test --solution Tiny.slnx -c Release --no-build > "$du_out/test.log" 2>&1 && grep -q 'succeeded: 1' "$du_out/test.log" \
    && pass "direct use: the page's test runs" || { bad "direct use: the page's test (see $du_out/test.log)"; tail -n 5 "$du_out/test.log"; }
fi
(cd "$du" && git init -q && printf 'bin/\nobj/\nartifacts/\n' > .gitignore && git add -A && git -c user.name=Jane -c user.email=jane@example.test -c core.hooksPath=/dev/null commit -q -m first) > "$du_out/git.log" 2>&1
du_stranger no-remote "a git repository without a remote"
printf '<Project>\n  <PropertyGroup>\n    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>\n  </PropertyGroup>\n</Project>\n' > "$du/Directory.Packages.props"
du_stranger central "central package management"
rm "$du/Directory.Packages.props"

# du_with <xml>...: the page's Directory.Build.props with more properties above the import.
du_with() { awk -v add="$1" '{ print } /<PropertyGroup>/ && !d { print "    " add; d = 1 }' "$du_out/page.props" > "$du_props"; }
du_bad=""
for du_m in $(sed -n 's/^| `DASDK_Module_\([A-Za-z]*\)` | `\(true\|false\)` .*/\1=\2/p' "$here/docs/how-tos/direct-use.md"); do
  du_v=false; [ "${du_m#*=}" = true ] || du_v=true
  du_with "<DASDK_Module_${du_m%=*}>$du_v</DASDK_Module_${du_m%=*}>"
  du_run dotnet build src/Tiny/Tiny.csproj -nologo -v q > "$du_out/module-${du_m%=*}.log" 2>&1 || du_bad="$du_bad ${du_m%=*}=$du_v"
done
# The first that sets a switch wins, and company/init.props comes before Sdk.props.
du_have=$(sed -n 's/.*<DASDK_Module_\([A-Za-z]*\) Condition=.*>\(true\|false\)<.*/\1=\2/p' "$kit/../company/init.props" "$kit/Sdk.props" | awk -F= '!seen[$1]++' | sort | tr '\n' ' ')
du_page=$(sed -n 's/^| `DASDK_Module_\([A-Za-z]*\)` | `\(true\|false\)` .*/\1=\2/p' "$here/docs/how-tos/direct-use.md" | sort | tr '\n' ' ')
[ -z "$du_bad" ] && pass "direct use: the library builds with each module switched alone ($(echo "$du_page" | wc -w | tr -d ' '))" || bad "direct use: does not build with:$du_bad (see $du_out/module-*.log)"
[ "$du_page" = "$du_have" ] && pass "direct use: the page lists every module switch with its default" || bad "direct use: the page says '$du_page', the package has '$du_have'"

# The three layers, each cell from the packed package: neutral here, the switch here, a copy in tests/company-copy.sh.
du_names="TreatWarningsAsErrors IsPackable DASDK_IsStableBranchRegex DASDK_PrereleasePackagePrefix Authors PackageLicenseExpression PackageIconPath NoWarn"
du_layer() { sdk_props "$du/Probe/Probe.csproj" $du_names -p:DASDK_IsDevEnv=False DASDK_VersionStrategy | grep -v MSBuildProjectName | sed 's/\\u002B/+/g; s#=.*company[/\\]*owner.icon.png#=<kit icon>#' | tr '\n' ' '; }
mkdir -p "$du/Probe"; printf '<Project Sdk="Microsoft.NET.Sdk">\n  <PropertyGroup>\n    <TargetFramework>net10.0</TargetFramework>\n  </PropertyGroup>\n</Project>\n' > "$du/Probe/Probe.csproj"
printf '<Project>\n  <PropertyGroup>\n  </PropertyGroup>\n  <Import Project="Sdk.props" Sdk="DragoAnt.Build.Sdk" />\n</Project>\n' > "$du_out/page.props"
du_with ""; du_got=$(du_layer)
du_want="TreatWarningsAsErrors=false IsPackable=false DASDK_IsStableBranchRegex=^main$ DASDK_PrereleasePackagePrefix= Authors=Probe PackageLicenseExpression= PackageIconPath= NoWarn=1701;1702 DASDK_VersionStrategy=ReleaseTag "
[ "$du_got" = "$du_want" ] && pass "direct use: the neutral package sets no rule and no identity" || bad "direct use: neutral: '$du_got', expected '$du_want'"
du_with "<DASDK_OwnerDefaults>true</DASDK_OwnerDefaults>"; du_got=$(du_layer)
du_want="TreatWarningsAsErrors=True IsPackable=True DASDK_IsStableBranchRegex=^(main|release/.+)$ DASDK_PrereleasePackagePrefix=DragoAnt. Authors=DragoAnt PackageLicenseExpression=MIT PackageIconPath=<kit icon> NoWarn=CS1591;xUnit1051; DASDK_VersionStrategy=ReleaseTag "
[ "$du_got" = "$du_want" ] && pass "direct use: DASDK_OwnerDefaults=true loads the owner's layer" || bad "direct use: the owner's switch: '$du_got', expected '$du_want'"

# The consumer's PackageVersion wins, from the csproj and from Directory.Build.props, under every strategy; NuGet's own
# default (Version, before the csproj's prefix is final) is not taken for one. A pipeline packs nothing without an owner and a URL.
# du_version <label> <expected> <xml in Directory.Build.props> <xml in the csproj> <strategy>
du_version() {
  du_with "$3"; rm -rf "$du/Probe/out" "$du/Probe/obj" "$du/Probe/bin"
  printf '<Project Sdk="Microsoft.NET.Sdk">\n  <PropertyGroup>\n    <TargetFramework>net10.0</TargetFramework>\n    <IsPackable>true</IsPackable>\n    %s\n  </PropertyGroup>\n</Project>\n' "$4" \
    | if [ "${6-}" = multi ]; then sed 's#<TargetFramework>net10.0</TargetFramework>#<TargetFrameworks>net8.0;net10.0</TargetFrameworks>#'; else cat; fi > "$du/Probe/Probe.csproj"
  du_run dotnet pack Probe/Probe.csproj -nologo -o Probe/out "-p:DASDK_IsDevEnv=False" "-p:ManufacturerName=Contoso" "-p:PackageProjectUrl=https://example.com" "-p:DASDK_Branch=main" "-p:DASDK_BuildNumber=77" "-p:DASDK_VersionStrategy=$5" > "$du_out/version-$1.log" 2>&1 || true
  du_got=$(cd "$du/Probe/out" 2>/dev/null && ls *.nupkg | tr '\n' ' ') || true; du_nuspec=$(zip_cat "$du/Probe/out/Probe.$2.nupkg" Probe.nuspec 2>/dev/null | sed -n 's#.*<version>\(.*\)</version>.*#\1#p') || true
  [ "$du_nuspec" = "$2" ] && [ "$du_got" = "Probe.$2.nupkg " ] || du_bad="$du_bad $1: '$du_got';"
}
du_bad=""; du_pv="<PackageVersion>1.2.3</PackageVersion>"
for du_s in ReleaseTag SemVer DateBased; do
  du_version "csproj-$du_s" 1.2.3 "" "$du_pv" "$du_s"
  du_version "props-$du_s" 1.2.3 "$du_pv" "" "$du_s"
done
du_version csproj-multi 1.2.3 "" "$du_pv" SemVer multi
[ -z "$du_bad" ] && pass "direct use: a PackageVersion in the csproj or in Directory.Build.props is the package's version (ReleaseTag, SemVer, DateBased)" || bad "direct use: the consumer's PackageVersion 1.2.3 is lost:$du_bad (see $du_out/version-*.log)"
du_bad=""; du_version default-ReleaseTag 0.0.0-ci.77 "" "" ReleaseTag; du_version default-prefix 2.5.0 "" "<VersionPrefix>2.5.0</VersionPrefix>" SemVer
du_from="<VersionPrefix>2.0.0</VersionPrefix><PackageVersion>\$(Version)</PackageVersion>"
du_version from-Version-SemVer 2.0.0 "" "$du_from" SemVer; du_version from-Version-multi 2.0.0 "" "$du_from" SemVer multi
du_version from-Version-ReleaseTag 2.0.0-ci.77 "" "$du_from" ReleaseTag
[ -z "$du_bad" ] && pass "direct use: without a PackageVersion the package has the rendered version, a VersionPrefix in the csproj and a PackageVersion of \$(Version) included" || bad "direct use: the rendered version:$du_bad (see $du_out/version-*.log)"

# The release flow with nothing configured, packed under each CI's own variables; run 77. The page and the README show
# the same table.
# du_flow <label> <expected> [VAR=value...]: packs Probe; its version is <expected>, and no version check warns.
du_flow() {
  df_label=$1 df_want=$2; shift 2; rm -rf "$du/Probe/out" "$du/Probe/obj" "$du/Probe/bin"
  (cd "$du" && $clean_env $sdk_env "$@" dotnet pack Probe/Probe.csproj -nologo -o Probe/out) > "$du_out/flow-$df_label.log" 2>&1 || true
  df_got=$(cd "$du/Probe/out" 2>/dev/null && ls *.nupkg | sed 's/^Probe\.//; s/\.nupkg$//' | tr '\n' ' ') || true
  [ "$df_got" = "$df_want " ] || du_bad="$du_bad $df_label: '${df_got% }' instead of '$df_want';"
  ! grep -Eq 'warning DASDK(VER|OVR)' "$du_out/flow-$df_label.log" || du_bad="$du_bad $df_label: a version warning;"
}
du_with "<Authors>Jane Doe</Authors>"; printf '<Project Sdk="Microsoft.NET.Sdk">\n  <PropertyGroup>\n    <TargetFramework>net10.0</TargetFramework>\n    <IsPackable>true</IsPackable>\n  </PropertyGroup>\n</Project>\n' > "$du/Probe/Probe.csproj"
du_gh="GITHUB_ACTIONS=true CI=true GITHUB_RUN_ID=9100200300 GITHUB_RUN_NUMBER=77 GITHUB_SHA=0123456789abcdef0123456789abcdef01234567 GITHUB_REPOSITORY=jane/tiny GITHUB_SERVER_URL=https://github.com"
du_gl="GITLAB_CI=true CI=true CI_PIPELINE_ID=5500600 CI_PIPELINE_IID=77 CI_COMMIT_SHA=0123456789abcdef0123456789abcdef01234567 CI_PROJECT_URL=https://gitlab.com/jane/tiny CI_SERVER_HOST=gitlab.com CI_SERVER_URL=https://gitlab.com"
for du_p in 1.4.0 none; do
  if [ "$du_p" = none ]; then rm -f "$du/Directory.Version.props"; du_v=0.0.0
  else printf '<Project>\n  <PropertyGroup>\n    <VersionPrefix>%s</VersionPrefix>\n  </PropertyGroup>\n</Project>\n' "$du_p" > "$du/Directory.Version.props"; du_v=$du_p; fi
  du_bad=""; du_flow "local-$du_p" 9999.0.0
  # shellcheck disable=SC2086
  {
    du_flow "github-pr-$du_p" "$du_v-pr.15.77" $du_gh GITHUB_EVENT_NAME=pull_request GITHUB_REF=refs/pull/15/merge GITHUB_REF_NAME=15/merge GITHUB_REF_TYPE=branch GITHUB_HEAD_REF=feature/x
    du_flow "github-main-$du_p" "$du_v-ci.77" $du_gh GITHUB_EVENT_NAME=push GITHUB_REF=refs/heads/main GITHUB_REF_NAME=main GITHUB_REF_TYPE=branch
    du_flow "github-tag-$du_p" 1.4.0 $du_gh GITHUB_EVENT_NAME=push GITHUB_REF=refs/tags/v1.4.0 GITHUB_REF_NAME=v1.4.0 GITHUB_REF_TYPE=tag
    du_flow "github-release-$du_p" 1.4.0 $du_gh GITHUB_EVENT_NAME=release GITHUB_REF=refs/tags/v1.4.0 GITHUB_REF_NAME=v1.4.0 GITHUB_REF_TYPE=tag
    du_flow "gitlab-mr-$du_p" "$du_v-pr.15.77" $du_gl CI_MERGE_REQUEST_IID=15 CI_COMMIT_REF_NAME=feature/x
    du_flow "gitlab-main-$du_p" "$du_v-ci.77" $du_gl CI_COMMIT_REF_NAME=main CI_COMMIT_BRANCH=main
    du_flow "gitlab-tag-$du_p" 1.4.0 $du_gl CI_COMMIT_REF_NAME=v1.4.0 CI_COMMIT_TAG=v1.4.0
  }
  [ -z "$du_bad" ] && pass "direct use: the release flow with nothing configured, VersionPrefix $du_p: local, pull request, main and tag, on GitHub and on GitLab" \
    || bad "direct use: the release flow, VersionPrefix $du_p:$du_bad (see $du_out/flow-*.log)"
done
du_bad=""
for du_v in 9999.0.0 '1.4.0-pr.15.<run>' '1.4.0-ci.<run>' 1.4.0 '0.0.0-pr.15.<run>' '0.0.0-ci.<run>'; do
  for du_p in docs/how-tos/direct-use.md README.md; do grep -qF "| \`$du_v\` |" "$here/$du_p" || du_bad="$du_bad $du_p lacks $du_v;"; done
done
[ -z "$du_bad" ] && pass "direct use: the page and the README show the release flow's versions" || bad "direct use: the release-flow table:$du_bad"
rm -rf "$du_tmp"
