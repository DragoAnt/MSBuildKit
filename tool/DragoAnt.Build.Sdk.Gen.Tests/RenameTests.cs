namespace DragoAnt.Build.Sdk.Gen.Tests;

/// <summary>
/// da-sdk-gen rename on a fixture repository written from one template: the input under the retired names, the
/// expected result under the kit's. Look-alikes stay, files that ship in a package are only reported, bin, obj and
/// .git are never touched, a second run changes nothing, and a round trip through a copy's prefixes gives the same files.
/// </summary>
public sealed class RenameTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    static readonly string Rp = TestKit.Kit.RetiredPropertyPrefix, Rc = TestKit.Kit.RetiredCodePrefix;
    static readonly string Kp = TestKit.Kit.OwnConfig.PropertyPrefix, Kc = TestKit.Kit.OwnConfig.CodePrefix;
    static readonly string[] Shipped = ["build/Pkg.targets", "pack/shipped.props", "bin/Out.props", "obj/Out.props", ".git/config"];

    static void Write(string dir, string p, string c)
    {
        var l = c.ToLowerInvariant();
        var rl = Rc.ToLowerInvariant();
        void W(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(dir, path))!);
            File.WriteAllText(Path.Combine(dir, path), text);
        }
        W("Directory.Build.props", $"""
<Project>
  <PropertyGroup>
    <{p}VersionStrategy>ReleaseTag</{p}VersionStrategy>
    <{p}Module_EF Condition="'$({p}Module_EF)'==''">true</{p}Module_EF>
    <NoWarn>$(NoWarn);{c}PKG001;{c}VER006</NoWarn>
    <Mine>$(_{p}Private)</Mine>
    <LookAlikes>X{Rp}Foo;{Rp.TrimEnd('_')}chen;.{rl}/.local/;{rl}-manager;{Rc}PKG0011;X{Rc}PKG001;{Rc}PKG01;__{Rp}Foo</LookAlikes>
  </PropertyGroup>
  <Import Project="Sdk.props" Sdk="Fixture.Sdk" />
</Project>

""".Replace("\r\n", "\n"));
        W("src/Lib/Lib.csproj", $"""
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <{p}RestrictPackageReference Include="Newtonsoft.Json" Type="Error" />
    <None Include="../../pack/shipped.props" Pack="true" PackagePath="buildTransitive/" />
  </ItemGroup>
  <Sdk Name="Fixture.Sdk" />
  <Target Name="Mine" BeforeTargets="{p}ValidateTestsDirSet" />
</Project>

""".Replace("\r\n", "\n"));
        W(".github/workflows/ci.yml", $"build:\n  script: dotnet build -p:{p}Branch=main\n  variables:\n    {p}DeferredVersion: \"true\"\n");
        W("docs/README.md", $"See [{c}PKG001](https://example.test/codes.md#{l}pkg001).\nUses Fixture.Sdk for builds.\n");
        W("docs/no-eol.txt", $"No final newline: {p}Branch");
        W("docs/crlf-no-eol.txt", $"CRLF: {p}Branch\r\nNo final newline: {c}PKG001");
        W("global.json", "{\n  \"msbuild-sdks\": { \"Fixture.Sdk\": \"1.0.0\" }\n}\n");
        foreach (var f in Shipped) W(f, $"<Project><PropertyGroup><A>$({Rp}Branch)</A></PropertyGroup></Project>\n");
    }

    static void SameTree(string want, string got)
    {
        Assert.Equal(TestKit.Files(want), TestKit.Files(got));
        foreach (var f in TestKit.Files(want))
            Assert.True(File.ReadAllBytes(Path.Combine(want, f)).SequenceEqual(File.ReadAllBytes(Path.Combine(got, f))), $"{f} differs");
    }

    [Fact]
    public void Retired_names_become_the_kits_and_look_alikes_and_shipped_files_stay()
    {
        var repo = scratch.Dir("repo");
        var want = scratch.Dir("want");
        Write(repo, Rp, Rc);
        Write(want, Kp, Kc);
        foreach (var f in Shipped) File.Copy(Path.Combine(repo, f), Path.Combine(want, f), overwrite: true);
        var before = scratch.Dir("before");
        TemplateRunner.CopyTree(repo, before);

        var dry = TestKit.Dasdk("rename", "--repo", repo, "--dry-run");
        Assert.Equal(3, dry.Code);
        Assert.Contains($"Directory.Build.props:3: {Rp}VersionStrategy -> {Kp}VersionStrategy", dry.Output);
        SameTree(before, repo);

        var run = TestKit.Dasdk("rename", "--repo", repo);
        Assert.Equal(3, run.Code);
        SameTree(want, repo);
        foreach (var f in new[] { "build/Pkg.targets", "pack/shipped.props" })
            Assert.Contains($"{f}:1: {Rp}Branch -> {Kp}Branch (review: ships in a package, not changed)", run.Output);
        Assert.DoesNotContain("bin/", run.Output);
        Assert.DoesNotContain(".git/", run.Output);

        var again = TestKit.Dasdk("rename", "--repo", repo);
        Assert.Contains("da-sdk-gen rename: 0 change(s) in 0 file(s)", again.Output);
        SameTree(want, repo);
    }

    [Fact]
    public void Kit_prefixes_to_a_copys_and_back_give_the_same_files()
    {
        var repo = scratch.Dir("repo");
        Write(repo, Kp, Kc);
        var start = scratch.Dir("start");
        TemplateRunner.CopyTree(repo, start);
        TestKit.Dasdk("rename", "--repo", repo, "--from-property-prefix", Kp, "--from-code-prefix", Kc, "--to-property-prefix", "NWB_",
            "--to-code-prefix", "NWB", "--from-sdk", "Fixture.Sdk", "--to-sdk", "Northwind.Build.Sdk");
        var props = File.ReadAllText(Path.Combine(repo, "Directory.Build.props"));
        Assert.Contains("<NWB_VersionStrategy>", props);
        Assert.Contains("NWBPKG001;NWBVER006", props);
        Assert.Contains("Sdk=\"Northwind.Build.Sdk\"", props);
        var lib = File.ReadAllText(Path.Combine(repo, "src/Lib/Lib.csproj"));
        Assert.Contains("BeforeTargets=\"NWB_ValidateTestsDirSet\"", lib);
        Assert.Contains("<Sdk Name=\"Northwind.Build.Sdk\" />", lib);
        Assert.Contains("\"Northwind.Build.Sdk\"", File.ReadAllText(Path.Combine(repo, "global.json")));
        Assert.Contains("Uses Fixture.Sdk for builds.", File.ReadAllText(Path.Combine(repo, "docs/README.md")));
        TestKit.Dasdk("rename", "--repo", repo, "--from-property-prefix", "NWB_", "--from-code-prefix", "NWB", "--to-property-prefix", Kp,
            "--to-code-prefix", Kc, "--from-sdk", "Northwind.Build.Sdk", "--to-sdk", "Fixture.Sdk");
        SameTree(start, repo);
    }

    [Fact]
    public void Bad_prefixes_are_refused()
    {
        var repo = scratch.Dir("repo");
        Write(repo, Rp, Rc);
        Assert.Equal(1, TestKit.Dasdk("rename", "--repo", repo, "--to-property-prefix", Rp, "--to-code-prefix", Rc).Code);
        Assert.Equal(1, TestKit.Dasdk("rename", "--repo", repo, "--to-property-prefix", Rp + "X_").Code);
        Assert.Equal(1, TestKit.Dasdk("rename", "--repo", repo, "--to-property-prefix", "Bad", "--to-code-prefix", "BAD").Code);
        Assert.Equal(1, TestKit.Dasdk("rename").Code);
    }

    [Fact]
    public void Many_files_each_get_their_own_content()
    {
        var repo = scratch.Dir("many");
        var want = scratch.Dir("many-want");
        for (var i = 1; i <= 600; i++)
        {
            var d = $"src/Company.Product.Platform.Integration.Module{(i - 1) % 10 + 1:00}";
            Directory.CreateDirectory(Path.Combine(repo, d));
            Directory.CreateDirectory(Path.Combine(want, d));
            string Text(string p, string c) => $"<Settings>\n  <{p}VersionTemplate>v{i}</{p}VersionTemplate>\n  <NoWarn>{c}PKG001</NoWarn>\n</Settings>\n";
            File.WriteAllText(Path.Combine(repo, d, $"Feature{i:0000}.Configuration.Settings.xml"), Text(Rp, Rc));
            File.WriteAllText(Path.Combine(want, d, $"Feature{i:0000}.Configuration.Settings.xml"), Text(Kp, Kc));
        }
        Assert.Equal(0, TestKit.Dasdk("rename", "--repo", repo).Code);
        SameTree(want, repo);
    }
}
