namespace DragoAnt.Build.Sdk.Gen;

/// <summary>da-sdk-gen: the tool of an SDK's maintainers. A repository that only uses an SDK needs it once, to migrate.</summary>
internal static class Program
{
    const string Usage = """
usage: da-sdk-gen generate <config> [--check] [--force]
       da-sdk-gen test <config> [--package <nupkg>]
       da-sdk-gen pack <config> [<version>] [--out <dir>]
       da-sdk-gen docs <config> [--out <dir>]
       da-sdk-gen migrate <repository> [--config <config>] [--dry-run] [--force]
       da-sdk-gen --version

  generate  writes gen/ beside the configuration (or the folder the key generated-folder names), an MSBuild SDK package
            project, from the kit and the configuration, and the lock (the tool, the hash of each file); lists the files
            that change. --check writes nothing and exits 1 when one would. A file changed by hand stops the run (exit 3)
            until --force discards it.
  test      checks the copy as its CI does: generate --check, the package (packed to a scratch folder, or --package) and
            a repository that restores it, the one shape of every check, a docs section per code, and the test projects
            in tests/ (with DA_SDK_PACKAGE and DA_SDK_VERSION set). Exit 1: a check failed.
  pack      packs gen/ into <out>/<id>.<version>.nupkg (default out: dist/ beside the configuration; default version:
            the VersionPrefix of Directory.Version.props beside it).
  docs      writes codes.md and properties.md of the copy (default out: dist/docs/), for MkDocs or any Markdown engine.
  migrate   changes a git repository to the SDK as migration.yml beside the configuration says: folders, names, check
            codes, switches. Without --config: from the kit's releases before 11.0.0. Files that ship in a package are
            only reported (exit 3), and so are files that differ between two folders (exit 4). --dry-run writes nothing;
            --force takes a repository with uncommitted changes.
  --kit <checkout>  the kit to use instead of the one inside the tool, for every command.
""";

    public static int Main(string[] args) => Run(args, Console.Out, Console.Error);

    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
        {
            (args.Length == 0 ? error : output).Write(Usage);
            return args.Length == 0 ? 1 : 0;
        }
        if (args[0] == "--version")
        {
            output.WriteLine(Kit.ToolVersion);
            return 0;
        }
        int Wrong(string what)
        {
            error.WriteLine($"da-sdk-gen: {what} (see da-sdk-gen --help)");
            return 1;
        }
        (string[] Values, string[] Flags, int Most) takes = args[0] switch
        {
            "generate" => ([], ["--check", "--force"], 1),
            "test" => (["--package"], [], 1),
            "pack" => (["--out"], [], 2),
            "docs" => (["--out"], [], 1),
            "migrate" => (["--config"], ["--dry-run", "--force"], 1),
            _ => ([], [], 0),
        };
        if (takes.Most == 0) return Wrong($"unknown command '{args[0]}'");
        var values = new Dictionary<string, string>();
        var positional = new List<string>();
        for (var i = 1; i < args.Length; i++)
        {
            var a = args[i];
            if (a == "--kit" || takes.Values.Contains(a))
            {
                if (i + 1 >= args.Length) return Wrong($"{a} needs a value");
                values[a] = args[++i];
            }
            else if (takes.Flags.Contains(a)) values[a] = "";
            else if (a.StartsWith('-')) return Wrong($"{args[0]} has no argument '{a}'");
            else positional.Add(a);
        }
        if (positional.Count == 0 || positional.Count > takes.Most) return Wrong($"{args[0]}: name one {(args[0] == "migrate" ? "repository" : "configuration file")}");
        var kit = values.GetValueOrDefault("--kit");
        try
        {
            return args[0] switch
            {
                "generate" => Generator.Run(new GenerateOptions(positional[0], kit, values.ContainsKey("--check"), values.ContainsKey("--force")), output, error),
                "test" => TestSdk.Run(positional[0], values.GetValueOrDefault("--package"), kit, output),
                "pack" => Pack.Run(positional[0], positional.ElementAtOrDefault(1), values.GetValueOrDefault("--out"), output, error),
                "docs" => Docs.Run(positional[0], values.GetValueOrDefault("--out"), kit, output),
                _ => Migrate.Run(positional[0], values.GetValueOrDefault("--config"), kit, values.ContainsKey("--dry-run"), values.ContainsKey("--force"), output),
            };
        }
        catch (ConfigException e)
        {
            error.WriteLine("da-sdk-gen: " + e.Message);
            return 1;
        }
        catch (CannotException e)
        {
            error.WriteLine("da-sdk-gen: " + e.Message);
            return 2;
        }
    }
}
