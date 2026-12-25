using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Gen;

/// <summary>
/// A custom file adds to the SDK: it may not redefine one of its targets or set one of its private properties. It may
/// define private names of its own in the namespace the configuration reserves (custom-private), which the SDK never uses.
/// With custom-hooks the custom files are the ones the hook files import, followed through their Import elements.
/// </summary>
internal static class CustomFiles
{
    public static void Check(Config config, Inventory copy, IReadOnlySet<string> sdkPrivate)
    {
        var problems = new List<string>();
        var privatePrefix = "_" + config.PropertyPrefix;
        var reserved = config.CustomPrivate == null ? null : privatePrefix + config.CustomPrivate;
        if (reserved != null)
            foreach (var n in sdkPrivate.Where(n => n.StartsWith(reserved, StringComparison.Ordinal)).Order(StringComparer.Ordinal))
                problems.Add($"custom-private {config.CustomPrivate}: the SDK has a private name of its own there, {n}; choose another namespace");
        var target = new Regex(@"<Target\b[^>]*?\bName=""([^""]+)""", RegexOptions.Singleline);
        var element = new Regex(@"<(" + Regex.Escape(privatePrefix) + @"[A-Za-z0-9_]+)[\s>/]");
        foreach (var path in Files(config, problems))
        {
            var text = Inventory.StripComments(File.ReadAllText(config.FullPath(path)));
            foreach (Match m in target.Matches(text))
                if (copy.Targets.ContainsKey(m.Groups[1].Value))
                    problems.Add($"{path}:{Inventory.LineOf(text, m.Index)}: redefines the SDK's target {m.Groups[1].Value} ({copy.Targets[m.Groups[1].Value]}); hook into it with BeforeTargets/AfterTargets instead");
            foreach (Match m in element.Matches(text))
            {
                var name = m.Groups[1].Value;
                if (reserved != null && name.StartsWith(reserved, StringComparison.Ordinal) && !sdkPrivate.Contains(name)) continue;
                problems.Add($"{path}:{Inventory.LineOf(text, m.Index)}: sets {name}, a private property of the SDK; set a public property, or a name of your own under custom-private"
                    + (reserved == null ? "" : $" ({reserved}...)"));
            }
        }
        if (problems.Count > 0) throw new ConfigException(string.Join(Environment.NewLine, problems));
    }

    /// <summary>
    /// The company's MSBuild files the SDK imports, relative to the configuration: the custom lines in order, or (custom-hooks)
    /// the hook files and every file they import, in the order they are reached. A file under the hooks folder that no hook
    /// reaches, and an import that leaves the folder or names no file, is a problem.
    /// </summary>
    public static IReadOnlyList<string> Files(Config config, List<string> problems)
    {
        if (config.CustomHooks == null) return config.Custom.Select(c => Config.Normal(c.Path)).ToList();
        var root = Path.GetFullPath(config.FullPath(config.CustomHooks));
        string Rel(string full) => Config.Normal(Path.GetRelativePath(config.Directory, full));
        var reached = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var import = new Regex(@"<Import\b([^>]*?)\bProject=""([^""]+)""([^>]*)>", RegexOptions.Singleline);
        void Visit(string full)
        {
            if (!seen.Add(full)) return;
            reached.Add(Rel(full));
            var text = Inventory.StripComments(File.ReadAllText(full));
            foreach (Match m in import.Matches(text))
            {
                var project = m.Groups[2].Value;
                var rel = project.StartsWith("$(MSBuildThisFileDirectory)", StringComparison.Ordinal) ? project["$(MSBuildThisFileDirectory)".Length..] : project;
                if (rel.Contains("$(", StringComparison.Ordinal) || rel.Contains('*') || rel.Contains("@(", StringComparison.Ordinal)) continue;
                var target = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(full)!, rel));
                var line = Inventory.LineOf(text, m.Index);
                if (!target.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    problems.Add($"{Rel(full)}:{line}: imports {project}, outside custom-hooks {config.CustomHooks}/, which the package does not carry");
                else if (File.Exists(target)) Visit(target);
                else if (!(m.Groups[1].Value + m.Groups[3].Value).Contains("Condition=", StringComparison.Ordinal))
                    problems.Add($"{Rel(full)}:{line}: imports {project}, which does not exist");
            }
        }
        foreach (var hook in Layout.HookFiles)
            if (File.Exists(Path.Combine(root, hook))) Visit(Path.GetFullPath(Path.Combine(root, hook)));
        if (Directory.Exists(root))
            foreach (var f in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
                if ((f.EndsWith(".props", StringComparison.Ordinal) || f.EndsWith(".targets", StringComparison.Ordinal)) && !seen.Contains(Path.GetFullPath(f)))
                    problems.Add($"{Rel(f)}: under custom-hooks {config.CustomHooks}/, but no hook file imports it ({string.Join(", ", Layout.HookFiles)})");
        return reached;
    }

    /// <summary>Every private name (_&lt;property prefix&gt;...) the SDK's own files use.</summary>
    public static HashSet<string> SdkPrivate(IEnumerable<string> files, string pp) =>
        new(files.SelectMany(f => Regex.Matches(File.ReadAllText(f), @"(?<![A-Za-z0-9_])_" + Regex.Escape(pp) + "[A-Za-z0-9_]+").Select(m => m.Value)), StringComparer.Ordinal);
}
