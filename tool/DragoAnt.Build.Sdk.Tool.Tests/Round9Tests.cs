using System.IO.Compression;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>Round 9: a flat gen/ with no copies, the company folder, LF.</summary>
public sealed class Round9Tests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    static List<string> Entries(string nupkg)
    {
        using var zip = ZipFile.OpenRead(nupkg);
        return zip.Entries.Select(e => e.FullName).Where(e => !e.StartsWith("package/", StringComparison.Ordinal) && !e.StartsWith("_rels/", StringComparison.Ordinal) && e != "[Content_Types].xml").Order(StringComparer.Ordinal).ToList();
    }

    static string Entry(string nupkg, string name)
    {
        using var zip = ZipFile.OpenRead(nupkg);
        using var r = new StreamReader(zip.GetEntry(name)!.Open());
        return r.ReadToEnd();
    }

    [Fact]
    public void Gen_is_flat_and_the_package_keeps_the_resolver_layout_with_each_company_file_and_the_icon_once()
    {
        var c = TestKit.Sample(scratch, "c");
        var r = TestKit.DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        var gen = TestKit.Gen(c);
        var top = Directory.EnumerateFileSystemEntries(gen).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(["Contoso.Build.CiMetadata", "Contoso.Build.Core", "Contoso.Build.EF", "Contoso.Build.GitLab",
            "Contoso.Build.Locals", "Contoso.Build.Microsoft", "Contoso.Build.Packaging", "Contoso.Build.Parity", "Contoso.Build.Roslyn", "Contoso.Build.Sdk.csproj", "Contoso.Build.Testing",
            "README.md", "Sdk.props", "Sdk.targets", "THIRD-PARTY-NOTICES.txt", "res"], top);
        Assert.DoesNotContain(TestKit.Files(gen), f => f.Contains("company/") || f.Contains("custom/") || f.StartsWith("Sdk/") || f.Contains("msbuild/"));

        var p = TestKit.DaSdk("pack", c, "1.2.3");
        Assert.True(p.Code == 0, p.All);
        var nupkg = p.Output.Trim();
        var entries = Entries(nupkg);
        foreach (var e in new[] { "Sdk/Sdk.props", "Sdk/Sdk.targets", "Sdk/msbuild/Contoso.Build.Core/Core.props", "Sdk/msbuild/Contoso.Build.EF/res/init.ps1", "Sdk/custom/company/before-sdk.props",
                     "Sdk/custom/company/after-sdk.targets", "Sdk/res/package.icon.png", "README.md", "THIRD-PARTY-NOTICES.txt" })
            Assert.Single(entries, e);
        Assert.Single(entries, e => e.EndsWith(".png", StringComparison.Ordinal));
        Assert.DoesNotContain(entries, e => e.StartsWith("Sdk/ci/", StringComparison.Ordinal) || e.EndsWith(".csproj", StringComparison.Ordinal) || e.Contains("GENERATED"));
        Assert.Contains("<icon>Sdk/res/package.icon.png</icon>", Entry(nupkg, "Contoso.Build.Sdk.nuspec"));
        Assert.Equal(File.ReadAllText(Path.Combine(Path.GetDirectoryName(c)!, "company", "before-sdk.props")), Entry(nupkg, "Sdk/custom/company/before-sdk.props"));
    }

    [Fact]
    public void Editing_a_company_file_needs_no_generate_and_the_next_package_carries_the_edit()
    {
        var c = TestKit.Sample(scratch, "c");
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        var defaults = Path.Combine(Path.GetDirectoryName(c)!, "company", "before-sdk.props");
        File.WriteAllText(defaults, File.ReadAllText(defaults).Replace("</Project>", "  <PropertyGroup>\n    <Round9Edit>yes</Round9Edit>\n  </PropertyGroup>\n</Project>"));
        var check = TestKit.DaSdk("generate", c, "--check");
        Assert.True(check.Code == 0, check.All);
        Assert.Contains("no change", check.Output);
        var p = TestKit.DaSdk("pack", c, "1.2.4");
        Assert.True(p.Code == 0, p.All);
        Assert.Contains("<Round9Edit>yes</Round9Edit>", Entry(p.Output.Trim(), "Sdk/custom/company/before-sdk.props"));
    }


    [Fact]
    public void Gen_is_the_same_on_every_OS_LF_line_ends_and_a_sorted_manifest_even_from_a_CRLF_kit()
    {
        var a = TestKit.Sample(scratch, "a");
        Assert.Equal(0, TestKit.DaSdk("generate", a).Code);
        foreach (var f in TestKit.Files(TestKit.Gen(a)).Where(f => !f.EndsWith(".png")))
            Assert.DoesNotContain((byte)'\r', File.ReadAllBytes(Path.Combine(TestKit.Gen(a), f)));
        string[] Files(string conf) => [.. TestKit.Lock(conf).Split("\nfiles:\n")[1].Split('\n', StringSplitOptions.RemoveEmptyEntries)];
        var manifest = Files(a).Select(l => l.Split(':')[0].Trim()).ToList();
        Assert.Equal(manifest.Order(StringComparer.Ordinal), manifest);

        var kit = TestKit.KitCopy(scratch, "kit");
        foreach (var f in new[] { "kit/msbuild/__N__.Core/Core.targets", "kit/Sdk.props", "kit/msbuild/__N__.EF/res/init.ps1" })
            File.WriteAllText(Path.Combine(kit, f), File.ReadAllText(Path.Combine(kit, f)).Replace("\r\n", "\n").Replace("\n", "\r\n"));
        var b = TestKit.Sample(scratch, "b");
        var r = TestKit.DaSdk("generate", b, "--kit", kit);
        Assert.True(r.Code == 0, r.All);
        Assert.Equal(Files(a), Files(b));
    }
}
