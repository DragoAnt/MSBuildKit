using System.Net;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Gen;

/// <summary>An Error or Warning of a company file: its kind, file, message and the doc comment right above it.</summary>
internal sealed record CompanyCheck(string Kind, string File, string Text, string Doc);

/// <summary>
/// own-check: a check of the kit the company raises itself, with its own text, severity or condition. The kit's Error or
/// Warning of that code leaves the copy, and so does a target that holds nothing but such checks, so a company file may
/// define a target of that name. A check never disappears in silence: a code the copy does not raise, and one no company
/// file raises, stops the run.
/// </summary>
internal static class OwnChecks
{
    static readonly Regex Element = new(@"[ \t]*<(?<k>Error|Warning)\b(?<a>(?:[^""/>]|""[^""]*"")*)/>[ \t]*\r?\n?", RegexOptions.Singleline);
    static readonly Regex Target = new(@"(?:[ \t]*<!--(?:(?!-->).)*-->[ \t]*\r?\n)?[ \t]*<Target\b(?<a>(?:[^"">]|""[^""]*"")*)(?<!/)>(?<body>.*?)</Target>[ \t]*\r?\n?", RegexOptions.Singleline);

    /// <summary>The guards whose names come from the configuration, which gives them a text and a code of the company's too.</summary>
    static readonly string[] Configured = ["CORE005", "CORE006", "CORE007"];

    public static void Apply(Kit kit, Config config, string sdk)
    {
        if (config.OwnChecks.Count == 0) return;
        var cp = config.CodePrefix;
        var problems = new List<string>();
        var raised = Raised(config);
        foreach (var (code, own) in config.OwnChecks)
        {
            var check = kit.Checks.All.FirstOrDefault(k => k.Code == code);
            if (check == null) problems.Add($"own-check {cp}{code}: the kit has no such check");
            else if (check.IsScript) problems.Add($"own-check {cp}{code}: a script of the SDK reports it, not a target, so a company file cannot take it over");
            else if (Configured.Contains(code)) problems.Add($"own-check {cp}{code}: the configuration lists what it refuses and can give it a code and a text (retired, retired-text, retired-folder, old-part-switches); change those lines instead");
            else if (own != code && !config.OwnChecks.ContainsKey(own) && kit.Checks.All.Any(k => k.Code == own)) problems.Add($"own-check {cp}{code} as {cp}{own}: {cp}{own} is another check of this SDK; choose a code of your own");
            else if (!raised.ContainsKey(cp + own))
                problems.Add($"own-check {cp}{code}: no company file raises {(own == code ? "it" : cp + own)} (an Error or Warning with Code=\"{cp}{own}\"), so the check would be gone; write it or delete the line");
        }
        if (problems.Count > 0) throw new ConfigException(string.Join(Environment.NewLine, problems));

        string? CodeOf(Match m) => Regex.Match(m.Groups["a"].Value, @"\bCode=""" + Regex.Escape(cp) + @"(?<c>[A-Z]+[0-9]{3})""") is { Success: true } c ? c.Groups["c"].Value : null;
        bool Own(Match m) => CodeOf(m) is { } c && config.OwnChecks.ContainsKey(c);
        var found = new HashSet<string>(StringComparer.Ordinal);
        var files = Directory.EnumerateFiles(sdk, "*", SearchOption.AllDirectories).Where(f => Path.GetExtension(f) is ".props" or ".targets").ToDictionary(f => f, File.ReadAllText);
        foreach (var file in files.Keys.ToList())
        {
            var text = files[file];
            var now = Target.Replace(text, t =>
            {
                var checks = Element.Matches(t.Value).ToList();
                if (checks.Count == 0 || !checks.All(Own) || !OnlyChecks(t, files.Values)) return t.Value;
                foreach (var c in checks) found.Add(CodeOf(c)!);
                return "";
            });
            now = Element.Replace(now, m =>
            {
                if (!Own(m)) return m.Value;
                found.Add(CodeOf(m)!);
                return "";
            });
            // A comment that names a check the company raises under a code of its own names that code.
            foreach (var (code, own) in config.OwnChecks.Where(c => c.Key != c.Value)) now = Regex.Replace(now, $@"\b{Regex.Escape(cp + code)}\b", cp + own);
            if (now == text) continue;
            File.WriteAllText(file, files[file] = now);
        }
        var absent = config.OwnChecks.Keys.Where(c => !found.Contains(c)).ToList();
        if (absent.Count > 0)
            throw new ConfigException(string.Join(Environment.NewLine, absent.Select(c => $"own-check {cp}{c}: this copy does not raise it (its module or feature is out); delete the line")));
    }

    /// <summary>
    /// True when the SDK loses nothing but the checks with the target: it runs no task that acts, no other target depends
    /// on it, no other target reads what only this one sets, and the generator writes nothing into it later.
    /// </summary>
    static bool OnlyChecks(Match target, IEnumerable<string> files)
    {
        if (target.Value.Contains("<!-- generator:", StringComparison.Ordinal)) return false;
        var body = Inventory.StripComments(target.Groups["body"].Value);
        var outsideGroups = Regex.Replace(body, @"<(PropertyGroup|ItemGroup)\b.*?</\1>", "", RegexOptions.Singleline);
        if (Regex.Matches(outsideGroups, @"<([A-Za-z]+)").Any(m => m.Groups[1].Value is not ("Error" or "Warning" or "XmlPeek" or "Output"))) return false;
        var name = Regex.Match(target.Groups["a"].Value, @"\bName=""([^""]+)""").Groups[1].Value;
        var set = Inventory.Sets(target.Value).Select(s => s.Name).Distinct().ToList();
        var rest = files.Select(f => Inventory.StripComments(f.Replace(target.Value, ""))).ToList();
        return !rest.Any(f => Regex.IsMatch(f, $@"\b(DependsOnTargets|Targets)=""[^""]*(?<![A-Za-z0-9_]){Regex.Escape(name)}(?![A-Za-z0-9_])"))
            && !rest.SelectMany(f => Regex.Matches(f, @"<Target\b.*?</Target>", RegexOptions.Singleline)).Any(t => set.Any(n => ReadsFirst(t.Value, n)));
    }

    /// <summary>True when a target reads a name before it sets it itself, so the value comes from another target.</summary>
    static bool ReadsFirst(string target, string name)
    {
        var read = Regex.Match(target, $@"[$@%]\({Regex.Escape(name)}(?![A-Za-z0-9_])");
        if (!read.Success) return false;
        var write = Regex.Match(target, $@"<{Regex.Escape(name)}(?![A-Za-z0-9_])|\b(PropertyName|ItemName)=""{Regex.Escape(name)}""");
        return !write.Success || read.Index < write.Index;
    }

    /// <summary>Every code an Error or Warning of the company's own MSBuild files raises, comments aside.</summary>
    public static IReadOnlyDictionary<string, CompanyCheck> Raised(Config config)
    {
        var result = new SortedDictionary<string, CompanyCheck>(StringComparer.Ordinal);
        foreach (var file in CustomFiles.Files(config, []).Concat(config.Resources.Select(Config.Normal)).Where(f => Path.GetExtension(f) is ".props" or ".targets").Distinct())
        {
            if (!File.Exists(config.FullPath(file))) continue;
            var text = File.ReadAllText(config.FullPath(file));
            foreach (Match m in Element.Matches(Inventory.StripComments(text)))
            {
                var code = Regex.Match(m.Groups["a"].Value, @"\bCode=""([^""]+)""");
                if (!code.Success) continue;
                var message = WebUtility.HtmlDecode(Regex.Match(m.Groups["a"].Value, @"\bText=""([^""]*)""").Groups[1].Value);
                // StripComments keeps every position, so the comment above is in the file's own text.
                var doc = Regex.Match(text[..(m.Index + m.Value.IndexOf('<'))], @"<!--\s*doc:\s*(?<d>(?:(?!-->).)*?)\s*-->\s*$", RegexOptions.Singleline);
                result.TryAdd(code.Groups[1].Value, new CompanyCheck(m.Groups["k"].Value, file, message, doc.Success ? Regex.Replace(doc.Groups["d"].Value, @"\s+", " ") : ""));
            }
        }
        return result;
    }
}
