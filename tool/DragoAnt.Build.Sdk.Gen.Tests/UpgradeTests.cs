namespace DragoAnt.Build.Sdk.Gen.Tests;

/// <summary>Regenerating a copy: the re-run rule, --check, and the upgrade report against a later kit.</summary>
public sealed class UpgradeTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    static string Sum(string dir) =>
        string.Join("\n", TestKit.Files(dir).Select(f => f + " " + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(Path.Combine(dir, f))))));

    [Fact]
    public void An_unchanged_copy_says_no_change_and_check_passes()
    {
        var c = TestKit.Sample(scratch, "c");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var again = TestKit.Dasdk("generate", c);
        Assert.Equal(0, again.Code);
        Assert.Contains("da-sdk-gen generate: no change: the generated files are the same as in gen/", again.Output);
        Assert.Contains("no generated file changed", again.Output);
        var check = TestKit.Dasdk("generate", c, "--check");
        Assert.Equal(0, check.Code);
        Assert.Contains("no change", check.Output);
    }

    [Fact]
    public void A_hand_edit_in_gen_stops_the_run_and_check_reports_it_until_force()
    {
        var c = TestKit.Sample(scratch, "c");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var props = Path.Combine(TestKit.Gen(c), "Sdk.props");
        File.AppendAllText(props, "<!-- local edit -->\n");
        var r = TestKit.Dasdk("generate", c);
        Assert.Equal(3, r.Code);
        Assert.Contains("changed  gen/Sdk.props", r.Error);
        Assert.Contains("local edit", File.ReadAllText(props));
        var check = TestKit.Dasdk("generate", c, "--check");
        Assert.Equal(1, check.Code);
        Assert.Contains("--check: gen/Sdk.props was changed by hand since it was generated", check.Output);
        Assert.Equal(0, TestKit.Dasdk("generate", c, "--force").Code);
        Assert.DoesNotContain("local edit", File.ReadAllText(props));
    }

    [Fact]
    public void A_changed_configuration_shows_the_changed_file_in_check()
    {
        var c = TestKit.Sample(scratch, "c");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        TestKit.Edit(c, "CTSDK_PlatformPackagesVersion 2.4.0", "CTSDK_PlatformPackagesVersion 2.5.0");
        var check = TestKit.Dasdk("generate", c, "--check");
        Assert.Equal(1, check.Code);
        Assert.Contains("changed  Contoso.Build.Families/Families.targets", check.Output);
    }

    [Fact]
    public void A_later_kit_with_a_new_property_is_reported_with_its_module_and_feature_and_written()
    {
        var c = TestKit.Sample(scratch, "c");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var kit = TestKit.KitCopy(scratch, "kit");
        TestKit.Edit(Path.Combine(kit, "kit/msbuild/__N__.Packaging/Packaging.props"), "    <!--#if (Feature_Packaging_NuGetAudit) -->\n",
            "    <!--#if (Feature_Packaging_NuGetAudit) -->\n    <__P__NewSwitch Condition=\"'$(__P__NewSwitch)'==''\">true</__P__NewSwitch>\n");
        var r = TestKit.Dasdk("generate", c, "--kit", kit);
        Assert.True(r.Code == 0, r.All);
        Assert.Contains("\n  Packaging\n", r.Output.Replace("\r\n", "\n"));
        Assert.Contains("changed  Contoso.Build.Packaging/Packaging.props", r.Output);
        Assert.Contains("property added    CTSDK_NewSwitch (feature Packaging.NuGetAudit)", r.Output);
        Assert.Contains("CTSDK_NewSwitch", TestKit.Read(c, "Contoso.Build.Packaging/Packaging.props"));
    }

    [Fact]
    public void A_renamed_property_a_custom_file_still_sets_needs_a_decision_until_the_file_follows()
    {
        var c = TestKit.Sample(scratch, "c", "custom props-after company/release.props");
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(c)!, "company", "release.props"),
            "<Project>\n  <PropertyGroup>\n    <CTSDK_DefaultReleaseNotes>False</CTSDK_DefaultReleaseNotes>\n  </PropertyGroup>\n</Project>\n");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var kit = TestKit.KitCopy(scratch, "kit");
        foreach (var f in Directory.EnumerateFiles(Path.Combine(kit, "kit"), "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".props") || f.EndsWith(".targets")))
            File.WriteAllText(f, File.ReadAllText(f).Replace("__P__DefaultReleaseNotes", "__P__ReleaseNotesDefault"));
        File.AppendAllText(Path.Combine(kit, "kit/kit.renames"), "__P__DefaultReleaseNotes __P__ReleaseNotesDefault\n");
        var before = Sum(TestKit.Gen(c));
        var r = TestKit.Dasdk("generate", c, "--kit", kit);
        Assert.Equal(4, r.Code);
        Assert.Contains("property renamed  CTSDK_DefaultReleaseNotes -> CTSDK_ReleaseNotesDefault", r.Output);
        Assert.Contains("DECIDE: property renamed CTSDK_DefaultReleaseNotes -> CTSDK_ReleaseNotesDefault, but company/release.props:3 still uses it", r.Output);
        Assert.Equal(before, Sum(TestKit.Gen(c)));
        TestKit.Edit(Path.Combine(Path.GetDirectoryName(c)!, "company", "release.props"), "DefaultReleaseNotes", "ReleaseNotesDefault");
        var after = TestKit.Dasdk("generate", c, "--kit", kit);
        Assert.True(after.Code == 0, after.All);
        Assert.DoesNotContain("DECIDE", after.Output);
    }

    [Fact]
    public void A_removed_property_a_custom_file_still_uses_needs_a_decision_and_accept_upgrade_writes_anyway()
    {
        var c = TestKit.Sample(scratch, "c", "custom props-after company/release.props");
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(c)!, "company", "release.props"),
            "<Project>\n  <PropertyGroup>\n    <CTSDK_ReleasesUrl>https://contoso.example/releases</CTSDK_ReleasesUrl>\n  </PropertyGroup>\n</Project>\n");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var kit = TestKit.KitCopy(scratch, "kit");
        var props = Path.Combine(kit, "kit/msbuild/__N__.Packaging/Packaging.props");
        File.WriteAllLines(props, File.ReadAllLines(props).Where(l => !l.Contains("__P__ReleasesUrl")));
        TestKit.Edit(Path.Combine(kit, "kit/msbuild/__N__.Packaging/Packaging.targets"), "'$(__P__ReleasesUrl)'=='auto' AND ", "");
        var targets = Path.Combine(kit, "kit/msbuild/__N__.Packaging/Packaging.targets");
        File.WriteAllLines(targets, File.ReadAllLines(targets).Where(l => !l.Contains("__P__ReleasesUrl.")));
        var before = Sum(TestKit.Gen(c));
        var r = TestKit.Dasdk("generate", c, "--kit", kit);
        Assert.Equal(4, r.Code);
        Assert.True(r.Output.Contains("property removed  CTSDK_ReleasesUrl"), r.Output);
        Assert.Contains("DECIDE: property removed CTSDK_ReleasesUrl, but company/release.props:3 still uses it", r.Output);
        Assert.Equal(before, Sum(TestKit.Gen(c)));
        Assert.Equal(4, TestKit.Dasdk("generate", c, "--kit", kit, "--check").Code);
        Assert.Equal(0, TestKit.Dasdk("generate", c, "--kit", kit, "--accept-upgrade").Code);
        Assert.DoesNotContain("CTSDK_ReleasesUrl", TestKit.Read(c, "Contoso.Build.Packaging/Packaging.props"));
    }

    [Fact]
    public void The_lock_names_the_configuration_the_kit_the_tool_and_each_module_with_its_version()
    {
        var c = TestKit.Sample(scratch, "c");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        var text = TestKit.Lock(c);
        foreach (var line in new[] { "configuration: sdk.conf", "folder: gen", $"kit: {TestKit.Kit.Describe}", $"commit: {TestKit.Kit.Commit}", $"tool: {Kit.ToolVersion}", $"  Core: {TestKit.Kit.Version} required" })
            Assert.Contains($"\n{line}\n", text);
        Assert.Equal(TestKit.Files(TestKit.Gen(c)), LockFile.Read(Path.ChangeExtension(c, ".lock"))!.Files.Keys);
    }
}
