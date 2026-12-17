# Troubleshooting

Symptoms, their cause, and the fix. A kit warning or error code such as `MSKITVER006` is explained in the [code reference](./reference/codes.md), and the code links to its section.

## SDK delivery

| Symptom | Cause | Fix |
| --- | --- | --- |
| `MSB4236: The SDK 'DragoAnt.MSBuildKit.Sdk' specified could not be found` | the version in `global.json` is not on any feed in `nuget.config`, or the feed cannot be reached (then the error says `No packages exist with this id in source(s): …` after a warning `Unable to load the service index for source …`) | check the version on the [releases page](https://github.com/DragoAnt/MSBuildKit/releases) and the feed; a clean machine needs the feed before its first build ([SDK delivery](./sdk.md#how-msbuild-finds-the-sdk)) |
| The IDE still builds with the old kit after you changed `global.json` | the IDE resolved the SDK when it loaded the solution | close and reopen the solution. A command-line build picked up the new pin without anything else (measured); `dotnet build-server shutdown` may help an IDE or a long-lived build server (not verified) ([Pinning and updating](./sdk.md#pinning-and-updating)) |
| A repacked local SDK changes nothing | that version is already in the NuGet packages folder and is not downloaded again | pack under a new version ([Testing a local build](./sdk.md#testing-a-local-build)) |
| `MSKit_Part_<Name>` has no effect | it is set below the `Sdk.props` import or in a csproj, after the kit chose its parts | set it in `Directory.Build.props` above the import ([Choosing parts](./parts.md#choosing-parts)) |
| Local-file templates or `Directory.Version.props` are not found in one folder of the repository | a `global.json` below the root makes that folder the root for its projects | set `MSKit_SlnFileDirectory` ([The repository root](./sdk.md#the-repository-root)) |
| `MSB4236` with "no version specified in the project or global.json" for one folder | a nested `global.json` without the `msbuild-sdks` entry | add the entry there too |
| Extension files next to the `.slnx` are not found after moving to the SDK | in SDK delivery the root is the `global.json` folder, not the `.slnx` folder | move `global.json` next to the `.slnx`, or set `MSKit_SlnFileDirectory` |
| The kit version is not the one in `global.json` | a [company SDK](./company-sdk.md) imports the kit with a `Version` of its own; that `Version` wins and the `global.json` entry is ignored without a warning | remove the kit's entry from `global.json`; the company SDK names the version |

## Updating plain files

| Symptom | Cause | Fix |
| --- | --- | --- |
| `update.sh` stops with `syntax error` or `unexpected EOF`; `kit.json` still names the old version | an update started from 0.2.0 or earlier runs the old script, which the new copy overwrites while it runs | run the same command once more |
| `SHA-256 mismatch … expected … (kit.json or --sha256)` | the release zip differs from the one pinned in `kit.json` for the same version | find out why the release changed before installing; `--sha256` with the new hash accepts it |
| `update.sh` without `--version` installs the version you already have | it reinstalls the pinned version | pass `--version <x.y.z>` ([Install and update](./install-and-update.md)) |
| `'<Part>' is a default part and cannot be removed` | default parts are always installed | — |
| After an update, `NoWarn`, `WarningsAsErrors`, `WarningsNotAsErrors` or `MSKit_SkipPackageChecks` no longer affect a kit code | codes lost the underscore after the prefix (`MSKITVER006`) | rename the entries; each section of the [code reference](./reference/codes.md) names the code's former spelling |

## Building

| Symptom | Cause | Fix |
| --- | --- | --- |
| Many [`MSKITDUP001`](./reference/codes.md#mskitdup001) errors right after installing | `Directory.Packages.props` repeats versions the kit provides | delete those `PackageVersion` lines, or override the kit's `MSKit_PackageVersion_*` property ([Build](./build.md#central-package-versions)) |
| The version is `9999.0.0` | a developer-machine build (no `GITHUB_RUN_ID`, no `CI_PIPELINE_ID` with Vcs.GitLab on, no `MSKit_DeferredVersion`) | expected; `-p:MSKit_IsDevEnv=False` builds as CI ([Versioning](./versioning.md)) |
| Every GitLab CI build gets `9999.0.0` | the Vcs.GitLab part is off, so nothing reads `CI_PIPELINE_ID` | set `MSKit_Part_Vcs_GitLab=true` above the `Sdk.props` import, or `update.sh --add Vcs.GitLab` ([GitLab CI](./versioning.md#gitlab-ci)) |
| A pack fails with [`MSKITVER008`](./reference/codes.md#mskitver008) | `MSKit_DeferredVersion=true` and the pack step got no run number | pass `MSKit_BuildNumber` or the CI run variables to the pack step ([Deferred versions](./versioning.md#deferred-versions)) |
| The build fails with [`MSKITCORE002`](./reference/codes.md#mskitcore002) | `MSKit_Part_Core` or `MSKit_Part_Trunk` is set to something other than `true` | remove the setting; these parts cannot be switched off |
| Every xunit.v3 test project fails with [`MSKITTEST005`](./reference/codes.md#mskittest005) though it targets net8.0 or later | `-p:MSKit_Part_TfmConstants=false` on the command line: a `-p:` value is final, so `Testing` cannot turn it back on | drop the `-p:`; set in `Directory.Build.props`, `Testing` turns `TfmConstants` back on |
| `dotnet msbuild -getProperty:Version` prints `unknown placeholder: …` | a version template uses a placeholder the engine does not know | fix the template; a real build stops with [`MSKITVER002`](./reference/codes.md#mskitver002) |
| Restore fails on a tag build with [`MSKITVER006`](./reference/codes.md#mskitver006) | the tag is not a SemVer 2.0 version | delete the tag and the release, tag again (`v2.1.0`, `v2.1.0-beta.1`) |
| [`MSKITSHARED006`](./reference/codes.md#mskitshared006) / [`007`](./reference/codes.md#mskitshared007) after moving `TargetFrameworks` to `Directory.Build.props` | the csproj still repeats the value | delete it from the csproj |
| [`MSKITSHARED020`](./reference/codes.md#mskitshared020) locally, but CI is green | a csproj changes `TreatWarningsAsErrors`; the check runs on developer machines only | align the csproj, or set `MSKit_SkipAudit_TreatWarningsAsErrors=True` |
| [`MSKITROSLYN001`](./reference/codes.md#mskitroslyn001)-`003` on a project that is not a Roslyn component | its name ends in `.Analyzers`, `.CodeFixes` or `.SourceGenerator` | rename it, or set `MSKit_Disable<Role>AutoDetect=true` in `Directory.Build.props` above the kit import ([Roslyn](./roslyn.md#wiring-a-project)) |
| An `*.Analyzers` project builds for the shared target frameworks and references no Roslyn package | the role's props are not imported | add `<Import Project="$(CodeAnalyzerCommonPropsPath)" />` ([Roslyn](./roslyn.md#wiring-a-project)) |
| `IsNET8` is empty in a csproj `PropertyGroup` of a single-framework project | the constants are known in the props phase only for multi-targeted inner builds | test them in item and target conditions or in `Directory.Build.targets` ([Build](./build.md#target-framework-constants)) |

## Testing

| Symptom | Cause | Fix |
| --- | --- | --- |
| [`MSKITTEST013`](./reference/codes.md#mskittest013) | the csproj sets `IsTestsProject` | rename the project to `*.Tests`, or use `$(TestsProjectCommonPropsPath)` ([Testing](./testing.md#which-projects-are-test-projects)) |
| `dotnet test` on SDK 10 rejects `--solution`, `--coverage` or `--report-trx` | without the runner in `global.json` it runs in VSTest mode | add `"test": { "runner": "Microsoft.Testing.Platform" }` ([Microsoft.Testing.Platform mode](https://learn.microsoft.com/dotnet/core/testing/unit-testing-with-dotnet-test)) |
| NSubstitute cannot mock an internal type | the project under test is not exposing internals | keep `InternalsVisibleToAllTestsProjects` on and the test project under `MSKit_TestsDir` ([Testing](./testing.md#internalsvisibleto)) |

## Packing

| Symptom | Cause | Fix |
| --- | --- | --- |
| `dotnet pack` passes locally and fails on CI with `MSKITPKG` errors | the checks are warnings on a developer machine and errors on CI | fix the warnings the local pack prints ([Packaging](./packaging.md#checks)) |
| [`MSKITPKG016`](./reference/codes.md#mskitpkg016) on GitHub Enterprise, GitLab or another host | the release-notes default exists only for `github.com` | set `PackageReleaseNotes`, or generate the readme with `MSKit_PackageReadmeFrom` ([Package readme](./package-readme.md)) |
| [`MSKITPKG021`](./reference/codes.md#mskitpkg021) for every image of a self-hosted GitLab | nuget.org shows images only from its allowed hosts | host the images elsewhere, or point `MSKit_RepoRawUrlTemplate` at an allowed host |
