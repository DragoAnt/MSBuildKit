using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool.Tests;

public sealed class GenerateTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    /// <summary>What the package carries names no kit: the generated files, company/ and the files the configuration names.</summary>
    [Theory]
    [InlineData("company/a/b.targets")]
    [InlineData("company/note.txt")]
    [InlineData("pkg/README.md")]
    [InlineData("company/folder-readme.md")]
    public void A_kit_name_in_a_file_of_the_company_stops_the_run(string file)
    {
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal, "readme pkg/README.md"]);
        var dir = Path.GetDirectoryName(c)!;
        foreach (var f in new[] { "pkg/README.md", file })
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(dir, f))!);
            File.WriteAllText(Path.Combine(dir, f), "<Project />\n");
        }
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        File.WriteAllText(Path.Combine(dir, file), "<Project />\n<!-- from MSBuildKit -->\n");
        var r = TestKit.DaSdk("generate", c, "--force");
        Assert.True(r.Code == 2, r.All);
        Assert.Contains($"{file}:2: <!-- from MSBuildKit -->", r.Error);
    }

    [Theory]
    [InlineData("company")]
    [InlineData("Sdk")]
    public void A_link_among_the_packed_files_stops_the_run(string folder)
    {
        var outside = scratch.Dir("outside");
        File.WriteAllText(Path.Combine(outside, "far.txt"), "far\n");
        var c = TestKit.Company(TestKit.Config(scratch, "c", TestKit.Minimal), ("a.txt", "a\n"));
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        Directory.CreateSymbolicLink(Path.Combine(Path.GetDirectoryName(c)!, folder, "far"), outside);
        foreach (var command in new[] { new[] { "generate", c, "--force" }, ["pack", c, "1.0.0"] })
        {
            var r = TestKit.DaSdk(command);
            Assert.True(r.Code == 1, r.All);
            Assert.Contains($"{folder}/far is a link", r.Error);
        }
        Assert.True(File.Exists(Path.Combine(outside, "far.txt")));
    }

    [Fact]
    public void Sample_is_written_the_same_twice_and_says_it_is_the_first_generation()
    {
        var a = TestKit.Sample(scratch, "a");
        var b = TestKit.Sample(scratch, "b");
        var ra = TestKit.DaSdk("generate", a);
        var rb = TestKit.DaSdk("generate", b);
        Assert.True(ra.Code == 0, ra.All);
        Assert.Equal(0, rb.Code);
        Assert.Matches(@"wrote Sdk/ \(\d+ files", ra.Output);
        var fa = TestKit.Files(TestKit.Gen(a)).ToList();
        Assert.Equal(fa, TestKit.Files(TestKit.Gen(b)));
        foreach (var f in fa) Assert.Equal(File.ReadAllBytes(Path.Combine(TestKit.Gen(a), f)), File.ReadAllBytes(Path.Combine(TestKit.Gen(b), f)));
        Assert.Contains("Contoso.Build.Sdk.csproj", fa);
        Assert.Contains("Contoso.Build.Core/Core.props", fa);
    }

    [Fact]
    public void A_copy_holds_no_marker_and_no_name_of_the_kit()
    {
        var c = TestKit.Sample(scratch, "c");
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        var gen = TestKit.Gen(c);
        foreach (var f in TestKit.Files(gen))
            Assert.DoesNotMatch(@"__(P|C|c|N|MANUFACTURER|FULL_MANUFACTURER|LICENSE|HELP_URL)__|<!--#|<!-- generator:", File.ReadAllText(Path.Combine(gen, f)));
        Assert.Empty(Scan.Find(TestKit.Files(gen).Select(f => (f, Path.Combine(gen, f))), TestKit.Kit.OwnNames(), strict: false));
    }

    /// <summary>The kit's comments are for who changes the kit; one marked keep: is for who reads the copy.</summary>
    [Fact]
    public void A_copy_leaves_the_comments_of_the_kit_out_but_the_ones_marked_keep()
    {
        var kit = TestKit.KitCopy(scratch, "kit");
        File.WriteAllText(Path.Combine(kit, "template", "__N__.EF", "EF.props"), """
            <Project>

              <!-- Why, on
                   two lines. -->

              <!-- Another. -->
              <PropertyGroup>
                <!-- keep: A reader
                     needs __P__One. -->
                <__P__One Condition="'$(__P__One)'==''">&lt;!-- text --&gt;</__P__One> <!-- at the end -->
                <__P__Two>2</__P__Two>
              </PropertyGroup>
              <!-- Before a blank line. -->

            </Project>

            """);
        var c = TestKit.Config(scratch, "c", [.. TestKit.Minimal, "module EF on"]);
        var r = TestKit.DaSdk("generate", c, "--kit", kit);
        Assert.True(r.Code == 0, r.All);
        var text = TestKit.Read(c, "Northwind.Build.EF/EF.props");
        Assert.Equal("""
            <Project>

              <PropertyGroup>
                <!-- A reader
                     needs NWB_One. -->
                <NWB_One Condition="'$(NWB_One)'==''">&lt;!-- text --&gt;</NWB_One>
                <NWB_Two>2</NWB_Two>
              </PropertyGroup>

            </Project>

            """.Replace("\r\n", "\n"), text[(text.IndexOf('\n') + 1)..]);
        Assert.StartsWith("<!-- Generated by the SDK generator: ", text);
    }

    [Fact]
    public void The_comments_of_a_copy_are_the_statement_and_the_ones_marked_keep()
    {
        var c = TestKit.OwnCopy(scratch);
        static string[] Comments(string text) => Regex.Matches(text, "<!--(.*?)-->", RegexOptions.Singleline).Select(m => Regex.Replace(m.Groups[1].Value, @"\s+", " ").Trim()).ToArray();
        var kept = Directory.EnumerateFiles(Path.Combine(TestKit.Root, "template"), "*.*", SearchOption.AllDirectories).Where(f => Path.GetExtension(f) is ".props" or ".targets")
            .SelectMany(f => Comments(File.ReadAllText(f))).Count(t => t.StartsWith("keep: "));
        var files = TestKit.Files(TestKit.Gen(c)).Where(f => Path.GetExtension(f) is ".props" or ".targets").ToList();
        var all = files.SelectMany(f => Comments(TestKit.Read(c, f))).Where(t => !t.StartsWith("Generated by ")).ToList();
        Assert.True(kept > 0);
        Assert.Equal(kept, all.Count);
        Assert.DoesNotContain(all, t => t.StartsWith("keep:"));
    }

    [Fact]
    public void A_module_and_features_left_out_leave_no_file_property_or_target()
    {
        var c = TestKit.Sample(scratch, "c", "module CiMetadata off", "feature Locals.Secrets off");
        var r = TestKit.DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        var gen = TestKit.Gen(c);
        var files = TestKit.Files(gen).ToList();
        Assert.DoesNotContain(files, f => f.Contains("Contoso.Build.CiMetadata"));
        var all = string.Concat(files.Select(f => File.ReadAllText(Path.Combine(gen, f))));
        Assert.DoesNotContain("CTSDK_Module_CiMetadata", all);
        Assert.DoesNotContain("CheckPrereleasePackages", all);
        Assert.DoesNotContain("CTSDK_PrereleasePackagePrefix", all);
        Assert.DoesNotContain("CreateLocalSecrets", all);
        Assert.DoesNotContain("CTSDK_ScaffoldTestConfig", all);
    }

    [Theory]
    [InlineData("Core.TfmRoutine")]
    [InlineData("Core.GlobalUsings")]
    [InlineData("Core.InitHooks")]
    [InlineData("GitLab.DeferredBuild")]
    [InlineData("CiMetadata.Branch")]
    [InlineData("Packaging.Readme")]
    [InlineData("Testing.Assertions")]
    [InlineData("Roslyn.GeneratedFiles")]
    public void Each_feature_can_be_left_out_alone(string feature)
    {
        var c = TestKit.Sample(scratch, "c", $"feature {feature} off");
        var r = TestKit.DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
    }

    [Fact]
    public void Sdk_props_and_targets_list_every_import_in_the_order_kit_modules_and_the_configuration_give()
    {
        var c = TestKit.Sample(scratch, "c", "module CiMetadata off");
        var r = TestKit.DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        var config = Config.Load(c);
        var selection = Selection.Of(TestKit.Kit, config);
        string Family(string name) => $"$(MSBuildThisFileDirectory)Contoso.Build.ImplicitPackages/families/{name}.targets";
        string Custom(string hook) => "$(MSBuildThisFileDirectory)../company/" + hook;
        string Modules(string ext, Func<ModuleInfo, bool> imports) =>
            string.Join("|", selection.Kept.Where(imports).Select(m => $"$(MSBuildThisFileDirectory)Contoso.Build.{m.Name}/{m.Name}.{ext}"));
        var props = string.Join("|", new[] { "$(_CTSDK_TeamFile).props", Custom("init.props"), "$(CTSDK_BeforeInitProps)", Modules("props", m => m.ImportsProps), "$(CTSDK_AfterInitProps)" }.Where(s => s.Length > 0));
        var targets = string.Join("|", new[] { "$(_CTSDK_TeamFile).targets", Custom("init.targets"), Custom("implicit-packages/platform.targets"), "$(CTSDK_BeforeInitTargets)", Modules("targets", m => m.ImportsTargets),
            Family("microsoft"), Family("testing"), "$(CTSDK_SlnFileDirectory)Directory.Packages.Metadata.targets", "$(CTSDK_AfterInitTargets)", "$(MSBuildThisFileDirectory)Contoso.Build.ImplicitPackages/ImplicitPackages.targets" }.Where(s => s.Length > 0));
        Assert.Equal(props, string.Join("|", TestKit.Imports(Path.Combine(TestKit.Gen(c), "Sdk.props"))));
        Assert.Equal(targets, string.Join("|", TestKit.Imports(Path.Combine(TestKit.Gen(c), "Sdk.targets"))));
        Assert.DoesNotContain(TestKit.Files(TestKit.Gen(c)), f => f.Contains("init.company") || f.EndsWith("init.props") || f.EndsWith("init.targets"));
    }

    [Theory]
    [InlineData("colour red", "unknown key 'colour'")]
    [InlineData("module Core off", "the SDK cannot work without it")]
    [InlineData("module GitHub on", "choose the CI vendor with 'ci'")]
    [InlineData("feature Core.NoSuch off", "feature Core.NoSuch: no such feature")]
    [InlineData("rename NoSuchProperty CTSDK_X", "rename NoSuchProperty: the copy has no property CTSDK_NoSuchProperty")]
    [InlineData("readme missing.md", "readme missing.md: no such file")]
    [InlineData("readme ../outside.txt", "a path inside the configuration's folder")]
    [InlineData("custom props-before company/x.props", "unknown key 'custom'")]
    public void A_configuration_error_is_refused_with_its_reason(string line, string reason)
    {
        var c = TestKit.Sample(scratch, "c", line);
        var r = TestKit.DaSdk("generate", c);
        Assert.Equal(1, r.Code);
        Assert.Contains(reason, r.Error);
        Assert.False(Directory.Exists(TestKit.Gen(c)));
    }

    [Fact]
    public void A_copy_needs_prefixes_of_its_own()
    {
        var own = TestKit.Kit.OwnConfig;
        var c = TestKit.Config(scratch, "c", "prefix Northwind.Build", $"property-prefix {own.PropertyPrefix}", "code-prefix NWB", "ci gitlab");
        var r = TestKit.DaSdk("generate", c);
        Assert.Equal(1, r.Code);
        Assert.Contains("must not contain the kit's names", r.Error);
        var d = TestKit.Config(scratch, "d", "prefix Northwind.Build", $"property-prefix X{own.PropertyPrefix}", "code-prefix NWB", "ci gitlab");
        Assert.Equal(1, TestKit.DaSdk("generate", d).Code);
    }

    [Fact]
    public void Properties_and_targets_take_the_property_prefix_codes_and_help_anchors_the_code_prefix()
    {
        var c = TestKit.Sample(scratch, "c");
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        var core = TestKit.Read(c, "Contoso.Build.Core/Core.targets");
        Assert.Contains("Code=\"CTSDKVER004\" HelpLink=\"$(CTSDK_CodesHelpBaseUrl)#ctsdkver004\"", core);
        Assert.Contains("<_CTSDK_Error Include=\"CTSDKVER006\"", core);
        Assert.Contains("<Target Name=\"_CTSDK_CheckProject\"", core);
        Assert.Contains("<CTSDK_CodesHelpBaseUrl Condition=\"'$(CTSDK_CodesHelpBaseUrl)'==''\">https://contoso.example/build/codes.html</CTSDK_CodesHelpBaseUrl>",
            TestKit.Read(c, "Contoso.Build.Core/Core.props"));
    }

    [Fact]
    public void Every_MSBuild_condition_of_the_kit_survives_the_template_engine()
    {
        var c = TestKit.Config(scratch, "c", "prefix Fabrikam.Kit", "property-prefix PX_", "code-prefix PX", "ci github", "ci gitlab",
            "help-url https://example.test/codes.md", "module Roslyn on", "module EF on", "module Parity on");
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        var gen = TestKit.Gen(c);
        foreach (var src in Directory.EnumerateFiles(Path.Combine(TestKit.Root, "template"), "*.*", SearchOption.AllDirectories)
                     .Where(f => Path.GetFileName(f) is not ("Sdk.props" or "Sdk.targets") && (f.EndsWith(".props") || f.EndsWith(".targets"))))
        {
            var rel = Config.Normal(Path.GetRelativePath(Path.Combine(TestKit.Root, "template"), src)).Replace("__N__", "Fabrikam.Kit");
            var text = Regex.Replace(File.ReadAllText(src), @"<!--#if \((?!Feature_|Module_|!)[^)]*\) -->(?:(?!<!--#).)*?(?:<!--#else -->(?<b>(?:(?!<!--#).)*?))?<!--#endif -->", "${b}", RegexOptions.Singleline);
            text = Regex.Replace(text, @"<!--#else -->.*?<!--#endif -->", "", RegexOptions.Singleline);
            var want = Regex.Matches(text, @"Condition=""[^""]*""").Count;
            var got = Regex.Matches(File.ReadAllText(Path.Combine(gen, rel)), @"Condition=""[^""]*""").Count;
            if (rel.EndsWith("Core.targets")) Assert.True(got >= want, rel);
            else Assert.True(want == got, $"{rel}: {want} conditions in the kit, {got} in the copy");
        }
    }
}
