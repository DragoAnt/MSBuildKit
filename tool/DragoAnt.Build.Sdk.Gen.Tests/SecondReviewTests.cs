using System.Diagnostics;

namespace DragoAnt.Build.Sdk.Gen.Tests;

/// <summary>Defects the second review found in the tool: runs that stop half way, rename, custom files, the tool manifest.</summary>
public sealed class SecondReviewTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    static string Dir(string config, string path) => Path.Combine(Path.GetDirectoryName(config)!, path);

    static TestKit.Result Ok(TestKit.Result r)
    {
        Assert.True(r.Code == 0, r.All);
        return r;
    }

    string Generated(string name, params string[] extra)
    {
        var c = TestKit.Config(scratch, name, [.. TestKit.Minimal, .. extra]);
        Ok(TestKit.Dasdk("generate", c));
        return c;
    }

    [Fact]
    public void A_read_only_file_of_the_old_copy_does_not_stop_a_run()
    {
        var c = Generated("c");
        File.SetAttributes(Dir(c, "gen/Sdk.props"), FileAttributes.ReadOnly);
        Ok(TestKit.Dasdk("generate", c));
        Assert.Equal(["gen", "sdk.conf", "sdk.lock"], Directory.EnumerateFileSystemEntries(Path.GetDirectoryName(c)!).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Ok(TestKit.Dasdk("generate", c, "--check"));
    }

    [Fact]
    public void A_run_that_stopped_before_it_wrote_the_lock_is_resumed()
    {
        // The upgrade's new file is there, the lock is the old one.
        var c = Generated("c");
        var text = File.ReadAllLines(Path.ChangeExtension(c, ".lock"));
        File.WriteAllLines(Path.ChangeExtension(c, ".lock"), text.Where(l => !l.StartsWith("  Sdk.targets:", StringComparison.Ordinal)));
        Ok(TestKit.Dasdk("generate", c));
        Ok(TestKit.Dasdk("generate", c, "--check"));

        // A move: the new folder is written, the lock names the old one.
        var m = Generated("m", "generated-folder two");
        var two = Dir(m, "two");
        var kept = Dir(m, "kept");
        TemplateRunner.CopyTree(two, kept);
        File.WriteAllLines(m, [.. TestKit.Minimal, "generated-folder one"]);
        Ok(TestKit.Dasdk("generate", m));
        File.WriteAllLines(m, [.. TestKit.Minimal, "generated-folder two"]);
        Directory.Move(kept, two);
        Ok(TestKit.Dasdk("generate", m));
        Assert.False(Directory.Exists(Dir(m, "one")));
        Ok(TestKit.Dasdk("generate", m, "--check"));
    }

    [Fact]
    public void Force_without_a_lock_keeps_a_file_the_generator_does_not_write()
    {
        var c = Generated("c");
        File.Delete(Path.ChangeExtension(c, ".lock"));
        File.WriteAllText(Dir(c, "gen/precious.txt"), "mine\n");
        foreach (var extra in new string[][] { [], ["--force"] })
        {
            var r = TestKit.Dasdk(["generate", c, .. extra]);
            Assert.Equal(1, r.Code);
            Assert.Contains("gen/ holds files the generator did not write (precious.txt)", r.Error);
        }
        File.Delete(Dir(c, "gen/precious.txt"));
        File.AppendAllText(Dir(c, "gen/Sdk.props"), "<!-- mine -->\n");
        Assert.Contains("was not written by this tool", TestKit.Dasdk("generate", c).Error);
        Ok(TestKit.Dasdk("generate", c, "--force"));
    }

    [Fact]
    public void A_url_of_the_configuration_may_name_a_CI_the_copy_leaves_out() =>
        Ok(TestKit.Dasdk("generate", TestKit.Config(scratch, "c", [.. TestKit.Minimal.Where(l => l != "ci gitlab"), "ci none", "package-url https://github.com/northwind/sdk", "package-description Build SDK for GitHub & GitLab"])));

    [Theory]
    [InlineData("<<<<<<< HEAD\n{}")]
    [InlineData("{ \"tools\": [] }")]
    [InlineData("[]")]
    public void A_tool_manifest_that_is_none_stops_before_anything_is_written(string text)
    {
        var c = TestKit.Config(scratch, "c", TestKit.Minimal);
        File.WriteAllText(Dir(c, "dotnet-tools.json"), text);
        var r = TestKit.Dasdk("generate", c);
        Assert.Equal(1, r.Code);
        Assert.Contains("dotnet-tools.json is not a tool manifest", r.Error);
        Assert.False(Directory.Exists(Dir(c, "gen")));
    }

    [Fact]
    public void A_lone_carriage_return_and_a_retired_name_that_is_its_own_new_one_are_refused()
    {
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal, "retired NWB_A NWB_A"]);
        Assert.Contains("line 6: retired NWB_A: the old and the new name are the same", TestKit.Dasdk("generate", c).Error);
        File.WriteAllText(c, string.Join('\r', TestKit.Minimal));
        Assert.Contains("a carriage return without a line feed", TestKit.Dasdk("generate", c).Error);
    }

    [Fact]
    public void The_configuration_in_another_letter_case_is_the_same_file()
    {
        if (!OperatingSystem.IsWindows()) return;
        var c = Generated("c");
        Ok(TestKit.Dasdk("generate", Dir(c, "SDK.CONF")));
        Assert.Contains("\nconfiguration: sdk.conf\n", TestKit.Lock(c));
    }

    [Theory]
    [InlineData("01.2.3")]
    [InlineData("1.0.0-")]
    [InlineData("1.0")]
    public void Pack_takes_SemVer_only(string version) => Assert.Contains("is not a SemVer 2.0 version", TestKit.Dasdk("pack", Generated("c"), version).Error);

    [Fact]
    public void A_custom_file_cannot_take_an_SDK_name_in_another_letter_case()
    {
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal, "custom targets-after company/x.targets"]);
        Directory.CreateDirectory(Dir(c, "company"));
        File.WriteAllText(Dir(c, "company/x.targets"), "<Project>\n  <PropertyGroup><_nwb_CsprojCode>x</_nwb_CsprojCode></PropertyGroup>\n  <Target Name=\"sharedpropertiesprojectaudit\" />\n</Project>\n");
        var r = TestKit.Dasdk("generate", c);
        Assert.Equal(1, r.Code);
        Assert.Contains("redefines the SDK's target SharedPropertiesProjectAudit", r.Error);
        Assert.Contains("sets _nwb_CsprojCode, a private property of the SDK", r.Error);
    }

    [Fact]
    public void Hook_files_may_import_another_SDK_and_import_under_a_condition()
    {
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal, "custom-hooks company"]);
        Directory.CreateDirectory(Dir(c, "company"));
        File.WriteAllText(Dir(c, "company/after-sdk.props"), "<Project>\n  <Import Project=\"Sdk.props\" Sdk=\"Other.Sdk/1.0.0\" Condition=\"'x'=='y'\" />\n  <Import Project=\"tests.props\" Condition=\"'$(IsTestsProject)'=='True'\" />\n</Project>\n");
        File.WriteAllText(Dir(c, "company/tests.props"), "<Project />\n");
        Ok(TestKit.Dasdk("generate", c));
        Assert.Equal(0, Pack.Run(c, "1.0.0", null, TextWriter.Null, TextWriter.Null));
        Ok(TestKit.Dasdk("verify", Dir(c, "dist/Northwind.Build.Sdk.1.0.0.nupkg"), "--config", c));
    }

    [Fact]
    public void Rename_leaves_the_copys_own_configuration_and_reads_names_in_any_case()
    {
        var c = Generated("c", "retired CT_Label NWB_Label");
        var before = File.ReadAllText(c);
        var root = Path.GetDirectoryName(c)!;
        File.WriteAllText(Path.Combine(root, "a.props"), "<ct_label>x</ct_label> <CT_Label />\n");
        File.WriteAllText(Path.Combine(root, "b.props"), "<CT_Label />\n", System.Text.Encoding.Unicode);
        var r = Ok(TestKit.Dasdk("rename", "--repo", root, "--config", c));
        Assert.Equal("<NWB_Label>x</NWB_Label> <NWB_Label />\n", File.ReadAllText(Path.Combine(root, "a.props")));
        Assert.Equal(before, File.ReadAllText(c));
        Assert.Contains("not read: b.props is UTF-16", r.Output);
    }

    [Fact]
    public void Rename_reads_any_case_in_MSBuild_files_only_and_settles()
    {
        var c = Generated("c", "retired CT_Label|CT_LABEL NWB_Label", "retired TestsDir NWB_TestsDir", "retired nwb_foo NWB_Foo");
        var repo = scratch.Dir("repo");
        File.WriteAllText(Path.Combine(repo, "a.csproj"), "<ct_label /><nwb_foo /><testsdir />\n");
        File.WriteAllText(Path.Combine(repo, "a.cs"), "var testsDir = 1; var TestsDir = 2;\n");
        Ok(TestKit.Dasdk("rename", "--repo", repo, "--config", c));
        Assert.Equal("<NWB_Label /><NWB_Foo /><NWB_TestsDir />\n", File.ReadAllText(Path.Combine(repo, "a.csproj")));
        Assert.Equal("var testsDir = 1; var NWB_TestsDir = 2;\n", File.ReadAllText(Path.Combine(repo, "a.cs")));
        Assert.Contains("0 change(s) in 0 file(s)", Ok(TestKit.Dasdk("rename", "--repo", repo, "--config", c)).Output);
        if (!OperatingSystem.IsWindows()) return;
        var before = File.ReadAllText(c);
        var root = Path.GetDirectoryName(c)!;
        Ok(TestKit.Dasdk("rename", "--repo", char.ToLowerInvariant(root[0]) + root[1..], "--config", char.ToUpperInvariant(c[0]) + c[1..]));
        Assert.Equal(before, File.ReadAllText(c));
    }

    [Fact]
    public void A_move_deletes_a_read_only_file_and_a_failed_run_leaves_no_folder_behind()
    {
        var c = Generated("c");
        File.SetAttributes(Dir(c, "gen/Sdk.props"), FileAttributes.ReadOnly);
        File.AppendAllText(c, "generated-folder two\n");
        Ok(TestKit.Dasdk("generate", c));
        Assert.False(Directory.Exists(Dir(c, "gen")));
        if (!OperatingSystem.IsWindows()) return;
        using (File.Open(Dir(c, "two/Sdk.props"), FileMode.Open, FileAccess.Read, FileShare.Read)) Assert.Equal(1, TestKit.Dasdk("generate", c).Code);
        Assert.Equal(["sdk.conf", "sdk.lock", "two"], Directory.EnumerateFileSystemEntries(Path.GetDirectoryName(c)!).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("'bad code': upper-case", "--from-code-prefix", "CC", "--to-code-prefix", "bad code")]
    [InlineData("a second run would rename it again", "--from-code-prefix", "C", "--to-code-prefix", "CC")]
    [InlineData("--to-code-prefix goes with --from-code-prefix", "--to-code-prefix", "CC")]
    public void Rename_checks_its_prefixes_with_a_configuration_too(string error, params string[] args)
    {
        var c = Generated("c");
        var r = TestKit.Dasdk(["rename", "--repo", scratch.Dir("repo"), "--config", c, .. args]);
        Assert.Equal(1, r.Code);
        Assert.Contains(error, r.Error);
    }

    [Fact]
    public void Rename_follows_no_link_out_of_the_repository()
    {
        var c = Generated("c", "retired CT_Label NWB_Label");
        var outside = scratch.Dir("outside");
        File.WriteAllText(Path.Combine(outside, "a.props"), "<CT_Label />\n");
        var repo = scratch.Dir("repo");
        foreach (var (link, to) in new[] { ("away", outside), ("loop", repo) })
        {
            if (OperatingSystem.IsWindows()) Process.Start(new ProcessStartInfo("cmd", ["/c", "mklink", "/J", Path.Combine(repo, link), to]) { CreateNoWindow = true, RedirectStandardOutput = true })!.WaitForExit();
            else Directory.CreateSymbolicLink(Path.Combine(repo, link), to);
            Assert.True(Directory.Exists(Path.Combine(repo, link)));
        }
        Ok(TestKit.Dasdk("rename", "--repo", repo, "--config", c));
        Assert.Equal("<CT_Label />\n", File.ReadAllText(Path.Combine(outside, "a.props")));
        Directory.Delete(Path.Combine(repo, "away"));
        Directory.Delete(Path.Combine(repo, "loop"));
    }
}
