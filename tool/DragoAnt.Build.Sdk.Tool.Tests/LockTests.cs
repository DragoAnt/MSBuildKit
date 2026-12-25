namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>Generating again: the files that differ are listed and written, and nothing a person wrote is lost. The lock tells the two apart.</summary>
public sealed class LockTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    string Generated(string name, params string[] extra)
    {
        var c = TestKit.Config(scratch, name, [.. TestKit.Minimal, .. extra]);
        var r = TestKit.DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        return c;
    }

    static string Dir(string config, string path) => Path.Combine(Path.GetDirectoryName(config)!, path);

    static string LockOf(string config) => Path.ChangeExtension(config, ".lock");

    [Fact]
    public void The_lock_holds_the_tool_and_a_hash_per_file_and_an_unchanged_copy_says_so()
    {
        var c = Generated("c");
        var text = TestKit.Lock(c);
        Assert.Matches("^# Written by the SDK generator from [^\n]+\ntool: [^\n]+\nfiles:\n(  [^\n]+: [0-9a-f]{64}\n)+$", text);
        Assert.Equal(TestKit.Files(TestKit.Gen(c)).Count(), text.Split('\n').Count(l => l.StartsWith("  ", StringComparison.Ordinal)));
        foreach (var args in new string[][] { ["generate", c], ["generate", c, "--check"] })
        {
            var r = TestKit.DaSdk(args);
            Assert.True(r.Code == 0, r.All);
            Assert.Contains("no change in gen/", r.Output);
        }
        Assert.Equal(text, TestKit.Lock(c));
    }

    [Fact]
    public void A_changed_configuration_lists_the_files_and_check_writes_nothing()
    {
        var c = Generated("c", "module EF on");
        TestKit.Edit(c, "EF on", "EF out");
        var before = TestKit.Lock(c);
        var check = TestKit.DaSdk("generate", c, "--check");
        Assert.Equal(1, check.Code);
        Assert.Contains("  changed  gen/Sdk.props", check.Output);
        Assert.Contains("  removed  gen/Northwind.Build.EF/EF.props", check.Output);
        Assert.Equal(before, TestKit.Lock(c));
        Assert.True(File.Exists(Dir(c, "gen/Northwind.Build.EF/EF.props")));
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        Assert.False(Directory.Exists(Dir(c, "gen/Northwind.Build.EF")));
        Assert.Equal(0, TestKit.DaSdk("generate", c, "--check").Code);
    }

    [Fact]
    public void A_lock_of_another_tool_fails_the_check_until_this_one_generates()
    {
        var c = Generated("c");
        TestKit.Edit(LockOf(c), "tool: ", "tool: 1.0.0-x");
        var r = TestKit.DaSdk("generate", c, "--check");
        Assert.Equal(1, r.Code);
        Assert.Contains("sdk.lock is of tool 1.0.0-x", r.Output);
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        Assert.Equal(0, TestKit.DaSdk("generate", c, "--check").Code);
    }

    [Fact]
    public void A_file_changed_by_hand_stops_the_run_until_force()
    {
        var c = Generated("c");
        var props = Dir(c, "gen/Sdk.props");
        File.AppendAllText(props, "<!-- local edit -->\n");
        foreach (var extra in new string[][] { [], ["--check"], ["--check", "--force"] })
        {
            var r = TestKit.DaSdk(["generate", c, .. extra]);
            Assert.Equal(3, r.Code);
            Assert.Contains("nothing was written: gen/ was changed by hand (Sdk.props)", r.Error);
            Assert.Contains("local edit", File.ReadAllText(props));
        }
        Assert.Equal(0, TestKit.DaSdk("generate", c, "--force").Code);
        Assert.DoesNotContain("local edit", File.ReadAllText(props));
    }

    [Fact]
    public void A_file_the_generator_did_not_write_is_never_deleted()
    {
        var c = Generated("c");
        File.WriteAllText(Dir(c, "gen/Mine.cs"), "// mine\n");
        var none = TestKit.Config(scratch, "none", TestKit.Minimal);
        Directory.CreateDirectory(Dir(none, "gen"));
        File.WriteAllText(Dir(none, "gen/Mine.cs"), "// mine\n");
        foreach (var args in new string[][] { [c], [c, "--force"], [none], [none, "--force"] })
        {
            var r = TestKit.DaSdk(["generate", .. args]);
            Assert.Equal(3, r.Code);
            Assert.Contains("gen/ holds files the generator did not write (Mine.cs)", r.Error);
            Assert.True(File.Exists(Dir(args[0], "gen/Mine.cs")));
        }
        Assert.False(File.Exists(LockOf(none)));
    }

    [Fact]
    public void A_missing_or_read_only_file_and_a_run_that_stopped_halfway_are_written_again()
    {
        var c = Generated("c");
        var whole = TestKit.Files(TestKit.Gen(c)).ToDictionary(f => f, f => File.ReadAllText(Dir(c, "gen/" + f)));
        TestKit.Edit(c, "manufacturer: 'Northwind'", "manufacturer: 'Northwind Ltd'");
        File.Delete(Dir(c, "gen/Sdk.targets"));
        File.SetAttributes(Dir(c, "gen/Sdk.props"), FileAttributes.ReadOnly);
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        TestKit.Edit(c, "manufacturer: 'Northwind Ltd'", "manufacturer: 'Northwind'");
        // Half of the new files are there, and the lock is still the old one.
        File.WriteAllText(Dir(c, "gen/Sdk.props"), whole["Sdk.props"]);
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        Assert.Equal(whole, TestKit.Files(TestKit.Gen(c)).ToDictionary(f => f, f => File.ReadAllText(Dir(c, "gen/" + f))));
    }

    [Theory]
    [InlineData("  Sdk.props: ", "  ../victim/README.md: ")]
    [InlineData("files:\n", "files:\n<<<<<<< HEAD\n")]
    [InlineData("tool: ", "")]
    public void A_lock_that_names_a_place_outside_the_copy_or_is_half_merged_stops_every_run(string from, string to)
    {
        var c = Generated("c");
        Directory.CreateDirectory(Dir(c, "../victim"));
        File.WriteAllText(Dir(c, "../victim/README.md"), "mine\n");
        TestKit.Edit(LockOf(c), from, to);
        foreach (var args in new string[][] { ["generate", c], ["generate", c, "--check"], ["generate", c, "--force"] })
        {
            var r = TestKit.DaSdk(args);
            Assert.Equal(1, r.Code);
            Assert.Contains("sdk.lock is not a lock this tool wrote", r.Error);
        }
        Assert.Equal("mine\n", File.ReadAllText(Dir(c, "../victim/README.md")));
        Assert.True(File.Exists(Dir(c, "gen/Sdk.props")));
    }

    [Fact]
    public void A_CRLF_checkout_is_no_hand_edit()
    {
        var c = Generated("c");
        foreach (var f in TestKit.Files(TestKit.Gen(c)).Select(f => Dir(c, "gen/" + f)).Append(LockOf(c)).Where(f => !f.EndsWith(".png", StringComparison.Ordinal)))
            File.WriteAllText(f, File.ReadAllText(f).Replace("\n", "\r\n"));
        var r = TestKit.DaSdk("generate", c, "--check");
        Assert.True(r.Code == 0, r.All);
    }
}
