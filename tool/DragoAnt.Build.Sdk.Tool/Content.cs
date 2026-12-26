using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool;

/// <summary>
/// The content a copy is generated from: the package DragoAnt.Build.Sdk at the version a configuration pins. An ordinary
/// restore of a scratch project gets it, so the sources, mapping, credentials and packages folder are the repository's.
/// </summary>
internal static class Content
{
    public const string Package = "DragoAnt.Build.Sdk";

    /// <summary>The folder of a version (null: the newest stable one) for a configuration in dir, and the version.</summary>
    public static (string Folder, string Version) Restore(string? version, string dir)
    {
        var scratch = Path.Combine(Path.GetTempPath(), "da-sdk-content-" + Guid.NewGuid().ToString("N")[..12]);
        Directory.CreateDirectory(scratch);
        try
        {
            File.WriteAllText(Path.Combine(scratch, "content.csproj"), $"""
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <DisableImplicitFrameworkReferences>true</DisableImplicitFrameworkReferences>
    <NuGetAudit>false</NuGetAudit>
    <RestoreRootConfigDirectory>{System.Security.SecurityElement.Escape(MSBuildText(dir))}</RestoreRootConfigDirectory>
    <RestoreNoHttpCache>true</RestoreNoHttpCache>
  </PropertyGroup>
  <ItemGroup>
    {(version != null ? $"<PackageDownload Include=\"{Package}\" Version=\"[{version}]\" />" : $"<PackageReference Include=\"{Package}\" Version=\"*\" />")}
  </ItemGroup>
</Project>
""");
            var r = TestSdk.Exec("dotnet", scratch, null, "restore", "content.csproj", "-nologo", "-p:ImportDirectoryBuildProps=false", "-p:ImportDirectoryBuildTargets=false", "-p:ImportDirectoryPackagesProps=false");
            if (r.Code != 0)
                throw new ConfigException((version != null ? $"{Package} {version} does not restore" : $"no stable version of {Package} restores; a prerelease has to be named")
                    + string.Concat(r.Output.Split('\n').Where(l => l.Contains("error", StringComparison.Ordinal)).Select(l => Environment.NewLine + "  " + l[l.IndexOf("error", StringComparison.Ordinal)..].Trim()).Distinct()));
            var assets = JsonNode.Parse(File.ReadAllText(Path.Combine(scratch, "obj", "project.assets.json")))!;
            version ??= assets["libraries"]!.AsObject().Single(l => l.Key.StartsWith(Package + "/", StringComparison.OrdinalIgnoreCase)).Key[(Package.Length + 1)..];
            return (assets["packageFolders"]!.AsObject().Select(f => Path.Combine(f.Key, Package.ToLowerInvariant(), version.ToLowerInvariant())).First(Directory.Exists), version);
        }
        finally { Directory.Delete(scratch, recursive: true); }
    }

    /// <summary>A path as MSBuild reads it back unchanged: the characters it gives a meaning, by their codes.</summary>
    static string MSBuildText(string path) => Regex.Replace(path, "[%$@;']", m => $"%{(int)m.Value[0]:X2}");

    /// <summary>da-sdk update: the configuration on another content, and the copy generated from it; both or neither.</summary>
    public static int Update(string configPath, string? version, TextWriter output, TextWriter error)
    {
        var pinned = Config.PinOf(configPath);
        var dir = Path.GetDirectoryName(Path.GetFullPath(configPath))!;
        if (version == null)
        {
            version = Restore(null, dir).Version;
            if (Core(version) < Core(pinned)) throw new ConfigException($"the newest stable {Package} is {version}, older than {pinned}; name a version to go back");
        }
        var kit = Kit.OfPackage(Config.Exact(version), dir);
        var before = File.ReadAllText(configPath);
        var code = 1;
        try
        {
            File.WriteAllText(configPath, Regex.Replace(before, @"(?m)^(sdk:[ \t]*)[^\s#]+", "${1}" + version));
            if (Config.PinOf(configPath) != version) throw new ConfigException($"{Path.GetFileName(configPath)}: write 'sdk: {pinned}' on a line of its own");
            output.WriteLine($"  sdk: {pinned} -> {version}");
            return code = Generator.Run(new GenerateOptions(configPath, kit, Check: false, Force: false), output, error);
        }
        finally { if (code != 0) File.WriteAllText(configPath, before); }
    }

    static Version Core(string version) => Version.Parse(version.Split('-')[0]);

    /// <summary>The version of the SDK a repository pins in its global.json: what it moves to.</summary>
    public static string PinnedBy(string repo)
    {
        var file = Path.Combine(repo, "global.json");
        var json = File.Exists(file) ? JsonNode.Parse(File.ReadAllText(file), null, new() { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true }) : null;
        return json?["msbuild-sdks"]?[Package]?.ToString() is { } version ? Config.Exact(version)
            : throw new ConfigException($"da-sdk migrate: {repo}: pin {Package} under msbuild-sdks in its global.json first, the version it moves to");
    }
}
