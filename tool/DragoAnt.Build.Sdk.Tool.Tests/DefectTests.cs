namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>The defects a real company copy found (G1..G4), the custom-file rule and the CI vendor rule.</summary>
public sealed class DefectTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    [Fact]
    public void G1_startup_targets_stay_whatever_the_order_of_a_targets_attributes()
    {
        var c = TestKit.Sample(scratch, "c");
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        Assert.StartsWith("<Project InitialTargets=\"CreateLocalCompileFiles;CreateLocalSecretsTemplate;CreateLocalSecrets;CTSDK_CopySecretsToProject\">",
            TestKit.Read(c, "Contoso.Build.Locals/Locals.targets"));
        var m = TestKit.Config(scratch, "m", TestKit.Minimal);
        Assert.Equal(0, TestKit.DaSdk("generate", m).Code);
        Assert.StartsWith("<Project InitialTargets=\"CreateMTPTestConfigJson;CreateXUnitRunnerJson\">",
            TestKit.Read(m, "Northwind.Build.Testing/Testing.targets"));
        Assert.StartsWith("<Project>", TestKit.Read(c, "Contoso.Build.Testing/Testing.targets"));
        Assert.Matches("<Target Condition=\"[^\"]*LocalCompileFile[^\"]*\" Name=\"CreateLocalCompileFiles\">", TestKit.Read(c, "Contoso.Build.Locals/Locals.targets"));
    }

    [Fact]
    public void G1_a_target_left_out_with_its_feature_leaves_the_startup_list()
    {
        var c = TestKit.Sample(scratch, "c", "feature Locals.Compile out");
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        var locals = TestKit.Read(c, "Contoso.Build.Locals/Locals.targets");
        Assert.StartsWith("<Project InitialTargets=\"CreateLocalSecretsTemplate;CreateLocalSecrets;CTSDK_CopySecretsToProject\">", locals);
    }

    [Fact]
    public void G3_a_copy_gets_none_of_the_kits_owner_defaults()
    {
        var c = TestKit.Config(scratch, "c", TestKit.Minimal);
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        var gen = TestKit.Gen(c);
        var all = string.Concat(TestKit.Files(gen).Where(f => !f.EndsWith(".png")).Select(f => File.ReadAllText(Path.Combine(gen, f))));
        Assert.DoesNotContain("PackageLicenseExpression", all);
        // IsPackable, TreatWarningsAsErrors and the ReleaseTag strategy are the kit's or the configuration's own defaults, not the owner's.
        Assert.Contains("<IsPackable Condition=\"'$(IsPackable)'==''\">false</IsPackable>", TestKit.Read(c, "Sdk.props"));
        Assert.DoesNotContain("<IsPackable Condition=\"'$(IsPackable)'==''\">True</IsPackable>", all);
        Assert.DoesNotContain("Use NSubstitute for test doubles.", all);
        Assert.DoesNotContain("CS1591;xUnit1051", all);
        Assert.DoesNotContain("<TreatWarningsAsErrors Condition=\"'$(TreatWarningsAsErrors)'==''\">True", all);
        var d = TestKit.Config(scratch, "d", [.. TestKit.Minimal, "license Apache-2.0"]);
        Assert.Equal(0, TestKit.DaSdk("generate", d).Code);
        Assert.Contains("<PackageLicenseExpression>Apache-2.0</PackageLicenseExpression>", TestKit.Read(d, "Northwind.Build.Sdk.csproj"));
        Assert.Contains(">Apache-2.0</PackageLicenseExpression>", TestKit.Read(d, "Sdk.props"));
    }

    [Fact]
    public void G4_messages_name_the_SDK_and_no_help_link_is_written_without_a_help_url()
    {
        var c = TestKit.Config(scratch, "c", TestKit.Minimal);
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        var gen = TestKit.Gen(c);
        foreach (var f in TestKit.Files(gen).Where(f => f.EndsWith(".props") || f.EndsWith(".targets")))
        {
            var text = File.ReadAllText(Path.Combine(gen, f));
            Assert.DoesNotContain("HelpLink=", text);
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text, @"(Text|Message)=""([^""]*)"""))
                Assert.DoesNotContain("the kit", m.Groups[2].Value, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void A_company_file_may_not_redefine_a_target_of_the_SDK()
    {
        var c = TestKit.Sample(scratch, "c");
        var file = Path.Combine(Path.GetDirectoryName(c)!, "company", "after-sdk.targets");
        File.WriteAllText(file, "<Project>\n  <Target Condition=\"true\" Name=\"CheckPrereleasePackages\" />\n  <Target Name=\"renderversionfromtemplate\" />\n</Project>\n");
        var r = TestKit.DaSdk("generate", c);
        Assert.Equal(1, r.Code);
        Assert.Contains("company/after-sdk.targets:3: redefines the SDK's target RenderVersionFromTemplate", r.Error);
        Assert.DoesNotContain("CheckPrereleasePackages", r.Error);
    }

    [Fact]
    public void A_gitlab_copy_holds_nothing_of_github_and_the_reverse()
    {
        var gl = TestKit.Config(scratch, "gl", TestKit.Minimal);
        var gh = TestKit.Config(scratch, "gh", [.. TestKit.Minimal.Where(l => !l.StartsWith("ci ")), "ci github"]);
        Assert.Equal(0, TestKit.DaSdk("generate", gl).Code);
        Assert.Equal(0, TestKit.DaSdk("generate", gh).Code);
        foreach (var (config, other) in new[] { (gl, "github"), (gh, "gitlab") })
        {
            var gen = TestKit.Gen(config);
            foreach (var f in TestKit.Files(gen).Where(f => !f.EndsWith(".png") && f != "THIRD-PARTY-NOTICES.txt"))
            {
                Assert.DoesNotContain(other, f, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain(other, File.ReadAllText(Path.Combine(gen, f)), StringComparison.OrdinalIgnoreCase);
            }
        }
        Assert.DoesNotContain("CI_PIPELINE_ID", TestKit.Read(gh, "Northwind.Build.Core/Core.props"));
        Assert.DoesNotContain("GITHUB_", TestKit.Read(gl, "Northwind.Build.Core/Core.props"));
    }

    [Fact]
    public void Deferred_build_is_a_feature_of_the_gitlab_module()
    {
        var c = TestKit.Config(scratch, "c", TestKit.Minimal);
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        Assert.Contains("<_NWB_Ph_branchSlug></_NWB_Ph_branchSlug>", TestKit.Read(c, "Northwind.Build.Core/Core.props"));
        var d = TestKit.Config(scratch, "d", [.. TestKit.Minimal, "feature GitLab.DeferredBuild out"]);
        Assert.Equal(0, TestKit.DaSdk("generate", d).Code);
        Assert.DoesNotContain("<_NWB_Ph_branchSlug></_NWB_Ph_branchSlug>", TestKit.Read(d, "Northwind.Build.Core/Core.props"));
    }
}
