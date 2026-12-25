using System.Diagnostics;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Gen;

internal sealed record ModuleInfo(string Name, string Kind, string Doc, bool ImportsProps, bool ImportsTargets);

internal sealed record FeatureInfo(string Name, string Doc, IReadOnlyList<string>? Files = null)
{
    public string Module => Name[..Name.IndexOf('.')];
    public string Symbol => "Feature_" + Name.Replace('.', '_');
}

/// <summary>
/// The kit a copy is generated from: a checkout (or the copy shipped inside the tool) with kit/ (the template,
/// its names written as markers), kit/kit.modules, kit/kit.renames, tools/kit-names, LICENSE and sdk.conf.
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
    public required IReadOnlyList<(string Old, string New)> Renames { get; init; }
    /// <summary>The part switches of the releases before modules: part, the module that replaced it (or null), why.</summary>
    public required IReadOnlyList<(string Part, string? Module, string Why)> OldParts { get; init; }
    public required string RetiredPropertyPrefix { get; init; }
    public required string RetiredCodePrefix { get; init; }
    /// <summary>The kit's own configuration (sdk.conf): its names, which no other copy may carry.</summary>
    public required Config OwnConfig { get; init; }
    /// <summary>kit/kit.checks: every check's message, docs and catalog entry.</summary>
    public required Checks Checks { get; init; }
    public required string Describe { get; init; }
    public required string Commit { get; init; }
    public required string Version { get; init; }
    public required bool Dirty { get; init; }

    public static string ToolVersion =>
        typeof(Kit).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion.Split('+')[0] ?? "0.0.0";

    /// <summary>A released tool: its version names a release, not a local build (0.0.0-local, -dev, -local).</summary>
    public static bool ToolIsRelease => !ToolVersion.StartsWith("0.0.0", StringComparison.Ordinal) && !ToolVersion.Contains("-local") && !ToolVersion.Contains("-dev");

    /// <summary>
    /// The running tool's content: SHA-256 over its assemblies and .json files and the kit inside it (kitroot/), by
    /// relative path, so every install of one package has the same value whatever the OS.
    /// </summary>
    public static string ToolHash => toolHash.Value;

    static readonly Lazy<string> toolHash = new(() =>
    {
        var dir = AppContext.BaseDirectory;
        var kitroot = Path.Combine(dir, "kitroot");
        var files = Directory.EnumerateFiles(dir, "*.dll").Concat(Directory.EnumerateFiles(dir, "*.json"))
            .Concat(Directory.Exists(kitroot) ? Directory.EnumerateFiles(kitroot, "*", SearchOption.AllDirectories) : [])
            .Select(f => (Rel: Config.Normal(Path.GetRelativePath(dir, f)), Full: f)).OrderBy(x => x.Rel, StringComparer.Ordinal);
        using var sha = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        foreach (var (rel, full) in files)
        {
            sha.AppendData(System.Text.Encoding.UTF8.GetBytes(rel + "\n"));
            sha.AppendData(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(full)));
        }
        return Convert.ToHexStringLower(sha.GetHashAndReset());
    });

    public static Kit Load(string? root)
    {
        root ??= Path.Combine(AppContext.BaseDirectory, "kitroot");
        root = Path.GetFullPath(root);
        foreach (var need in new[] { "kit/kit.modules", "kit/kit.renames", "kit/kit.oldparts", "kit/kit.checks", "tools/kit-names", "LICENSE", "sdk.conf" })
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

        var renames = File.ReadAllLines(Path.Combine(root, "kit/kit.renames"))
            .Select(l => Regex.Replace(l, "#.*$", "").Trim()).Where(l => l.Length > 0)
            .Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Select(p => (p[0], p[1])).ToList();

        var oldParts = File.ReadAllLines(Path.Combine(root, "kit/kit.oldparts"))
            .Select(l => Regex.Replace(l, "#.*$", "").Trim()).Where(l => l.Length > 0)
            .Select(l => l.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries))
            .Select(p => (p[0], p[1] == "-" ? null : p[1], p.Length > 2 ? p[2] : "")).ToList();

        var names = File.ReadAllLines(Path.Combine(root, "tools/kit-names"))
            .Select(l => Regex.Match(l, "^([a-z_]+)=(.*)$")).Where(m => m.Success)
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value.Trim());

        var (describe, commit, version, dirty) = SourceOf(root);
        return new Kit
        {
            Root = root, Modules = modules, Features = features, Renames = renames, OldParts = oldParts,
            RetiredPropertyPrefix = names["retired_property_prefix"], RetiredCodePrefix = names["retired_code_prefix"],
            OwnConfig = Config.Load(Path.Combine(root, "sdk.conf"), checkFiles: false),
            Checks = Checks.Load(Path.Combine(root, "kit", "kit.checks")),
            Describe = describe, Commit = commit, Version = version, Dirty = dirty,
        };
    }

    /// <summary>Where the kit came from: git for a checkout, source.txt for the copy inside the tool.</summary>
    static (string Describe, string Commit, string Version, bool Dirty) SourceOf(string root)
    {
        var stored = Path.Combine(root, "source.txt");
        if (File.Exists(stored))
        {
            var kv = File.ReadAllLines(stored).Select(l => l.Split('=', 2)).Where(p => p.Length == 2).ToDictionary(p => p[0], p => p[1]);
            return (kv.GetValueOrDefault("describe", "unknown"), kv.GetValueOrDefault("commit", "unknown"), kv.GetValueOrDefault("version", "unknown"), false);
        }
        var commit = Git(root, "rev-parse HEAD") ?? "unknown";
        var describe = Git(root, "describe --tags --always") ?? "unknown";
        var version = Git(root, "describe --tags --abbrev=0")?.TrimStart('v') ?? "unknown";
        var status = Git(root, "status --porcelain -- kit tools/kit-names LICENSE");
        return (describe, commit, version, !string.IsNullOrEmpty(status));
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
        var names = new List<string> { OwnConfig.Prefix.Split('.')[0], OwnConfig.PackageUrl.TrimEnd('/').Split('/')[^1] };
        names.Add(OwnConfig.PropertyPrefix.TrimEnd('_'));
        names.Add(OwnConfig.CodePrefix);
        names.Add(RetiredPropertyPrefix.TrimEnd('_'));
        names.Add(RetiredCodePrefix);
        names.Add(ToolCommand);
        return names.Select(n => n.ToLowerInvariant()).Distinct().ToList();
    }

    /// <summary>The tool's own package id, the one name of the kit a copy's repository holds (its tool manifest).</summary>
    public string ToolPackage => OwnConfig.PackageId + ".Gen";

    /// <summary>The tool's command (the .NET tool convention: kebab-case); a copy names it only through its tool manifest.</summary>
    public const string ToolCommand = "da-sdk-gen";

    /// <summary>Words no copy may carry outside its tool manifest: the command's first part, too short to find as a substring.</summary>
    public static readonly IReadOnlyList<string> OwnWords = [ToolCommand.Split('-')[0]];

    /// <summary>The part of the command a copy's scripts find it by in the tool manifest, without spelling the kit's word.</summary>
    public static string ToolCommandSuffix => ToolCommand[(ToolCommand.IndexOf('-') + 1)..];

    public bool IsOwn(Config config) =>
        config.Prefix == OwnConfig.Prefix && config.PropertyPrefix == OwnConfig.PropertyPrefix && config.CodePrefix == OwnConfig.CodePrefix;
}
