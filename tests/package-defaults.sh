# Implicit package versions: every default the kit gives a package restores and builds on the run's SDK line,
# for every framework the sample targets on it. A test project takes each assertion library in turn (the
# sample covers the default one, NSubstitute and the test platform), and an analyzer and a source generator
# build against the Roslyn defaults.
# Sourced by tests/suite.sh after the sample suite: uses its pass, bad, $out, $sample, $sample_tfms and $clean_env.

pd_dir="$out/package-defaults"
rm -rf "$pd_dir"; mkdir -p "$pd_dir"
(cd "$sample" && tar -cf - --exclude=bin --exclude=obj --exclude=nested --exclude=TestResults global.json nuget.config Directory.Build.props Directory.Build.targets Directory.Packages.props Directory.Version.props) \
  | tar -xf - -C "$pd_dir"
sed 's#<PropertyGroup>#<PropertyGroup>\n    <DASDK_Part_Project_CodeAnalyzer>true</DASDK_Part_Project_CodeAnalyzer>\n    <DASDK_Part_Project_SourceGenerator>true</DASDK_Part_Project_SourceGenerator>#' \
  "$pd_dir/Directory.Build.props" > "$pd_dir/Directory.Build.props.new" && mv "$pd_dir/Directory.Build.props.new" "$pd_dir/Directory.Build.props"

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
    pass "package defaults: a Roslyn $pd_p project builds against Microsoft.CodeAnalysis $(sed -n 's#.*<DASDK_PackageVersion_MicrosoftCodeAnalysis Condition=[^>]*>\([^<]*\)<.*#\1#p' "$here/kit/msbuild/DragoAnt.MSBuildKit.Project.RoslynComponent/implicit.package.targets")"
  else
    bad "package defaults: a Roslyn $pd_p project (see $pd_dir/roslyn-$pd_p.log)"; grep -m 3 "error" "$pd_dir/roslyn-$pd_p.log" || true
  fi
done
rm -rf "$pd_dir"/*/bin "$pd_dir"/*/obj
