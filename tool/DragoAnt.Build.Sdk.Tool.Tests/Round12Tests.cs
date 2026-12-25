namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>Round 12: the name of the generated folder (generated-folder) and a folder that looks like sources.</summary>
public sealed class Round12Tests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    static readonly string[] Both = [.. TestKit.Minimal.Where(l => !l.StartsWith("ci ", StringComparison.Ordinal)), "ci github", "ci gitlab"];

    string Conf(string name, params string[] extra) => TestKit.Config(scratch, name, [.. Both, .. extra]);

    static string Dir(string config, string path) => Path.Combine(Path.GetDirectoryName(config)!, path);

    static TestKit.Result Ok(TestKit.Result r)
    {
        Assert.True(r.Code == 0, r.All);
        return r;
    }

    [Fact]
    public void A_copy_goes_into_the_folder_the_configuration_names_and_every_command_follows()
    {
        var c = Conf("c", "generated-folder src");
        Ok(TestKit.DaSdk("generate", c));
        Assert.False(Directory.Exists(Dir(c, "gen")));
        var src = Dir(c, "src");
        foreach (var f in TestKit.Files(src).Where(f => !f.EndsWith(".png", StringComparison.Ordinal)))
            Assert.False(File.ReadAllText(Path.Combine(src, f)).Contains("gen/", StringComparison.Ordinal), f + " names gen/");

        Ok(TestKit.DaSdk("generate", c, "--check"));
        Assert.Contains("no change in src/", Ok(TestKit.DaSdk("generate", c)).Output);
        Ok(TestKit.DaSdk("docs", c));
        Assert.True(File.Exists(Dir(c, "dist/docs/codes.md")));
        Assert.Contains("it holds src/ and the company's files, byte for byte", Ok(TestKit.DaSdk("test", c)).Output);
    }

    [Theory]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("/abs")]
    [InlineData("C:/abs")]
    [InlineData("..")]
    [InlineData(".")]
    [InlineData("a..b")]
    [InlineData("a--b")]
    [InlineData("src.")]
    [InlineData("two words")]
    [InlineData(".git")]
    [InlineData(".GIT")]
    [InlineData(".github")]
    [InlineData(".config")]
    [InlineData("company")]
    [InlineData("Company")]
    [InlineData("dist")]
    [InlineData("site")]
    [InlineData("bin")]
    [InlineData("obj")]
    [InlineData("nul")]
    [InlineData(".msbuild")]
    [InlineData("assets")]
    public void A_folder_name_that_is_no_plain_name_or_is_in_use_is_refused(string name)
    {
        var c = Conf("c", "generated-folder " + name, "package-props assets/package.props");
        Directory.CreateDirectory(Dir(c, "assets"));
        File.WriteAllText(Dir(c, "assets/package.props"), "<Project />\n");
        var r = TestKit.DaSdk("generate", c);
        Assert.Equal(1, r.Code);
        Assert.Contains($"generated-folder '{name}'", r.Error);
        Assert.False(Directory.Exists(Dir(c, "gen")));
    }

    [Fact]
    public void Every_generated_file_of_a_named_folder_says_that_it_is_generated()
    {
        var c = Conf("c", "generated-folder src");
        Ok(TestKit.DaSdk("generate", c));
        var src = Dir(c, "src");
        // The licence is verbatim, and an image has no text.
        var silent = TestKit.Files(src).Where(f => f != "THIRD-PARTY-NOTICES.txt" && !f.EndsWith(".png", StringComparison.Ordinal))
            .Where(f => !File.ReadLines(Path.Combine(src, f)).Take(8).Any(l => l.Contains("Generated", StringComparison.Ordinal) && l.Contains("enerat", StringComparison.Ordinal))).ToList();
        Assert.True(silent.Count == 0, "no word that they are generated: " + string.Join(", ", silent));
        foreach (var f in TestKit.Files(src).Where(f => f.EndsWith(".props", StringComparison.Ordinal) || f.EndsWith(".targets", StringComparison.Ordinal) || f.EndsWith(".csproj", StringComparison.Ordinal)))
            System.Xml.Linq.XDocument.Load(Path.Combine(src, f));
        // PowerShell reads a script's help only when a blank line parts it from the comment above.
        Assert.Matches(@"^# Generated [^\n]*\n\n", File.ReadAllText(Path.Combine(src, "Northwind.Build.EF/res/init.ps1")));
    }

    [Fact]
    public void Check_fails_on_an_edit_of_any_file_of_a_named_folder()
    {
        var c = Conf("c", "generated-folder src");
        Ok(TestKit.DaSdk("generate", c));
        var src = Dir(c, "src");
        foreach (var f in TestKit.Files(src).ToList())
        {
            var file = Path.Combine(src, f);
            var bytes = File.ReadAllBytes(file);
            File.WriteAllBytes(file, [.. bytes, (byte)'\n']);
            var r = TestKit.DaSdk("generate", c, "--check");
            Assert.True(r.Code == 3, $"{f}: {r.All}");
            Assert.Contains($"src/ was changed by hand ({f})", r.Error);
            File.WriteAllBytes(file, bytes);
        }
        File.WriteAllText(Path.Combine(src, "Extra.cs"), "// mine\n");
        Assert.Contains("did not write (Extra.cs)", TestKit.DaSdk("generate", c, "--check").Error);
        Assert.Equal(3, TestKit.DaSdk("generate", c).Code);
        File.Delete(Path.Combine(src, "Extra.cs"));
        Ok(TestKit.DaSdk("generate", c, "--check"));
    }
}
