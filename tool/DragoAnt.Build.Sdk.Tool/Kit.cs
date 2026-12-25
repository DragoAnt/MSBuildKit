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
/// The content a copy is generated from, a checkout or the package DragoAnt.Build.Sdk, which has the same layout: template/
/// (names written as markers, kit.modules, kit.checks, kit-names, tool-version), LICENSE, sdk.yml, migration.yml and docs/reference/properties.md.
/// </summary>
internal sealed class Kit
{
    /// <summary>The markers of the kit's source: the property prefix, the code prefix, its lower case, the prefix.</summary>
    public const string P = "__P__", C = "__C__", CLower = "__c__", N = "__N__";

    public static readonly string[] ValueMarkers = ["__HELP_URL__", "__LOCAL_FOLDER__", "__DOCS_URL__"];

    public required string Root { get; init; }
    public string Source => Path.Combine(Root, "template");
    public required IReadOnlyList<ModuleInfo> Modules { get; init; }
    public required IReadOnlyList<FeatureInfo> Features { get; init; }
    public required string RetiredPropertyPrefix { get; init; }
    public required string RetiredCodePrefix { get; init; }
    public required string Repository { get; init; }
    /// <summary>The kit's own configuration (sdk.yml): its names, which no other copy may carry.</summary>
    public required Config OwnConfig { get; init; }
    /// <summary>template/kit.checks: every check's message and docs.</summary>
    public required Checks Checks { get; init; }
    /// <summary>The lock's record of the content: the package version, or the commit of the checkout --kit names.</summary>
    public required string Stamp { get; init; }

    public static string ToolVersion =>
        typeof(Kit).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion.Split('+')[0] ?? "0.0.0";

    /// <summary>The content a configuration pins, or the checkout.</summary>
    public static Kit Of(string config, string? checkout) =>
        checkout != null ? OfCheckout(checkout) : OfPackage(Config.PinOf(config), Path.GetDirectoryName(Path.GetFullPath(config))!);

    public static Kit OfPackage(string version, string dir) => Read(Content.Restore(version, dir).Folder, $"{Content.Package} {version}", version);

    public static Kit OfCheckout(string root) => Read(Path.GetFullPath(root), root, "checkout+" + CommitOf(root));

    /// <summary>
    /// The one place that reads a content. It says which tool it needs, that version or any later one, so the adapter that
    /// brings the contents of an older major into the present form goes here, by <c>needs.Major</c>.
    /// </summary>
    static Kit Read(string root, string name, string stamp)
    {
        var file = Path.Combine(root, "template", "tool-version");
        var stated = File.Exists(file) ? File.ReadAllText(file).Trim() : "";
        if (!Regex.IsMatch(stated, @"^[0-9]+\.[0-9]+$")) throw new ConfigException($"{name} has no template/tool-version, one line such as 1.0: this tool reads no such content");
        var needs = Version.Parse(stated);
        if (needs > Version.Parse(ToolVersion.Split('-')[0]))
            throw new ConfigException($"{name} needs the tool {needs} or later, and this one is {ToolVersion}: dotnet tool update {ToolPackage.ToLowerInvariant()}");

        var modules = new List<ModuleInfo>();
        var features = new List<FeatureInfo>();
        foreach (var raw in File.ReadAllLines(Path.Combine(root, "template/kit.modules")))
        {
            var line = Regex.Replace(raw, "#.*$", "").Trim();
            if (line.Length == 0) continue;
            var p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (p[0] == "feature") features.Add(new FeatureInfo(p[1], p[2], p.Skip(3).ToList()));
            else
                modules.Add(new ModuleInfo(p[0], p[1], p[2], p[3].Split('+').Contains("props"), p[3].Split('+').Contains("targets")));
        }

        var names = File.ReadAllLines(Path.Combine(root, "template/kit-names"))
            .Select(l => Regex.Match(l, "^([a-z_]+)=(.*)$")).Where(m => m.Success)
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value.Trim());

        return new Kit
        {
            Root = root, Stamp = stamp, Modules = modules, Features = features,
            RetiredPropertyPrefix = names["retired_property_prefix"], RetiredCodePrefix = names["retired_code_prefix"],
            Repository = names["kit_repository"].Split('/')[^1],
            OwnConfig = Config.Load(Path.Combine(root, "sdk.yml"), checkFiles: false),
            Checks = Checks.Load(Path.Combine(root, "template", "kit.checks")),
        };
    }

    /// <summary>The commit of a checkout.</summary>
    static string CommitOf(string root)
    {
        var dirty = !string.IsNullOrEmpty(Git(root, "status --porcelain -- template LICENSE docs/reference/properties.md"));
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
    public const string ToolPackage = Content.Package + ".Tool";

    /// <summary>The tool's command.</summary>
    public const string ToolCommand = "da-sdk";

    public bool IsOwn(Config config) =>
        config.Prefix == OwnConfig.Prefix && config.PropertyPrefix == OwnConfig.PropertyPrefix && config.CodePrefix == OwnConfig.CodePrefix;
}
