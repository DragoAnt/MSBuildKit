using System.Diagnostics;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool;

internal sealed record ModuleInfo(string Name, string Kind, string Doc, bool ImportsProps, bool ImportsTargets);

internal sealed record FeatureInfo(string Name, string Doc, IReadOnlyList<string>? Files = null)
{
    public string Module => Name[..Name.IndexOf('.')];
    public string Symbol => "Feature_" + Name.Replace('.', '_');
}

/// <summary>
/// The kit a copy is generated from: a checkout (or the copy shipped inside the tool) with kit/ (the template,
/// its names written as markers), kit/kit.modules, tools/kit-names, LICENSE and sdk.yml.
/// </summary>
internal sealed class Kit
{
    /// <summary>The markers of the kit's source: the property prefix, the code prefix, its lower case, the prefix.</summary>
    public const string P = "__P__", C = "__C__", CLower = "__c__", N = "__N__";

    public static readonly string[] ValueMarkers = ["__MANUFACTURER__", "__FULL_MANUFACTURER__", "__LICENSE__", "__HELP_URL__", "__COPYRIGHT__", "__CI_HOST__", "__LOCAL_FOLDER__", "__DOCS_URL__"];

    public required string Root { get; init; }
    public string Source => Path.Combine(Root, "kit");
    public required IReadOnlyList<ModuleInfo> Modules { get; init; }
    public required IReadOnlyList<FeatureInfo> Features { get; init; }
    public required string RetiredPropertyPrefix { get; init; }
    public required string RetiredCodePrefix { get; init; }
    public required string Repository { get; init; }
    /// <summary>The kit's own configuration (sdk.yml): its names, which no other copy may carry.</summary>
    public required Config OwnConfig { get; init; }
    /// <summary>kit/kit.checks: every check's message and docs.</summary>
    public required Checks Checks { get; init; }
    /// <summary>The lock's record of the tool: its version, and the kit's commit where the version names no release or --kit another kit.</summary>
    public required string ToolStamp { get; init; }

    public static string ToolVersion =>
        typeof(Kit).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion.Split('+')[0] ?? "0.0.0";

    /// <summary>The kit checkout given, or the kit inside the tool.</summary>
    public static string RootOf(string? root) => Path.GetFullPath(root ?? Path.Combine(AppContext.BaseDirectory, "kitroot"));

    public static Kit Load(string? root)
    {
        var own = root == null;
        root = RootOf(root);
        foreach (var need in new[] { "kit/kit.modules", "kit/kit.checks", "tools/kit-names", "LICENSE", "sdk.yml" })
            if (!File.Exists(Path.Combine(root, need)))
                throw new ConfigException($"no kit at {root}: {need} is missing (--kit names a kit checkout)");

        var modules = new List<ModuleInfo>();
        var features = new List<FeatureInfo>();
        foreach (var raw in File.ReadAllLines(Path.Combine(root, "kit/kit.modules")))
        {
            var line = Regex.Replace(raw, "#.*$", "").Trim();
            if (line.Length == 0) continue;
            var p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p[0] == "feature") features.Add(new FeatureInfo(p[1], p[2], p.Skip(3).ToList()));
            else
                modules.Add(new ModuleInfo(p[0], p[1], p[2], p[3].Split('+').Contains("props"), p[3].Split('+').Contains("targets")));
        }

        var names = File.ReadAllLines(Path.Combine(root, "tools/kit-names"))
            .Select(l => Regex.Match(l, "^([a-z_]+)=(.*)$")).Where(m => m.Success)
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value.Trim());

        return new Kit
        {
            Root = root, Modules = modules, Features = features, 
            RetiredPropertyPrefix = names["retired_property_prefix"], RetiredCodePrefix = names["retired_code_prefix"],
            Repository = names["kit_repository"].Split('/')[^1],
            OwnConfig = Config.Load(Path.Combine(root, "sdk.yml"), checkFiles: false),
            Checks = Checks.Load(Path.Combine(root, "kit", "kit.checks")),
            ToolStamp = own && !ToolVersion.StartsWith("0.0.0", StringComparison.Ordinal) ? ToolVersion : $"{ToolVersion}+{CommitOf(root)}",
        };
    }

    /// <summary>The commit of a kit: git for a checkout, source.txt for the copy inside the tool.</summary>
    static string CommitOf(string root)
    {
        var stored = Path.Combine(root, "source.txt");
        if (File.Exists(stored)) return File.ReadAllText(stored).Trim();
        var dirty = !string.IsNullOrEmpty(Git(root, "status --porcelain -- kit tools/kit-names LICENSE"));
        return (Git(root, "rev-parse --short=12 HEAD") ?? "unknown") + (dirty ? ".dirty" : "");
    }

    internal static string? Git(string dir, string args)
    {
        try
        {
            var psi = new ProcessStartInfo("git", $"-C \"{dir}\" {args}")
            {
                RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
            };
            using var p = Process.Start(psi)!;
            var o = p.StandardOutput.ReadToEnd().Trim();
            p.StandardError.ReadToEnd();
            p.WaitForExit();
            return p.ExitCode == 0 ? o : null;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// The names no other copy may carry: the owner's (the first part of the kit's prefix; the rest, Build, is every SDK's
    /// word), the repository's, the property and code prefixes and the retired ones, and the tool's command.
    /// </summary>
    public IReadOnlyList<string> OwnNames()
    {
        var names = new List<string> { OwnConfig.Prefix.Split('.')[0], Repository };
        names.Add(OwnConfig.PropertyPrefix.TrimEnd('_'));
        names.Add(OwnConfig.CodePrefix);
        names.Add(RetiredPropertyPrefix.TrimEnd('_'));
        names.Add(RetiredCodePrefix);
        names.Add(ToolCommand);
        return names.Select(n => n.ToLowerInvariant()).Distinct().ToList();
    }

    /// <summary>The tool's own package id.</summary>
    public string ToolPackage => OwnConfig.PackageId + ".Tool";

    /// <summary>The tool's command.</summary>
    public const string ToolCommand = "da-sdk";

    public bool IsOwn(Config config) =>
        config.Prefix == OwnConfig.Prefix && config.PropertyPrefix == OwnConfig.PropertyPrefix && config.CodePrefix == OwnConfig.CodePrefix;
}
