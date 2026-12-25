using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool;

/// <summary>
/// da-sdk docs: codes.md and properties.md of a copy, in its names, for the docs engine of the company (MkDocs, or a
/// Markdown viewer): every check of the SDK, of company/ and of its scripts, and every public property and item. A check's
/// heading is its code, so the engine's anchor is the code in lower case, where the HelpLinks of the SDK point.
/// </summary>
internal static class Docs
{
    public static int Run(string configPath, string? outDir, string? kitRoot, TextWriter output)
    {
        var config = Config.Load(configPath);
        var kit = Kit.Load(kitRoot);
        if (!File.Exists(Path.Combine(config.GeneratedPath, "Sdk.props"))) throw new ConfigException($"{Config.Normal(config.GeneratedPath)}: no generated copy; run da-sdk generate {configPath} first");
        var to = Path.GetFullPath(outDir ?? Path.Combine(config.Directory, "dist", "docs"));
        Directory.CreateDirectory(to);
        var writer = new DocsWriter(kit, config);
        foreach (var (name, text) in new[] { ("codes.md", writer.Codes()), ("properties.md", writer.Properties()) })
        {
            File.WriteAllText(Path.Combine(to, name), text.Replace("\r\n", "\n"));
            output.WriteLine($"da-sdk docs: {Config.Normal(Path.Combine(to, name))}");
        }
        return 0;
    }
}

internal sealed class DocsWriter(Kit kit, Config config)
{
    readonly string pp = config.PropertyPrefix, cp = config.CodePrefix;
    readonly Selection selection = Selection.Of(kit, config);
    readonly bool own = kit.IsOwn(config);
    readonly IReadOnlyDictionary<string, CompanyCheck> company = OwnChecks.Raised(config);
    readonly IReadOnlyList<(string Where, string Text)> generated = Layout.PackageFiles(config).Where(f => f.PackagePath.StartsWith("Sdk/", StringComparison.Ordinal) && Path.GetExtension(f.File) is ".props" or ".targets").Select(f => (f.PackagePath, File.ReadAllText(f.File))).ToList();

    public string Codes()
    {
        var raised = Inventory.Of(generated, pp, cp).Codes.Keys.ToHashSet(StringComparer.Ordinal);
        var checks = kit.Checks.All.Where(c => c.IsScript ? selection.Has("EF") : raised.Contains(cp + c.Code)).GroupBy(c => c.Code).Select(g => CheckOf(kit, config, g.Key)!).ToList();
        var families = kit.Checks.Families.Select(f => (Family: f, Checks: checks.Where(c => c.Family == f.Name).ToList())).Where(f => f.Checks.Count > 0).ToList();
        var others = company.Where(c => c.Key.StartsWith(cp, StringComparison.Ordinal) && !raised.Contains(c.Key)).ToList();
        var sb = new StringBuilder();
        sb.Append($"# Code reference\n\nEvery warning and error of {config.PackageId}, one section per code, written by the SDK generator from the source of each message. A message is one line: what is wrong, `Fix:` the change to make, `Or:` the alternatives, how to silence it, and the URL of its section here (`{pp}CodesHelpBaseUrl`).\n\n");
        sb.Append("| Family | Module | Codes |\n| --- | --- | --- |\n");
        foreach (var (f, list) in families) sb.Append($"| [{f.Name}](#{Anchor(f.Name)}) | {f.Module} | {string.Join(", ", list.Select(c => $"`{c.Code}`"))} |\n");
        if (others.Count > 0) sb.Append($"| [Company checks](#company-checks) | `company/` | {string.Join(", ", others.Select(c => $"`{c.Key[cp.Length..]}`"))} |\n");
        foreach (var (f, list) in families)
        {
            sb.Append($"\n## {f.Name}\n\n{Links(Checks.Names(f.Intro, kit, config))}\n");
            foreach (var c in list)
            {
                sb.Append($"\n### {cp}{c.Code}\n\n**{Links(Checks.Names(c.Title, kit, config))}**\n\n`{cp}{c.Code}` ({(c.IsScript ? "error of the EF scripts" : c.Severity)}) — {Links(Checks.Names(c.When.TrimEnd('.'), kit, config))}.\n\n");
                sb.Append($"**Message:** {Md(Values(Checks.Names(c.Text, kit, config)))}\n\n**Fix:** {Fix(Checks.Names(c.Fix, kit, config))}\n\n");
                foreach (var o in c.Or) sb.Append($"**Or:** {Fix(Checks.Names(o, kit, config))}\n\n");
                sb.Append(c.Silence switch
                {
                    "nowarn" => $"**Silence:** `<NoWarn>$(NoWarn);{cp}{c.Code}</NoWarn>` in the csproj or `Directory.Build.props`.\n",
                    "none" => "It cannot be switched off.\n",
                    _ => $"**Skip:** `<{pp}SkipErrors>$({pp}SkipErrors);{cp}{c.Code}</{pp}SkipErrors>` in the csproj or `Directory.Build.props`.\n",
                });
            }
        }
        if (others.Count == 0) return sb.ToString();
        sb.Append("\n## Company checks\n\nThe checks of `company/`, from the message and the comment above each.\n");
        foreach (var (code, c) in others)
        {
            // A company file may link its code as it is written; the heading's anchor is lower case.
            sb.Append($"\n### {code}\n\n<a id=\"{code}\"></a>`{code}` ({c.Kind}) — {Md(c.When.Length > 0 ? c.When.TrimEnd('.') : "see the message")}.\n");
            var parts = Regex.Split(Values(Regex.Replace(c.Text.Replace("%0A", " "), @"\s*Docs: \S+$", "")), @"\s*(?<k>\bFix|\bOr|\bSilence|\bSkip): ").ToList();
            sb.Append($"\n**Message:** {Md(CannotOff(parts[0], out var cannot))}\n");
            for (var i = 1; i + 1 < parts.Count; i += 2)
            {
                sb.Append($"\n**{parts[i]}:** {Fix(CannotOff(parts[i + 1], out var here))}\n");
                cannot |= here;
            }
            if (cannot) sb.Append("\nIt cannot be switched off.\n");
            sb.Append($"\n**Defined in:** `{c.File}`\n");
        }
        return sb.ToString();
    }

    static string CannotOff(string text, out bool cannot)
    {
        const string said = "Cannot be switched off.";
        cannot = text.Contains(said, StringComparison.Ordinal);
        return text.Replace(said, "").Trim();
    }

    /// <summary>The variant of a check this copy has (the configuration picks it), else its only one.</summary>
    internal static Check? CheckOf(Kit kit, Config config, string bare)
    {
        var all = kit.Checks.All.Where(c => c.Code == bare).ToList();
        var want = bare switch { "TEST013" => config.TestsCsprojSwitch, _ => null };
        return all.FirstOrDefault(c => c.Variant == want) ?? all.FirstOrDefault();
    }

    public string Properties()
    {
        var rows = Rows();
        var features = Features();
        string[] values = File.Exists(config.Values) && !own ? [File.ReadAllText(config.Values)] : [];
        var inventory = Inventory.Of(generated, pp, cp);
        var sb = new StringBuilder();
        sb.Append($"# Properties and items\n\nEvery public property and item of {config.PackageId}, written by the SDK generator. **set**: a value a repository may set, above the `Sdk.props` import unless the row says otherwise. **out**: a value the SDK computes, to read. A module's feature is named where the property belongs to one.\n");
        var all = inventory.Properties.Select(p => (Name: p.Key, Where: p.Value, Item: false)).Concat(inventory.Items.Select(p => (Name: p.Key, Where: p.Value, Item: true)))
            .Select(p => (p.Name, p.Item, Module: Regex.Match(p.Where, @"^Sdk/[^/]+\.(?<m>[A-Za-z0-9]+)/") is { Success: true } m ? m.Groups["m"].Value : "Core")).ToList();
        foreach (var module in selection.Kept.Select(m => m.Name))
        {
            var mine = all.Where(p => p.Module == module).OrderBy(p => p.Name, StringComparer.Ordinal).ToList();
            if (mine.Count == 0) continue;
            sb.Append($"\n## {module}\n\n| Name | Kind | Default | Feature | Meaning |\n| --- | --- | --- | --- | --- |\n");
            foreach (var (name, item, _) in mine)
            {
                var row = rows.GetValueOrDefault(name);
                // The company's default comes before the kit's.
                var ours = Default(values, name);
                var value = Default(generated.Select(f => f.Text), name);
                sb.Append($"| <a id=\"{name}\"></a>`{name}` | {row.Kind ?? (value != null ? "set" : item ? "item" : "")} | {(ours != null ? Cell(ours) : row.Default is { Length: > 0 } d ? Links(d) : Cell(value))} | {features.GetValueOrDefault(name, "")} | {Links(row.Meaning ?? "")} |\n");
            }
        }
        foreach (var file in CustomFiles.Files(config))
        {
            var text = File.ReadAllText(config.FullPath(file));
            var bare = Inventory.StripComments(text);
            // A name a company file only refuses (an item that lists it) is no property of the SDK.
            var names = Regex.Matches(bare, $@"<({Regex.Escape(pp)}[A-Za-z0-9_]+)[\s>/]|[$@]\(({Regex.Escape(pp)}[A-Za-z0-9_]+)").Select(m => m.Groups[1].Value + m.Groups[2].Value).Distinct()
                .Where(n => all.All(p => p.Name != n) && !Regex.IsMatch(bare, $@"\bInclude=""{Regex.Escape(n)}""")).Order(StringComparer.Ordinal).ToList();
            foreach (var n in names) all.Add((n, false, file));
            if (names.Count == 0) continue;
            sb.Append($"\n## {file}\n\n| Name | Default | Meaning |\n| --- | --- | --- |\n");
            foreach (var n in names)
            {
                var doc = Regex.Match(text, $@"<!--\s*(?:doc:\s*)?(?<d>(?:(?!-->).)*?)\s*-->\s*<{Regex.Escape(n)}[\s>]", RegexOptions.Singleline).Groups["d"].Value;
                sb.Append($"| <a id=\"{n}\"></a>`{n}` | {Cell(Default([text], n))} | {Md(Regex.Replace(doc, @"\s+", " ")).Replace("|", "&#124;")} |\n");
            }
        }
        return sb.ToString();
    }

    static string Cell(string? value) => value == null ? "" : value.Length == 0 ? "empty" : $"`{value.Replace("|", "\\|")}`";

    static string? Default(IEnumerable<string> texts, string name)
    {
        var line = new Regex($@"<{Regex.Escape(name)}\s+Condition=""'\$\({Regex.Escape(name)}\)'\s*==\s*''[^""]*""\s*>([^<]*)</");
        return texts.Select(t => line.Match(t)).FirstOrDefault(m => m.Success) is { } m ? WebUtility.HtmlDecode(m.Groups[1].Value) : null;
    }

    /// <summary>The kit's own reference, docs/reference/properties.md, by the copy's names: kind, default and meaning.</summary>
    Dictionary<string, (string? Kind, string? Default, string? Meaning)> Rows()
    {
        var rows = new Dictionary<string, (string?, string?, string?)>(StringComparer.Ordinal);
        foreach (var line in Sub(File.ReadAllText(Path.Combine(kit.Root, "docs", "reference", "properties.md"))).Split('\n').Where(l => l.StartsWith("| `", StringComparison.Ordinal)))
        {
            // A pipe inside inline code stays in its cell.
            var cells = Regex.Matches(line.Trim().Trim('|') + "|", @"((?:`[^`]*`|[^|`])*)\|").Select(m => m.Groups[1].Value.Trim()).ToList();
            if (cells.Count < 4) continue;
            foreach (Match n in Regex.Matches(cells[0], "`([^`]+)`")) rows.TryAdd(n.Groups[1].Value, (cells[1], cells[2], cells[3]));
        }
        return rows;
    }

    /// <summary>The kit's text in the copy's names; in a copy, a sentence that still names the kit is dropped.</summary>
    string Sub(string md)
    {
        md = md.Replace("\r\n", "\n");
        if (own) return md;
        var k = kit.OwnConfig;
        md = Regex.Replace(md, @"\s*\((formerly|was|before 11)[^)]*\)", "");
        if (config.LocalFolder != ".msbuild") md = md.Replace(".msbuild/", config.LocalFolder + "/").Replace("`.msbuild`", $"`{config.LocalFolder}`");
        md = md.Replace(k.PackageId, config.PackageId).Replace(k.Prefix, config.Prefix).Replace(k.PropertyPrefix, pp);
        md = Regex.Replace(md, Regex.Escape(k.CodePrefix) + "(?=[A-Z]+[0-9]{3})", cp);
        md = Regex.Replace(md, Regex.Escape(k.CodePrefix.ToLowerInvariant()) + "(?=[a-z]+[0-9]{3})", cp.ToLowerInvariant());
        md = Generator.RenameWhole(md, config.Renames.Select(r => (pp + r.Name, r.NewName)));
        var names = kit.OwnNames().Append("tools/").ToList();
        bool HasKit(string s) => names.Any(n => s.Contains(n, StringComparison.OrdinalIgnoreCase));
        return string.Join("\n", md.Split('\n').Select(l => !HasKit(l) ? l : l.StartsWith('|') ? "" : string.Join(" ", Regex.Split(l, @"(?<=[.!?])\s+").Where(s => !HasKit(s)))));
    }

    /// <summary>The kit's links lead to pages of its own docs, which a copy does not have but for these two.</summary>
    string Links(string md) => own ? md : Regex.Replace(md, @"\[([^\]]+)\]\(([^)\s]+)\)", m =>
        m.Groups[2].Value.StartsWith("http", StringComparison.Ordinal) || m.Groups[2].Value.StartsWith('#') ? m.Value
        : Regex.Match(m.Groups[2].Value, @"(?:^|/)(properties|codes)\.md(#.*)?$") is { Success: true } page ? $"[{m.Groups[1].Value}](./{page.Groups[1].Value}.md{page.Groups[2].Value})" : m.Groups[1].Value);

    /// <summary>The feature of the kit whose text sets a property first, by the copy's name of it.</summary>
    Dictionary<string, string> Features()
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        var bySymbol = kit.Features.ToDictionary(f => f.Symbol, f => f.Name[(f.Name.IndexOf('.') + 1)..]);
        foreach (var file in Directory.EnumerateFiles(kit.Source, "*.*", SearchOption.AllDirectories).Where(f => Path.GetExtension(f) is ".props" or ".targets").Order(StringComparer.Ordinal))
        {
            var open = new Stack<string?>();
            foreach (var line in File.ReadLines(file))
            {
                if (Regex.Match(line, @"<!--#if\s*\((?<e>[^)]*)\)") is { Success: true } c) open.Push(bySymbol.GetValueOrDefault(c.Groups["e"].Value));
                else if (line.Contains("<!--#endif", StringComparison.Ordinal) && open.Count > 0) open.Pop();
                else foreach (Match m in Regex.Matches(line, Regex.Escape("<" + Kit.P) + "([A-Za-z0-9_]+)[ >]")) result.TryAdd(Generator.CopyName(config, m.Groups[1].Value), open.FirstOrDefault(f => f != null) ?? "");
            }
        }
        return result;
    }

    /// <summary>The MSBuild values of a message, as the reader sees them: the project, an id, a value.</summary>
    static string Values(string text)
    {
        text = text.Replace("%24", "$").Replace("$(MSBuildProjectFile)", "the csproj").Replace("$(MSBuildProjectName)", "<project>");
        text = Regex.Replace(text, @"[@%]\([A-Za-z_][^)]*?(?:->'[^']*'(?:, '[^']*')?)?\)", "<id>");
        text = Regex.Replace(text, @"\$\(_[A-Za-z0-9_]+\)", "<value>");
        return Regex.Replace(text, @"(?<!\$\(NoWarn\);)(?<![`<>])\$\((?!NoWarn\)|WarningsAsErrors\)|CI\)|MSBuildThisFileDirectory\))[A-Za-z_][A-Za-z0-9_.]*(?:\([^)]*\))?\)", "<value>");
    }

    /// <summary>A fix with its XML elements and its git, dotnet and pwsh command lines in code spans.</summary>
    static string Fix(string text)
    {
        text = text.Trim().Replace("%24", "$");
        text = Regex.Replace(text, @"(?<!`)(<(?<n>[A-Za-z_][A-Za-z0-9_.]*)[^<>]*>[^<>]*</\k<n>>|<[A-Za-z_][A-Za-z0-9_.]*[^<>]*/>)", "`$1`");
        text = Regex.Replace(text, @"(?<![`\w])((?:git|dotnet|pwsh) [^;,`]+?)(?=$|;| or | \(|, |\.\s*$)", "`$1`");
        text = Values(text);
        return Md(char.ToUpperInvariant(text[0]) + text[1..] + (".!?`)".Contains(text[^1]) ? "" : "."));
    }

    /// <summary>Text as Markdown: outside code spans nothing reads as HTML or emphasis.</summary>
    static string Md(string text) => string.Concat(Regex.Split(text, "(`[^`]*`)").Select(p => p.StartsWith('`') ? p : p.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("*", "&#42;").Replace("[", "&#91;")));

    public static string Anchor(string heading) => Regex.Replace(Regex.Replace(heading.ToLowerInvariant(), "[`*_]", ""), "[^a-z0-9 -]", "").Trim().Replace(' ', '-');
}
