# Code reference

Every warning and error the kit reports, one section per code. A code is the kit prefix, a family and a three-digit number with no separator (`MSKITVER006`); its section anchor is the code in lower case (`#mskitver006`). Every warning and error carries a `HelpLink` to its section, which the terminal logger and IDEs show as a link on the code; `MSKit_CodesHelpBaseUrl` names the page the links point at ([property reference](./properties.md#machine-ci-and-paths)). Each section opens with the code's short title and names its default severity; the section says how to change or skip it. Tools read the same title, severity and opening sentence from the kit itself, as `BuildDiagnosticDescriptor` items ([diagnostic catalog](./diagnostic-catalog.md)).

Earlier releases put an underscore between the prefix and the family; each section names its former spelling, and `NoWarn`, `WarningsAsErrors`, `WarningsNotAsErrors` or `MSKit_SkipPackageChecks` entries that use it no longer match. A code is never renumbered or reused: `VER003` is reserved, and no release reported it.

| Family | Part | Codes |
| --- | --- | --- |
| [Packaging](#packaging) | Packaging | `PKG001`-`PKG022` |
| [Versioning](#versioning) | Trunk | `VER001`, `VER002`, `VER004`, `VER006`-`VER008` |
| [References](#references) | Trunk | `DUP001`, `PRE001`, `RES001`-`RES004` |
| [Shared properties](#shared-properties) | Trunk | `SHARED006`-`SHARED010`, `SHARED020` |
| [Parts](#parts) | Core | `CORE002` |
| [Project types](#project-types) | Core | `CORE001`, `ROSLYN001`-`ROSLYN003` |
| [Testing](#testing) | Testing, Testing.XUnit.v3 | `TEST005`, `TEST010`-`TEST014`, `TEST020`-`TEST022`, `TEST025`, `TEST026`, `TEST030`, `TEST031` |
| [PackageAsProj](#packageasproj) | PackageAsProj | `PAP001`, `PAP002` |

## Packaging

`PKG001`-`PKG019` run on `dotnet pack` for packable projects: **warnings on a developer machine, errors on CI** (`MSKit_PackageChecksAsErrors`). Skip one with `MSKit_SkipPackageChecks=<code>` (several separated by `;`, all with `All`) or by adding the code to `NoWarn`. `PKG020`-`PKG022` come from the readme generator and stay warnings. Background: [Packaging](../packaging.md), [Package readme](../package-readme.md).

### MSKITPKG001

**Package has no real `Description`**

`MSKITPKG001` (formerly `MSKIT_PKG001`) (warning, error on CI) — the package has no real `Description`: it is empty, the SDK's `Package Description`, the package id or the project name. Write one or two sentences on what the package does and what sets it apart; nuget.org search shows it first.

### MSKITPKG002

**Package `Description` is too short**

`MSKITPKG002` (formerly `MSKIT_PKG002`) (warning, error on CI) — `Description` is shorter than `MSKit_PackageDescriptionMinLength` (30 characters). Say what it does and for whom, or lower the bar.

### MSKITPKG003

**Package has no README**

`MSKITPKG003` (formerly `MSKIT_PKG003`) (warning, error on CI) — no README is packed. Add `package.readme.md` (or `README.md`) next to the csproj, or set `MSKit_PackageReadmeFrom`.

### MSKITPKG004

**Package has no `PackageTags`**

`MSKITPKG004` (formerly `MSKIT_PKG004`) (warning, error on CI) — no `PackageTags`. Add a few search terms that are not already in the package id.

### MSKITPKG005

**Package has no icon**

`MSKITPKG005` (formerly `MSKIT_PKG005`) (warning, error on CI) — no icon. Set `PackageIconPath` to a 128×128 PNG or JPEG, packed as `icon<extension, lowercased>`; the owner layer sets one for every package.

### MSKITPKG006

**Package has no licence**

`MSKITPKG006` (formerly `MSKIT_PKG006`) (warning, error on CI) — no licence. Set `PackageLicenseExpression` to an [SPDX id](https://spdx.org/licenses/) or `PackageLicenseFile`.

### MSKITPKG007

**`PackageLicenseUrl` is deprecated**

`MSKITPKG007` (formerly `MSKIT_PKG007`) (warning, error on CI) — the deprecated `PackageLicenseUrl` is set. Use `PackageLicenseExpression` or `PackageLicenseFile`.

### MSKITPKG008

**`PackageIconUrl` is deprecated**

`MSKITPKG008` (formerly `MSKIT_PKG008`) (warning, error on CI) — the project sets the deprecated `PackageIconUrl`. Pack the image and use `PackageIcon` or `PackageIconPath`. To keep a URL for older clients, set `MSKit_DefaultPackageIconUrl` instead: the kit writes it only next to its own embedded icon, and that one is not reported.

### MSKITPKG009

**Package README has relative images**

`MSKITPKG009` (formerly `MSKIT_PKG009`) (warning, error on CI) — the package README has relative images, which nuget.org does not render. Use absolute `https` URLs from an [allowed host](https://learn.microsoft.com/nuget/nuget-org/package-readme-on-nuget-org#allowed-domains-for-images-and-badges), or generate the readme with `MSKit_PackageReadmeFrom`.

### MSKITPKG010

**Package README contains HTML**

`MSKITPKG010` (formerly `MSKIT_PKG010`) (warning, error on CI) — the package README contains HTML, which nuget.org does not render. Use Markdown.

### MSKITPKG011

**Package README uses GitHub alerts**

`MSKITPKG011` (formerly `MSKIT_PKG011`) (warning, error on CI) — the package README uses GitHub alerts (`> [!NOTE]`), which nuget.org shows as plain quotes. Use a bold lead-in such as `**Note:**`.

### MSKITPKG012

**Package README loads images from a blocked host**

`MSKITPKG012` (formerly `MSKIT_PKG012`) (warning, error on CI) — the package README loads images from a host nuget.org blocks. Host them on an allowed domain (`img.shields.io`, `raw.githubusercontent.com`, …).

### MSKITPKG013

**Package version is not SemVer 2.0**

`MSKITPKG013` (formerly `MSKIT_PKG013`) (warning, error on CI) — the package version is not [SemVer 2.0](https://semver.org/) (`MSKit_SemVerRegex`).

### MSKITPKG014

**Package has no repository or project URL**

`MSKITPKG014` (formerly `MSKIT_PKG014`) (warning, error on CI) — no repository or project URL. Set `RepositoryUrl`, or build from a git clone whose `origin` remote Source Link can read.

### MSKITPKG015

**Package icon has the wrong format or size**

`MSKITPKG015` (formerly `MSKIT_PKG015`) (warning, error on CI) — the icon is not a PNG or JPEG of `MSKit_PackageIconSize` × `MSKit_PackageIconSize` pixels (128); the size is checked on both formats.

### MSKITPKG016

**Package has no `PackageReleaseNotes`**

`MSKITPKG016` (formerly `MSKIT_PKG016`) (warning, error on CI) — no `PackageReleaseNotes`. The kit fills them on `github.com` and GitLab hosts (`gitlab.com`, `MSKit_GitLabHost`), and on any host the generated readme knows with `MSKit_PackageReadmeFrom`; elsewhere set them (a link to the changelog is enough).

### MSKITPKG017

**Package README has relative links**

`MSKITPKG017` (formerly `MSKIT_PKG017`) (warning, error on CI) — the package README has relative links, which break on nuget.org. Use absolute URLs, or generate the readme with `MSKit_PackageReadmeFrom`.

### MSKITPKG018

**`Copyright` contradicts the open-source licence**

`MSKITPKG018` (formerly `MSKIT_PKG018`) (warning, error on CI) — the package has an open-source licence expression, but its `Copyright` says "all rights reserved". Use `Copyright (c) YEAR OWNER`.

### MSKITPKG019

**Package README contains a Mermaid diagram**

`MSKITPKG019` (formerly `MSKIT_PKG019`) (warning, error on CI) — the package README contains a Mermaid diagram, which nuget.org shows as code. Link to the diagram on the repository host instead.

### MSKITPKG020

**Package readme cannot be generated as asked**

`MSKITPKG020` (formerly `MSKIT_PKG020`) (warning) — the readme cannot be generated as asked: the `MSKit_PackageReadmeFrom` file is missing, a `nuget:skip` / `nuget:only` marker is unbalanced, a link leaves the repository, or links cannot be rewritten (no repository URL, an unknown host or provider, no commit). The message names the line.

### MSKITPKG021

**Generated readme loads an image from a blocked host**

`MSKITPKG021` (formerly `MSKIT_PKG021`) (warning) — a generated readme loads an image from a host nuget.org does not render images from; the message names the image and its README line.

### MSKITPKG022

**Repository is private or internal**

`MSKITPKG022` (formerly `MSKIT_PKG022`) (warning) — the repository is private or internal (`MSKit_RepositoryVisibility`, else GitLab's `CI_PROJECT_VISIBILITY`), so the readme's links will not open for package readers.

## Versioning

Background: [Versioning](../versioning.md).

### MSKITVER001

**`Version` is declared in the project**

`MSKITVER001` (formerly `MSKIT_VER001`) (error) — the csproj declares `<Version>` while a template strategy renders the version, so the value would be ignored. Remove it and declare `VersionPrefix` in `Directory.Version.props`, or set `MSKit_VersionStrategy=Manual`.

### MSKITVER002

**Version template has an unknown placeholder**

`MSKITVER002` (formerly `MSKIT_VER002`) (error) — a version template uses an unknown placeholder. The message lists the valid ones ([placeholders](../versioning.md#placeholders)).

### MSKITVER004

**`VersionTag` is empty**

`MSKITVER004` (formerly `MSKIT_VER004`) (error) — `MSKit_VersionStrategy=VersionTag` but `VersionTag` is empty. Pass `-p:VersionTag=1.2.3`, or use `ReleaseTag`.

### MSKITVER006

**Release tag is not SemVer 2.0**

`MSKITVER006` (formerly `MSKIT_VER006`) (error, stops restore) — a tag build whose tag, after removing a leading `v`, is not [SemVer 2.0](https://semver.org/) (`MSKit_ReleaseTagRegex`). Delete the tag and its release and tag again (`v2.1.0`, `v2.1.0-beta.1`).

### MSKITVER007

**Release tag differs from `VersionPrefix`**

`MSKITVER007` (formerly `MSKIT_VER007`) (warning) — the tag's `MAJOR.MINOR.PATCH` differs from the `VersionPrefix` the repository declares. Bump `VersionPrefix` after the release so branch builds sort above it; `MSKit_SkipAudit_ReleaseTagPrefix=True` silences it.

### MSKITVER008

**Deferred version packed without a run number**

`MSKITVER008` (new) (error) — `MSKit_DeferredVersion` is true and the pack has no run number, so the version is only a placeholder. Pass the number to the pack step (`MSKit_BuildNumber`, or the CI's run variables such as `CI_PIPELINE_IID` or `GITHUB_RUN_NUMBER`), or an explicit `-p:Version` ([Deferred versions](../versioning.md#deferred-versions)).

## References

Background: [reference checks](../build.md#reference-checks), [central package versions](../build.md#central-package-versions).

### MSKITDUP001

**`PackageVersion` repeats one the kit provides**

`MSKITDUP001` (formerly `MSKIT_DUP001`) (error, stops restore) — `Directory.Packages.props` declares a `PackageVersion` the kit already provides. Delete the line; to pin another version set the kit's `MSKit_PackageVersion_*` property, or turn the kit's versions off with `MSKit_ImplicitPackageVersions=False`. `MSKit_SkipAudit_ImplicitPackageDuplicates=True` skips the check.

### MSKITPRE001

**Prerelease package on a stable branch**

`MSKITPRE001` (formerly `MSKIT_PRE001`) (warning) — a stable-branch build references a prerelease version of a package whose id starts with `MSKit_PrereleasePackagePrefix`. Use a stable version; `MSKit_PrereleasePackageCheckAsWarning=false` makes it an error.

### MSKITRES001

**Package reference is prohibited**

`MSKITRES001` (formerly `MSKIT_RES001`) (error) — a referenced package is banned by an `MSKit_RestrictPackageReference` item with `Type="Error"`. Remove it or use the suggested alternative; `SkipGlobalRestriction="True"` on the one `PackageReference` turns it into a warning.

### MSKITRES002

**Package reference is discouraged**

`MSKITRES002` (formerly `MSKIT_RES002`) (warning) — a referenced package is discouraged by an `MSKit_RestrictPackageReference` item with `Type="Warning"`. `SkipGlobalRestriction="True"` on the reference silences it.

### MSKITRES003

**Project reference is not allowed**

`MSKITRES003` (formerly `MSKIT_RES003`) (error) — with `MSKit_RestrictProjectReferences=True` (or `MSKit_RestrictReferences=True`), a `ProjectReference` lacks `Allowed="True"`.

### MSKITRES004

**Package reference is not allowed**

`MSKITRES004` (formerly `MSKIT_RES004`) (error) — with `MSKit_RestrictPackageReferences=True` (or `MSKit_RestrictReferences=True`), a `PackageReference` lacks `Allowed="True"`.

## Shared properties

Background: [target frameworks declared once](../build.md#target-frameworks-declared-once).

### MSKITSHARED006

**`TargetFramework` repeats the shared value**

`MSKITSHARED006` (formerly `MSKIT_SHARED006`) (error) — the csproj declares the same `TargetFramework` as `Directory.Build.props`. Delete it from the csproj.

### MSKITSHARED007

**`TargetFrameworks` repeats the shared value**

`MSKITSHARED007` (formerly `MSKIT_SHARED007`) (error) — the csproj declares the same `TargetFrameworks` as `Directory.Build.props`. Delete it from the csproj.

### MSKITSHARED008

**`TargetFramework` overrides the shared value**

`MSKITSHARED008` (formerly `MSKIT_SHARED008`) (warning) — the csproj overrides the shared `TargetFramework` with another value. Remove it, or accept it with `MSKit_SkipAudit_TargetFrameworkOverride=True` in the csproj.

### MSKITSHARED009

**`TargetFrameworks` overrides the shared value**

`MSKITSHARED009` (formerly `MSKIT_SHARED009`) (warning) — the csproj overrides the shared `TargetFrameworks` with another value. Remove it, or accept it with `MSKit_SkipAudit_TargetFrameworkOverride=True`.

### MSKITSHARED010

**Both `TargetFramework` and `TargetFrameworks` are declared**

`MSKITSHARED010` (formerly `MSKIT_SHARED010`) (error) — the csproj declares both `TargetFramework` and `TargetFrameworks` (an empty `<TargetFramework></TargetFramework>` counts). Keep one.

### MSKITSHARED020

**`TreatWarningsAsErrors` differs from the shared value**

`MSKITSHARED020` (formerly `MSKIT_SHARED020`) (error, developer machines only) — the csproj's final `TreatWarningsAsErrors` differs from the shared value. Align it, or set `MSKit_SkipAudit_TreatWarningsAsErrors=True`.

## Parts

Background: [Choosing parts](../parts.md#choosing-parts).

### MSKITCORE002

**A required part is switched off**

`MSKITCORE002` (SDK delivery only) (error) — `MSKit_Part_Core` or `MSKit_Part_Trunk` is set to something other than true. They carry the version engine and the repository settings every other part reads; without them a local build silently gets a CI version or no version at all. Remove the setting from `Directory.Build.props` or the command line.

## Project types

Background: [Roslyn components](../roslyn.md).

### MSKITCORE001

**Project name matches several project types**

`MSKITCORE001` (formerly `MSKIT_CORE001`) (error) — the project name matches more than one detection regex (analyzer, code fix, source generator). Rename the project, narrow a `MSKit_*ProjectNameRegex`, or set the matching `MSKit_Disable*AutoDetect=true` in `Directory.Build.props` above the kit import.

### MSKITROSLYN001

**`Project.CodeAnalyzer` part is not installed**

`MSKITROSLYN001` (formerly `MSKIT_ROSLYN001`) (error) — the name matches the analyzer regex, but the `Project.CodeAnalyzer` part is not installed. Set `MSKit_Part_Project_CodeAnalyzer=true` (SDK) or run `sh .toolkit/update.sh --add Project.CodeAnalyzer` (plain files), or rename the project, or set `MSKit_DisableCodeAnalyzerAutoDetect=true` in `Directory.Build.props` above the kit import.

### MSKITROSLYN002

**`Project.CodeFixer` part is not installed**

`MSKITROSLYN002` (formerly `MSKIT_ROSLYN002`) (error) — the name matches the code-fix regex, but `Project.CodeFixer` is not installed. Switch the part on ([Choosing parts](../parts.md#choosing-parts)), rename, or set `MSKit_DisableCodeFixerAutoDetect=true` in `Directory.Build.props` above the kit import.

### MSKITROSLYN003

**`Project.SourceGenerator` part is not installed**

`MSKITROSLYN003` (formerly `MSKIT_ROSLYN003`) (error) — the name matches the source-generator regex, but `Project.SourceGenerator` is not installed. Switch the part on ([Choosing parts](../parts.md#choosing-parts)), rename, or set `MSKit_DisableSourceGeneratorAutoDetect=true` in `Directory.Build.props` above the kit import.

## Testing

Background: [Testing](../testing.md).

### MSKITTEST005

**xUnit v3 needs net8.0 or later**

`MSKITTEST005` (formerly `MSKIT_TEST005`) (error) — an xUnit v3 test project targets a framework older than net8.0.

### MSKITTEST010

**Test project props imported before `MSKit_TestingFramework` is set**

`MSKITTEST010` (formerly `MSKIT_TEST010`) (error) — `$(TestsProjectCommonPropsPath)` was imported before `MSKit_TestingFramework` was set. Put the `PropertyGroup` above the `Import`.

### MSKITTEST011

**`MSKit_TestingFramework` changed after the test project props import**

`MSKITTEST011` (formerly `MSKIT_TEST011`) (error) — `MSKit_TestingFramework` changed after `$(TestsProjectCommonPropsPath)` was imported. Move the `PropertyGroup` above the `Import`.

### MSKITTEST012

**No wiring for the testing framework**

`MSKITTEST012` (formerly `MSKIT_TEST012`) (error) — no wiring exists for the `MSKit_TestingFramework` of an explicit test project. Use `xunit.v3`, or point `MSKit_TestingFramework_CommonPropsPath` at your own props file.

### MSKITTEST013

**`IsTestsProject` is set in the project**

`MSKITTEST013` (formerly `MSKIT_TEST013`) (error) — the csproj sets `IsTestsProject` directly, too late for the props-phase wiring. Rename the project to match `MSKit_TestsProjectNameRegex`, or use the explicit endpoint `$(TestsProjectCommonPropsPath)`.

### MSKITTEST014

**Test project is marked as a test helper library**

`MSKITTEST014` (formerly `MSKIT_TEST014`) (error) — the name matches the test-project regex, but the project is marked as a test helper library. Rename it (`Acme.TestUtils`), narrow the regex, or drop the helper-library flag.

### MSKITTEST020

**Test library props imported before `MSKit_TestingFramework` is set**

`MSKITTEST020` (formerly `MSKIT_TEST020`) (error) — `$(TestsLibProjectCommonPropsPath)` was imported before `MSKit_TestingFramework` was set.

### MSKITTEST021

**`MSKit_TestingFramework` changed after the test library props import**

`MSKITTEST021` (formerly `MSKIT_TEST021`) (error) — `MSKit_TestingFramework` changed after `$(TestsLibProjectCommonPropsPath)` was imported.

### MSKITTEST022

**No helper-library wiring for the testing framework**

`MSKITTEST022` (formerly `MSKIT_TEST022`) (error) — no helper-library wiring exists for `MSKit_TestingFramework`. Use `xunit.v3`, or set `MSKit_TestingFramework_LibCommonPropsPath`.

### MSKITTEST025

**`MSKit_TestingFramework` is not set**

`MSKITTEST025` (formerly `MSKIT_TEST025`) (error) — a test project or helper library has no `MSKit_TestingFramework`. Set it in `Directory.Build.props` (the owner layer sets `xunit.v3`).

### MSKITTEST026

**No installed part wires the testing framework**

`MSKITTEST026` (formerly `MSKIT_TEST026`) (error) — no installed part wires the `MSKit_TestingFramework` value. Use `xunit.v3` (part `Testing.XUnit.v3`), or set `MSKit_TestingFramework_CommonPropsPath`.

### MSKITTEST030

**`MSKit_TestsDir` is empty**

`MSKITTEST030` (formerly `MSKIT_TEST030`) (warning) — `MSKit_TestsDir` is empty, so `InternalsVisibleTo` cannot be added. Set it, or turn `InternalsVisibleToAllTestsProjects` off.

### MSKITTEST031

**`MSKit_TestsDir` does not exist**

`MSKITTEST031` (formerly `MSKIT_TEST031`) (warning) — `MSKit_TestsDir` points at a folder that does not exist.

## PackageAsProj

Background: [PackageAsProj](../optional-parts.md#packageasproj).

### MSKITPAP001

**Package switched to a project is still resolved from the package**

`MSKITPAP001` (formerly `MSKIT_PAP001`) (error) — a package switched to a `ProjectReference` is still resolved from the package. Run `dotnet restore --force`.

### MSKITPAP002

**Package switched back from a project is not restored**

`MSKITPAP002` (formerly `MSKIT_PAP002`) (error) — a package switched back from a project is not restored yet. Run `dotnet restore --force`, or set `PackageAsProj_SkipChecks=True`.
