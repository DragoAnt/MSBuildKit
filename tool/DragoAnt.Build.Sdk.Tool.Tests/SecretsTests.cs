namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>The user secrets of the machine: no build of the tests reaches them, and no build of a copy deletes them.</summary>
public sealed class SecretsTests : IDisposable
{
    readonly Scratch scratch = new();

    public void Dispose() => scratch.Dispose();

    public static TheoryData<string> Prefixes => [.. TestKit.Prefixes];

    [Theory, MemberData(nameof(Prefixes))]
    public void A_build_of_the_tests_keeps_its_user_secrets_in_the_scratch_folder(string prefix)
    {
        var own = prefix == "DASDK_";
        var c = own ? TestKit.OwnCopy(scratch) : TestKit.Config(scratch, "c", [.. TestKit.Minimal.Select(l => l.Replace("NWB_", prefix))]);
        Assert.Equal(0, own ? 0 : TestKit.DaSdk("generate", c).Code);
        var repo = ConsumerWinsTests.Repo(c, "repo", []);
        AddUserSecretsId(repo, "scratch-probe");
        var got = ConsumerWinsTests.Evaluate(repo, null, ["LocalSecrets", "UserSecretsId"]);
        Assert.Equal("scratch-probe", got["UserSecretsId"]);
        Assert.Equal(Path.Combine(TestKit.SecretsRoot, "scratch-probe", "secrets.json"), Path.GetFullPath(got["LocalSecrets"]));
    }

    [Theory]
    [InlineData("GITLAB_CI")]
    [InlineData("NWB_DeferredVersion")]
    public void Restore_build_publish_and_pack_leave_the_developers_secrets_byte_for_byte(string variable)
    {
        var c = TestKit.Config(scratch, "c", TestKit.Minimal);
        Assert.Equal(0, TestKit.DaSdk("generate", c).Code);
        var repo = ConsumerWinsTests.Repo(c, "repo", [("IsPackable", "true"), ("NWB_VersionStrategy", "Manual"), .. variable == "GITLAB_CI" ? [("RepositoryUrl", "https://git.example/repo")] : Array.Empty<(string, string)>()]);
        var id = "kept-" + Guid.NewGuid().ToString("N")[..8];
        AddUserSecretsId(repo, id);
        var env = new Dictionary<string, string> { [variable] = "true" };
        if (variable == "GITLAB_CI") (env["CI_PIPELINE_ID"], env["CI_PIPELINE_IID"], env["CI_COMMIT_REF_NAME"]) = ("777", "7", "main");
        var file = ConsumerWinsTests.Evaluate(repo, null, ["LocalSecrets"])["LocalSecrets"];
        Assert.StartsWith(TestKit.SecretsRoot, Path.GetFullPath(file));
        Assert.Equal("False", ConsumerWinsTests.Evaluate(repo, env, ["NWB_IsDevEnv"])["NWB_IsDevEnv"]);

        byte[] known = [0xEF, 0xBB, 0xBF, .. "{ \"Key\": \"kept\" }\r\n"u8];
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var lost = new List<string>();
        foreach (var command in new[] { "restore", "build", "publish", "pack" })
        {
            File.WriteAllBytes(file, known);
            var r = ConsumerWinsTests.Run(repo, env, command, "Probe.csproj", "-nologo", "-p:Version=1.0.0");
            Assert.True(r.Code == 0, command + "\n" + r.Output);
            if (!File.Exists(file)) lost.Add(command + " deleted it");
            else if (!File.ReadAllBytes(file).AsSpan().SequenceEqual(known)) lost.Add(command + " changed it");
        }
        Assert.True(lost.Count == 0, $"{variable}: {string.Join(", ", lost)}");
    }

    [Fact]
    public void The_removed_clean_up_switch_stops_the_build_with_the_removed_name_message()
    {
        var repo = ConsumerWinsTests.Repo(TestKit.OwnCopy(scratch), "repo", [(TestKit.Kit.RetiredPropertyPrefix + "SecretsCleanUp", "False")]);
        var r = ConsumerWinsTests.Run(repo, null, "msbuild", "Probe.csproj", "-nologo", "-t:_DASDK_ValidateRetiredNames");
        Assert.NotEqual(0, r.Code);
        Assert.Matches("error DASDKCORE005: .*SecretsCleanUp \\(no build deletes secrets.json any more", r.Output);
    }

    static void AddUserSecretsId(string repo, string id) =>
        TestKit.Edit(Path.Combine(repo, "Probe.csproj"), "</TargetFramework>", $"</TargetFramework>\n    <UserSecretsId>{id}</UserSecretsId>");
}
