using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool.Tests;

/// <summary>The kit checkout the tests run on, scratch folders, and da-sdk run in process.</summary>
internal static class TestKit
{
    public static readonly string Root = FindRoot();
    public static readonly Kit Kit = Kit.OfCheckout(Root);

    static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "sdk.yml")) && File.Exists(Path.Combine(dir.FullName, "template", "kit.modules")))
                return dir.FullName;
        throw new InvalidOperationException("no kit checkout above " + AppContext.BaseDirectory);
    }

    public sealed record Result(int Code, string Output, string Error)
    {
        public string All => Output + Error;
    }

    /// <summary>Where a child build keeps its user secrets: never the developer's own folder.</summary>
    public static readonly string SecretsRoot = Path.Combine(Path.GetTempPath(), "da-sdk-tests", "user-secrets-" + Environment.ProcessId) + Path.DirectorySeparatorChar;

    static TestKit() => AppDomain.CurrentDomain.ProcessExit += (_, _) => { if (Directory.Exists(SecretsRoot)) Directory.Delete(SecretsRoot, recursive: true); };

    /// <summary>The property prefixes of the copies the tests build.</summary>
    public static readonly string[] Prefixes = ["DASDK_", "NWB_", "CTSDK_", "PX_"];

    /// <summary>A child MSBuild process with no CI variable and no SDK property of the environment but the user-secrets root: a test sets exactly what it needs.</summary>
    public static void CleanEnvironment(System.Diagnostics.ProcessStartInfo psi)
    {
        CiEnvironment.Clean(psi, [.. Prefixes, "Old_", Kit.RetiredPropertyPrefix]);
        foreach (var p in Prefixes) psi.Environment[p + "LocalSecretsBaseDirectory"] = SecretsRoot;
    }

    /// <summary>da-sdk on the checkout's kit (or another, with --kit in the arguments).</summary>
    public static Result DaSdk(params string[] args)
    {
        var o = new StringWriter();
        var e = new StringWriter();
        var withKit = args.Contains("--kit") || args is ["--version"] ? args : [.. args, "--kit", Root];
        var code = Program.Run(withKit, o, e);
        return new Result(code, o.ToString(), e.ToString());
    }

    /// <summary>The sample configuration (samples/CompanyCopy) in a folder of its own, with lines appended.</summary>
    public static string Sample(Scratch scratch, string name, params string[] extra)
    {
        var dir = scratch.Dir(name);
        TemplateRunner.CopyTree(Path.Combine(Root, "samples", "CompanyCopy", "company"), Path.Combine(dir, "company"));
        return Yaml(Path.Combine(dir, "sdk.yml"), [.. YamlLines.Read(Path.Combine(Root, "samples", "CompanyCopy", "sdk.yml")).Select(l => $"{l.Key} {l.Value}"), .. extra]);
    }

    /// <summary>Company files beside a configuration, by path under company/. An init.props that names no owner, which generate refuses, gets one.</summary>
    public static string Company(string config, params (string File, string Text)[] files)
    {
        foreach (var (file, text) in files)
        {
            var path = Path.Combine(Path.GetDirectoryName(config)!, "company", file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, file != "init.props" || text.Contains("<ManufacturerName", StringComparison.Ordinal) ? text
                : text.Replace("</Project>", "  <PropertyGroup>\n    <ManufacturerName Condition=\"'$(ManufacturerName)'==''\">Northwind</ManufacturerName>\n  </PropertyGroup>\n</Project>"));
        }
        return config;
    }

    /// <summary>The text of a company file that gives values, each in the form a repository can override.</summary>
    public static string Values(params (string Name, string Value)[] values) =>
        "<Project>\n  <PropertyGroup>\n" + string.Concat(values.Select(v => $"    <{v.Name} Condition=\"'$({v.Name})'==''\">{v.Value}</{v.Name}>\n")) + "  </PropertyGroup>\n</Project>\n";

    /// <summary>The kit's own configuration, generated in a folder of its own.</summary>
    public static string OwnCopy(Scratch scratch)
    {
        var dir = scratch.Dir("own");
        File.Copy(Path.Combine(Root, "sdk.yml"), Path.Combine(dir, "sdk.yml"));
        File.Copy(Path.Combine(Root, "README.md"), Path.Combine(dir, "README.md"));
        TemplateRunner.CopyTree(Path.Combine(Root, "company"), Path.Combine(dir, "company"));
        var c = Path.Combine(dir, "sdk.yml");
        var r = DaSdk("generate", c);
        Assert.True(r.Code == 0, r.All);
        return c;
    }

    /// <summary>A configuration of its own: the lines given and nothing else.</summary>
    public static string Config(Scratch scratch, string name, params string[] lines)
    {
        var dir = scratch.Dir(name);
        return Yaml(Path.Combine(dir, "sdk.yml"), lines);
    }

    /// <summary>Writes "&lt;key&gt; &lt;value&gt;" lines as YAML: a key given once is a value, more than once a list.</summary>
    public static string Yaml(string file, params string[] lines)
    {
        string Quote(string s) => "'" + s.Replace("'", "''") + "'";
        File.WriteAllLines(file, lines.Select(l => l.Split(' ', 2)).GroupBy(l => l[0]).SelectMany(g => g.Count() == 1 ? [$"{g.Key}: {Quote(g.First()[1])}"] : g.Select(l => $"  - {Quote(l[1])}").Prepend(g.Key + ":")));
        return file;
    }

    public static readonly string[] Minimal =
        ["prefix Northwind.Build", "property-prefix NWB_", "code-prefix NWB", "ci gitlab"];

    /// <summary>A copy of the kit checkout to change, for an upgrade from one kit to the next.</summary>
    public static string KitCopy(Scratch scratch, string name)
    {
        var dir = scratch.Dir(name);
        TemplateRunner.CopyTree(Path.Combine(Root, "template"), Path.Combine(dir, "template"));
        foreach (var f in new[] { "LICENSE", "sdk.yml", "migration.yml", "docs/reference/properties.md" })
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(dir, f))!);
            File.Copy(Path.Combine(Root, f), Path.Combine(dir, f));
        }
        return dir;
    }

    public static string Git(string dir, params string[] args)
    {
        var r = Migrate.Git(dir, ["-c", "user.name=t", "-c", "user.email=t@t", "-c", "core.autocrlf=false", .. args]);
        Assert.True(r.Code == 0, "git " + string.Join(" ", args));
        return r.Out;
    }

    public static string Gen(string config) => Path.Combine(Path.GetDirectoryName(config)!, "Sdk");

    /// <summary>The copy's Sdk/ as its package carries it (Sdk/ mapped, the company's files at their paths), a fresh one per call.</summary>
    public static string Sdk(string config)
    {
        var into = Path.Combine(Path.GetDirectoryName(config)!, "pkg-" + Guid.NewGuid().ToString("N")[..8]);
        foreach (var (path, file) in Layout.PackageFiles(DragoAnt.Build.Sdk.Tool.Config.Load(config)))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(into, path))!);
            File.Copy(file, Path.Combine(into, path));
        }
        return Path.Combine(into, "Sdk");
    }

    public static string Read(string config, string path) => File.ReadAllText(Path.Combine(Gen(config), path));

    /// <summary>The text of the configuration's lock.</summary>
    public static string Lock(string config) => File.ReadAllText(Path.ChangeExtension(config, ".lock"));

    public static IEnumerable<string> Files(string dir) =>
        Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Select(f => global::DragoAnt.Build.Sdk.Tool.Config.Normal(Path.GetRelativePath(dir, f))).Order(StringComparer.Ordinal);

    public static void Edit(string file, string from, string to)
    {
        var text = File.ReadAllText(file);
        Assert.Contains(from, text);
        File.WriteAllText(file, text.Replace(from, to));
    }

    public static List<string> Imports(string file) =>
        Regex.Matches(Inventory.StripComments(File.ReadAllText(file)), @"<Import\s+(?:Condition=""[^""]*""\s+)?Project=""([^""]+)""").Select(m => m.Groups[1].Value).ToList();
}

/// <summary>
/// A scratch folder removed after the test. Every file goes, or the test fails: it left one open. A folder that is empty
/// and in use by another process stays: an editor that has the temp folder open runs git status in a new repository, and
/// Windows keeps a folder a process works in.
/// </summary>
internal sealed class Scratch : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "da-sdk-tests", Guid.NewGuid().ToString("N"));

    public string Dir(string name)
    {
        var dir = System.IO.Path.Combine(Path, name);
        Directory.CreateDirectory(dir);
        return dir;
    }

    public void Dispose()
    {
        if (!Directory.Exists(Path)) return;
        Empty(new DirectoryInfo(Path));
        Remove(new DirectoryInfo(Path));
    }

    static bool IsLink(DirectoryInfo dir) => dir.Attributes.HasFlag(FileAttributes.ReparsePoint);

    static void Empty(DirectoryInfo dir)
    {
        foreach (var f in dir.GetFiles())
        {
            f.Attributes = FileAttributes.Normal;
            f.Delete();
        }
        // A link goes first: once its target is gone, Linux lists it as a file, not a folder.
        foreach (var d in dir.GetDirectories())
            if (IsLink(d)) d.Delete();
            else Empty(d);
    }

    static bool Remove(DirectoryInfo dir)
    {
        var empty = true;
        foreach (var d in dir.GetDirectories()) empty &= Remove(d);
        if (!empty) return false;
        try { dir.Delete(); }
        catch (IOException) when (!dir.EnumerateFileSystemInfos().Any()) { return false; }
        return true;
    }
}
