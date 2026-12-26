namespace DragoAnt.Build.Sdk.Tool;

/// <summary>da-sdk: the tool of an SDK's maintainers. A repository that only uses an SDK needs it once, to migrate.</summary>
internal static class Program
{
    const string Usage = """
usage: da-sdk generate <config> [--check] [--force]
       da-sdk update <config> [<version>]
       da-sdk test <config> [--package <nupkg>]
       da-sdk pack <config> [<version>] [--out <dir>]
       da-sdk migrate <repository> [--migration <file>] [--dry-run] [--force]
       da-sdk --version

  generate  writes Sdk/ beside the configuration: an MSBuild SDK package project, from the configuration and the content it
            pins (sdk), and its reference pages, Sdk/docs/codes.md and properties.md, for MkDocs or any Markdown engine; and the
            lock (the tool, the content, the hash of each file). Lists the files that change. --check writes nothing and exits 1 when one would. A file changed by hand
            stops the run (exit 3) until --force discards it.
  update    pins another content, the version named or the newest stable one, and generates; exit 1, 2 or 3: nothing changed.
  test      checks the copy as its CI does: generate --check, the package (packed to a scratch folder, or --package) and
            a repository that restores it, the one shape of every check, a docs section per code, and the test projects
            in tests/ (with DA_SDK_PACKAGE and DA_SDK_VERSION set). Exit 1: a check failed.
  pack      packs Sdk/ and company/ into <out>/<id>.<version>.nupkg (default out: dist/ beside the configuration; default version:
            the VersionPrefix of Directory.Version.props beside it).
  migrate   changes a git repository to the SDK as a migration.yml says: folders, names, check codes, switches.
            Without --migration: from the releases before 11.0.0 to the version its global.json pins. Files that
            ship in a package are only reported (exit 3), and so are what conflicts, left in place (exit 4). --dry-run
            writes nothing; --force takes a repository with uncommitted changes.
  --kit <checkout>  the content of a checkout instead of the pinned package DragoAnt.Build.Sdk, which NuGet restores with
            the repository's own sources and credentials; for every command but update.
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
            error.WriteLine($"da-sdk: {what} (see da-sdk --help)");
            return 1;
        }
        (string[] Values, string[] Flags, int Most) takes = args[0] switch
        {
            "generate" => ([], ["--check", "--force"], 1),
            "update" => ([], [], 2),
            "test" => (["--package"], [], 1),
            "pack" => (["--out"], [], 2),
            "migrate" => (["--migration"], ["--dry-run", "--force"], 1),
            _ => ([], [], 0),
        };
        if (takes.Most == 0) return Wrong($"unknown command '{args[0]}'");
        var values = new Dictionary<string, string>();
        var positional = new List<string>();
        for (var i = 1; i < args.Length; i++)
        {
            var a = args[i];
            if (a == "--kit" && args[0] != "update" || takes.Values.Contains(a))
            {
                if (i + 1 >= args.Length) return Wrong($"{a} needs a value");
                values[a] = args[++i];
            }
            else if (takes.Flags.Contains(a)) values[a] = "";
            else if (a.StartsWith('-')) return Wrong($"{args[0]} has no argument '{a}'");
            else positional.Add(a);
        }
        if (positional.Count == 0 || positional.Count > takes.Most) return Wrong($"{args[0]}: name one {(args[0] == "migrate" ? "repository" : "configuration file")}");
        try
        {
            if (args[0] == "update") return Content.Update(positional[0], positional.ElementAtOrDefault(1), output, error);
            var checkout = values.GetValueOrDefault("--kit");
            // Packs what generate wrote, so it needs no content.
            if (args[0] == "pack") return Pack.Run(positional[0], positional.ElementAtOrDefault(1), values.GetValueOrDefault("--out"), output, error);
            if (args[0] == "migrate")
                return Migrate.Run(positional[0], values.GetValueOrDefault("--migration") ?? Path.Combine((checkout != null ? Kit.OfCheckout(checkout) : Kit.OfPackage(Content.PinnedBy(positional[0]), positional[0])).Root, Migration.FileName),
                    values.ContainsKey("--dry-run"), values.ContainsKey("--force"), output);
            // Before anything else of the configuration is read: a tool too old for the content says so and nothing more.
            var kit = Kit.Of(positional[0], checkout);
            return args[0] == "generate" ? Generator.Run(new GenerateOptions(positional[0], kit, values.ContainsKey("--check"), values.ContainsKey("--force")), output, error)
                : TestSdk.Run(positional[0], values.GetValueOrDefault("--package"), kit, output);
        }
        catch (ConfigException e)
        {
            error.WriteLine("da-sdk: " + e.Message);
            return 1;
        }
        catch (CannotException e)
        {
            error.WriteLine("da-sdk: " + e.Message);
            return 2;
        }
    }
}
