namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>da-sdk docs: codes.md and properties.md, of the kit's checks and of the company's own.</summary>
public sealed class DocsTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    static readonly string[] Copy = [.. TestKit.Minimal, "help-url https://docs.northwind.example/sdk/codes.html", "module EF out", "rename IsStableBranchRegex NWB_StableBranches"];

    /// <summary>The two pages of a copy with company files, by name.</summary>
    (string Codes, string Properties) Pages(params (string File, string Text)[] company)
    {
        var c = TestKit.Company(TestKit.Config(scratch, "c", Copy), company);
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        var r = TestKit.DaSdk("docs", c, "--out", Path.Combine(scratch.Path, "out"));
        Assert.True(r.Code == 0, r.All);
        Assert.Equal(["codes.md", "properties.md"], TestKit.Files(Path.Combine(scratch.Path, "out")));
        return (File.ReadAllText(Path.Combine(scratch.Path, "out", "codes.md")), File.ReadAllText(Path.Combine(scratch.Path, "out", "properties.md")));
    }

    [Fact]
    public void Every_code_and_property_of_a_copy_is_there_in_its_names_and_nothing_it_leaves_out()
    {
        var (codes, properties) = Pages();
        Assert.Contains("\n### NWBVER001\n\n**`Version` is declared in the project**\n\n`NWBVER001` (warning) — the csproj declares `<Version>`", codes);
        Assert.Contains("**Silence:** `<NoWarn>$(NoWarn);NWBVER007</NoWarn>`", codes);
        Assert.Contains("| <a id=\"NWB_Branch\"></a>`NWB_Branch` | set |", properties);
        Assert.Contains("`NWB_StableBranches`", properties);
        foreach (var module in new[] { "Core", "GitLab", "CiMetadata", "Packaging", "Testing" }) Assert.Contains($"\n## {module}\n", properties);
        Assert.DoesNotContain("NWB_IsStableBranchRegex", properties);
        foreach (var page in new[] { codes, properties })
        {
            Assert.DoesNotContain("NWBEF0", page);
            Assert.DoesNotContain("NWB_Module_EF", page);
            Assert.DoesNotMatch(@"\]\(\.\./", page);
            foreach (var n in TestKit.Kit.OwnNames()) Assert.DoesNotContain(n, page, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void The_companys_checks_scripts_and_properties_are_documented_from_their_files()
    {
        var (codes, properties) = Pages(
            ("before-sdk.props", "<Project>\n  <PropertyGroup>\n    <!-- doc: The feed | of the team. -->\n    <NWB_Feed Condition=\"'$(NWB_Feed)'==''\">https://feed</NWB_Feed>\n  </PropertyGroup>\n</Project>\n"),
            ("before-sdk.targets", "<Project>\n  <Target Name=\"Old\">\n    <ItemGroup><_Old Include=\"NWB_Gone\" Condition=\"'$(NWB_Gone)'!=''\" /></ItemGroup>\n  </Target>\n</Project>\n"),
            ("after-sdk.targets", """
<Project>
  <Target Name="Ours" BeforeTargets="CoreCompile">
    <!-- NWBVER001: a version by hand. -->
    <Warning Code="NWBVER001" HelpLink="x#NWBVER001" File="a" Text="$(MSBuildProjectFile) sets &lt;Version&gt; '$(Version)'. Fix: remove &lt;Version&gt;$(Version)&lt;/Version&gt;. Or: keep it. Silence: &lt;NoWarn&gt;%24(NoWarn);NWBVER001&lt;/NoWarn&gt; in the csproj. Docs: x#NWBVER001" />
  </Target>
</Project>
"""),
            ("ef/errors.ps1", "# NWBEF901: the tool is missing.\nStop-Nw 'NWBEF901' \"No `$tool in \"\"PATH\"\". Fix: run dotnet tool restore. Cannot be switched off.\"\n".Replace("\"\"", "`\"")));
        Assert.Equal(1, codes.Split("\n### NWBVER001\n").Length - 1);
        Assert.Contains("<a id=\"NWBVER001\"></a>`NWBVER001` (warning) — a version by hand.\n\n**Message:** the csproj sets &lt;Version&gt; '&lt;value&gt;'.\n\n**Fix:** Remove `<Version>$(Version)</Version>`.\n\n**Or:** Keep it.\n\n**Silence:** `<NoWarn>$(NoWarn);NWBVER001</NoWarn>` in the csproj.\n\n**Defined in:** `company/after-sdk.targets`", codes);
        Assert.Contains("(error) — the tool is missing.\n\n**Message:** No $tool in \"PATH\".\n\n**Fix:** Run `dotnet tool restore`.\n\nIt cannot be switched off.\n\n**Defined in:** `company/ef/errors.ps1`", codes);
        Assert.Contains("| [Company checks](#company-checks) | `company/` | `EF901`, `VER001` |", codes);
        Assert.Contains("## company/before-sdk.props\n", properties);
        Assert.Contains("| <a id=\"NWB_Feed\"></a>`NWB_Feed` | `https://feed` | The feed &#124; of the team. |", properties);
        Assert.DoesNotContain("NWB_Gone", properties);
    }

    [Fact]
    public void The_code_reference_of_the_kit_is_the_one_the_command_writes()
    {
        var c = TestKit.OwnCopy(scratch);
        Assert.Equal(0, TestKit.DaSdk("docs", c, "--out", Path.Combine(scratch.Path, "out")).Code);
        Assert.True(File.ReadAllText(Path.Combine(TestKit.Root, "docs", "reference", "codes.md")).Replace("\r\n", "\n") == File.ReadAllText(Path.Combine(scratch.Path, "out", "codes.md")),
            "docs/reference/codes.md is not what the kit writes: generate sdk.yml, run da-sdk docs sdk.yml and copy dist/docs/codes.md there");
    }
}
