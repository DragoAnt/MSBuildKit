using System.Diagnostics;

namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>Defects the second review found in the tool: rename and pack.</summary>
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
        Ok(TestKit.DaSdk("generate", c));
        return c;
    }

    [Fact]
    public void A_url_of_the_configuration_may_name_a_CI_the_copy_leaves_out() =>
        Ok(TestKit.DaSdk("generate", TestKit.Config(scratch, "c", [.. TestKit.Minimal.Where(l => l != "ci gitlab"), "ci none", "package-url https://github.com/northwind/sdk", "package-description Build SDK for GitHub & GitLab"])));

    [Fact]
    public void The_configuration_in_another_letter_case_is_the_same_file()
    {
        if (!OperatingSystem.IsWindows()) return;
        var c = Generated("c");
        Ok(TestKit.DaSdk("generate", Dir(c, "SDK.YML")));
        Assert.Contains(" from sdk.yml: ", TestKit.Lock(c));
    }

    [Theory]
    [InlineData("01.2.3")]
    [InlineData("1.0.0-")]
    [InlineData("1.0")]
    public void Pack_takes_SemVer_only(string version) => Assert.Contains("is not a SemVer 2.0 version", TestKit.DaSdk("pack", Generated("c"), version).Error);
}
