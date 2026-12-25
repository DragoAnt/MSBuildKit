namespace DragoAnt.Build.Sdk.Gen.Tests;

/// <summary>packing-files: a company whose own CI packs the project leaves ci/ and pack.sh out.</summary>
public sealed class PackingFilesTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    string Config(string name, params string[] lines) => TestKit.Config(scratch, name, [.. TestKit.Minimal.Where(l => !l.StartsWith("ci ", StringComparison.Ordinal)), "ci gitlab github", .. lines]);

    string[] Left(string name) => new[] { "ci/gitlab-ci.yml", "ci/github/action.yml", "pack.sh" }.Where(f => File.Exists(Path.Combine(scratch.Path, name, "gen", f))).ToArray();

    [Theory]
    [InlineData("", 3)]
    [InlineData("packing-files on", 3)]
    [InlineData("packing-files out", 0)]
    public void The_files_are_there_unless_the_configuration_leaves_them_out(string line, int expected)
    {
        var c = Config("c", line.Length > 0 ? [line] : []);
        var r = TestKit.Dasdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        Assert.Equal(expected, Left("c").Length);
        Assert.Equal(expected > 0, Directory.Exists(Path.Combine(scratch.Path, "c", "gen", "ci")));
        Assert.Equal(0, TestKit.Dasdk("generate", c, "--check").Code);
    }

    [Fact]
    public void Leaving_them_out_later_deletes_them_and_the_copy_still_packs()
    {
        var c = Config("c");
        Assert.Equal(0, TestKit.Dasdk("generate", c).Code);
        File.AppendAllText(c, "packing-files out\n");
        Assert.NotEqual(0, TestKit.Dasdk("generate", c, "--check").Code);
        var r = TestKit.Dasdk("generate", c, "--accept-upgrade");
        Assert.True(r.Code == 0, r.All);
        Assert.Empty(Left("c"));
        var packed = TestKit.Dasdk("pack", c, "1.2.3");
        Assert.True(packed.Code == 0, packed.All);
        Assert.Contains("1.2.3.nupkg", packed.All);
    }

    [Fact]
    public void It_takes_two_values()
    {
        var r = TestKit.Dasdk("generate", Config("c", "packing-files none"));
        Assert.Equal(1, r.Code);
        Assert.Contains("packing-files none: on or out", r.Error);
    }
}
