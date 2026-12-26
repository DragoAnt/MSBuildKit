# The Parity module (DASDK_Module_Parity): a repository's own versions against the ones its sources ask for, on
# packages made here (a platform, a toolkit, their leaves) and on Microsoft's real ones. Each case restores a
# solution of its own and runs the check without the compiler; the last one builds.
# Sourced by tests/suite.sh after tests/sdk.sh: uses its sdk_* helpers, pass, bad, $out, $clean_env and $sdk_feed.

pa_out="$out/parity"
rm -rf "$pa_out"; mkdir -p "$pa_out/packages"
# pa_package <id> <version> [<framework>|<id> <range>[;<id> <range>...]]...
pa_package() {
  pp_dir="$pa_out/packages/$1.$2"; mkdir -p "$pp_dir"
  { printf '<?xml version="1.0"?>\n<package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd">\n<metadata><id>%s</id><version>%s</version><authors>t</authors><description>The test'"'"'s; (100%%) %s</description><dependencies>\n' "$1" "$2" "$1"
    pp_id="$1"; shift 2; [ $# -gt 0 ] || set -- 'net8.0|'
    for pp_g in "$@"; do
      printf '<group targetFramework="%s">\n' "${pp_g%%|*}"
      printf '%s\n' "${pp_g#*|}" | tr ';' '\n' | while read -r pp_d pp_r; do [ -z "$pp_d" ] || printf '<dependency id="%s" version="%s" />\n' "$pp_d" "$pp_r"; done
      printf '</group>\n'
    done; printf '</dependencies></metadata></package>\n'; } > "$pp_dir/pkg.nuspec"
}
pa_asks='Par.Older 3.4.0;Par.Newer 2.0.0;Par.Same 1.0.0;Par.Quiet 2.0.0;Par.Ahead 1.0.0;Par.Needs 2.0.0;Par.Pre 1.0.0-rc.9;Par.Core 3.4.0;Par.RangeIn 2.0.0;Par.RangeExact 12.5.0;Par.RangeOld 2.0.0;Par.Bounded [1.0.0, 2.0.0);Par.PreOlder 1.0.0'
pa_package Par.Platform.Host 8.10.1 "net10.0|$pa_asks;Par.Group 2.0.0;Par.Toolkit 20.0.0" "net8.0|$pa_asks;Par.Group 3.0.0"
pa_package Par.Toolkit 21.0.0 'net8.0|Par.Ahead 2.0.0;Par.ToolkitOnly 2.0.0;Par.Older 3.0.0'
pa_package Par.Toolkit 20.0.0
pa_package Par.ToolkitOther 1.0.0 'net8.0|Par.Free 2.0.0'
pa_package Par.Third 1.0.0 'net8.0|Par.Needs 3.0.0'
for pa_p in 'Older 3.4.0' 'Newer 2.0.0' 'Newer 2.1.0' 'Same 1.0.0' 'Quiet 2.0.0' 'Ahead 1.0.0' 'Ahead 2.0.0' 'Needs 2.0.0' 'Needs 3.0.0' 'Pre 1.0.0-rc.9' \
    'Core 3.2.0' 'Core 3.4.0' 'Group 1.0.0' 'Group 2.0.0' 'ToolkitOnly 2.0.0' 'Older 3.0.0' 'Older 3.2.0' 'Free 2.0.0' \
    'RangeIn 2.0.0' 'RangeExact 12.5.0' 'RangeOld 2.0.0' 'Bounded 1.0.0' 'PreOlder 1.0.0'; do pa_package "Par.${pa_p% *}" "${pa_p#* }"; done
pa_package Par.Carrier 3.2.0 'net8.0|Par.Core 3.2.0'
cat > "$pa_out/zip.proj" <<'E'
<Project>
  <Target Name="Zip">
    <ItemGroup><Folder Include="$([System.IO.Directory]::GetDirectories('$(MSBuildProjectDirectory)/packages'))" /></ItemGroup>
    <ZipDirectory SourceDirectory="%(Folder.FullPath)" DestinationFile="$(Feed)/%(Folder.Filename)%(Folder.Extension).nupkg" Overwrite="true" />
  </Target>
</Project>
E
$clean_env dotnet msbuild "$pa_out/zip.proj" -nologo -v:q -t:Zip "-p:Feed=$(sdk_native "$sdk_feed")" > "$pa_out/zip.log" 2>&1 || bad "parity: the test packages (see $pa_out/zip.log)"

pa_sources='<DASDK_ParitySource Include="platform" Packages="Par.Platform.*" /><DASDK_ParitySource Include="toolkit" Packages="Par.Toolkit" />'
# pa_repo <name> <PackageVersion lines "id version [NoWarn];..."> <items of Host> [<other central items>] [<properties>]: a solution of Host and Leaf.
pa_repo() {
  pa_dir="$pa_out/$1"; mkdir -p "$pa_dir/Host" "$pa_dir/Leaf"
  printf '<Project>\n<PropertyGroup><DASDK_Module_Parity>true</DASDK_Module_Parity><TargetFramework>net10.0</TargetFramework>%s</PropertyGroup>\n<Import Project="Sdk.props" Sdk="DragoAnt.Build.Sdk" />\n</Project>\n' "${5:-}" > "$pa_dir/Directory.Build.props"
  printf '<Project>\n<Import Project="Sdk.targets" Sdk="DragoAnt.Build.Sdk" />\n</Project>\n' > "$pa_dir/Directory.Build.targets"
  { printf '<Project>\n<PropertyGroup><ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally></PropertyGroup>\n<ItemGroup>%s\n' "${4:-}"
    printf '%s\n' "$2" | tr ';' '\n' | while read -r pr_i pr_v pr_n; do printf '<PackageVersion Include="%s" Version="%s" NoWarn="%s" />\n' "$pr_i" "$pr_v" "$pr_n"; done
    printf '</ItemGroup>\n</Project>\n'; } > "$pa_dir/Directory.Packages.props"
  printf '<Project Sdk="Microsoft.NET.Sdk">\n<ItemGroup>%s</ItemGroup>\n</Project>\n' "$3" > "$pa_dir/Host/Host.csproj"
  printf '<Project Sdk="Microsoft.NET.Sdk" />\n' > "$pa_dir/Leaf/Leaf.csproj"
  printf 'public class Probe;\n' | tee "$pa_dir/Host/Probe.cs" > "$pa_dir/Leaf/Probe.cs"
  printf '<Solution>\n<Project Path="Host/Host.csproj" />\n<Project Path="Leaf/Leaf.csproj" />\n</Solution>\n' > "$pa_dir/All.slnx"
  sdk_consumer "$pa_dir"
}
# pa_check <file> [<msbuild argument>...]: the findings, "<code> <what is wrong>" a line, sorted; the whole output in $pa_dir.log.
pa_check() {
  pc_f="$1"; shift; [ $# -gt 0 ] || set -- -restore -t:DASDK_CheckPackageParity
  $clean_env $sdk_env dotnet msbuild "$pa_dir/$pc_f" -nologo -v:m "$@" > "$pa_dir.log" 2>&1 || echo "failed: $(grep -m 1 'error' "$pa_dir.log")"
  tr -d '\r' < "$pa_dir.log" | sed -n 's/^.*warning DASDK\(PAR00[12]\): \(.*\) Fix: .*/\1 \2/p' | LC_ALL=C sort
}
# pa_expect <label> <expected findings> <found>
pa_expect() { if [ "$2" = "$3" ]; then pass "parity: $1"; else bad "parity: $1: expected:"; printf '%s\n--- found (see %s.log):\n%s\n' "$2" "$pa_dir" "$3"; fi; }
pa_ref() { for pf_i in "$@"; do printf '<PackageReference Include="%s" />' "$pf_i"; done; }

pa_by='Par.Platform.Host 8.10.1 asks for.'
pa_place='Directory.Packages.props declares'
pa_older="PAR001 $pa_place Par.Older 3.2.0, older than the 3.4.0 $pa_by"
pa_pins='Par.Older 3.2.0;Par.Newer 2.1.0;par.same 1.0;Par.Quiet 1.0.0 DASDKPAR001;Par.Ahead 1.0.0;Par.Needs 1.0.0;Par.Pre 1.0.0-rc.10;Par.Group 2.0.0;Par.ToolkitOnly 1.0.0;Par.Free 1.0.0;Par.Unknown 1.0.0;Par.Platform.Host 8.10.1;Par.Toolkit 21.0.0;Par.ToolkitOther 1.0.0;Par.Third 1.0.0'
pa_pins="$pa_pins;Par.RangeIn [1.0.0,3.0.0);Par.RangeExact [12.5.0];Par.RangeOld [1.0.0,2.0.0);Par.Bounded 1.5.0;Par.PreOlder 1.0.0-rc.11"
pa_refs=$(pa_ref Par.Platform.Host Par.Toolkit Par.ToolkitOther Par.Third)
pa_all="PAR001 $pa_place Par.Needs 1.0.0, older than the 2.0.0 $pa_by
PAR001 $pa_place Par.Newer 2.1.0, newer than the 2.0.0 $pa_by
$pa_older
PAR001 $pa_place Par.Pre 1.0.0-rc.10, newer than the 1.0.0-rc.9 $pa_by
PAR001 $pa_place Par.PreOlder 1.0.0-rc.11, older than the 1.0.0 $pa_by
PAR001 $pa_place Par.RangeOld [1.0.0,2.0.0), older than the 2.0.0 $pa_by
PAR001 $pa_place Par.ToolkitOnly 1.0.0, older than the 2.0.0 Par.Toolkit 21.0.0 asks for.
PAR002 Par.Toolkit 21.0.0 asks for Par.Ahead 2.0.0, but Par.Platform.Host 8.10.1 for 1.0.0: toolkit is out of parity with platform, and restore takes the higher version ($pa_place 1.0.0)."

pa_repo all "$pa_pins" "$pa_refs" "$pa_sources"
pa_expect "nothing before a restore" "" "$(pa_check Host/Host.csproj -t:DASDK_CheckPackageParity)"
pa_expect "each version of a solution that differs from the first source's is named once" "$pa_all" "$(pa_check All.slnx)"
grep -q 'Directory\.Packages\.props *: warning DASDKPAR001: .* Fix: (Par\.Third 1\.0\.0 needs 3\.0\.0) <PackageVersion Include="Par\.Needs" Version="3\.0\.0" /> in Directory\.Packages\.props\.' "$pa_dir.log" \
  && pass "parity: a finding is on its file, and its fix is never below what the graph needs" || bad "parity: the file or the fix of Par.Needs (see $pa_dir.log)"
pa_expect "one project alone finds the older ones, and calls none newer" "$(printf '%s\n' "$pa_all" | grep -v ', newer than')" "$(pa_check Host/Host.csproj)"
pa_expect "nothing in a design-time build" "" "$(pa_check Host/Host.csproj -t:DASDK_CheckPackageParity -p:DesignTimeBuild=true)"
pa_expect "nothing with the module off" "" "$(pa_check All.slnx -t:Compile -p:DASDK_Module_Parity=false)"
pa_expect "a build prints the same findings" "$pa_all" "$(pa_check All.slnx -restore -t:Build)"

pa_repo order "$pa_pins" "$pa_refs" "$pa_sources<DASDK_ParitySource Remove=\"platform\" /><DASDK_ParitySource Include=\"platform\" Packages=\"Par.Platform.*\" Newer=\"ignore\" />"
pa_expect "the other order: the toolkit decides, and a source with Newer=ignore reports an older version only, out of parity with nobody" \
"PAR001 $pa_place Par.Ahead 1.0.0, older than the 2.0.0 Par.Toolkit 21.0.0 asks for.
PAR001 $pa_place Par.Needs 1.0.0, older than the 2.0.0 $pa_by
PAR001 $pa_place Par.Older 3.2.0, newer than the 3.0.0 Par.Toolkit 21.0.0 asks for.
PAR001 $pa_place Par.PreOlder 1.0.0-rc.11, older than the 1.0.0 $pa_by
PAR001 $pa_place Par.RangeOld [1.0.0,2.0.0), older than the 2.0.0 $pa_by
PAR001 $pa_place Par.ToolkitOnly 1.0.0, older than the 2.0.0 Par.Toolkit 21.0.0 asks for." "$(pa_check All.slnx)"

pa_repo nowarn "$pa_pins" "$pa_refs" "$pa_sources" '<NoWarn>$(NoWarn);DASDKPAR001</NoWarn>'
pa_expect "NoWarn silences one code" "$(printf '%s\n' "$pa_all" | grep PAR002)" "$(pa_check All.slnx)"

pa_repo aserror "$pa_pins" "$pa_refs" "$pa_sources" '<WarningsAsErrors>$(WarningsAsErrors);DASDKPAR001</WarningsAsErrors>'
pa_errors=$($clean_env $sdk_env dotnet msbuild "$pa_dir/All.slnx" -nologo -v:m -restore -t:DASDK_CheckPackageParity 2>&1 | grep -oE '(error|warning) DASDKPAR00[12]' | sort -u | tr '\n' ' ')
[ "$pa_errors" = "error DASDKPAR001 warning DASDKPAR002 " ] && pass "parity: WarningsAsErrors stops the build for one code" || bad "parity: WarningsAsErrors gives '$pa_errors'"

pa_repo override 'Par.Older 3.4.0;Par.Newer 2.0.0;Par.Platform.Host 8.10.1' \
  "$(pa_ref Par.Platform.Host)<PackageReference Include=\"Par.Older\" VersionOverride=\"3.4.0\" /><PackageReference Include=\"Par.Newer\" VersionOverride=\"2.1.0\" />" "$pa_sources"
pa_expect "a VersionOverride is compared in its project" "PAR001 Host.csproj declares Par.Newer 2.1.0, newer than the 2.0.0 $pa_by" "$(pa_check All.slnx)"

pa_pair='Par.Carrier 3.2.0;Par.Platform.Host 8.10.1'
pa_repo pair "$pa_pair" "$(pa_ref Par.Platform.Host)" "$pa_sources<DASDK_ParityPair Include=\"Par.Carrier\" With=\"Par.Core\" />"
pa_expect "a pair: the ask for the package it brings counts for it" "PAR001 $pa_place Par.Carrier 3.2.0, older than the Par.Core 3.4.0 $pa_by" "$(pa_check All.slnx)"
pa_repo no-pair "$pa_pair" "$(pa_ref Par.Platform.Host)" "$pa_sources"
pa_expect "without the pair nobody asks for it" "" "$(pa_check All.slnx)"

pa_download='<PackageDownload Include="Par.Platform.Host" Version="[8.10.1]" />'
pa_repo download 'Par.Older 3.2.0;Par.Group 1.0.0' "$(pa_ref Par.Older)" "$pa_sources$pa_download"
pa_expect "a source's PackageDownload is read, the dependency group of the framework, and stays out of the graph" "PAR001 $pa_place Par.Group 1.0.0, older than the 2.0.0 $pa_by
$pa_older" "$(pa_check All.slnx)"
! grep -q 'Par.Platform.Host/' "$pa_dir/Host/obj/project.assets.json" || bad "parity: the downloaded package is in the graph (see $pa_dir/Host/obj/project.assets.json)"
pa_repo no-source 'Par.Older 3.2.0;Par.Group 1.0.0' "$(pa_ref Par.Older)" "$pa_download"
pa_expect "a package of no source asks for nothing" "" "$(pa_check All.slnx)"

# Microsoft's packages: EF Core asks for Microsoft.Extensions.Logging in its own version; no project references that one.
pa_ms='Microsoft.EntityFrameworkCore 10.0.12;Microsoft.Extensions.Logging 10.0.0;Microsoft.Extensions.Caching.Memory 10.0.16'
pa_repo microsoft "$pa_ms" "$(pa_ref Microsoft.EntityFrameworkCore)"
pa_found=$(pa_check All.slnx)
case "$pa_found" in "PAR001 $pa_place Microsoft.Extensions.Logging 10.0.0, older than the 10.0.12 Microsoft."*" 10.0.12 asks for.") pa_found=one ;; esac
pa_expect "Microsoft: a stale PackageVersion that NuGet passes is named, a newer one is not" one "$pa_found"
! grep -q 'NU1605\|NU1109' "$pa_dir.log" || bad "parity: NuGet reports the stale version itself (see $pa_dir.log)"
pa_repo microsoft-off "$pa_ms" "$(pa_ref Microsoft.EntityFrameworkCore)" "" '<DASDK_ParityMicrosoft>False</DASDK_ParityMicrosoft>'
pa_expect "Microsoft: DASDK_ParityMicrosoft=False leaves it out" "" "$(pa_check All.slnx)"
pa_repo microsoft-sdk 'Par.Same 1.0.0' "$(pa_ref Microsoft.EntityFrameworkCore)" "" \
  '<DASDK_MicrosoftPackagesVersion>10.0.12</DASDK_MicrosoftPackagesVersion><DASDK_MicrosoftRuntimePackagesVersion>10.0.0</DASDK_MicrosoftRuntimePackagesVersion>'
pa_expect "Microsoft: the versions the SDK declares are not the repository's" "" "$(pa_check All.slnx)"
