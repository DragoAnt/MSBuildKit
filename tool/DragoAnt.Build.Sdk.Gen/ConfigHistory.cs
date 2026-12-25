using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Gen;

/// <summary>
/// The configuration's version (config-version, which generate writes) and every key that changed since an older one,
/// in one table: a change names the key and what to write instead, so an older configuration never meets a bare
/// "unknown key". A removed key is reported whatever the version; a key whose meaning changed, only for a
/// configuration written before the change (no config-version: version 1).
/// </summary>
internal static class ConfigHistory
{
    public const int Current = 4;

    public sealed record Change(int Since, string Key, bool Removed, string Hint, Func<string, string, bool> Applies);

    public static readonly IReadOnlyList<Change> Changes =
    [
        new(2, "package-id", true, "'package-id' is gone: the package id is <prefix>.Sdk; delete the line",
            (k, _) => k == "package-id"),
        new(3, "help-url", false, "help-url names the codes page a HelpLink opens (.../codes.html); for the root of the docs site write docs-url <url> instead, and help-url then defaults to its codes.html",
            (k, v) => k == "help-url" && !Regex.IsMatch(v, @"/[^/]*codes[^/]*$", RegexOptions.IgnoreCase)),
        new(4, "the tool's command", false, $"the tool's command is {Kit.ToolCommand} now, and a copy runs it through .config/dotnet-tools.json (dotnet tool run <command>): write that instead of sdkgen",
            (_, v) => Regex.IsMatch(v, @"\bsdkgen\b")),
    ];

    /// <summary>The removed key's line, or null.</summary>
    public static string? Removed(string key) => Changes.FirstOrDefault(c => c.Removed && c.Applies(key, ""))?.Hint;

    /// <summary>The lines of a configuration of the given version that a later change concerns.</summary>
    public static IEnumerable<string> Changed(int version, IEnumerable<(string Key, string Value, int Line)> lines) =>
        from l in lines
        from c in Changes
        where !c.Removed && c.Since > version && c.Applies(l.Key, l.Value)
        select $"line {l.Line}: {c.Key} changed in config-version {c.Since} (this file is {version}): {c.Hint}";

    /// <summary>Sets the configuration's config-version line to the current version (appended when absent); its comment stays.</summary>
    public static bool Write(Config config)
    {
        var text = File.ReadAllText(config.File);
        var at = config.Lines.FirstOrDefault(l => l.Key == "config-version").Line;
        string now;
        if (at == 0) now = text + (text.Length == 0 || text.EndsWith('\n') ? "" : "\n") + config.Spell("config-version", $"{Current}") + "\n";
        else
        {
            var lines = text.Split('\n');
            lines[at - 1] = new Regex(@"(config-version\D*)\d+").Replace(lines[at - 1], m => m.Groups[1].Value + Current, 1);
            now = string.Join('\n', lines);
        }
        if (now == text) return false;
        File.WriteAllText(config.File, now);
        return true;
    }
}
