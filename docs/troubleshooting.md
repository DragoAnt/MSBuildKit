# Troubleshooting DragoAnt.Build.Sdk

Find the symptom, its cause and the fix. A kit warning or error code such as `DASDKVER006` is explained in the [code reference](./reference/codes.md), and the code links to its section.

## A value is wrong: fix it in your repository first

Every value the SDK fills (`RepositoryUrl`, `PackageProjectUrl`, `RepositoryBranch`, `RepositoryCommit`, `Authors`, `Company`, `Copyright`, `PackageTags`, `PackageIcon`, `PackageReadmeFile`, `VersionPrefix`, `PackageVersion`, `IsPackable`, the CI-derived `DASDK_*` values, every `DASDK_*` default) is set only when it is still empty, in props and in targets. So a value your repository sets wins: set it in `Directory.Build.props` above the `Sdk.props` import (or in the project file), today, in one line, and report the wrong default afterwards in the [issue tracker](https://github.com/DragoAnt/MSBuildKit/issues) (a company copy: its own repository's).

```xml
<PropertyGroup>
  <RepositoryUrl>https://git.example.com/group/repo.git</RepositoryUrl>
</PropertyGroup>
<Import Project="Sdk.props" Sdk="DragoAnt.Build.Sdk" />
```

The values the SDK does not let a repository override, and why:

| Value | Why | Instead |
| --- | --- | --- |
| `Version` in a project file, under a template strategy | the template renders it; a project's own `Version` stops the build with `DASDKVER001` | `DASDK_VersionStrategy=Manual`, or `Version` above the import (then nothing is rendered) |
| `VersionPrefix` and the templates under `DevEnv` (a developer machine: `9999.0.0`) and `DateBased` (the date) | the strategy is the value | `DASDK_IsDevEnv=False` builds a CI version locally; another `DASDK_VersionStrategy` |
| `DASDK_VersionStrategy` on a developer machine (`DevEnv`) | a local build never produces a release version | `DASDK_IsDevEnv=False` |
| `IsPackable` of a Roslyn component when an owner's default set it (the analyzer packs) | a component is a package; a default does not decide that | set `IsPackable` in `Directory.Build.props` above the import, or in the project |
| `IsPackable` and `GeneratePackageOnBuild` of a test project (`False`), and of a Roslyn code-fix project (`false`) | a test assembly is never published; a code fix ships inside its analyzer's package | pack a library the tests share instead |
| `TargetFramework` of a Roslyn component (`netstandard2.0`) | the compiler loads only `netstandard2.0` components | none |
| `TargetFramework` of a library, and what follows it: `IsNET*`, `TargetFrameworkVersionMajor` | the project file sets `TargetFramework` after `Directory.Build.props`; the constants follow it | set `TargetFramework` in the project file |
| The snapshots `DASDK_TargetFramework_Shared`, `DASDK_TargetFrameworks_Shared`, `DASDK_TargetFramework_Proj`, `DASDK_TargetFrameworks_Proj`, `DASDK_TreatWarningsAsErrors_Shared`, `DASDK_DeclaredVersionPrefix` and `DASDK_IsReleaseTagValid` | they record your files or the result of a check | change the file or the value they record |

## SDK delivery

| Symptom | Cause | Fix |
| --- | --- | --- |
| `MSB4236: The SDK 'DragoAnt.Build.Sdk' specified could not be found` | the version in `global.json` is not on any feed in `nuget.config`, or the feed cannot be reached (then the error says `No packages exist with this id in source(s): …` after a warning `Unable to load the service index for source …`) | check the version on the [releases page](https://github.com/DragoAnt/MSBuildKit/releases) and the feed; a clean machine needs the feed before its first build ([SDK delivery](./concepts/sdk.md#how-msbuild-finds-the-sdk)) |
| The IDE still builds with the old kit after you changed `global.json` | the IDE resolved the SDK when it loaded the solution | close and reopen the solution. A command-line build picked up the new pin without anything else (measured); `dotnet build-server shutdown` may help an IDE or a long-lived build server (not verified) ([Pinning and updating](./how-tos/install-and-update.md#updating-the-sdk)) |
| A repacked local SDK changes nothing | that version is already in the NuGet packages folder and is not downloaded again | pack under a new version ([Testing a local build](./how-tos/install-and-update.md#testing-a-local-build)) |
| `DASDK_Module_<Name>` has no effect | it is set below the `Sdk.props` import or in a csproj, after the kit chose its modules | set it in `Directory.Build.props` above the import ([Choosing modules](./reference/modules.md#choosing-modules)) |
| The build fails with [`DASDKCORE007`](./reference/codes.md#dasdkcore007) | a `DASDK_Part_<Name>` switch of an earlier release is set | use the module the message names, or remove the setting ([Modules](./reference/modules.md)) |
| Local-file templates or `Directory.Version.props` are not found in one folder of the repository | a `global.json` below the root makes that folder the root for its projects | set `DASDK_SlnFileDirectory` ([The repository root](./concepts/sdk.md#the-repository-root)) |
| `MSB4236` with "no version specified in the project or global.json" for one folder | a nested `global.json` without the `msbuild-sdks` entry | add the entry there too |
| The kit version is not the one in `global.json` | a [company SDK](./how-tos/company-sdk.md) imports the kit with a `Version` of its own; that `Version` wins and the `global.json` entry is ignored without a warning | remove the kit's entry from `global.json`; the company SDK names the version |

## Moving from the plain files of 0.4.0 and earlier

| Symptom | Cause | Fix |
| --- | --- | --- |
| The build fails with [`DASDKCORE003`](./reference/codes.md#dasdkcore003) | the local-file templates are still in `.toolkit/.local/` or `.mskit/.local/` | move them to `.msbuild/.local/`, or set `DASDK_Templates` ([Local files](./reference/local-files.md)) |
| Extension files next to the `.slnx` are not found | the root is now the `global.json` folder, not the `.slnx` folder | move `global.json` next to the `.slnx`, or set `DASDK_SlnFileDirectory` ([The repository root](./concepts/sdk.md#the-repository-root)) |
| `NoWarn`, `WarningsAsErrors` or `WarningsNotAsErrors` no longer affect a kit code (from 0.2.1 or earlier) | codes lost the underscore after the prefix (`DASDKVER006`) | rename the entries; each section of the [code reference](./reference/codes.md) names the code's former spelling |

## Building

| Symptom | Cause | Fix |
| --- | --- | --- |
| Many [`DASDKDUP001`](./reference/codes.md#dasdkdup001) errors right after installing | `Directory.Packages.props` repeats versions the kit provides | delete those `PackageVersion` lines, or override the kit's `DASDK_PackageVersion_*` property ([Build](./reference/build.md#central-package-versions)) |
| The version is `9999.0.0` | a developer-machine build (no `GITHUB_RUN_ID`, no `CI_PIPELINE_ID`, no `DASDK_DeferredVersion`) | expected; `-p:DASDK_IsDevEnv=False` builds as CI ([Versioning](./reference/versioning.md)) |
| Every GitLab CI build gets `9999.0.0` | the GitLab module is off, so nothing reads `CI_PIPELINE_ID` | remove `DASDK_Module_GitLab=false` above the `Sdk.props` import ([GitLab CI](./reference/ci.md#gitlab)) |
| A pack fails with [`DASDKVER008`](./reference/codes.md#dasdkver008) | `DASDK_DeferredVersion=true` and the pack step got no run number | pass `DASDK_BuildNumber` or the CI run variables to the pack step ([Deferred versions](./reference/versioning.md#deferred-versions)) |
| `dotnet msbuild -getProperty:Version` prints `unknown placeholder: …` | a version template uses a placeholder the engine does not know | fix the template; a real build stops with [`DASDKVER002`](./reference/codes.md#dasdkver002) |
| Restore fails on a tag build with [`DASDKVER006`](./reference/codes.md#dasdkver006) | the tag is not a SemVer 2.0 version | delete the tag and the release, tag again (`v2.1.0`, `v2.1.0-beta.1`) |
| [`DASDKSHARED006`](./reference/codes.md#dasdkshared006) / [`007`](./reference/codes.md#dasdkshared007) after moving `TargetFrameworks` to `Directory.Build.props` | the csproj still repeats the value | delete it from the csproj |
| [`DASDKSHARED020`](./reference/codes.md#dasdkshared020) locally, but CI is green | a csproj changes `TreatWarningsAsErrors`; the check runs on developer machines only | align the csproj, or set `DASDK_SkipAudit_TreatWarningsAsErrors=True` |
| An analyzer project builds for the shared target frameworks and references no Roslyn package | the Roslyn module is off, or the role's props are not imported | set `DASDK_Module_Roslyn=true` and add `<Import Project="$(CodeAnalyzerCommonPropsPath)" />` ([Roslyn](./how-tos/roslyn.md#wiring-a-project)) |
| Restore fails with `NU1010` for `Microsoft.CodeAnalysis.*` in a Roslyn project | the kit pins no Roslyn version | add the `PackageVersion` items to `Directory.Packages.props` ([Roslyn](./how-tos/roslyn.md#package-versions)) |
| `IsNET8` is empty in a csproj `PropertyGroup` of a single-framework project | the constants are known in the props phase only for multi-targeted inner builds | test them in item and target conditions or in `Directory.Build.targets` ([Build](./reference/build.md#target-framework-constants)) |

## Testing

| Symptom | Cause | Fix |
| --- | --- | --- |
| [`DASDKTEST013`](./reference/codes.md#dasdktest013) | the csproj sets `IsTestsProject` | rename the project to `*.Tests`, or use `$(TestsProjectCommonPropsPath)` ([Testing](./reference/testing.md#which-projects-are-test-projects)) |
| `dotnet test` on SDK 10 rejects `--solution`, `--coverage` or `--report-trx` | without the runner in `global.json` it runs in VSTest mode | add `"test": { "runner": "Microsoft.Testing.Platform" }` ([Microsoft.Testing.Platform mode](https://learn.microsoft.com/dotnet/core/testing/unit-testing-with-dotnet-test)) |
| NSubstitute cannot mock an internal type | the project under test is not exposing internals | keep `InternalsVisibleToAllTestsProjects` on and the test project under `DASDK_TestsDir` ([Testing](./reference/testing.md#internalsvisibleto)) |

## Packing

| Symptom | Cause | Fix |
| --- | --- | --- |
| The package has no release-notes link on GitHub Enterprise or another host | the release-notes default exists only for `github.com` and GitLab hosts | set `PackageReleaseNotes` ([Packaging](./reference/packaging.md#package-metadata)) |
