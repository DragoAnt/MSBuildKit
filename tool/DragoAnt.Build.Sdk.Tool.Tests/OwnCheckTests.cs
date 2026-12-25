using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>A check a company file raises replaces the kit's check of that code. package-versions: the implicit versions without central package management.</summary>
public sealed class OwnCheckTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    static string Check(string target, string kind, string code, string when = "'$(MSBuildProjectName)'!=''") =>
        $"<Target Name=\"{target}\" BeforeTargets=\"Restore;Build;CoreCompile\"><{kind} Code=\"{code}\" Condition=\"{when}\" Text=\"company text\" /></Target>";

    TestKit.Result Generate(string name, string company, params string[] lines)
    {
        var c = TestKit.Config(scratch, name, [.. TestKit.Minimal, .. lines]);
        Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(c)!, "company"));
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(c)!, "company", "after-sdk.targets"), $"<Project>{company}</Project>");
        return TestKit.DaSdk("generate", c);
    }

    string Gen(string name, string file) => File.ReadAllText(Path.Combine(scratch.Path, name, "gen", file));

    [Fact]
    public void The_kits_check_and_its_target_leave_and_the_company_defines_both()
    {
        var r = Generate("c", Check("RestrictManualVersion", "Warning", "NWBVER001"));
        Assert.True(r.Code == 0, r.All);
        var core = Gen("c", "Northwind.Build.Core/Core.targets");
        Assert.DoesNotContain("NWBVER001", core);
        Assert.DoesNotContain("RestrictManualVersion", core);
        Assert.Contains("Code=\"NWBVER002\"", core);

        var c = Path.Combine(scratch.Path, "c", "sdk.yml");
        var repo = ConsumerWinsTests.Repo(c, "repo", []);
        var got = ConsumerWinsTests.Run(repo, null, "msbuild", "Probe.csproj", "-nologo", "-t:RestrictManualVersion");
        Assert.True(got.Code == 0, got.Output);
        Assert.Contains("warning NWBVER001: company text", got.Output);
        Assert.Single(Regex.Matches(got.Output, "NWBVER001"));
    }

    [Fact]
    public void A_target_with_another_check_keeps_the_rest()
    {
        var r = Generate("c", Check("CompanyTag", "Warning", "NWBVER007"));
        Assert.True(r.Code == 0, r.All);
        var core = Gen("c", "Northwind.Build.Core/Core.targets");
        Assert.Contains("Name=\"ValidateReleaseTag\"", core);
        Assert.Contains("Code=\"NWBVER006\"", core);
        Assert.DoesNotContain("Code=\"NWBVER007\"", core);
    }

    [Fact]
    public void InitialTargets_loses_a_target_that_left()
    {
        var before = Generate("before", "");
        Assert.True(before.Code == 0, before.All);
        Assert.Matches("InitialTargets=\"[^\"]*_NWB_ProtectedValues", Gen("before", "Northwind.Build.Core/Core.targets"));
        string[] codes = ["NWBOVR001", "NWBOVR002", "NWBOVR003", "NWBOVR004"];
        var r = Generate("c", string.Concat(codes.Select(c => Check("Company" + c, "Warning", c))));
        Assert.True(r.Code == 0, r.All);
        Assert.DoesNotContain("_NWB_ProtectedValues", Gen("c", "Northwind.Build.Core/Core.targets"));
    }

    [Theory]
    [InlineData("", "a code no company file raises")]
    [InlineData("<!-- <Error Code=\"NWBVER001\" Text=\"off\" /> -->", "a commented check")]
    [InlineData("<Target Name=\"T\"><Error Code=\"NWBOWN001\" Text=\"x\" /></Target>", "a code of the company's own")]
    public void Nothing_else_leaves(string company, string why)
    {
        var r = Generate("c", company);
        Assert.True(r.Code == 0, why + ": " + r.All);
        var plain = Generate("plain", "");
        Assert.True(plain.Code == 0, plain.All);
        Assert.Equal(Gen("plain", "Northwind.Build.Core/Core.targets"), Gen("c", "Northwind.Build.Core/Core.targets"));
    }

    [Theory]
    [InlineData("<Import Project=\"$(MSBuildThisFileDirectory)sub/b.targets\" />", "<Import Project=\"../c.targets\" />")]
    [InlineData("<Import Project='sub\\b.targets' />", "<Target Name=\"T\" AfterTargets=\"Build\"><MSBuild Projects=\"$(MSBuildThisFileDirectory)../c.targets\" Targets=\"X\" /></Target>")]
    [InlineData("<Import Condition=\"'$(X)'!=''\" Project=\"$(MSBuildThisFileDirectory)sub/*.targets\" />", "<Import Project=\"$(MSBuildThisFileDirectory)..\\c.targets\" />")]
    public void A_check_replaces_the_kits_from_any_file_the_hooks_lead_to(string first, string second)
    {
        var c = TestKit.Company(TestKit.Config(scratch, "c", TestKit.Minimal), ("after-sdk.targets", $"<Project>{first}</Project>"), ("sub/b.targets", $"<Project>{second}</Project>"), ("c.targets", $"<Project>{Check("Ours", "Warning", "NWBVER001")}</Project>"));
        var r = TestKit.DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        Assert.Contains("NWBVER001: company/c.targets raises it in place of the SDK", r.Output);
        Assert.DoesNotContain("NWBVER001", Gen("c", "Northwind.Build.Core/Core.targets"));
    }

    [Theory]
    [InlineData("<Project />", "c.targets", "NWBVER001: company/c.targets raises it too, but no hook file imports that file: the SDK's check stays")]
    [InlineData("<Project><Import Project=\"$(Folder)c.targets\" /></Project>", "c.targets", "company/after-sdk.targets:1: Import $(Folder)c.targets leads to no file of company/")]
    [InlineData("<Project><Import Condition=\"false\" Project=\"c.targets\" /></Project>", "c.targets", "but no hook file imports that file")]
    [InlineData("<Project><Import Project=\"c.targets\" /></Project>", "c.targets", "but its condition is false", "false")]
    [InlineData("<Project><Import Project=\"c.targets\" /></Project>", "c.targets", "but its condition is false", "'False'")]
    [InlineData("<Project />", "tool.ps1", null)]
    public void A_check_no_build_reaches_replaces_nothing(string hook, string file, string? said, string when = "true")
    {
        var check = file.EndsWith(".ps1") ? "# NWBVER001 is the SDK's.\nFail 'NWBVER001' \"text\"\n" : $"<Project>{Check("Ours", "Warning", "NWBVER001", when)}</Project>";
        var c = TestKit.Company(TestKit.Config(scratch, "c", TestKit.Minimal), ("after-sdk.targets", hook), (file, check));
        var r = TestKit.DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        if (said != null) Assert.Contains(said, r.Output);
        else Assert.DoesNotContain("in place of", r.Output);
        Assert.Contains("Code=\"NWBVER001\"", Gen("c", "Northwind.Build.Core/Core.targets"));
        Assert.Single(Regex.Matches(new DocsWriter(TestKit.Kit, global::DragoAnt.Build.Sdk.Tool.Config.Load(c)).Codes(), "(?m)^### NWBVER001"));
    }

    [Fact]
    public void A_target_with_a_condition_of_false_replaces_nothing()
    {
        var r = Generate("c", "<Target Name=\"Off\" Condition=\" 'false' \"><Warning Code=\"NWBVER001\" Text=\"x\" /></Target>" + Check("Live", "Warning", "NWBVER002"));
        Assert.True(r.Code == 0, r.All);
        Assert.Contains("Code=\"NWBVER001\"", Gen("c", "Northwind.Build.Core/Core.targets"));
        Assert.DoesNotContain("Code=\"NWBVER002\"", Gen("c", "Northwind.Build.Core/Core.targets"));
    }

    [Fact]
    public void A_check_the_copy_left_out_is_the_companys_alone()
    {
        var r = Generate("c", Check("Own", "Error", "NWBPRE001"), "feature Core.PrereleaseCheck out");
        Assert.True(r.Code == 0, r.All);
    }

    [Theory]
    [InlineData("", "0")]
    [InlineData("package-versions central", "0")]
    [InlineData("package-versions always", "1")]
    public void The_versions_without_central_package_management(string line, string expected)
    {
        string[] lines = ["module Microsoft on", line];
        var r = Generate("c", "", lines.Where(l => l.Length > 0).ToArray());
        Assert.True(r.Code == 0, r.All);
        var repo = ConsumerWinsTests.Repo(Path.Combine(scratch.Path, "c", "sdk.yml"), "repo", []);
        var got = ConsumerWinsTests.Run(repo, null, "msbuild", "Probe.csproj", "-nologo", "-getItem:PackageVersion");
        Assert.True(got.Code == 0, got.Output);
        Assert.Equal(expected, Regex.Matches(got.Output, "\"Identity\": \"Microsoft.EntityFrameworkCore\"").Count.ToString());
    }

    [Fact]
    public void Package_versions_takes_two_values()
    {
        var r = Generate("c", "", "package-versions never");
        Assert.Equal(1, r.Code);
        Assert.Contains("package-versions never: always or central", r.Error);
    }

    [Fact]
    public void Every_check_can_be_taken_over_and_the_sdk_still_loads()
    {
        var codes = TestKit.Kit.Checks.All.Where(c => !c.IsScript).Select(c => c.Code).Distinct().ToList();
        Assert.True(codes.Count > 25, codes.Count.ToString());
        // Each code alone, on the module files: whatever leaves, no target is named that is not there.
        var one = Generate("all", "<Import Project=\"checks.targets\" Condition=\"Exists('$(MSBuildThisFileDirectory)checks.targets')\" />");
        Assert.True(one.Code == 0, one.All);
        var conf = Path.Combine(scratch.Path, "all", "sdk.yml");
        var sources = Directory.EnumerateFiles(Path.Combine(scratch.Path, "all", "gen"), "*.targets", SearchOption.AllDirectories).ToList();
        void Raise(IEnumerable<string> raise) => File.WriteAllText(Path.Combine(scratch.Path, "all", "company", "checks.targets"), $"<Project>{string.Concat(raise.Select(c => Check("Company" + c, "Warning", "NWB" + c, "'$(NoSuchName)'!=''")))}</Project>");
        HashSet<string> Targets(string text) => Regex.Matches(text, @"<Target\b[^>]*?\bName=""([^""]+)""").Select(m => m.Groups[1].Value).ToHashSet();
        var all = Targets(string.Concat(sources.Select(f => Inventory.StripComments(File.ReadAllText(f)))));
        foreach (var code in codes)
        {
            Raise([code]);
            var dir = scratch.Dir("one-" + code);
            foreach (var f in sources) File.Copy(f, Path.Combine(dir, Path.GetFileName(f)));
            OwnChecks.Apply(TestKit.Kit, global::DragoAnt.Build.Sdk.Tool.Config.Load(conf), dir);
            var text = string.Concat(Directory.EnumerateFiles(dir).Select(f => { System.Xml.Linq.XDocument.Load(f); return Inventory.StripComments(File.ReadAllText(f)); }));
            Assert.DoesNotContain($"Code=\"NWB{code}\"", text);
            var defined = Targets(text);
            foreach (Match m in Regex.Matches(text, @"\bDependsOnTargets=""([^""$]*)"""))
                foreach (var t in m.Groups[1].Value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    Assert.True(defined.Contains(t) || !all.Contains(t), $"{code}: {t} is not there any more");
        }
        // All of them together, in a real build.
        Raise(codes);
        var r = TestKit.DaSdk("generate", conf);
        Assert.True(r.Code == 0, r.All);
        var repo = ConsumerWinsTests.Repo(conf, "repo", []);
        var got = ConsumerWinsTests.Run(repo, null, "msbuild", "Probe.csproj", "-nologo", "-t:Restore");
        Assert.True(got.Code == 0, got.Output);
    }
}
