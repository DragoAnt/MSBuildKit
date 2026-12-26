# Packaging defaults

The `Packaging` module (on by default, `DASDK_Module_Packaging`) sets what nuget.org expects from a package. Every default yields to a value you set. The rules come from Microsoft's [package authoring best practices](https://learn.microsoft.com/nuget/create-packages/package-authoring-best-practices) and [package readme on nuget.org](https://learn.microsoft.com/nuget/nuget-org/package-readme-on-nuget-org).

## Build settings for every project

These apply to **all** projects, packable or not, except where the table says so:

| Property | Default | Why |
| --- | --- | --- |
| `EmbedUntrackedSources`, `Deterministic` | `true` | [Source Link](https://learn.microsoft.com/dotnet/standard/library-guidance/sourcelink) |
| `ContinuousIntegrationBuild`, `DeterministicSourcePaths` | `true` on CI for a project with `IsPackable=True`. On a developer machine, and for an app or a test project, PDBs keep real paths: with `/_/` paths code coverage can report no module. Set `ContinuousIntegrationBuild` above the `Sdk.props` import to have it for every project | [Source Link](https://learn.microsoft.com/dotnet/standard/library-guidance/sourcelink) |
| `GenerateDocumentationFile` | `True` for a project packed by `Directory.Build.props` or by a plain `<IsPackable>true</IsPackable>` of its csproj (the feature `Packaging.CsprojDocumentation`); unset for any other, so a package's build files can turn it on | XML docs ship with the package |
| `NuGetAudit`, `NuGetAuditMode`, `NuGetAuditLevel` | `true`, `all`, `low` | [auditing packages](https://learn.microsoft.com/nuget/concepts/auditing-packages) |

## Package metadata

For projects with `IsPackable=True` (`false` unless a project or `Directory.Build.props` sets it; test projects and code fixers stay out of a shared `True`):

| Property | Default | Rule |
| --- | --- | --- |
| `PackageId` | the project name | |
| `Description` | the project name | [description](https://learn.microsoft.com/nuget/create-packages/package-authoring-best-practices#description) |
| `PublishRepositoryUrl` | `true` | [Source Link](https://learn.microsoft.com/dotnet/standard/library-guidance/sourcelink) |
| `PackageLicenseExpression` | none: set it, or `PackageLicenseFile` | [licensing](https://learn.microsoft.com/nuget/create-packages/package-authoring-best-practices#licensing) |
| `PackageRequireLicenseAcceptance` | `false` | |
| `Authors`, `Copyright` | `ManufacturerName`; `Copyright (c) <year> <FullManufacturerName>` ([Build](./build.md#language-and-product-defaults)) | [copyright](https://learn.microsoft.com/nuget/create-packages/package-authoring-best-practices#copyright) |
| `PackageIcon` | `PackageIconPath` (yours, 128×128 PNG or JPEG; none by default) packed as `icon<extension, lowercased>` (`icon.png`, `icon.jpg`); a `PackageIcon` the project sets is kept. With the icon of a company SDK, `DASDK_DefaultPackageIconUrl` also writes `PackageIconUrl` (nuget.org shows the embedded icon, older clients the URL) | [icon](https://learn.microsoft.com/nuget/create-packages/package-authoring-best-practices#icon) |
| `PackageReadmeFile` | `package.readme.md` next to the csproj, else `README.md` next to it; packed as `readme.md`. `DASDK_PackageReadmeSourcePath` names another file | [README](https://learn.microsoft.com/nuget/create-packages/package-authoring-best-practices#readme) |
| `RepositoryType`, `RepositoryUrl`, `PackageProjectUrl` | `git`; the CI's repository URL ([CiMetadata](./ci.md#cimetadata)), else the git remote [Source Link](https://learn.microsoft.com/dotnet/standard/library-guidance/sourcelink) reads, without `.git` | [repository](https://learn.microsoft.com/nuget/create-packages/package-authoring-best-practices#repository-type-and-url) |
| `PackageReleaseNotes` | on a `https://github.com/` repository the tag's release page on a tag build, else its releases page; on a GitLab host (`gitlab.com` or `DASDK_GitLabHost`) its `-/releases` page while `DASDK_ReleasesUrl` is `auto`. `DASDK_DefaultReleaseNotes=False` turns the default off | [release notes](https://learn.microsoft.com/nuget/create-packages/package-authoring-best-practices#release-notes) |
| `IncludeSymbols`, `SymbolPackageFormat` | `true`, `snupkg` — `false` when `IncludeBuildOutput=false` or `DebugType` is `embedded` / `none`, since there is no PDB to ship | [symbol packages](https://learn.microsoft.com/nuget/create-packages/symbol-packages-snupkg) |
| `EnablePackageValidation` | `true`; `DASDK_PackageValidationBaselineVersion` (or `PackageValidationBaselineVersion`) also compares against that release | [package validation](https://learn.microsoft.com/dotnet/fundamentals/apicompat/package-validation/overview) |

Folders named `build/`, `buildMultiTargeting/` and `buildTransitive/` next to the csproj are packed under the same names, so a package can ship [MSBuild props and targets](https://learn.microsoft.com/nuget/concepts/msbuild-props-and-targets) by dropping them there.

Set `DASDK_PackageValidationBaselineVersion` to the last published version once there is one; package validation then reports API breaks against it.

## What a package needs

A pack anywhere but on a developer machine, after Source Link has read the repository, stops or warns, each time with one line that lists everything missing:

| Code | When |
| --- | --- |
| [`DASDKPACK001`](./codes.md#dasdkpack001) | error: no owner (`ManufacturerName`, or `Authors` other than the project's name), no repository or project URL (not asked of a [deferred build](./versioning.md#deferred-versions), whose container may hold no `.git`), or no team where a company sets `DASDK_TeamRequired=true` |
| [`DASDKPACK002`](./codes.md#dasdkpack002) | warning: no `PackageLicenseExpression` or `PackageLicenseFile`, no `Description` of its own |

[`DASDKPACK003`](./codes.md#dasdkpack003) stops a pack on every machine when `PackageIconPath` names a file that is not there. A project with a `NuspecFile` of its own is not checked.

## Features

A [generated copy](../how-tos/generate-sdk.md) can leave any of these out:

| Feature | What it is |
| --- | --- |
| `Packaging.Readme` | the package readme from `package.readme.md` or `README.md` next to the csproj |
| `Packaging.Icon` | the default icon from `PackageIconPath`, and `DASDK_DefaultPackageIconUrl` |
| `Packaging.CsprojDocumentation` | the documentation file of a project packed by its csproj alone |
| `Packaging.Changes` | `PackageChangesFileEnabled=true` packs the project's `package.CHANGES.md` (`PackageChangesProjectFileName`) as `CHANGES.md` |
| `Packaging.Scaffold` | `DASDK_ScaffoldPackageFiles=True` writes a packed project's missing `package.readme.md`, and its changes file where that is packed, on a developer build, to fill in |
| `Packaging.ReleaseNotes` | the `PackageReleaseNotes` default from the repository's releases page |
| `Packaging.LicenseCheck`, `Packaging.DescriptionCheck` | the two parts of `DASDKPACK002` |
| `Packaging.NuGetAudit` | the `NuGetAudit` defaults |
