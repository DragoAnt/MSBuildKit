namespace DragoAnt.Build.Sdk.Gen;

/// <summary>
/// gen/ is flat: Sdk.props, Sdk.targets, one folder per module and res/ (the kit's icon). The package keeps the layout
/// the MSBuild SDK resolver needs: Sdk/Sdk.props, Sdk/Sdk.targets, Sdk/msbuild/&lt;module&gt;/, Sdk/res/, and the
/// company's files at Sdk/custom/&lt;path&gt;, packed from where the company keeps them, never copied into gen/.
/// </summary>
internal static class Layout
{
    public static readonly string[] HookFiles = ["before-sdk.props", "after-sdk.props", "before-sdk.targets", "after-sdk.targets"];

    /// <summary>The package path of a file of gen/, or null for a file of the package project (csproj, CI, metadata).</summary>
    public static string? PackagePath(Config config, string genRel)
    {
        if (genRel is "Sdk.props" or "Sdk.targets" || genRel.StartsWith("res/", StringComparison.Ordinal)) return "Sdk/" + genRel;
        var slash = genRel.IndexOf('/');
        return slash > 0 && genRel[..slash].StartsWith(config.Prefix + ".", StringComparison.Ordinal) ? "Sdk/msbuild/" + genRel : null;
    }

    /// <summary>The files under custom-hooks the package carries elsewhere or not at all: the icon and the readme.</summary>
    public static IReadOnlyList<string> HooksExcluded(Config config) =>
        config.CustomHooks == null ? [] : new[] { config.Icon, config.Readme }.OfType<string>().Select(Config.Normal)
            .Where(f => f.StartsWith(Config.Normal(config.CustomHooks) + "/", StringComparison.Ordinal)).ToList();

    /// <summary>The company's files the package carries, as (file under the configuration's folder, package path).</summary>
    public static IEnumerable<(string Source, string PackagePath)> CompanyFiles(Config config)
    {
        IEnumerable<string> files = config.CustomHooks != null
            ? Directory.Exists(config.FullPath(config.CustomHooks))
                ? Directory.EnumerateFiles(config.FullPath(config.CustomHooks), "*", SearchOption.AllDirectories)
                    .Select(f => Config.Normal(Path.GetRelativePath(config.Directory, f))).Except(HooksExcluded(config))
                : []
            : config.Custom.Select(c => Config.Normal(c.Path)).Concat(config.Resources.Select(Config.Normal));
        foreach (var f in files.Distinct().Order(StringComparer.Ordinal)) yield return (f, "Sdk/custom/" + f);
        if (config.Icon != null) yield return (Config.Normal(config.Icon), "Sdk/res/" + Path.GetFileName(config.Icon));
    }

    /// <summary>The package's own icon path: the company's icon, else the kit's in res/.</summary>
    public static string IconPackagePath(Config config) => "Sdk/res/" + (config.Icon != null ? Path.GetFileName(config.Icon) : "package.icon.png");

    /// <summary>
    /// The package's Sdk/ as the package project packs it, in a folder of its own (&lt;view&gt;/Sdk): gen/'s files at their
    /// package paths and the company's files at theirs. The caller deletes the folder.
    /// </summary>
    public static string View(Config config, string gen, string? into = null)
    {
        var view = into ?? Path.Combine(Path.GetTempPath(), "da-sdk-gen-view-" + Guid.NewGuid().ToString("N")[..12]);
        foreach (var file in Directory.EnumerateFiles(gen, "*", SearchOption.AllDirectories))
        {
            var to = PackagePath(config, Config.Normal(Path.GetRelativePath(gen, file)));
            if (to != null) Put(file, Path.Combine(view, to));
        }
        foreach (var (source, to) in CompanyFiles(config))
            if (File.Exists(config.FullPath(source))) Put(config.FullPath(source), Path.Combine(view, to));
        Directory.CreateDirectory(Path.Combine(view, "Sdk"));
        return view;
    }

    static void Put(string from, string to)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        File.Copy(from, to, overwrite: true);
    }

    /// <summary>A staged copy in the package's layout (stage/Sdk/...) moved to gen/'s flat one.</summary>
    public static void Flatten(string stage)
    {
        var sdk = Path.Combine(stage, "Sdk");
        foreach (var f in new[] { "Sdk.props", "Sdk.targets" })
            if (File.Exists(Path.Combine(sdk, f))) File.Move(Path.Combine(sdk, f), Path.Combine(stage, f));
        var msbuild = Path.Combine(sdk, "msbuild");
        if (Directory.Exists(msbuild))
            foreach (var d in Directory.EnumerateDirectories(msbuild).ToList()) Directory.Move(d, Path.Combine(stage, Path.GetFileName(d)));
        if (Directory.Exists(Path.Combine(sdk, "res"))) Directory.Move(Path.Combine(sdk, "res"), Path.Combine(stage, "res"));
        var left = Directory.EnumerateFiles(sdk, "*", SearchOption.AllDirectories).ToList();
        if (left.Count > 0) throw new CannotException("the staged Sdk/ keeps files the flat gen/ has no place for: " + string.Join(", ", left.Select(f => Config.Normal(Path.GetRelativePath(stage, f)))));
        Directory.Delete(sdk, recursive: true);
    }

    /// <summary>Every text file of the staged copy with LF line ends, so gen/ is the same on every OS (a kit checked out with CRLF included).</summary>
    public static void NormalizeLineEnds(string stage)
    {
        foreach (var file in Directory.EnumerateFiles(stage, "*", SearchOption.AllDirectories))
        {
            var bytes = File.ReadAllBytes(file);
            if (bytes.AsSpan(0, Math.Min(bytes.Length, 8000)).Contains((byte)0) || !bytes.AsSpan().Contains((byte)'\r')) continue;
            var text = System.Text.Encoding.UTF8.GetString(bytes);
            File.WriteAllBytes(file, System.Text.Encoding.UTF8.GetBytes(text.Replace("\r\n", "\n")));
        }
    }

    /// <summary>A gen/ written by a tool before the flat layout (gen/Sdk/...).</summary>
    public static bool IsNested(string gen) => File.Exists(Path.Combine(gen, "Sdk", "Sdk.props"));
}
