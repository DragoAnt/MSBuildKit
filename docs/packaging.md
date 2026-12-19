# Packaging

The Packaging part sets what nuget.org expects from a package and checks it on `dotnet pack`. Every default yields to a value you set. The rules come from Microsoft's [package authoring best practices](https://learn.microsoft.com/nuget/create-packages/package-authoring-best-practices) and [package readme on nuget.org](https://learn.microsoft.com/nuget/nuget-org/package-readme-on-nuget-org).

## Build settings for every project

These apply to **all** projects, packable or not, so a library and the projects it references are built the same way:

| Property | Default | Why |
| --- | --- | --- |
| `PublishRepositoryUrl`, `EmbedUntrackedSources`, `Deterministic` | `true` | [Source Link](https://learn.microsoft.com/dotnet/standard/library-guidance/sourcelink) |
| `ContinuousIntegrationBuild` | `true` on CI only, so local PDBs keep real paths | [Source Link](https://learn.microsoft.com/dotnet/standard/library-guidance/sourcelink) |
| `GenerateDocumentationFile` | `True` | XML docs ship with the package |
| `NuGetAudit`, `NuGetAuditMode`, `NuGetAuditLevel` | `true`, `all`, `low` | [auditing packages](https://learn.microsoft.com/nuget/concepts/auditing-packages) |

## Package metadata

For projects with `IsPackable=True` (the owner layer makes that the default; test projects and code fixers are never packable):

| Property | Default | Rule |
| --- | --- | --- |
| `PackageId` | the project name | |
| `PackageLicenseExpression` | `MIT` (owner layer), unless `PackageLicenseFile` is set | [licensing](https://learn.microsoft.com/nuget/create-packages/package-authoring-best-practices#licensing) |
| `PackageRequireLicenseAcceptance` | `false` | |
| `Authors`, `Copyright` | the owner; `Copyright (c) <year> <owner>` ([Build](./build.md#language-and-product-defaults)) | [copyright](https://learn.microsoft.com/nuget/create-packages/package-authoring-best-practices#copyright) |
| `PackageIcon` | `PackageIconPath` (owner layer: the kit's `res/package.icon.png`, 128×128; PNG or JPEG) packed as `icon<extension, lowercased>` (`icon.png`, `icon.jpg`); a `PackageIcon` the project sets is kept. With the kit's icon, `DASDK_DefaultPackageIconUrl` also writes `PackageIconUrl` (nuget.org shows the embedded icon, older clients the URL) | [icon](https://learn.microsoft.com/nuget/create-packages/package-authoring-best-practices#icon) |
| `PackageReadmeFile` | generated from `DASDK_PackageReadmeFrom` ([Package readme](./package-readme.md)), else `package.readme.md` next to the csproj, else `README.md` next to it; packed as `readme.md`. `DASDK_PackageReadmeSourcePath` names another file | [README](https://learn.microsoft.com/nuget/create-packages/package-authoring-best-practices#readme) |
| `RepositoryType`, `RepositoryUrl`, `PackageProjectUrl` | `git`; `GITHUB_SERVER_URL/GITHUB_REPOSITORY` on GitHub Actions, else the git remote [Source Link](https://learn.microsoft.com/dotnet/standard/library-guidance/sourcelink) reads, without `.git` | [repository](https://learn.microsoft.com/nuget/create-packages/package-authoring-best-practices#repository-type-and-url) |
| `PackageReleaseNotes` | on a `https://github.com/` repository the tag's release page on a tag build, else its releases page; on other hosts the releases page the generated readme links (needs `DASDK_PackageReadmeFrom`). `DASDK_DefaultReleaseNotes=False` turns the default off | [release notes](https://learn.microsoft.com/nuget/create-packages/package-authoring-best-practices#release-notes) |
| `IncludeSymbols`, `SymbolPackageFormat` | `true`, `snupkg` — `false` when `IncludeBuildOutput=false` or `DebugType` is `embedded` / `none`, since there is no PDB to ship | [symbol packages](https://learn.microsoft.com/nuget/create-packages/symbol-packages-snupkg) |
| `EnablePackageValidation` | `true`; `DASDK_PackageValidationBaselineVersion` (or `PackageValidationBaselineVersion`) also compares against that release | [package validation](https://learn.microsoft.com/dotnet/fundamentals/apicompat/package-validation/overview) |

Folders named `build/`, `buildMultiTargeting/` and `buildTransitive/` next to the csproj are packed under the same names, so a package can ship [MSBuild props and targets](https://learn.microsoft.com/nuget/concepts/msbuild-props-and-targets) by dropping them there.

Set `DASDK_PackageValidationBaselineVersion` to the last published version once there is one; package validation then reports API breaks against it.

## Checks

`dotnet pack` runs nineteen checks on each packable project. They are **warnings on a developer machine and errors on CI** (`DASDK_PackageChecksAsErrors`, default `True` when `DASDK_IsDevEnv` is not); every message names the rule and how to skip it.

| Code | Fires when |
| --- | --- |
| [`DASDKPKG001`](./reference/codes.md#dasdkpkg001) | `Description` is missing, the SDK default, or the package id |
| [`DASDKPKG002`](./reference/codes.md#dasdkpkg002) | `Description` is shorter than `DASDK_PackageDescriptionMinLength` (30) |
| [`DASDKPKG003`](./reference/codes.md#dasdkpkg003) | no README is packed |
| [`DASDKPKG004`](./reference/codes.md#dasdkpkg004) | no `PackageTags` |
| [`DASDKPKG005`](./reference/codes.md#dasdkpkg005) | no icon |
| [`DASDKPKG006`](./reference/codes.md#dasdkpkg006) | no licence expression or file |
| [`DASDKPKG007`](./reference/codes.md#dasdkpkg007) | the deprecated `PackageLicenseUrl` is set |
| [`DASDKPKG008`](./reference/codes.md#dasdkpkg008) | the project sets the deprecated `PackageIconUrl` (the one `DASDK_DefaultPackageIconUrl` writes is not reported) |
| [`DASDKPKG009`](./reference/codes.md#dasdkpkg009) | the README has relative images |
| [`DASDKPKG010`](./reference/codes.md#dasdkpkg010) | the README contains HTML |
| [`DASDKPKG011`](./reference/codes.md#dasdkpkg011) | the README uses GitHub alerts (`> [!NOTE]`) |
| [`DASDKPKG012`](./reference/codes.md#dasdkpkg012) | the README loads images from a host nuget.org blocks |
| [`DASDKPKG013`](./reference/codes.md#dasdkpkg013) | the version is not SemVer 2.0 (`DASDK_SemVerRegex`) |
| [`DASDKPKG014`](./reference/codes.md#dasdkpkg014) | no repository or project URL |
| [`DASDKPKG015`](./reference/codes.md#dasdkpkg015) | the icon is not a 128×128 PNG or JPEG (`DASDK_PackageIconSize`) |
| [`DASDKPKG016`](./reference/codes.md#dasdkpkg016) | no `PackageReleaseNotes` |
| [`DASDKPKG017`](./reference/codes.md#dasdkpkg017) | the README has relative links |
| [`DASDKPKG018`](./reference/codes.md#dasdkpkg018) | an open-source licence with an "All rights reserved" copyright |
| [`DASDKPKG019`](./reference/codes.md#dasdkpkg019) | the README contains a Mermaid diagram |

Images, links, HTML and alerts inside a fenced block or inline code are ignored; a GitHub Actions workflow badge from `github.com` counts as an allowed image. The readme generator adds three warnings of its own, `DASDKPKG020`-`022`, which stay warnings on CI ([Package readme](./package-readme.md#warnings)).

**Skipping a check:** list its code in `DASDK_SkipPackageChecks` (`DASDKPKG004;DASDKPKG016`) or in `NoWarn`; `DASDK_SkipPackageChecks=All` skips them all. Set it in a csproj to skip for one package.
