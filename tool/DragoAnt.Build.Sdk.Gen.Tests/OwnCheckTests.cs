using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Gen.Tests;

/// <summary>A check a company file raises replaces the kit's check of that code. package-versions: the implicit versions without central package management.</summary>
public sealed class OwnCheckTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    static string Check(string target, string kind, string code, string when = "'$(MSBuildProjectName)'!=''") =>
        $"<Target Name=\"{target}\" BeforeTargets=\"Restore;Build;CoreCompile\"><{kind} Code=\"{code}\" Condition=\"{when}\" Text=\"company text\" /></Target>";

    TestKit.Result Generate(string name, string company, params string[] lines)
    {
        var c = TestKit.Config(scratch, name, [.. TestKit.Minimal, "custom targets-after company/checks.targets", .. lines]);
        Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(c)!, "company"));
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(c)!, "company", "checks.targets"), $"<Project>{company}</Project>");
        return TestKit.Dasdk("generate", c);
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

        var c = Path.Combine(scratch.Path, "c", "sdk.conf");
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
    [InlineData("<Target Name=\"T\"><Error Code=\"NWBCORE005\" Text=\"x\" /></Target>", "a guard the configuration fills")]
    [InlineData("<Target Name=\"T\"><Error Code=\"NWBOWN001\" Text=\"x\" /></Target>", "a code of the company's own")]
    public void Nothing_else_leaves(string company, string why)
    {
        var r = Generate("c", company);
        Assert.True(r.Code == 0, why + ": " + r.All);
        var plain = Generate("plain", "");
        Assert.True(plain.Code == 0, plain.All);
        Assert.Equal(Gen("plain", "Northwind.Build.Core/Core.targets"), Gen("c", "Northwind.Build.Core/Core.targets"));
    }

    [Fact]
    public void A_check_the_copy_left_out_is_the_companys_alone()
    {
        var r = Generate("c", Check("Own", "Error", "NWBPRE001"), "feature Core.PrereleaseCheck out");
        Assert.True(r.Code == 0, r.All);
        Assert.Matches("Include=\"NWBPRE001\" Severity=\"error\"", Gen("c", "Northwind.Build.Catalog/Catalog.targets"));
    }

    [Theory]
    [InlineData("", "0")]
    [InlineData("package-versions central", "0")]
    [InlineData("package-versions always", "1")]
    public void The_versions_without_central_package_management(string line, string expected)
    {
        string[] lines = ["module Microsoft on", "module Families on", "family Acme NWB_AcmeVersion 1.2.3", "family-packages Acme Acme.Core", line];
        var r = Generate("c", "", lines.Where(l => l.Length > 0).ToArray());
        Assert.True(r.Code == 0, r.All);
        var repo = ConsumerWinsTests.Repo(Path.Combine(scratch.Path, "c", "sdk.conf"), "repo", []);
        var got = ConsumerWinsTests.Run(repo, null, "msbuild", "Probe.csproj", "-nologo", "-getItem:PackageVersion");
        Assert.True(got.Code == 0, got.Output);
        Assert.Equal(expected, Regex.Matches(got.Output, "\"Identity\": \"Acme.Core\"").Count.ToString());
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
    public void Versions_always_need_no_Microsoft_module()
    {
        var r = Generate("c", "", "module Microsoft out", "module Families on", "family Acme NWB_AcmeVersion 1.2.3", "family-packages Acme Acme.Core", "package-versions always");
        Assert.True(r.Code == 0, r.All);
        Assert.DoesNotContain("ManagePackageVersionsCentrally", Inventory.StripComments(Gen("c", "Northwind.Build.Families/Families.targets")));
        var none = Generate("none", "", "module Microsoft out", "module Families out", "package-versions always");
        Assert.Equal(1, none.Code);
        Assert.Contains("the Microsoft and Families modules are out", none.Error);
    }

    [Fact]
    public void The_docs_site_and_the_catalog_list_the_check_with_the_companys_text()
    {
        const string company = "<Target Name=\"RestrictManualVersion\" BeforeTargets=\"CoreCompile\">\n    <!-- doc: A version by hand. The tag gives it. -->\n    "
            + "<Warning Code=\"NWBVER001\" Text=\"company &lt;text&gt;\" />\n    <Error Condition=\"false\" Code=\"NWBOWN001\" Text=\"A rule of ours. Do it.\" /><Warning Code=\"NWBOVR004\" Text=\"dates\" /></Target>";
        var r = Generate("c", company);
        Assert.True(r.Code == 0, r.All);
        var dir = Path.Combine(scratch.Path, "c");
        var docs = TestKit.Dasdk("docs", Path.Combine(dir, "sdk.conf"), "--out", Path.Combine(dir, "site"));
        Assert.True(docs.Code == 0, docs.All);
        var codes = File.ReadAllText(Path.Combine(dir, "site", "codes.html"));
        Assert.Contains("<h2 id=\"nwbver001\">NWBVER001</h2>\n<p><strong>A version by hand.</strong> (<code>company/checks.targets</code>)</p>", codes);
        Assert.Contains("<p>Warning message:</p>\n<pre><code>company &lt;text&gt;</code></pre>", codes);
        Assert.Contains("<strong>A rule of ours.</strong>", codes);
        Assert.Contains("id=\"nwbovr004\"", codes);
        Assert.Matches("Include=\"NWBVER001\" Severity=\"warning\" Module=\"Core\"[^>]*Silence=\"nowarn\"", Gen("c", "Northwind.Build.Catalog/Catalog.targets"));
        Assert.Contains("Include=\"NWBOVR004\" Severity=\"warning\"", Gen("c", "Northwind.Build.Catalog/Catalog.targets"));
    }

    [Fact]
    public void Taking_a_check_over_is_no_removed_code_in_the_upgrade_report()
    {
        Assert.Equal(0, Generate("c", "").Code);
        var c = Path.Combine(scratch.Path, "c", "sdk.conf");
        File.WriteAllText(Path.Combine(scratch.Path, "c", "company", "checks.targets"), $"<Project>{Check("RestrictManualVersion", "Warning", "NWBVER001")}{Check("Dates", "Warning", "NWBOVR004")}</Project>");
        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        Assert.DoesNotContain("NWBVER001", r.Output);
        Assert.DoesNotContain("NWBOVR004", r.Output);
        Assert.Contains("no change", TestKit.Dasdk("generate", c).Output);
        Assert.Equal(0, TestKit.Dasdk("generate", c, "--check").Code);
    }

    [Fact]
    public void Every_check_can_be_taken_over_and_the_sdk_still_loads()
    {
        string[] configured = ["CORE005", "CORE006", "CORE007"];
        var codes = TestKit.Kit.Checks.All.Where(c => !c.IsScript && !configured.Contains(c.Code)).Select(c => c.Code).Distinct().ToList();
        Assert.True(codes.Count > 25, codes.Count.ToString());
        // Each code alone, on the module files: whatever leaves, no target is named that is not there.
        var one = Generate("all", "");
        Assert.True(one.Code == 0, one.All);
        var conf = Path.Combine(scratch.Path, "all", "sdk.conf");
        var sources = Directory.EnumerateFiles(Path.Combine(scratch.Path, "all", "gen"), "*.targets", SearchOption.AllDirectories).ToList();
        void Raise(IEnumerable<string> raise) => File.WriteAllText(Path.Combine(scratch.Path, "all", "company", "checks.targets"), $"<Project>{string.Concat(raise.Select(c => Check("Company" + c, "Warning", "NWB" + c, "false")))}</Project>");
        HashSet<string> Targets(string text) => Regex.Matches(text, @"<Target\b[^>]*?\bName=""([^""]+)""").Select(m => m.Groups[1].Value).ToHashSet();
        var all = Targets(string.Concat(sources.Select(f => Inventory.StripComments(File.ReadAllText(f)))));
        foreach (var code in codes)
        {
            Raise([code]);
            var dir = scratch.Dir("one-" + code);
            foreach (var f in sources) File.Copy(f, Path.Combine(dir, Path.GetFileName(f)));
            OwnChecks.Apply(TestKit.Kit, global::DragoAnt.Build.Sdk.Gen.Config.Load(conf), dir);
            var text = string.Concat(Directory.EnumerateFiles(dir).Select(f => { System.Xml.Linq.XDocument.Load(f); return Inventory.StripComments(File.ReadAllText(f)); }));
            Assert.DoesNotContain($"Code=\"NWB{code}\"", text);
            var defined = Targets(text);
            foreach (Match m in Regex.Matches(text, @"\bDependsOnTargets=""([^""$]*)"""))
                foreach (var t in m.Groups[1].Value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    Assert.True(defined.Contains(t) || !all.Contains(t), $"{code}: {t} is not there any more");
        }
        // All of them together, in a real build.
        Raise(codes);
        var r = TestKit.Dasdk("generate", conf);
        Assert.True(r.Code == 0, r.All);
        var repo = ConsumerWinsTests.Repo(conf, "repo", []);
        var got = ConsumerWinsTests.Run(repo, null, "msbuild", "Probe.csproj", "-nologo", "-t:Restore;_NWB_ValidateGuards;_NWB_ValidateLocalFilesFolder");
        Assert.True(got.Code == 0, got.Output);
    }
}
