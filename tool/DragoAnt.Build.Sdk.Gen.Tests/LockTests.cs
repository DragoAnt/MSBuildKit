namespace DragoAnt.Build.Sdk.Gen.Tests;

/// <summary>The lock is a file people merge and edit: what it says is checked before anything is deleted or moved by it.</summary>
public sealed class LockTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    string Generated(string name, params string[] extra)
    {
        var c = TestKit.Config(scratch, name, [.. TestKit.Minimal, .. extra]);
        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        return c;
    }

    static string Dir(string config, string path) => Path.Combine(Path.GetDirectoryName(config)!, path);

    static string LockOf(string config) => Path.ChangeExtension(config, ".lock");

    [Theory]
    [InlineData("folder: gen\n", "folder: ../victim\n")]
    [InlineData("folder: gen\n", "folder: .\n")]
    [InlineData("folder: gen\n", "folder: C:/victim\n")]
    [InlineData("folder: gen\n", "folder: .git\n")]
    [InlineData("  Sdk.props: ", "  ../victim/README.md: ")]
    [InlineData("files:\n", "files:\n<<<<<<< HEAD\n")]
    [InlineData("configuration: sdk.conf\n", "configuration: ../sdk.conf\n")]
    public void A_lock_that_names_a_place_outside_the_copy_or_is_half_merged_stops_every_run(string from, string to)
    {
        var c = Generated("c");
        Directory.CreateDirectory(Dir(c, "../victim"));
        File.WriteAllText(Dir(c, "../victim/README.md"), "mine\n");
        TestKit.Edit(LockOf(c), from, to);
        foreach (var args in new string[][] { ["generate", c], ["generate", c, "--check"], ["generate", c, "--force", "--accept-upgrade"] })
        {
            var r = TestKit.Dasdk(args);
            Assert.Equal(1, r.Code);
            Assert.Contains("sdk.lock is not a lock this tool wrote", r.Error);
        }
        Assert.Equal("mine\n", File.ReadAllText(Dir(c, "../victim/README.md")));
        Assert.True(File.Exists(Dir(c, "gen/Sdk.props")));
    }

    [Fact]
    public void Two_configurations_of_one_name_do_not_share_a_lock()
    {
        var c = Generated("c");
        var other = Dir(c, "sdk.yml");
        File.WriteAllText(other, "prefix: Northwind.Build\nmanufacturer: Northwind\nproperty-prefix: NWB_\ncode-prefix: NWB\nci: gitlab\ngenerated-folder: two\n");
        var r = TestKit.Dasdk("generate", other);
        Assert.Equal(1, r.Code);
        Assert.Contains("sdk.lock is the lock of sdk.conf", r.Error);
        Assert.True(File.Exists(Dir(c, "gen/Sdk.props")));

        // Renamed: the lock goes with it.
        File.Delete(c);
        TestKit.Edit(other, "generated-folder: two\n", "");
        Assert.Contains("names the configuration sdk.conf", TestKit.Dasdk("generate", other, "--check").Output);
        Assert.Equal(0, TestKit.Dasdk("generate", other).Code);
        Assert.Equal(0, TestKit.Dasdk("generate", other, "--check").Code);
    }

    [Fact]
    public void A_CRLF_checkout_is_no_hand_edit()
    {
        var c = Generated("c");
        foreach (var f in TestKit.Files(TestKit.Gen(c)).Select(f => Dir(c, "gen/" + f)).Append(LockOf(c)).Where(f => !f.EndsWith(".png", StringComparison.Ordinal)))
            File.WriteAllText(f, File.ReadAllText(f).Replace("\n", "\r\n"));
        var r = TestKit.Dasdk("generate", c, "--check");
        Assert.True(r.Code == 0, r.All);
    }

    [Fact]
    public void Force_does_not_delete_a_file_the_generator_did_not_write()
    {
        var c = Generated("c");
        File.WriteAllText(Dir(c, "gen/Mine.cs"), "// mine\n");
        foreach (var extra in new string[][] { [], ["--force"] })
        {
            var r = TestKit.Dasdk(["generate", c, .. extra]);
            Assert.Equal(3, r.Code);
            Assert.Contains("Mine.cs", r.Error);
            Assert.True(File.Exists(Dir(c, "gen/Mine.cs")));
        }
    }

    [Fact]
    public void Check_reads_the_modules_and_features_of_the_lock()
    {
        var c = Generated("c");
        TestKit.Edit(LockOf(c), "  - Core.TfmRoutine\n", "");
        var r = TestKit.Dasdk("generate", c, "--check");
        Assert.Equal(1, r.Code);
        Assert.Contains("sdk.lock does not list the modules and features of the copy (Core.TfmRoutine)", r.Output);
    }

    [Fact]
    public void A_run_that_stops_writes_nothing_the_configuration_included()
    {
        var c = Generated("c");
        TestKit.Edit(c, $"config-version {ConfigHistory.Current}", "config-version 3 # ours");
        File.AppendAllText(Dir(c, "gen/Sdk.props"), "<!-- mine -->\n");
        var before = File.ReadAllText(c);
        Assert.Equal(3, TestKit.Dasdk("generate", c).Code);
        Assert.Equal(before, File.ReadAllText(c));
        Assert.Equal(0, TestKit.Dasdk("generate", c, "--force").Code);
        Assert.Contains($"config-version {ConfigHistory.Current} # ours", File.ReadAllText(c));
    }

    [Fact]
    public void A_file_held_open_leaves_the_copy_whole()
    {
        if (!OperatingSystem.IsWindows()) return;
        var c = Generated("c");
        var files = TestKit.Files(TestKit.Gen(c)).ToList();
        using (File.Open(Dir(c, "gen/Sdk.targets"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var r = TestKit.Dasdk("generate", c);
            Assert.Equal(1, r.Code);
            Assert.Contains("nothing was written", r.Error);
        }
        Assert.Equal(files, TestKit.Files(TestKit.Gen(c)));
        Assert.Equal(0, TestKit.Dasdk("generate", c, "--check").Code);
    }

    [Theory]
    [InlineData("generated-folder sdk.lock", "generated-folder 'sdk.lock'")]
    [InlineData("resource gen/mine.txt", "generated-folder 'gen': the configuration names a file in it")]
    public void The_folder_is_no_name_in_use(string line, string error)
    {
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal, line]);
        Assert.Contains(error, TestKit.Dasdk("generate", c).Error);
    }

    [Fact]
    public void A_configuration_name_with_a_space_and_a_folder_in_another_case_are_refused()
    {
        var c = Generated("c");
        File.AppendAllText(c, "generated-folder Gen\n");
        Assert.Contains("only in letter case", TestKit.Dasdk("generate", c).Error);
        var spaced = Dir(c, "my sdk.conf");
        File.WriteAllLines(spaced, TestKit.Minimal);
        Assert.Contains("name the configuration with letters", TestKit.Dasdk("generate", spaced).Error);
    }
}
