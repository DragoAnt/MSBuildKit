using System.IO.Compression;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>Round 9: a flat Sdk/ with no copies, the company folder, LF.</summary>
public sealed class Round9Tests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    static string Entry(string nupkg, string name)
    {
        using var zip = ZipFile.OpenRead(nupkg);
        using var r = new StreamReader(zip.GetEntry(name)!.Open());
        return r.ReadToEnd();
    }

    [Fact]
    public void Gen_is_flat_and_holds_no_company_file()
    {
        var c = TestKit.Sample(scratch, "c");
        var r = TestKit.DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        var gen = TestKit.Gen(c);
        var top = Directory.EnumerateFileSystemEntries(gen).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(["Contoso.Build.CiMetadata", "Contoso.Build.Core", "Contoso.Build.GitLab",
            "Contoso.Build.ImplicitPackages", "Contoso.Build.Locals", "Contoso.Build.Packaging", "Contoso.Build.Parity", "Contoso.Build.Roslyn", "Contoso.Build.Sdk.csproj", "Contoso.Build.Testing",
            "Directory.Build.props", "Directory.Build.targets", "README.md", "Sdk.props", "Sdk.targets", "THIRD-PARTY-NOTICES.txt", "docs"], top);
    }

    [Fact]
    public void Editing_a_company_file_needs_no_generate_and_the_next_package_carries_the_edit()
    {
        var c = TestKit.Sample(scratch, "c");
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        var defaults = Path.Combine(Path.GetDirectoryName(c)!, "company", "init.props");
        File.WriteAllText(defaults, File.ReadAllText(defaults).Replace("</Project>", "  <PropertyGroup>\n    <Round9Edit Condition=\"'$(Round9Edit)'==''\">yes</Round9Edit>\n  </PropertyGroup>\n</Project>"));
        var check = TestKit.DaSdk("generate", c, "--check");
        Assert.True(check.Code == 0, check.All);
        Assert.Contains("no change", check.Output);
        var p = TestKit.DaSdk("pack", c, "1.2.4");
        Assert.True(p.Code == 0, p.All);
        Assert.Contains(">yes</Round9Edit>", Entry(p.Output.Trim(), "company/init.props"));
    }


    [Fact]
    public void Gen_is_the_same_on_every_OS_LF_line_ends_and_a_sorted_manifest_even_from_a_CRLF_kit()
    {
        var a = TestKit.Sample(scratch, "a");
        Assert.Equal(0, TestKit.DaSdk("generate", a).Code);
        foreach (var f in TestKit.Files(TestKit.Gen(a)))
            Assert.DoesNotContain((byte)'\r', File.ReadAllBytes(Path.Combine(TestKit.Gen(a), f)));
        string[] Files(string conf) => [.. TestKit.Lock(conf).Split("\nfiles:\n")[1].Split('\n', StringSplitOptions.RemoveEmptyEntries)];
        var manifest = Files(a).Select(l => l.Split(':')[0].Trim()).ToList();
        Assert.Equal(manifest.Order(StringComparer.Ordinal), manifest);

        var kit = TestKit.KitCopy(scratch, "kit");
        foreach (var f in new[] { "template/__N__.Core/Core.targets", "template/Sdk.props", "template/__N__.EF/res/init.ps1" })
            File.WriteAllText(Path.Combine(kit, f), File.ReadAllText(Path.Combine(kit, f)).Replace("\r\n", "\n").Replace("\n", "\r\n"));
        var b = TestKit.Sample(scratch, "b");
        var r = TestKit.DaSdk("generate", b, "--kit", kit);
        Assert.True(r.Code == 0, r.All);
        Assert.Equal(Files(a), Files(b));
    }
}
