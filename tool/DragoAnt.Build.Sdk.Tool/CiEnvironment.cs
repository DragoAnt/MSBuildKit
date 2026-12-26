using System.Diagnostics;

namespace DragoAnt.Build.Sdk.Tool;

/// <summary>
/// An MSBuild child process that must not see the CI it runs on: every CI variable the SDK reads (GitHub, GitLab,
/// <c>CI</c>) and every variable under one of the given property prefixes is removed, since MSBuild reads each
/// environment variable as a property.
/// </summary>
internal static class CiEnvironment
{
    static readonly string[] CiPrefixes = ["GITHUB_", "GITLAB_", "CI_"];

    public static void Clean(ProcessStartInfo psi, params string[] propertyPrefixes)
    {
        foreach (var name in psi.Environment.Keys.ToList())
            if (name.Equals("CI", StringComparison.OrdinalIgnoreCase)
                || CiPrefixes.Concat(propertyPrefixes).Any(p => p.Length > 0 && name.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
                psi.Environment.Remove(name);
    }
}
