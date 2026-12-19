# Migrating from MSBuild.Routine

[MSBuild.Routine](https://github.com/DragoAnt/MSBuild.Routine) is the older, submodule-based predecessor of the kit. Moving a repository over:

1. **Remove the submodule:** `git rm .msbuild`, delete `.gitmodules`, and drop `submodules:` from your workflows.
2. **Install the kit** ([Getting started](./getting-started.md)), with `DASDK_Part_PackageAsProj=true` if you use `Directory.PackageAsProj.targets`, and replace the `.msbuild\shared\init.props` / `init.targets` imports with the kit's two imports.
3. **Drop what is now a default:** `Copyright`, `PackageLicenseExpression`, `RepositoryUrl`, `PackageReleaseNotes`, `TargetFrameworkStrategy`, and the `.msbuild\tfm.constants.props` import.
4. **Remove the versions the kit provides** from `Directory.Packages.props` (`xunit.v3*`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`, `Microsoft.Testing.Extensions.CodeCoverage`, `NSubstitute*`, your assertion library, `coverlet.collector`) and the explicit `Microsoft.Testing.Extensions.CodeCoverage` references from test projects; [`DASDKDUP001`](./reference/codes.md#dasdkdup001) lists any you missed. To keep FluentAssertions 7, set `DASDK_TestsAssertions=FluentAssertions`.
5. **Add `Directory.Version.props`** with the next `VersionPrefix`, and publish releases with tags such as `v2.0.1` ([Versioning](./versioning.md)).

Renamed properties:

| MSBuild.Routine | MSBuildKit |
| --- | --- |
| `IncrementVersionType` | `DASDK_VersionStrategy` |
| `IsDevEnv`, `Branch`, `BuildNumber`, `CommitSha` | `DASDK_IsDevEnv`, `DASDK_Branch`, `DASDK_BuildNumber`, `DASDK_CommitSha` |
| `SlnSecretsId`, `SecretsTemplatesDir` | `DASDK_SlnSecretsId`, `DASDK_Templates` |
| `TestsDir` | `DASDK_TestsDir` |
| `SkipCheck_*` | `DASDK_SkipAudit_*` |
| `IsCodeAnalizerLib` | the `Project.CodeAnalyzer` part (`*.Analyzers` projects that import `$(CodeAnalyzerCommonPropsPath)`, [Roslyn](./roslyn.md)) |
