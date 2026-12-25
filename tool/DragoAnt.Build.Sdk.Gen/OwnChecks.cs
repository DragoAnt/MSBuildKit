using System.Net;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Gen;

/// <summary>An Error or Warning of a company file: its kind, file, message and the doc comment right above it.</summary>
internal sealed record CompanyCheck(string Kind, string File, string Text, string Doc);

/// <summary>
/// A check a company file raises: an Error or Warning with a code of the kit replaces the kit's check of that code, with
/// the company's own text, severity and condition. The kit's Error or Warning leaves the copy, and so does a target that
/// holds nothing but such checks, so a company file may define a target of that name.
/// </summary>
internal static class OwnChecks
{
    static readonly Regex Element = new(@"[ \t]*<(?<k>Error|Warning)\b(?<a>(?:[^""/>]|""[^""]*"")*)/>[ \t]*\r?\n?", RegexOptions.Singleline);
    static readonly Regex Target = new(@"(?:[ \t]*<!--(?:(?!-->).)*-->[ \t]*\r?\n)?[ \t]*<Target\b(?<a>(?:[^"">]|""[^""]*"")*)(?<!/)>(?<body>.*?)</Target>[ \t]*\r?\n?", RegexOptions.Singleline);

    /// <summary>The guards whose names come from the configuration: a company file that raises their code adds to them.</summary>
    static readonly string[] Configured = ["CORE005", "CORE006", "CORE007"];

    public static void Apply(Kit kit, Config config, string sdk)
    {
        var taken = Taken(kit, config);
        if (taken.Count == 0) return;
        var cp = config.CodePrefix;

        string? CodeOf(Match m) => Regex.Match(m.Groups["a"].Value, @"\bCode=""" + Regex.Escape(cp) + @"(?<c>[A-Z]+[0-9]{3})""") is { Success: true } c ? c.Groups["c"].Value : null;
        bool Own(Match m) => CodeOf(m) is { } c && taken.Contains(c);
        var files = Directory.EnumerateFiles(sdk, "*", SearchOption.AllDirectories).Where(f => Path.GetExtension(f) is ".props" or ".targets").ToDictionary(f => f, File.ReadAllText);
        foreach (var file in files.Keys.ToList())
        {
            var text = files[file];
            var now = Target.Replace(text, t => Element.Matches(t.Value) is { Count: > 0 } checks && checks.All(Own) && OnlyChecks(t, files.Values) ? "" : t.Value);
            now = Element.Replace(now, m => Own(m) ? "" : m.Value);
            if (now == text) continue;
            File.WriteAllText(file, files[file] = now);
        }
    }

    /// <summary>The kit's codes, without the prefix, that a company file raises. An EF script raises its own codes, not a target.</summary>
    public static IReadOnlySet<string> Taken(Kit kit, Config config)
    {
        var raised = Raised(config);
        return kit.Checks.All.Where(c => !c.IsScript && !Configured.Contains(c.Code) && raised.ContainsKey(config.CodePrefix + c.Code)).Select(c => c.Code).ToHashSet(StringComparer.Ordinal);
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
