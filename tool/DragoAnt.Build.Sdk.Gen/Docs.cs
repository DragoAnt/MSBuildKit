using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Gen;

/// <summary>
/// da-sdk-gen docs: a static site of a generated copy (gen/ beside the configuration), in the copy's names: its modules and
/// features, every public property and item (default, module, feature), every check code (message, cause, fix), the
/// company's custom files and its own Markdown pages. Plain HTML with relative links, served as is by GitLab Pages or
/// GitHub Pages. A code's HelpLink lands on codes.html#&lt;code&gt; when help-url names that page.
/// </summary>
internal static class Docs
{
    sealed record Row(string Section, string Kind, string Default, string Meaning);

    public static int Run(string? configPath, string? outDir, string? kitRoot, TextWriter output, TextWriter error, string? codesMd = null)
    {
        if (configPath == null) throw new ConfigException("da-sdk-gen docs: name one configuration file (see da-sdk-gen --help)");
        var config = Config.Load(configPath);
        var kit = Kit.Load(kitRoot);
        var selection = Selection.Of(kit, config);
        if (codesMd != null)
        {
            File.WriteAllText(codesMd, DocsCodes.Page(kit, config).Replace("\r\n", "\n"));
            output.WriteLine($"da-sdk-gen docs: {Config.Normal(Path.GetFullPath(codesMd))}");
            return 0;
        }
        var gen = config.GeneratedPath;
        if (!File.Exists(Path.Combine(gen, "Sdk.props"))) throw new ConfigException($"{Config.Normal(gen)}: no generated copy; run da-sdk-gen generate {configPath} first");
        var site = Path.GetFullPath(outDir ?? Path.Combine(config.Directory, "site"));
        if (Directory.Exists(site)) Directory.Delete(site, true);
        Directory.CreateDirectory(site);
        var own = kit.IsOwn(config);
        var view = Layout.View(config, gen);
        List<string> problems;
        Writer docs;
        try
        {
            var changes = Path.Combine(gen, Upgrade.ChangesFile);
            docs = new Docs.Writer(kit, config, selection, Path.Combine(view, "Sdk"), own) { Changes = File.Exists(changes) ? File.ReadAllText(changes) : null };
            foreach (var (name, html) in docs.Pages()) WriteFile(site, name, html);
            problems = Check(kit, config, own, site, docs);
        }
        finally
        {
            Directory.Delete(view, true);
        }
        if (problems.Count > 0) throw new CannotException("the docs site:\n  " + string.Join("\n  ", problems));
        if (config.HelpUrl.Length > 0 && !config.HelpUrl.EndsWith("codes.html", StringComparison.Ordinal))
            error.WriteLine($"da-sdk-gen docs: WARNING: help-url {config.HelpUrl} does not end with codes.html: a code's HelpLink does not land on this site");
        output.WriteLine($"da-sdk-gen docs: {Directory.EnumerateFiles(site, "*", SearchOption.AllDirectories).Count()} page(s) in {Config.Normal(site)}");
        return 0;
    }

    static void WriteFile(string site, string name, string html)
    {
        var file = Path.Combine(site, name);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, html.Replace("\r\n", "\n"));
    }

    /// <summary>An anchor per code and per property, no link to a page that is not there, and (a copy) no name of the kit.</summary>
    static List<string> Check(Kit kit, Config config, bool own, string site, Writer docs)
    {
        var problems = new List<string>();
        var codes = File.ReadAllText(Path.Combine(site, "codes.html"));
        foreach (var code in docs.Inventory.Codes.Keys.Concat(config.OwnChecks.Values.Select(c => config.CodePrefix + c)))
            if (!codes.Contains($"id=\"{code.ToLowerInvariant()}\"", StringComparison.Ordinal)) problems.Add($"codes.html: no anchor for {code}");
        var props = File.ReadAllText(Path.Combine(site, "properties.html"));
        foreach (var name in docs.Inventory.Properties.Keys.Concat(docs.Inventory.Items.Keys))
            if (!props.Contains($"id=\"{Markdown.Anchor(name)}\"", StringComparison.Ordinal)) problems.Add($"properties.html: no anchor for {name}");
        var names = own ? [] : kit.OwnNames().ToList();
        foreach (var f in Directory.EnumerateFiles(site, "*", SearchOption.AllDirectories))
        {
            var rel = Config.Normal(Path.GetRelativePath(site, f));
            var text = File.ReadAllText(f);
            foreach (Match m in Regex.Matches(text, @"href=""([^""#:]+)(#[^""]*)?"""))
                if (!File.Exists(Path.Combine(Path.GetDirectoryName(f)!, m.Groups[1].Value))) problems.Add($"{rel}: a link to {m.Groups[1].Value}, which the site does not have");
            foreach (var n in names)
                if (text.Contains(n, StringComparison.OrdinalIgnoreCase)) problems.Add($"{rel}: names the kit ('{n}')");
        }
        return problems;
    }

    internal sealed class Writer(Kit kit, Config config, Selection selection, string sdk, bool own)
    {
        public readonly Inventory Inventory = Generator.InventoryOf(sdk, config);
        readonly Dictionary<string, string> copyText = Directory.EnumerateFiles(sdk, "*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".props", StringComparison.Ordinal) || f.EndsWith(".targets", StringComparison.Ordinal))
            .ToDictionary(f => Config.Normal(Path.GetRelativePath(Path.GetDirectoryName(sdk)!, f)), File.ReadAllText);
        readonly string pp = config.PropertyPrefix;

        /// <summary>gen/'s page of what changed for the repositories, or null.</summary>
        public string? Changes { get; init; }

        readonly IReadOnlyList<string> companyFiles = CustomFiles.Files(config, []);

        List<(string File, string Title)> CompanyPages() => own
            ? Directory.EnumerateFiles(Path.Combine(kit.Root, "docs"), "*.md").Order(StringComparer.Ordinal).Select(f => (f, Title(File.ReadAllText(f), f))).ToList()
            : config.DocsPages.Select(p => config.FullPath(p)).Select(f => (f, Title(File.ReadAllText(f), f))).ToList();

        static string Title(string md, string file) => Regex.Match(md, "^# (.+)$", RegexOptions.Multiline) is { Success: true } m ? m.Groups[1].Value : Path.GetFileNameWithoutExtension(file);

        static string PageName(string file) => "pages/" + Path.GetFileNameWithoutExtension(file).ToLowerInvariant() + ".html";

        public IEnumerable<(string Name, string Html)> Pages()
        {
            yield return ("index.html", Page("", config.PackageId, Index()));
            yield return ("properties.html", Page("", "Properties and items", Properties()));
            yield return ("codes.html", Page("", "Check codes", Codes()));
            if (companyFiles.Count > 0) yield return ("custom.html", Page("", "Company files", Custom()));
            if (Changes != null) yield return ("changes.html", Page("", "What changed for repositories", Markdown.ToHtml(Regex.Replace(Changes, @"\A(\[//\]: # [^\n]*\n+)?# [^\n]*\n", ""), t => Link(t, ""))));
            foreach (var (file, title) in CompanyPages())
                yield return (PageName(file), Page("../", title, Markdown.ToHtml(Sub(File.ReadAllText(file)), t => Link(t, "../"))));
        }

        string Page(string up, string title, string body)
        {
            var nav = new StringBuilder($"<a href=\"{up}index.html\">{WebUtility.HtmlEncode(config.PackageId)}</a> · <a href=\"{up}properties.html\">Properties</a> · <a href=\"{up}codes.html\">Codes</a>");
            if (companyFiles.Count > 0) nav.Append($" · <a href=\"{up}custom.html\">Company files</a>");
            if (Changes != null) nav.Append($" · <a href=\"{up}changes.html\">What changed</a>");
            foreach (var (file, t) in CompanyPages()) nav.Append($" · <a href=\"{up}{PageName(file)}\">{WebUtility.HtmlEncode(t)}</a>");
            return $"""
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>{WebUtility.HtmlEncode(title)} - {WebUtility.HtmlEncode(config.PackageId)}</title>
<style>
body {"{"} font-family: system-ui, sans-serif; max-width: 72rem; margin: 2rem auto; padding: 0 1rem; line-height: 1.5; color: #1f2328; background: #fff; {"}"}
nav {"{"} margin-bottom: 1.5rem; {"}"}
table {"{"} border-collapse: collapse; width: 100%; margin: 1rem 0; {"}"}
th, td {"{"} border: 1px solid #d0d7de; padding: .3rem .5rem; text-align: left; vertical-align: top; {"}"}
code, pre {"{"} background: #f6f8fa; border-radius: 4px; {"}"}
pre {"{"} padding: .6rem; overflow-x: auto; white-space: pre-wrap; {"}"}
:target {"{"} background: #fff8c5; {"}"}
@media (prefers-color-scheme: dark) {"{"} body {"{"} color: #e6edf3; background: #0d1117; {"}"} th, td {"{"} border-color: #30363d; {"}"} code, pre {"{"} background: #161b22; {"}"} :target {"{"} background: #3b2e00; {"}"} a {"{"} color: #58a6ff; {"}"} {"}"}
</style>
</head>
<body>
<nav>{nav}</nav>
<h1>{WebUtility.HtmlEncode(title)}</h1>
{body}
</body>
</html>

""";
        }

        string Index()
        {
            var id = config.PackageId;
            var sb = new StringBuilder();
            sb.Append($"<p>An MSBuild project SDK with the build defaults of {WebUtility.HtmlEncode(config.FullManufacturer)}.</p>\n");
            sb.Append("<p><code>global.json</code>:</p>\n<pre><code>{\n  \"msbuild-sdks\": { \"" + id + "\": \"&lt;version&gt;\" }\n}</code></pre>\n");
            sb.Append("<p><code>Directory.Build.props</code> and <code>Directory.Build.targets</code>:</p>\n");
            sb.Append($"<pre><code>&lt;Import Project=\"Sdk.props\" Sdk=\"{id}\" /&gt;\n&lt;Import Project=\"Sdk.targets\" Sdk=\"{id}\" /&gt;</code></pre>\n");
            sb.Append($"<h2 id=\"modules\">Modules</h2>\n<p>A module switches with <code>{pp}Module_&lt;Name&gt;</code> (<code>true</code> or <code>false</code>) above the <code>Sdk.props</code> import; a required module cannot be switched off. The features listed are in this SDK.</p>\n");
            sb.Append("<table>\n<thead><tr><th>Module</th><th>Default</th><th>Features</th></tr></thead>\n<tbody>\n");
            foreach (var m in selection.Kept)
            {
                var state = selection.Modules[m.Name] switch { "required" => "required", "on" => "on", _ => "off" };
                var features = kit.Features.Where(f => f.Module == m.Name && selection.FeaturesIn.Contains(f.Name)).Select(f => f.Name[(f.Name.IndexOf('.') + 1)..]);
                sb.Append($"<tr><td id=\"{Markdown.Anchor("module-" + m.Name)}\">{m.Name}</td><td>{state}</td><td>{string.Join(", ", features)}</td></tr>\n");
            }
            sb.Append("</tbody>\n</table>\n");
            sb.Append("<p>See the <a href=\"properties.html\">properties and items</a> and the <a href=\"codes.html\">check codes</a>.</p>\n");
            return sb.ToString();
        }

        /// <summary>The kit's text in the copy's names: prefixes and the package id swapped; in a copy, the kit's history dropped.</summary>
        string Sub(string md)
        {
            var k = kit.OwnConfig;
            if (own) return md;
            md = Regex.Replace(md, @"\s*\((formerly|was|before 11)[^)]*\)", "");
            if (config.LocalFolder != ".msbuild") md = md.Replace(".msbuild/", config.LocalFolder + "/").Replace("`.msbuild`", $"`{config.LocalFolder}`");
            md = md.Replace(kit.ToolPackage, Kit.ToolCommand).Replace(k.PackageId, config.PackageId).Replace(k.Prefix, config.Prefix).Replace(k.PropertyPrefix, pp);
            md = Regex.Replace(md, Regex.Escape(k.CodePrefix) + "(?=[A-Z]+[0-9]{3})", config.CodePrefix);
            md = Regex.Replace(md, Regex.Escape(k.CodePrefix.ToLowerInvariant()) + "(?=[a-z]+[0-9]{3})", config.CodePrefix.ToLowerInvariant());
            foreach (var (name, now) in config.Renames) md = Regex.Replace(md, $@"(?<![A-Za-z0-9_]){Regex.Escape(pp + name)}(?![A-Za-z0-9_])", now);
            var names = kit.OwnNames().Append("da-sdk-gen").Append("tools/").ToList();
            bool HasKit(string s) => names.Any(n => s.Contains(n, StringComparison.OrdinalIgnoreCase));
            var lines = new List<string>();
            foreach (var line in md.Replace("\r\n", "\n").Split('\n'))
            {
                if (!HasKit(line)) { lines.Add(line); continue; }
                if (line.StartsWith('|') || line.StartsWith('#')) continue;
                lines.Add(string.Join(" ", Regex.Split(line, @"(?<=[.!?])\s+").Where(s => !HasKit(s))));
            }
            return string.Join("\n", lines);
        }

        /// <summary>A link of the kit's text: to the reference pages, kept; to a page this site has, rewritten; else none.</summary>
        string Link(string target, string up)
        {
            if (Regex.IsMatch(target, "^[a-z]+:")) return target;
            if (target.StartsWith('#')) return target;
            var m = Regex.Match(target, @"^(?:\.{1,2}/)*(?:reference/)?(?<page>[A-Za-z0-9_-]+)\.md(?<anchor>#.*)?$");
            if (!m.Success) return "";
            var page = m.Groups["page"].Value;
            if (page is "properties" or "codes") return up + page + ".html" + m.Groups["anchor"].Value;
            var company = CompanyPages().FirstOrDefault(p => Path.GetFileNameWithoutExtension(p.File).Equals(page, StringComparison.OrdinalIgnoreCase));
            return company.File == null ? "" : up + PageName(company.File) + m.Groups["anchor"].Value;
        }

        Dictionary<string, Row> PropertyRows()
        {
            var rows = new Dictionary<string, Row>(StringComparer.Ordinal);
            var section = "";
            foreach (var line in Sub(File.ReadAllText(Path.Combine(kit.Root, "docs", "reference", "properties.md"))).Split('\n'))
            {
                if (line.StartsWith("## ", StringComparison.Ordinal)) { section = line[3..].Trim(); continue; }
                if (!line.StartsWith('|') || line.StartsWith("| Name", StringComparison.Ordinal) || line.StartsWith("| ---", StringComparison.Ordinal)) continue;
                var cells = Markdown.Cells(line);
                if (cells.Count < 4) continue;
                foreach (Match n in Regex.Matches(cells[0], "`([^`]+)`"))
                    rows.TryAdd(n.Groups[1].Value, new Row(section, cells[1], cells[2], cells[3]));
            }
            return rows;
        }

        /// <summary>The feature of the kit whose text sets a property first, by the copy's name of it.</summary>
        Dictionary<string, string> Features()
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            var renamed = config.Renames.ToDictionary(r => r.Name, r => r.NewName);
            var bySymbol = kit.Features.ToDictionary(f => f.Symbol, f => f.Name);
            foreach (var f in Directory.EnumerateFiles(kit.Source, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
            {
                var stack = new List<string?>();
                foreach (var line in File.ReadLines(f))
                {
                    var c = Regex.Match(line, @"<!--#(if|elseif|else|endif)\b\s*(?:\((?<e>[^)]*)\))?");
                    if (c.Success)
                    {
                        var kind = c.Groups[1].Value;
                        if (kind == "if") stack.Add(Regex.Match(c.Groups["e"].Value, @"Feature_[A-Za-z0-9_]+").Value is { Length: > 0 } s ? s : null);
                        else if (kind == "endif" && stack.Count > 0) stack.RemoveAt(stack.Count - 1);
                        else if (stack.Count > 0) stack[^1] = null;
                        continue;
                    }
                    foreach (Match m in Regex.Matches(line, Regex.Escape("<" + Kit.P) + "([A-Za-z0-9_]+)[ >]"))
                    {
                        var bare = m.Groups[1].Value;
                        var name = renamed.TryGetValue(bare, out var now) ? now : pp + bare;
                        var symbol = stack.LastOrDefault(s => s != null);
                        if (symbol != null && bySymbol.TryGetValue(symbol, out var feature)) result.TryAdd(name, feature);
                        else result.TryAdd(name, "");
                    }
                }
            }
            return result;
        }

        string? CopyDefault(string name)
        {
            var re = new Regex($@"<{Regex.Escape(name)} Condition=""'\$\({Regex.Escape(name)}\)'\s*==\s*''""[^>]*>([^<]*)</{Regex.Escape(name)}>");
            foreach (var text in copyText.Values)
                if (re.Match(text) is { Success: true } m) return WebUtility.HtmlDecode(m.Groups[1].Value);
            return null;
        }

        static string ModuleOf(string where)
        {
            var m = Regex.Match(where, @"msbuild/[^/]+\.(?<m>[A-Za-z0-9]+)/");
            return m.Success ? m.Groups["m"].Value : "Core";
        }

        string Properties()
        {
            var rows = PropertyRows();
            var features = Features();
            var sb = new StringBuilder();
            sb.Append("<p><strong>set</strong>: a value you may set (its default is shown); <strong>out</strong>: a value the SDK computes for you to read. A feature column names the part of a module the property belongs to.</p>\n");
            var all = Inventory.Properties.Select(p => (Name: p.Key, Where: p.Value, Item: false)).Concat(Inventory.Items.Select(p => (Name: p.Key, Where: p.Value, Item: true))).ToList();
            foreach (var module in selection.Kept.Select(m => m.Name))
            {
                var mine = all.Where(p => ModuleOf(p.Where) == module).OrderBy(p => p.Name, StringComparer.Ordinal).ToList();
                if (mine.Count == 0) continue;
                sb.Append($"<h2 id=\"{Markdown.Anchor("module-" + module)}\">{module}</h2>\n<table>\n<thead><tr><th>Name</th><th>Kind</th><th>Default</th><th>Feature</th><th>Meaning</th></tr></thead>\n<tbody>\n");
                foreach (var (name, _, item) in mine)
                {
                    rows.TryGetValue(name, out var row);
                    var def = row?.Default is { Length: > 0 } d ? Markdown.Inline(d, t => Link(t, "")) : CopyDefault(name) is { } cd ? $"<code>{WebUtility.HtmlEncode(cd)}</code>" : "";
                    var kind = row?.Kind ?? (CopyDefault(name) != null ? "set" : item ? "item" : "");
                    var feature = features.GetValueOrDefault(name, "");
                    sb.Append($"<tr><td id=\"{Markdown.Anchor(name)}\"><code>{name}</code></td><td>{WebUtility.HtmlEncode(kind)}</td><td>{def}</td><td>{feature}</td><td>{(row == null ? "" : Markdown.Inline(row.Meaning, t => Link(t, "")))}</td></tr>\n");
                }
                sb.Append("</tbody>\n</table>\n");
            }
            return sb.ToString();
        }

        /// <summary>The variant of a check this copy has (the configuration picks it), else its only one.</summary>
        internal static Check? CheckOf(Kit kit, Config config, string bare)
        {
            var all = kit.Checks.All.Where(c => c.Code == bare).ToList();
            if (all.Count <= 1) return all.FirstOrDefault();
            var want = bare switch
            {
                "VER008" => config.DeferredVersion,
                "TEST013" => config.TestsCsprojSwitch,
                _ => all[0].Variant,
            };
            return all.FirstOrDefault(c => c.Variant == want) ?? all[0];
        }

        /// <summary>A check's docs body, in Markdown, from the same data as its message: when, Fix, Or, how to silence it.</summary>
        internal static string Body(Check c, Kit kit, Config config)
        {
            var sb = new StringBuilder();
            sb.Append(c.Severity == "script" ? "An error of the EF scripts" : char.ToUpperInvariant(c.Severity[0]) + c.Severity[1..]).Append(": ").Append(c.When.TrimEnd('.')).Append(".\n\n");
            sb.Append("**Fix:** ").Append(Code(c.Fix)).Append("\n\n");
            foreach (var o in c.Or) sb.Append("**Or:** ").Append(Code(o)).Append("\n\n");
            sb.Append(c.Silence switch
            {
                "nowarn" => $"**Silence:** `<NoWarn>$(NoWarn);__C__{c.Code}</NoWarn>` in the csproj or `Directory.Build.props`.",
                "none" => "It cannot be switched off.",
                _ => $"**Skip:** `<{c.SkipSwitch}>True</{c.SkipSwitch}>` in `Directory.Build.props` above the SDK import.",
            }).Append("\n");
            return Placeholders(Checks.Names(sb.ToString(), kit, config).Replace("%24", "$"));
        }

        /// <summary>The MSBuild values of a fix, as the reader sees them: the project, an id, a value.</summary>
        static string Placeholders(string text)
        {
            text = text.Replace("$(MSBuildProjectFile)", "the csproj").Replace("$(MSBuildProjectName)", "<project>");
            text = Regex.Replace(text, @"%\([A-Za-z_][A-Za-z0-9_]*\.Identity\)", "<id>");
            text = Regex.Replace(text, @"\$\(_[A-Za-z0-9_]+\)", "<value>");
            text = Regex.Replace(text, @"(?<!\$\(NoWarn\);)(?<![`<>])\$\((?!NoWarn\)|WarningsAsErrors\)|CI\)|MSBuildThisFileDirectory\))[A-Za-z_][A-Za-z0-9_]*\)", "<value>");
            return text;
        }

        /// <summary>The XML of a fix in code spans: each &lt;...&gt; element, git and dotnet command lines.</summary>
        static string Code(string text)
        {
            text = text.Trim().Replace("%24", "$");
            text = Regex.Replace(text, @"(<(?<n>[A-Za-z_][A-Za-z0-9_.]*)[^<>]*>[^<>]*</\k<n>>|<[A-Za-z_][A-Za-z0-9_.]*[^<>]*/>)", "`$1`");
            text = Regex.Replace(text, @"(?<![`\w])((?:git|dotnet|pwsh) [^;,`]+?)(?=$|;| or | \(|, |\.\s*$)", "`$1`");
            return char.ToUpperInvariant(text[0]) + text[1..] + (".!?`)".Contains(text[^1]) ? "" : ".");
        }

        string Codes()
        {
            var cp = config.CodePrefix;
            Check? Doc(string code) => code.StartsWith(cp, StringComparison.Ordinal) ? CheckOf(kit, config, code[cp.Length..]) : null;
            var scripts = selection.Has("EF") ? kit.Checks.All.Where(c => c.IsScript).Select(c => cp + c.Code) : [];
            var codes = Inventory.Codes.Select(c => (Code: c.Key, Module: ModuleOf(c.Value))).Concat(scripts.Select(c => (Code: c, Module: "EF"))).ToList();
            // The codes the company's files raise: in place of a check of the kit (own-check), or checks of the company's own.
            var company = OwnChecks.Raised(config).Where(c => c.Key.StartsWith(cp, StringComparison.Ordinal) && codes.All(x => x.Code != c.Key)).ToList();
            string CompanyTitle(string code, CompanyCheck c) => c.Doc.Length > 0 ? FirstSentence(c.Doc)
                : config.OwnChecks.FirstOrDefault(o => cp + o.Value == code).Key is { } kitCode ? Checks.Names(CheckOf(kit, config, kitCode)!.Title, kit, config) : FirstSentence(c.Text);
            var sb = new StringBuilder();
            sb.Append($"<p>Every warning and error of this SDK. A code's <code>HelpLink</code> points at its section here when <code>{pp}CodesHelpBaseUrl</code> names this page.</p>\n");
            sb.Append("<table>\n<thead><tr><th>Code</th><th>Module</th><th>Title</th></tr></thead>\n<tbody>\n");
            foreach (var (code, module) in codes)
                sb.Append($"<tr><td><a href=\"#{code.ToLowerInvariant()}\">{code}</a></td><td>{module}</td><td>{Markdown.Inline(Checks.Names(Doc(code)?.Title ?? "A name or folder the configuration retired", kit, config), t => Link(t, ""))}</td></tr>\n");
            foreach (var (code, c) in company)
                sb.Append($"<tr><td><a href=\"#{code.ToLowerInvariant()}\">{code}</a></td><td>{WebUtility.HtmlEncode(c.File)}</td><td>{Markdown.Inline(CompanyTitle(code, c), t => Link(t, ""))}</td></tr>\n");
            sb.Append("</tbody>\n</table>\n");
            foreach (var (code, module) in codes)
            {
                var doc = Doc(code);
                sb.Append($"<h2 id=\"{code.ToLowerInvariant()}\">{code}</h2>\n");
                sb.Append($"<p><strong>{Markdown.Inline(Checks.Names(doc?.Title ?? "A name or folder the configuration retired", kit, config), t => Link(t, ""))}</strong> ({module} module)</p>\n");
                foreach (var (kind, text) in Messages(code))
                    sb.Append($"<p>{kind} message:</p>\n<pre><code>{WebUtility.HtmlEncode(text)}</code></pre>\n");
                if (doc != null) sb.Append(Markdown.ToHtml(Sub(Body(doc, kit, config)), t => Link(t, "")));
                else sb.Append("<p>The configuration of this SDK retired the name or folder the message names. The message says what to change.</p>\n");
            }
            foreach (var (code, c) in company)
            {
                sb.Append($"<h2 id=\"{code.ToLowerInvariant()}\">{code}</h2>\n");
                sb.Append($"<p><strong>{Markdown.Inline(CompanyTitle(code, c), t => Link(t, ""))}</strong> (<code>{WebUtility.HtmlEncode(c.File)}</code>)</p>\n");
                if (c.Doc.Length > 0 && FirstSentence(c.Doc) != c.Doc) sb.Append(Markdown.ToHtml(c.Doc, t => Link(t, "")));
                foreach (var (kind, text) in Messages(code))
                    sb.Append($"<p>{kind} message:</p>\n<pre><code>{WebUtility.HtmlEncode(text)}</code></pre>\n");
            }
            return sb.ToString();
        }

        static string FirstSentence(string text) => Regex.Match(text, @"^.*?[.!?](?=\s|$)", RegexOptions.Singleline) is { Success: true } m ? m.Value : text;

        IEnumerable<(string Kind, string Text)> Messages(string code)
        {
            var seen = new HashSet<string>();
            foreach (var text in copyText.Values)
                foreach (Match m in Regex.Matches(text, $@"<(?<k>Error|Warning)\b(?:[^""/>]|""[^""]*"")*?Code=""{Regex.Escape(code)}""(?:[^""/>]|""[^""]*"")*/>", RegexOptions.Singleline))
                {
                    var t = Regex.Match(m.Value, @"\sText=""([^""]*)""");
                    if (!t.Success) continue;
                    var message = WebUtility.HtmlDecode(t.Groups[1].Value).Replace("%0A", "\n");
                    if (seen.Add(m.Groups["k"].Value + message)) yield return (m.Groups["k"].Value, message);
                }
        }

        string Custom()
        {
            var sb = new StringBuilder();
            sb.Append("<p>The files of the company that the SDK imports at its hooks, in order. A file documents itself with a <code>&lt;!-- doc: ... --&gt;</code> comment at its top, and a property with one right above the line that sets it.</p>\n");
            var files = config.CustomHooks == null
                ? Config.Hooks.SelectMany(h => config.Custom.Where(c => c.Hook == h).Select(c => (c.Path, Where: $"Imported at <code>{h}</code>."))).ToList()
                : companyFiles.Select(f => (Path: f, Where: Layout.HookFiles.Contains(Path.GetFileName(f)) && Path.GetDirectoryName(f)!.Replace('\\', '/') == config.CustomHooks
                    ? "A hook file: the SDK imports it when it is there." : "Imported by the hook files.")).ToList();
            foreach (var (path, where) in files)
                {
                    var text = File.ReadAllText(config.FullPath(path));
                    sb.Append($"<h2 id=\"{Markdown.Anchor(Path.GetFileName(path))}\">{WebUtility.HtmlEncode(path)}</h2>\n<p>{where}</p>\n");
                    var doc = Regex.Match(text, @"^\s*(?:<Project[^>]*>\s*)?<!--\s*doc:\s*(?<d>.*?)-->", RegexOptions.Singleline);
                    if (doc.Success) sb.Append(Markdown.ToHtml(Regex.Replace(doc.Groups["d"].Value, @"^\s+", "", RegexOptions.Multiline), t => Link(t, "")));
                    var props = new List<(string Name, string Default, string Doc)>();
                    foreach (Match m in Regex.Matches(text, $@"(?:<!--\s*doc:\s*(?<doc>.*?)-->\s*)?<(?<n>{Regex.Escape(pp)}[A-Za-z0-9_]+)(?:\s[^>]*)?>(?<v>[^<]*)</\k<n>>", RegexOptions.Singleline))
                        if (props.All(p => p.Name != m.Groups["n"].Value))
                            props.Add((m.Groups["n"].Value, WebUtility.HtmlDecode(m.Groups["v"].Value), m.Groups["doc"].Value.Trim()));
                    if (props.Count == 0) continue;
                    sb.Append("<table>\n<thead><tr><th>Name</th><th>Value</th><th>Meaning</th></tr></thead>\n<tbody>\n");
                    foreach (var (name, value, d) in props)
                        sb.Append($"<tr><td id=\"{Markdown.Anchor(name)}\"><code>{name}</code></td><td><code>{WebUtility.HtmlEncode(value)}</code></td><td>{Markdown.Inline(d, t => Link(t, ""))}</td></tr>\n");
                    sb.Append("</tbody>\n</table>\n");
                }
            return sb.ToString();
        }
    }
}
