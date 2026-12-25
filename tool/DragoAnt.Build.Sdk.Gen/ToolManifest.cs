using System.Text.Json;
using System.Text.Json.Nodes;

namespace DragoAnt.Build.Sdk.Gen;

/// <summary>
/// The tool manifest beside the configuration (.config/dotnet-tools.json, or the one the repository has): generate names the tool package and the exact version that
/// generated the copy, so dotnet tool restore gives the CI that tool. Only a released tool is written there; a local
/// build is not on a feed, and the output says so.
/// </summary>
internal static class ToolManifest
{
    /// <summary>
    /// The repository's tool manifest: the one that names the tool, else the one it has (dotnet new tool-manifest writes
    /// dotnet-tools.json at the root, older SDKs in .config/), else .config/dotnet-tools.json. Never a second one.
    /// </summary>
    public static string PathOf(Kit kit, Config config)
    {
        string[] places = [Path.Combine(config.Directory, ".config", "dotnet-tools.json"), Path.Combine(config.Directory, "dotnet-tools.json")];
        var there = places.Where(File.Exists).ToList();
        return there.FirstOrDefault(f => File.ReadAllText(f).Contains('"' + kit.ToolPackage + '"', StringComparison.OrdinalIgnoreCase)) ?? there.FirstOrDefault() ?? places[0];
    }

    /// <summary>Refuses a tool manifest that is none (conflict markers, a list of tools), before anything is written.</summary>
    public static void Check(Kit kit, Config config)
    {
        var file = PathOf(kit, config);
        if (!File.Exists(file)) return;
        try
        {
            if (JsonNode.Parse(File.ReadAllText(file)) is JsonObject root && (root["tools"] is null or JsonObject))
            {
                Set(File.ReadAllText(file), kit.ToolPackage, Kit.ToolVersion, Kit.ToolCommand);
                return;
            }
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException) { }
        throw new ConfigException($"{Config.Normal(Path.GetRelativePath(config.Directory, file))} is not a tool manifest; correct it, or delete it and run dotnet new tool-manifest");
    }

    public static void Update(Kit kit, Config config, TextWriter output)
    {
        var file = PathOf(kit, config);
        if (!Kit.ToolIsRelease)
        {
            output.WriteLine($"da-sdk-gen generate: this tool is a local build ({Kit.ToolVersion}), not on a feed, so {Config.Normal(Path.GetRelativePath(config.Directory, file))} is left as it is."
                + $" Install a released version (dotnet tool install --local {kit.ToolPackage} --version <version>) and generate with it, so the CI restores the tool that wrote {config.GeneratedFolder}/.");
            return;
        }
        var text = File.Exists(file) ? File.ReadAllText(file) : null;
        var changed = Set(text, kit.ToolPackage, Kit.ToolVersion, Kit.ToolCommand);
        if (changed == text) return;
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, changed);
        output.WriteLine($"da-sdk-gen generate: {Config.Normal(Path.GetRelativePath(config.Directory, file))}: {kit.ToolPackage} {Kit.ToolVersion}");
    }

    /// <summary>The manifest text with the package at the version (the other tools kept), LF line ends.</summary>
    internal static string Set(string? text, string package, string version, string command)
    {
        var root = (text == null ? null : JsonNode.Parse(text) as JsonObject) ?? new JsonObject { ["version"] = 1, ["isRoot"] = true };
        if (root["tools"] is not JsonObject tools) root["tools"] = tools = new JsonObject();
        var key = tools.Select(t => t.Key).FirstOrDefault(k => string.Equals(k, package, StringComparison.OrdinalIgnoreCase)) ?? package.ToLowerInvariant();
        var entry = tools[key] as JsonObject;
        if (entry?["version"]?.GetValue<string>() == version && entry["commands"] is JsonArray c && c.Count == 1 && c[0]?.GetValue<string>() == command)
            return text!;
        tools[key] = new JsonObject { ["version"] = version, ["commands"] = new JsonArray(command), ["rollForward"] = entry?["rollForward"]?.DeepClone() ?? false };
        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }).Replace("\r\n", "\n") + "\n";
    }
}
