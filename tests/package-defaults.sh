# Implicit package versions: every default the kit gives a package restores and builds on the run's SDK line,
# for every framework the sample targets on it. A test project takes each assertion library in turn (the
# sample covers the default one, NSubstitute and the test platform), an analyzer and a source generator build
# with the Roslyn module, and a library takes an ASP.NET Core and a runtime package from the Microsoft family.
# Sourced by tests/suite.sh after the sample suite: uses its pass, bad, $out, $sample, $sample_tfms and $clean_env.

pd_dir="$out/package-defaults"
rm -rf "$pd_dir"; mkdir -p "$pd_dir"
(cd "$sample" && tar -cf - --exclude=bin --exclude=obj --exclude=nested --exclude=TestResults global.json nuget.config Directory.Build.props Directory.Build.targets Directory.Packages.props Directory.Version.props) \
  | tar -xf - -C "$pd_dir"
sed 's#<PropertyGroup>#<PropertyGroup>\n    <DASDK_Module_Roslyn>true</DASDK_Module_Roslyn>\n    <DASDK_MicrosoftTestedVersions>true</DASDK_MicrosoftTestedVersions>#' \
  "$pd_dir/Directory.Build.props" > "$pd_dir/Directory.Build.props.new" && mv "$pd_dir/Directory.Build.props.new" "$pd_dir/Directory.Build.props"
# The kit pins no Roslyn version: the repository does, as for any other package.
pd_roslyn=4.14.0
sed "s#</Project>#  <ItemGroup>\n    <PackageVersion Include=\"Microsoft.CodeAnalysis.Common\" Version=\"$pd_roslyn\" />\n    <PackageVersion Include=\"Microsoft.CodeAnalysis.CSharp\" Version=\"$pd_roslyn\" />\n    <PackageVersion Include=\"Microsoft.CodeAnalysis.Analyzers\" Version=\"3.11.0\" />\n  </ItemGroup>\n</Project>#" \
  "$pd_dir/Directory.Packages.props" > "$pd_dir/Directory.Packages.props.new" && mv "$pd_dir/Directory.Packages.props.new" "$pd_dir/Directory.Packages.props"

mkdir -p "$pd_dir/Defaults.Tests"
printf '<Project Sdk="Microsoft.NET.Sdk">\n</Project>\n' > "$pd_dir/Defaults.Tests/Defaults.Tests.csproj"
printf 'namespace Defaults.Tests;\n\npublic class DefaultsTests\n{\n    [Fact]\n    public void Runs() => Assert.True(true);\n}\n' > "$pd_dir/Defaults.Tests/DefaultsTests.cs"
for pd_a in AwesomeAssertions FluentAssertions Shouldly; do
  if $clean_env dotnet build "$pd_dir/Defaults.Tests/Defaults.Tests.csproj" -c Release -nologo "-p:DASDK_TestsAssertions=$pd_a" > "$pd_dir/tests-$pd_a.log" 2>&1; then
    pass "package defaults: a test project with $pd_a builds for $sample_tfms"
  else
    bad "package defaults: a test project with $pd_a (see $pd_dir/tests-$pd_a.log)"; grep -m 3 "error" "$pd_dir/tests-$pd_a.log" || true
  fi
  rm -rf "$pd_dir/Defaults.Tests/bin" "$pd_dir/Defaults.Tests/obj"
done

mkdir -p "$pd_dir/Defaults.Analyzers" "$pd_dir/Defaults.SourceGenerator"
printf '<Project Sdk="Microsoft.NET.Sdk">\n  <Import Project="$(CodeAnalyzerCommonPropsPath)" />\n  <PropertyGroup>\n    <Description>An analyzer built against the kit'"'"'s Roslyn defaults.</Description>\n  </PropertyGroup>\n</Project>\n' \
  > "$pd_dir/Defaults.Analyzers/Defaults.Analyzers.csproj"
printf 'namespace Defaults.Analyzers;\n\npublic static class Marker\n{\n}\n' > "$pd_dir/Defaults.Analyzers/Marker.cs"
printf '<Project Sdk="Microsoft.NET.Sdk">\n  <Import Project="$(SourceGeneratorCommonPropsPath)" />\n  <PropertyGroup>\n    <Description>A source generator built against the kit'"'"'s Roslyn defaults.</Description>\n  </PropertyGroup>\n</Project>\n' \
  > "$pd_dir/Defaults.SourceGenerator/Defaults.SourceGenerator.csproj"
printf 'namespace Defaults.SourceGenerator;\n\npublic static class Marker\n{\n}\n' > "$pd_dir/Defaults.SourceGenerator/Marker.cs"
for pd_p in Analyzers SourceGenerator; do
  if $clean_env dotnet build "$pd_dir/Defaults.$pd_p/Defaults.$pd_p.csproj" -c Release -nologo > "$pd_dir/roslyn-$pd_p.log" 2>&1; then
    pass "package defaults: a Roslyn $pd_p project builds against Microsoft.CodeAnalysis $pd_roslyn"
  else
    bad "package defaults: a Roslyn $pd_p project (see $pd_dir/roslyn-$pd_p.log)"; grep -m 3 "error" "$pd_dir/roslyn-$pd_p.log" || true
  fi
done

# The Microsoft family: each framework gets its own release line, so an ASP.NET Core package restores for all.
mkdir -p "$pd_dir/Defaults.Web"
printf '<Project Sdk="Microsoft.NET.Sdk">\n  <PropertyGroup>\n    <IsPackable>False</IsPackable>\n  </PropertyGroup>\n  <ItemGroup>\n    <PackageReference Include="Microsoft.AspNetCore.Authentication.JwtBearer" />\n    <PackageReference Include="Microsoft.Extensions.Caching.Memory" />\n  </ItemGroup>\n</Project>\n' \
  > "$pd_dir/Defaults.Web/Defaults.Web.csproj"
printf 'namespace Defaults.Web;\n\npublic static class Marker\n{\n}\n' > "$pd_dir/Defaults.Web/Marker.cs"
if $clean_env dotnet build "$pd_dir/Defaults.Web/Defaults.Web.csproj" -c Release -nologo > "$pd_dir/microsoft.log" 2>&1; then
  pd_versions=$(for pd_t in $sample_tfms; do $clean_env dotnet msbuild "$pd_dir/Defaults.Web/Defaults.Web.csproj" -nologo "-p:TargetFramework=$pd_t" -getProperty:_DASDK_MicrosoftPackagesVersion 2>/dev/null | tr -d '\r'; done | tr '\n' ' ')
  pass "package defaults: the Microsoft family's versions restore and build for $sample_tfms ($pd_versions)"
else
  bad "package defaults: a library with Microsoft packages (see $pd_dir/microsoft.log)"; grep -m 3 "error" "$pd_dir/microsoft.log" || true
fi
pd_net8=$($clean_env dotnet msbuild "$pd_dir/Defaults.Web/Defaults.Web.csproj" -nologo -p:TargetFramework=net8.0 -getItem:PackageVersion 2>/dev/null | tr -d '\r' \
  | awk '/"Identity": "Microsoft.AspNetCore.Authentication.JwtBearer"/ { f = 1 } f && !d && /"Version":/ { gsub(/[", ]/, ""); sub(/^Version:/, ""); print; d = 1 }')
pd_n8=$(sed -n 's#.*<_DASDK_MicrosoftLine_Net8>\([^<]*\)<.*#\1#p' "$kit/DragoAnt.Build.ImplicitPackages/families/microsoft.targets")
[ -n "$pd_net8" ] && [ "$pd_net8" = "$pd_n8" ] && pass "package defaults: net8.0 takes the .NET 8 line of the Microsoft family ($pd_net8)" \
  || bad "package defaults: net8.0 got Microsoft.AspNetCore.Authentication.JwtBearer '$pd_net8', expected '$pd_n8'"
pd_rt8=$($clean_env dotnet msbuild "$pd_dir/Defaults.Web/Defaults.Web.csproj" -nologo -p:TargetFramework=net8.0 -getItem:PackageVersion 2>/dev/null | tr -d '\r' \
  | awk '/"Identity": "Microsoft.Extensions.Caching.Memory"/ { f = 1 } f && !d && /"Version":/ { gsub(/[", ]/, ""); sub(/^Version:/, ""); print; d = 1 }')
pd_n10=$(sed -n 's#.*<_DASDK_MicrosoftLine_Net10>\([^<]*\)<.*#\1#p' "$kit/DragoAnt.Build.ImplicitPackages/families/microsoft.targets")
[ -n "$pd_rt8" ] && [ "$pd_rt8" = "$pd_n10" ] && pass "package defaults: on net8.0 a runtime package takes the .NET 10 line ($pd_rt8)" \
  || bad "package defaults: net8.0 got Microsoft.Extensions.Caching.Memory '$pd_rt8', expected '$pd_n10'"
rm -rf "$pd_dir"/*/bin "$pd_dir"/*/obj
