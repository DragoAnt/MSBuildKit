using System.Text;

namespace DragoAnt.Build.Sdk.Gen;

/// <summary>
/// docs/reference/codes.md of the kit: one section per code, written from kit/kit.checks (the same data as each
/// message and the docs site's codes page), so the page and the messages cannot drift. da-sdk-gen docs --codes-md.
/// </summary>
internal static class DocsCodes
{
    public static string Page(Kit kit, Config config)
    {
        var cp = config.CodePrefix;
        var own = kit.IsOwn(config);
        var sb = new StringBuilder();
        sb.Append("# Code reference\n\n");
        sb.Append($"Every warning and error the SDK reports, one section per code, written from `kit/kit.checks`, the source of each message too. A code is the prefix, a family and three digits with no separator (`{cp}VER006`); its section anchor is the code in lower case (`#{cp.ToLowerInvariant()}ver006`). Every message is one line: what is wrong, `Fix:` the change to make, `Or:` the alternatives, how to silence it, and the URL of its section, which is also the code's `HelpLink`; `{config.PropertyPrefix}CodesHelpBaseUrl` names the page the URLs point at ([property reference](./properties.md#machine-ci-and-paths)). A warning is silenced with `<NoWarn>$(NoWarn);CODE</NoWarn>`; an error that may be skipped has one `{config.PropertyPrefix}SkipAudit_<Name>` switch; any other error cannot be switched off.\n\n");
        if (own)
            sb.Append($"Before 11.0.0 the prefix was `{kit.RetiredCodePrefix}`, and earlier releases put an underscore between the prefix and the family; each section names its former spellings, and `NoWarn`, `WarningsAsErrors` or `WarningsNotAsErrors` entries that use one no longer match. `da-sdk-gen rename` renames them in a repository ([Renaming a repository](../how-tos/switching-company-modes.md#renaming-a-repository)). A code is never renumbered or reused: `VER003` is reserved, and no release reported it; the codes 11.0 removed are listed in the [changelog](https://github.com/DragoAnt/MSBuildKit/blob/main/CHANGELOG.md).\n\n");
        sb.Append("| Family | Module | Codes |\n| --- | --- | --- |\n");
        foreach (var f in kit.Checks.Families)
        {
            var codes = kit.Checks.All.Where(c => c.Family == f.Name).Select(c => c.Code).Distinct().ToList();
            if (codes.Count == 0) continue;
            sb.Append($"| [{f.Name}](#{Markdown.Anchor(f.Name)}) | {f.Module} | {string.Join(", ", codes.Select(c => $"`{c}`"))} |\n");
        }
        foreach (var f in kit.Checks.Families)
        {
            var checks = kit.Checks.All.Where(c => c.Family == f.Name).GroupBy(c => c.Code).ToList();
            if (checks.Count == 0) continue;
            sb.Append($"\n## {f.Name}\n\n{Checks.Names(f.Intro, kit, config)}\n");
            foreach (var g in checks)
            {
                var first = g.First();
                var code = cp + g.Key;
                var former = first.Former && own ? $" (formerly `{kit.RetiredCodePrefix}{g.Key}`, `{kit.RetiredCodePrefix}_{g.Key}`)" : "";
                var severity = first.IsScript ? "error of the EF scripts" : first.Severity;
                sb.Append($"\n### {code}\n\n**{Checks.Names(first.Title, kit, config)}**\n\n`{code}`{former} ({severity}) — ");
                if (g.Count() == 1) sb.Append(Lead(Docs.Writer.Body(first, kit, config)));
                else
                {
                    sb.Append("its meaning follows the configuration of the copy.\n");
                    foreach (var v in g)
                        sb.Append($"\nWith the variant `{v.Variant}`: **{Checks.Names(v.Title, kit, config)}**. {Docs.Writer.Body(v, kit, config).Replace("\n\n", " ").TrimEnd()}\n");
                }
            }
        }
        sb.Append($"\n## Catalog\n\nThe `Catalog` module (on by default, `{config.PropertyPrefix}Module_Catalog`) gives every project the codes of this page as `{config.PropertyPrefix}Diagnostic` items, from the same data: `Severity`, `Module`, `Title`, `HelpLink`, `Silence` and `Fix`. `dotnet msbuild -t:ListSdkDiagnostics` prints them; a copy can leave the module out (`module Catalog out`).\n");
        return sb.ToString();
    }

    /// <summary>The body after the lead: its first sentence without the severity word it starts with.</summary>
    static string Lead(string body)
    {
        var colon = body.IndexOf(": ", StringComparison.Ordinal);
        var rest = colon >= 0 ? body[(colon + 2)..] : body;
        return char.ToLowerInvariant(rest[0]) + rest[1..];
    }
}
