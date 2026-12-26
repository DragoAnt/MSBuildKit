using System.Diagnostics;
using System.Text.RegularExpressions;

namespace DragoAnt.Build.Sdk.Tool;

/// <summary>
/// da-sdk pack: packs Sdk/&lt;id&gt;.csproj into &lt;out&gt;/&lt;id&gt;.&lt;version&gt;.nupkg (default
/// out: dist/ beside the configuration), build output in a scratch folder; the version is the argument, else the
/// VersionPrefix of Directory.Version.props beside the configuration. Prints the package path.
/// </summary>
internal static class Pack
{
    public static int Run(string configPath, string? version, string? outDir, TextWriter output, TextWriter error, IReadOnlyDictionary<string, string>? pipeline = null)
    {
        var config = Config.Load(configPath, checkFiles: false);
        var project = Path.Combine(config.GeneratedPath, config.PackageId + ".csproj");
        if (!File.Exists(project)) throw new ConfigException($"{Config.Normal(project)}: no generated copy; run da-sdk generate {configPath} first");
        // A link among the packed files stops here.
        _ = Layout.PackageFiles(config).Count();
        version ??= VersionOf(config.Directory);
        version = version.TrimStart('v');
        if (!Regex.IsMatch(version, Config.SemVer + @"(\+[0-9A-Za-z-]+(\.[0-9A-Za-z-]+)*)?$")) throw new ConfigException($"da-sdk pack: '{version}' is not a SemVer 2.0 version");
        var dist = Path.GetFullPath(outDir ?? Path.Combine(config.Directory, "dist"));
        Directory.CreateDirectory(dist);
        var file = Path.Combine(dist, $"{config.PackageId}.{version.Split('+')[0]}.nupkg");
        if (File.Exists(file)) File.Delete(file);
        var scratch = Path.Combine(Path.GetTempPath(), "da-sdk-pack-" + Guid.NewGuid().ToString("N")[..12]);
        try
        {
            var psi = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
            foreach (var a in new[] { "pack", project, "-nologo", "-c", "Release", "-p:Version=" + version, "-o", dist,
                         // Nothing of the SDK's own writes into the repository.
                         $"-p:{Generator.CopyName(config, "ScaffoldPackageFiles")}=false", $"-p:{Generator.CopyName(config, "LocalFolderReadme")}=false",
                         // Whatever the company sets for its libraries: no symbols, API or documentation here, and no lock file between the generated ones.
                         "-p:IncludeSymbols=false", "-p:IncludeSource=false", "-p:EnablePackageValidation=false", "-p:GenerateDocumentationFile=false", "-p:DocumentationFile=", "-p:RestorePackagesWithLockFile=false",
                         "-p:BaseIntermediateOutputPath=" + Path.Combine(scratch, "obj") + Path.DirectorySeparatorChar, "-p:BaseOutputPath=" + Path.Combine(scratch, "bin") + Path.DirectorySeparatorChar })
                psi.ArgumentList.Add(a);
            if (pipeline != null)
            {
                CiEnvironment.Clean(psi, config.PropertyPrefix);
                foreach (var name in new[] { "RepositoryUrl", "RepositoryBranch", "RepositoryCommit" }) psi.Environment.Remove(name);
                foreach (var (name, value) in pipeline) psi.Environment[name] = value;
            }
            using var p = Process.Start(psi)!;
            var err = p.StandardError.ReadToEndAsync();
            var log = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            if (p.ExitCode != 0 || !File.Exists(file))
            {
                error.Write(log + err.Result);
                error.WriteLine("da-sdk pack: no package produced");
                return 1;
            }
        }
        finally
        {
            try { if (Directory.Exists(scratch)) Directory.Delete(scratch, true); } catch (IOException) { }
        }
        output.WriteLine(Config.Normal(file));
        return 0;
    }

    static string VersionOf(string dir)
    {
        var props = Path.Combine(dir, "Directory.Version.props");
        if (!File.Exists(props)) throw new ConfigException("da-sdk pack: give the version, or a Directory.Version.props with a VersionPrefix beside the configuration");
        var m = Regex.Match(File.ReadAllText(props), "<VersionPrefix>([^<]+)</VersionPrefix>");
        if (!m.Success) throw new ConfigException($"{Config.Normal(props)}: no VersionPrefix");
        return m.Groups[1].Value.Trim();
    }
}
