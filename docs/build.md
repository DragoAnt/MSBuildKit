# Core: build defaults and checks

What the `Core` module sets for every project, and the checks that keep a repository consistent. `Core` cannot be switched off. Every default yields to a value you set ([load order](./modules.md#load-order)); every property is in the [property reference](./reference/properties.md).

## Language and product defaults

| Property | Default |
| --- | --- |
| [`Nullable`](https://learn.microsoft.com/dotnet/csharp/language-reference/compiler-options/language#nullable), [`ImplicitUsings`](https://learn.microsoft.com/dotnet/core/project-sdk/overview#implicit-using-directives) | `enable` |
| [`LangVersion`](https://learn.microsoft.com/dotnet/csharp/language-reference/configure-language-version) | `latest` |
| [`EnforceCodeStyleInBuild`](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/overview#code-style-analysis) | `True` |
| `GeneratePackageOnBuild` | `False` |
| `AssemblyTitle` | the project name |
| `Authors`, `LegalTrademarks` | `$(ManufacturerName)` |
| `Company` | `$(FullManufacturerName)` |
| `Copyright` | `Copyright (c) <current UTC year> $(FullManufacturerName)` — no "All rights reserved", which contradicts an open-source licence |

`IsPackable` is `false` and `TreatWarningsAsErrors` is not set; what each layer changes: [Customizing](./customizing.md#the-owner-layer).

## Developer machine or CI

`DASDK_IsDevEnv` is `True` unless the GitHub module sees `GITHUB_RUN_ID`, which GitHub Actions sets for every job, the GitLab module sees `CI_PIPELINE_ID`, or `DASDK_DeferredVersion=true` ([deferred versions](./versioning.md#deferred-versions)). It decides:

| | Developer machine | CI |
| --- | --- | --- |
| Version | `9999.0.0` | from the tag, pull request or run ([Versioning](./versioning.md)) |
| [`ContinuousIntegrationBuild`](https://learn.microsoft.com/dotnet/core/project-sdk/msbuild-props#continuousintegrationbuild) | unset (PDBs keep real paths) | `true` for a packed project ([Packaging](./packaging.md#build-settings-for-every-project)) |
| Local secrets | created from templates | not touched ([Local files](./local-files.md)) |
| `TreatWarningsAsErrors` drift check | on | off: CI passes its own `-p:TreatWarningsAsErrors` |

Set `DASDK_IsDevEnv` yourself to build "as CI" locally (`-p:DASDK_IsDevEnv=False`).

## Roots, branch and commit

| Property | Value |
| --- | --- |
| `DASDK_SlnFileDirectory` | the repository root, ending with `/`: the folder of the nearest `global.json`, else of the nearest `Directory.Build.props` ([SDK](./sdk.md#the-repository-root)). A value you set before the kit import wins |
| `DASDK_SlnFileName` | the solution name without extension, when building a `.slnx` |
| `DASDK_GitRoot` | the nearest folder above the project with a `.git` (worktrees included) |
| `DASDK_ToolkitDir`, `DASDK_ToolkitMSBuildDir` | the SDK package's `Sdk/` and `Sdk/msbuild/` in the NuGet packages folder; absolute, ending with `/` |
| `DASDK_ProjectObjDir` | the project's `obj` folder, absolute |
| `DASDK_Branch` | on GitHub Actions `GITHUB_HEAD_REF` (pull requests) or `GITHUB_REF_NAME`; on GitLab CI `CI_COMMIT_REF_NAME` ([CI](./ci.md)); else read from `.git/HEAD`; else `unknown-branch` |
| `DASDK_IsStableBranch` | `true` when `DASDK_Branch` matches `DASDK_IsStableBranchRegex` (case-insensitive), `^main$` by default |
| `DASDK_CommitSha` | `GITHUB_SHA` on CI, empty on a developer machine |

The kit imports these files from `DASDK_SlnFileDirectory` when they exist: `Directory.Version.props`, `Directory.GlobalUsings.props` / `.targets` and `Directory.Packages.Metadata.targets` ([Customizing](./customizing.md#extension-files)).

## Target frameworks declared once

Declare `TargetFramework` or `TargetFrameworks` once, in `Directory.Build.props` above the kit import, and leave it out of the projects. A project that needs the other shape declares only that one; the kit clears the shared value of the shape the project does not use, so a library can multi-target while one tool project targets a single framework (the feature `Core.TfmRoutine`, with the checks below). The props phase reads the two files as text for this, because the SDK fixes cross-targeting before the targets phase.

| Code | When |
| --- | --- |
| [`DASDKSHARED006`](./reference/codes.md#dasdkshared006), [`DASDKSHARED007`](./reference/codes.md#dasdkshared007) | error: the csproj repeats the shared `TargetFramework` / `TargetFrameworks` value |
| [`DASDKSHARED008`](./reference/codes.md#dasdkshared008), [`DASDKSHARED009`](./reference/codes.md#dasdkshared009) | warning: the csproj sets a different value of the same shape; `<NoWarn>$(NoWarn);DASDKSHARED008;DASDKSHARED009</NoWarn>` accepts it |
| [`DASDKSHARED010`](./reference/codes.md#dasdkshared010) | error: the csproj declares both shapes |

`DASDK_GuardXmlPeekRoutine=False` and `DASDK_GuardXmlPeekAudit=False` turn off a cheap text pre-check and always parse the csproj; leave them alone unless a declaration is missed.

## Target framework constants

Core sets these to `True` for conditions in items, targets and `Directory.Build.targets`:

| Property | `True` when `TargetFramework` is |
| --- | --- |
| `IsNET7` … `IsNET14` | `net7.0` … `net14.0` |
| `IsNET7_OR_GREATER` … `IsNET14_OR_GREATER` | that version or later, up to `net14.0` |
| `IsNETSTANDARD20`, `IsNETSTANDARD21`, `IsNETSTANDARD` | `netstandard2.0`, `netstandard2.1`, either |
| `IsNETFRAMEWORK` | `net48` (only that one) |
| `IsNETFRAMEWORK_OR_STANDARD` | `IsNETFRAMEWORK` or `IsNETSTANDARD` |

`TargetFrameworkVersionMajor` holds `7` … `14`. They are evaluated twice: in the props phase, where only a multi-targeted inner build knows its framework, and again in the targets phase, after the csproj body, where a single `TargetFramework` is known too. A `PropertyGroup` in the csproj itself runs between the two and cannot rely on them for a single-framework project.

```xml
<ItemGroup Condition="'$(IsNET8_OR_GREATER)'=='True'">
  <PackageReference Include="System.IO.Hashing" />
</ItemGroup>
```

## Global usings

The feature `Core.GlobalUsings`: every project except analyzers and source generators gets `global using` for `System.Diagnostics.CodeAnalysis` and `System.Runtime.CompilerServices`, and `global using static` for `System.Runtime.CompilerServices.MethodImplOptions` and (not on `netstandard2.0`) `System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes`. `DASDK_IncludeCodeAnalysisGlobalUsings=False` turns them off. Add your own in `Directory.GlobalUsings.props` / `.targets` next to the solution.

A project with `ExcludeFromCodeCoverage=true` gets the [`[ExcludeFromCodeCoverage]`](https://learn.microsoft.com/dotnet/api/system.diagnostics.codeanalysis.excludefromcodecoverageattribute) assembly attribute; test projects set it by default.

## Central package versions

The modules that add package references also provide their versions: as `PackageVersion` items with [central package management](https://learn.microsoft.com/nuget/consume-packages/central-package-management), else on the `PackageReference` itself when it has no version. Each version is a property you can override, `DASDK_PackageVersion_<Package>` (lists: [Testing](./testing.md#package-versions), [Implicit packages](./implicit-packages.md)); `DASDK_ImplicitPackageVersions=False` turns them all off. One set of versions serves every supported .NET SDK and target framework: the self-test restores, builds and runs them on each supported SDK line for `net8.0` to that line's framework, so nothing switches by SDK or framework. Source Link is not among them: the .NET SDK brings it for GitHub and GitLab. A `PackageVersion` of yours for the same id fails restore with [`DASDKDUP001`](./reference/codes.md#dasdkdup001) (the feature `Core.ImplicitVersionsAudit`; bypass: `DASDK_SkipAudit_ImplicitPackageDuplicates=True`).

The feature `Core.BuildOnlyPackages`: `PrivateAssets=all` is set on references to `Fody`, `ConfigureAwait.Fody`, `IgnoresAccessChecksToGenerator`, `Grpc.Tools`, `Microsoft.EntityFrameworkCore.Design` and `Microsoft.EntityFrameworkCore.Tools`, so these build-time tools never become package dependencies. Add your own `Update` items in `Directory.Packages.Metadata.targets`.

## Reference checks

**Banned and discouraged packages** (the feature `Core.ReferenceAudits`, with the allow-list mode). Each `DASDK_RestrictPackageReference` item names a package:

```xml
<ItemGroup>
  <DASDK_RestrictPackageReference Include="Acme.Legacy" Type="Error" Message="Use Acme.Core." />
  <DASDK_RestrictPackageReference Include="Newtonsoft.Json" Type="Warning" Message="Prefer System.Text.Json." />
</ItemGroup>
```

A reference to a `Type="Error"` package fails with [`DASDKRES001`](./reference/codes.md#dasdkres001), a `Type="Warning"` one warns with [`DASDKRES002`](./reference/codes.md#dasdkres002). `SkipGlobalRestriction="True"` on one `PackageReference` allows it (an error becomes a warning). No package is banned unless you list it.

**Allow-list mode.** With `DASDK_RestrictProjectReferences=True` (or `DASDK_RestrictPackageReferences`, or `DASDK_RestrictReferences` for both) every reference must carry `Allowed="True"`, else [`DASDKRES003`](./reference/codes.md#dasdkres003) / [`DASDKRES004`](./reference/codes.md#dasdkres004). Off by default.

**Prerelease dependencies on a stable branch** (the feature `Core.PrereleaseCheck`). On a stable branch a reference to a prerelease version of a package whose id starts with `DASDK_PrereleasePackagePrefix` (empty by default, and then nothing is checked) warns with [`DASDKPRE001`](./reference/codes.md#dasdkpre001); `<WarningsAsErrors>$(WarningsAsErrors);DASDKPRE001</WarningsAsErrors>` makes it an error.

**`TreatWarningsAsErrors` drift** (the feature `Core.TwaeAudit`). On a developer machine a csproj that changes the shared `TreatWarningsAsErrors` fails with [`DASDKSHARED020`](./reference/codes.md#dasdkshared020); `DASDK_SkipAudit_TreatWarningsAsErrors=True` allows it.

## Retired names

A property or item set under its spelling before 11.0.0 (`MSKit_<Name>`) stops the build with [`DASDKCORE005`](./reference/codes.md#dasdkcore005) naming the new spelling, and a part switch of the releases before modules (`DASDK_Part_<Name>`) with [`DASDKCORE007`](./reference/codes.md#dasdkcore007) naming the module that replaced it. Both lists come from the SDK's configuration (`retired-prefix MSKit_`, `old-part-switches all` in [`sdk.conf`](../sdk.conf)); `da-sdk-gen generate` writes a guard line for every public name, the old spelling written with a character reference. A [copy](./generate-sdk.md) has neither check unless its configuration asks for one.
