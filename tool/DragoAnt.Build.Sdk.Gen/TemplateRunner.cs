using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.TemplateEngine.Abstractions;
using Microsoft.TemplateEngine.Abstractions.Installer;
using Microsoft.TemplateEngine.Edge;
using Microsoft.TemplateEngine.Edge.Settings;
using Microsoft.TemplateEngine.IDE;

namespace DragoAnt.Build.Sdk.Gen;

/// <summary>
/// The kit's source as a dotnet template: symbols replace the markers (in text and in file and folder names),
/// a module left out excludes its folder, and a feature or module left out drops its #if regions.
/// </summary>
internal static class TemplateRunner
{
    public static void Instantiate(Kit kit, Config config, Selection selection, string output)
    {
        var work = Path.Combine(Path.GetTempPath(), "da-sdk-gen-" + Guid.NewGuid().ToString("N"));
        try
        {
            CopyTree(kit.Source, work);
            File.Delete(Path.Combine(work, "kit.modules"));
            File.Delete(Path.Combine(work, "kit.renames"));
            File.Delete(Path.Combine(work, "kit.oldparts"));
            File.Delete(Path.Combine(work, "kit.checks"));
            // The template engine evaluates the Condition attributes of MSBuild files and drops what it can decide;
            // under a neutral extension only the replacements and the #if regions below apply.
            foreach (var f in Directory.EnumerateFiles(work, "*", SearchOption.AllDirectories).Where(IsMsBuild).ToList())
                File.Move(f, f + Neutral);
            Directory.CreateDirectory(Path.Combine(work, ".template.config"));
            File.WriteAllText(Path.Combine(work, ".template.config", "template.json"), TemplateJson(kit));

            var parameters = new Dictionary<string, string?>
            {
                ["PropertyPrefix"] = config.PropertyPrefix,
                ["CodePrefix"] = config.CodePrefix,
                ["CodePrefixLower"] = config.CodePrefix.ToLowerInvariant(),
                ["Prefix"] = config.Prefix,
                ["Manufacturer"] = config.Manufacturer,
                ["FullManufacturer"] = config.FullManufacturer,
                ["License"] = config.License,
                ["OwnerDefaults"] = config.OwnerDefaults ? "true" : "false",
                ["HasLicense"] = config.License.Length > 0 ? "true" : "false",
                ["HelpUrl"] = config.HelpUrl,
                ["Copyright"] = System.Security.SecurityElement.Escape(config.Copyright),
                ["HasCopyright"] = config.Copyright.Length > 0 ? "true" : "false",
                ["CiHost"] = config.CiHost,
                ["HasCiHost"] = config.CiHost.Length > 0 ? "true" : "false",
                ["BuildNumberFromId"] = config.BuildNumber == "id" ? "true" : "false",
                ["HasRetiredFolders"] = config.RetiredFolders.Count > 0 ? "true" : "false",
                ["LocalFolder"] = config.LocalFolder,
                ["DeferredPacksPrefix"] = config.DeferredVersion == "version-prefix" ? "true" : "false",
                ["TestsCsprojRefused"] = config.TestsCsprojSwitch == "refuse" ? "true" : "false",
                ["CustomLocalFolderReadme"] = config.LocalFolderReadme != null ? "true" : "false",
                ["DocsUrl"] = System.Security.SecurityElement.Escape(config.DocsUrl),
                ["HasDocsUrl"] = config.DocsUrl.Length > 0 ? "true" : "false",
                ["HasRetiredNames"] = config.Retired.Count > 0 || config.RetiredPrefixes.Count > 0 || config.RefusedRenames.Count > 0 ? "true" : "false",
                ["PackageVersionsAlways"] = config.PackageVersionsAlways ? "true" : "false",
                ["HasOldPartSwitches"] = config.OldPartSwitches.Count > 0 ? "true" : "false",
            };
            foreach (var m in kit.Modules) parameters["Module_" + m.Name] = selection.Has(m.Name) ? "true" : "false";
            foreach (var f in kit.Features) parameters[f.Symbol] = selection.FeaturesIn.Contains(f.Name) ? "true" : "false";

            Run(work, output, parameters).GetAwaiter().GetResult();
            foreach (var f in Directory.EnumerateFiles(output, "*" + Neutral, SearchOption.AllDirectories).ToList())
                File.Move(f, f[..^Neutral.Length]);
        }
        finally
        {
            if (Directory.Exists(work)) Directory.Delete(work, recursive: true);
        }
    }

    static async Task Run(string template, string output, IReadOnlyDictionary<string, string?> parameters)
    {
        var host = new DefaultTemplateEngineHost("da-sdk-gen", Kit.ToolVersion, null,
            [.. Microsoft.TemplateEngine.Orchestrator.RunnableProjects.Components.AllComponents]);
        using var bootstrapper = new Bootstrapper(host, virtualizeConfiguration: true, loadDefaultComponents: true);
        var installed = await bootstrapper.InstallTemplatePackagesAsync([new InstallRequest(template)], InstallationScope.Global, default);
        if (installed.Any(r => !r.Success))
            throw new InvalidOperationException("the template engine refused the kit: " + string.Join("; ", installed.Select(r => r.ErrorMessage)));
        var templates = await bootstrapper.GetTemplatesAsync(default);
        var info = templates.Single(t => t.Identity == Identity);
        var result = await bootstrapper.CreateAsync(info, "copy", output, parameters, null, default);
        if (result.Status != Microsoft.TemplateEngine.Edge.Template.CreationResultStatus.Success)
            throw new InvalidOperationException($"the template engine failed: {result.Status} {result.ErrorMessage}");
    }

    const string Identity = "DragoAnt.Build.Kit";
    const string Neutral = ".da-sdk-gen-msbuild";

    static bool IsMsBuild(string f) => f.EndsWith(".props", StringComparison.Ordinal) || f.EndsWith(".targets", StringComparison.Ordinal);

    static string TemplateJson(Kit kit)
    {
        JsonObject Text(string marker, bool rename = false)
        {
            var o = new JsonObject { ["type"] = "parameter", ["datatype"] = "string", ["replaces"] = marker };
            if (rename) o["fileRename"] = marker;
            return o;
        }
        JsonObject Bool() => new() { ["type"] = "parameter", ["datatype"] = "bool", ["defaultValue"] = "false" };

        var symbols = new JsonObject
        {
            ["PropertyPrefix"] = Text(Kit.P),
            ["CodePrefix"] = Text(Kit.C),
            ["CodePrefixLower"] = Text(Kit.CLower),
            ["Prefix"] = Text(Kit.N, rename: true),
            ["Manufacturer"] = Text("__MANUFACTURER__"),
            ["FullManufacturer"] = Text("__FULL_MANUFACTURER__"),
            ["License"] = Text("__LICENSE__"),
            ["HelpUrl"] = Text("__HELP_URL__"),
            ["OwnerDefaults"] = Bool(),
            ["HasLicense"] = Bool(),
            ["Copyright"] = Text("__COPYRIGHT__"),
            ["HasCopyright"] = Bool(),
            ["CiHost"] = Text("__CI_HOST__"),
            ["HasCiHost"] = Bool(),
            ["BuildNumberFromId"] = Bool(),
            ["HasRetiredFolders"] = Bool(),
            ["LocalFolder"] = Text("__LOCAL_FOLDER__"),
            ["DeferredPacksPrefix"] = Bool(),
            ["TestsCsprojRefused"] = Bool(),
            ["CustomLocalFolderReadme"] = Bool(),
            ["DocsUrl"] = Text("__DOCS_URL__"),
            ["HasDocsUrl"] = Bool(),
            ["HasRetiredNames"] = Bool(),
            ["PackageVersionsAlways"] = Bool(),
            ["HasOldPartSwitches"] = Bool(),
        };
        var modifiers = new JsonArray();
        foreach (var m in kit.Modules)
        {
            symbols["Module_" + m.Name] = Bool();
            modifiers.Add(new JsonObject { ["condition"] = $"(!Module_{m.Name})", ["exclude"] = new JsonArray($"msbuild/{Kit.N}.{m.Name}/**") });
        }
        foreach (var f in kit.Features)
        {
            symbols[f.Symbol] = Bool();
            // A feature that is files of its module (feature <Module>.<Feature> <doc> <file>...) leaves them out with it.
            if (f.Files is { Count: > 0 })
                modifiers.Add(new JsonObject { ["condition"] = $"(!{f.Symbol})", ["exclude"] = new JsonArray(f.Files.Select(x => (JsonNode)$"msbuild/{Kit.N}.{f.Module}/{x}").ToArray()) });
        }

        var template = new JsonObject
        {
            ["$schema"] = "http://json.schemastore.org/template",
            ["author"] = "kit",
            ["identity"] = Identity,
            ["name"] = "kit",
            ["shortName"] = "da-sdk-gen-kit",
            ["classifications"] = new JsonArray(),
            ["tags"] = new JsonObject { ["type"] = "item" },
            ["sourceName"] = "__DASDK_NO_SOURCE_NAME__",
            ["preferNameDirectory"] = false,
            ["symbols"] = symbols,
            ["SpecialCustomOperations"] = new JsonObject
            {
                ["**/*" + Neutral] = new JsonObject
                {
                    ["operations"] = new JsonArray(new JsonObject
                    {
                        ["type"] = "conditional",
                        ["configuration"] = new JsonObject
                        {
                            ["if"] = new JsonArray("<!--#if"),
                            ["else"] = new JsonArray("<!--#else"),
                            ["elseif"] = new JsonArray("<!--#elseif"),
                            ["endif"] = new JsonArray("<!--#endif"),
                            ["trim"] = "true",
                            ["wholeLine"] = "true",
                            ["evaluator"] = "C++",
                        },
                    }),
                },
            },
            ["sources"] = new JsonArray(new JsonObject
            {
                ["source"] = "./",
                ["target"] = "./",
                ["copyOnly"] = new JsonArray("**/*.png"),
                ["modifiers"] = modifiers,
            }),
        };
        return template.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    internal static void CopyTree(string from, string to)
    {
        foreach (var dir in Directory.EnumerateDirectories(from, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(to, Path.GetRelativePath(from, dir)));
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
            File.Copy(file, Path.Combine(to, Path.GetRelativePath(from, file)), overwrite: true);
    }
}
