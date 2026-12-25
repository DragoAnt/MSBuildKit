# Releasing with the page's files (docs/how-tos/direct-use.md): a beta packed and pushed by hand, the 9999.x packages of the same
# folders left behind, a CI that would pack 9999.x stopped, and the tag rules of the page's release workflow.
# Sourced by tests/suite.sh after tests/direct-use.sh: uses its du_page, the sdk_* helpers, $sdk_out, $clean_env, zip_cat.

rh_out="$sdk_out/release-by-hand"; rm -rf "$rh_out"; mkdir -p "$rh_out"
rh_tmp=$(mktemp -d); rh="$rh_tmp/tiny"; mkdir "$rh"; du_page "$rh"; sdk_consumer "$rh"
mkdir -p "$rh/src/Tiny.More"
sed 's#</Project>#  <ItemGroup>\n    <ProjectReference Include="../Tiny/Tiny.csproj" />\n  </ItemGroup>\n</Project>#' "$rh/src/Tiny/Tiny.csproj" > "$rh/src/Tiny.More/Tiny.More.csproj"
printf 'namespace Tiny.More;\n\n/// <summary>Doubles numbers.</summary>\npublic static class Doubler\n{\n    /// <summary>Twice the number.</summary>\n    public static int Double(int a) => Adder.Add(a, a);\n}\n' > "$rh/src/Tiny.More/Doubler.cs"
sed 's#</Solution>#  <Project Path="src/Tiny.More/Tiny.More.csproj" />\n</Solution>#' "$rh/Tiny.slnx" > "$rh/t" && mv "$rh/t" "$rh/Tiny.slnx"
printf '<Project>\n  <PropertyGroup>\n    <VersionPrefix>1.4.0</VersionPrefix>\n  </PropertyGroup>\n</Project>\n' > "$rh/Directory.Version.props"
rh_run() { (cd "$rh" && $clean_env $sdk_env "$@"); }
rh_cmd=$(tr -d '\r' < "$here/docs/how-tos/direct-use.md" | sed -n 's/^\(dotnet pack .*-p:Version=1\.4\.0-beta\.1.*\)$/\1/p')
rh_push=$(tr -d '\r' < "$here/docs/how-tos/direct-use.md" | sed -n 's/^dotnet nuget push "\([^"]*1\.4\.0-beta\.1[^"]*\)".*/\1/p')
rh_bin() { ls "$rh/src/$1/bin/Release" | grep '\.nupkg$' | tr '\n' ' '; }

# An ordinary local pack first, so 9999.0.0 packages and their obj/ are there when the beta is made.
rh_run dotnet pack -c Release -nologo > "$rh_out/local.log" 2>&1 || true
# shellcheck disable=SC2086
if [ -n "$rh_cmd" ] && rh_run $rh_cmd -nologo > "$rh_out/beta.log" 2>&1; then rh_bad=""; else rh_bad=" '$rh_cmd' fails;"; fi
for rh_p in Tiny Tiny.More; do
  rh_got=$(rh_bin $rh_p) || true; [ "$rh_got" = "$rh_p.1.4.0-beta.1.nupkg $rh_p.9999.0.0.nupkg " ] || rh_bad="$rh_bad $rh_p packages: $rh_got;"
  rh_dll="$rh/src/$rh_p/bin/Release/net10.0/$rh_p.dll"
  grep -aq '1\.4\.0-beta\.1' "$rh_dll" && grep -aq '1\.4\.0\.0' "$rh_dll" && ! grep -aq '9999\.0\.0' "$rh_dll" || rh_bad="$rh_bad $rh_p.dll has another version;"
  zip_cat "$rh/src/$rh_p/bin/Release/$rh_p.1.4.0-beta.1.nupkg" "$rh_p.nuspec" 2> /dev/null | tr -d '\r' > "$rh_out/$rh_p.nuspec" || true
  grep -q '<version>1\.4\.0-beta\.1</version>' "$rh_out/$rh_p.nuspec" || rh_bad="$rh_bad $rh_p.nuspec has another version;"
done
grep -q '<dependency id="Tiny" version="1\.4\.0-beta\.1"' "$rh_out/Tiny.More.nuspec" || rh_bad="$rh_bad Tiny.More depends on another Tiny;"
! grep -q ': warning ' "$rh_out/beta.log" || rh_bad="$rh_bad a warning;"
[ -z "$rh_bad" ] && pass "beta by hand: '$rh_cmd' gives packages, assemblies and the dependency between two projects 1.4.0-beta.1" || bad "beta by hand:$rh_bad (see $rh_out/beta.log)"

mkdir -p "$rh/feed"; rh_run dotnet nuget push "${rh_push:-none}" --source "$(cd "$rh/feed" && { pwd -W 2> /dev/null || pwd; })" > "$rh_out/push.log" 2>&1 || true
rh_got=$(cd "$rh/feed" && ls | grep '\.nupkg$' | tr '\n' ' ') || true
[ "$rh_got" = "Tiny.1.4.0-beta.1.nupkg Tiny.More.1.4.0-beta.1.nupkg " ] && pass "beta by hand: the page's push takes the beta's packages and leaves 9999.0.0 where it is" \
  || bad "beta by hand: '$rh_push' pushed '$rh_got' (see $rh_out/push.log)"

# rh_stop <label> <what> [VAR=value...] -- [argument...]: a CI's pack is stopped with VER009 and writes no package.
rh_bad=""
rh_stop() {
  rh_l=$1; shift; rh_vars=""; while [ "$1" != -- ]; do rh_vars="$rh_vars $1"; shift; done; shift
  rm -rf "$rh/src/Tiny/bin" "$rh/src/Tiny/obj"
  # shellcheck disable=SC2086
  if (cd "$rh" && $clean_env $sdk_env $rh_vars dotnet pack src/Tiny/Tiny.csproj -c Release -nologo "$@") > "$rh_out/$rh_l.log" 2>&1; then rh_bad="$rh_bad $rh_l packs;"; fi
  grep -q 'error DASDKVER009: .*9999\.' "$rh_out/$rh_l.log" || rh_bad="$rh_bad $rh_l: no DASDKVER009;"
  [ -z "$(find "$rh/src/Tiny/bin" -name '*.nupkg' 2> /dev/null)" ] || rh_bad="$rh_bad $rh_l wrote a package;"
}
rh_stop unknown-ci CI=true --
rh_stop tag CI=true GITHUB_ACTIONS=true GITHUB_RUN_ID=9100 GITHUB_RUN_NUMBER=77 GITHUB_REF=refs/tags/v9999.0.0 GITHUB_REF_NAME=v9999.0.0 GITHUB_REF_TYPE=tag --
rh_stop explicit CI=true -- -p:Version=9999.0.1
[ -z "$rh_bad" ] && pass "9999.x: a CI no module knows, a tag v9999.0.0 and an explicit 9999.0.1 stop with DASDKVER009, before any package" || bad "9999.x:$rh_bad (see $rh_out/*.log)"

# The tag rules in the page's release.yml, run as the workflow runs them.
awk '/^ *run: \|$/ && !d { on = 1; match($0, /^ */); n = RLENGTH; next } on { match($0, /^ */); if ($0 != "" && RLENGTH <= n) { on = 0; d = 1; next } print substr($0, n + 3) }' "$rh/.github/workflows/release.yml" > "$rh_out/tag.sh" 2> /dev/null || true
rh_tag() { : > "$rh_out/tag.out"; TAG=$1 PRERELEASE=$2 GITHUB_OUTPUT="$rh_out/tag.out" bash -e "$rh_out/tag.sh" > "$rh_out/tag.log" 2>&1 && cat "$rh_out/tag.out" || echo refused; }
rh_bad=""
for rh_c in v1.2.3/false/version=1.2.3 v1.2.3-beta.1/true/version=1.2.3-beta.1 v1.2.3-beta.1/false/refused v1.2.3/true/refused v9999.0.0/false/refused v1.2.3+7/false/refused v1.2/false/refused v1.2.3-01/true/refused; do
  rh_t=${rh_c%%/*}; rh_w=${rh_c##*/}; rh_pre=${rh_c#*/}; rh_pre=${rh_pre%/*}
  rh_got=$(rh_tag "$rh_t" "$rh_pre"); [ "$rh_got" = "$rh_w" ] || rh_bad="$rh_bad $rh_t (pre-release $rh_pre): $rh_got;"
done
[ -s "$rh_out/tag.sh" ] && [ -z "$rh_bad" ] && pass "release workflow of the page: the tag is the version; the pre-release tick, 9999.x and build metadata are checked" || bad "release workflow of the page:$rh_bad (see $rh_out/tag.sh)"
rm -rf "$rh_tmp"
