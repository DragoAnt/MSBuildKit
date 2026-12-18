# Code reference

Every warning and error the kit reports, one section per code. A code is the kit prefix, a family and a three-digit number with no separator (`DASDKVER006`); its section anchor is the code in lower case (`#dasdkver006`). Every warning and error carries a `HelpLink` to its section, which the terminal logger and IDEs show as a link on the code; `DASDK_CodesHelpBaseUrl` names the page the links point at ([property reference](./properties.md#machine-ci-and-paths)). Each section opens with the code's short title and names its default severity; the section says how to change or skip it. Tools read the same title, severity and opening sentence from the kit itself, as `BuildDiagnosticDescriptor` items ([diagnostic catalog](./diagnostic-catalog.md)).

Before 11.0.0 the prefix was `MSKIT`, and earlier releases put an underscore between the prefix and the family; each section names its former spellings, and `NoWarn`, `WarningsAsErrors`, `WarningsNotAsErrors` or `DASDK_SkipPackageChecks` entries that use one no longer match. `tools/rename-consumer.sh` renames them in a repository ([Renaming a repository](../company-modes.md#renaming-a-repository)). A code is never renumbered or reused: `VER003` is reserved, and no release reported it.

| Family | Part | Codes |
| --- | --- | --- |
| [Packaging](#packaging) | Packaging | `PKG001`-`PKG022` |
| [Versioning](#versioning) | Trunk | `VER001`, `VER002`, `VER004`, `VER006`-`VER008` |
| [References](#references) | Trunk | `DUP001`, `PRE001`, `RES001`-`RES004` |
| [Shared properties](#shared-properties) | Trunk | `SHARED006`-`SHARED010`, `SHARED020` |
| [.NET SDK](#net-sdk) | Core | `CORE004` |
| [Parts](#parts) | Core | `CORE002` |
| [Local files](#local-files) | Core | `CORE003` |
| [Renamed names](#renamed-names) | Core | `CORE005` |
| [Project types](#project-types) | Core | `CORE001`, `ROSLYN001`-`ROSLYN003` |
| [Testing](#testing) | Testing, Testing.XUnit.v3 | `TEST005`, `TEST010`-`TEST014`, `TEST020`-`TEST022`, `TEST025`, `TEST026`, `TEST030`, `TEST031` |
| [PackageAsProj](#packageasproj) | PackageAsProj | `PAP001`, `PAP002` |

## Packaging

`PKG001`-`PKG019` run on `dotnet pack` for packable projects: **warnings on a developer machine, errors on CI** (`DASDK_PackageChecksAsErrors`). Skip one with `DASDK_SkipPackageChecks=<code>` (several separated by `;`, all with `All`) or by adding the code to `NoWarn`. `PKG020`-`PKG022` come from the readme generator and stay warnings. Background: [Packaging](../packaging.md), [Package readme](../package-readme.md).

### DASDKPKG001

**Package has no real `Description`**

`DASDKPKG001` (formerly `MSKITPKG001`, `MSKIT_PKG001`) (warning, error on CI) — the package has no real `Description`: it is empty, the SDK's `Package Description`, the package id or the project name. Write one or two sentences on what the package does and what sets it apart; nuget.org search shows it first.

### DASDKPKG002

**Package `Description` is too short**

`DASDKPKG002` (formerly `MSKITPKG002`, `MSKIT_PKG002`) (warning, error on CI) — `Description` is shorter than `DASDK_PackageDescriptionMinLength` (30 characters). Say what it does and for whom, or lower the bar.

### DASDKPKG003

**Package has no README**

`DASDKPKG003` (formerly `MSKITPKG003`, `MSKIT_PKG003`) (warning, error on CI) — no README is packed. Add `package.readme.md` (or `README.md`) next to the csproj, or set `DASDK_PackageReadmeFrom`.

### DASDKPKG004

**Package has no `PackageTags`**

`DASDKPKG004` (formerly `MSKITPKG004`, `MSKIT_PKG004`) (warning, error on CI) — no `PackageTags`. Add a few search terms that are not already in the package id.

### DASDKPKG005

**Package has no icon**

`DASDKPKG005` (formerly `MSKITPKG005`, `MSKIT_PKG005`) (warning, error on CI) — no icon. Set `PackageIconPath` to a 128×128 PNG or JPEG, packed as `icon<extension, lowercased>`; the owner layer sets one for every package.

### DASDKPKG006

**Package has no licence**

`DASDKPKG006` (formerly `MSKITPKG006`, `MSKIT_PKG006`) (warning, error on CI) — no licence. Set `PackageLicenseExpression` to an [SPDX id](https://spdx.org/licenses/) or `PackageLicenseFile`.

### DASDKPKG007

**`PackageLicenseUrl` is deprecated**

`DASDKPKG007` (formerly `MSKITPKG007`, `MSKIT_PKG007`) (warning, error on CI) — the deprecated `PackageLicenseUrl` is set. Use `PackageLicenseExpression` or `PackageLicenseFile`.

### DASDKPKG008

**`PackageIconUrl` is deprecated**

`DASDKPKG008` (formerly `MSKITPKG008`, `MSKIT_PKG008`) (warning, error on CI) — the project sets the deprecated `PackageIconUrl`. Pack the image and use `PackageIcon` or `PackageIconPath`. To keep a URL for older clients, set `DASDK_DefaultPackageIconUrl` instead: the kit writes it only next to its own embedded icon, and that one is not reported.

### DASDKPKG009

**Package README has relative images**

`DASDKPKG009` (formerly `MSKITPKG009`, `MSKIT_PKG009`) (warning, error on CI) — the package README has relative images, which nuget.org does not render. Use absolute `https` URLs from an [allowed host](https://learn.microsoft.com/nuget/nuget-org/package-readme-on-nuget-org#allowed-domains-for-images-and-badges), or generate the readme with `DASDK_PackageReadmeFrom`.

### DASDKPKG010

**Package README contains HTML**

`DASDKPKG010` (formerly `MSKITPKG010`, `MSKIT_PKG010`) (warning, error on CI) — the package README contains HTML, which nuget.org does not render. Use Markdown.

### DASDKPKG011

**Package README uses GitHub alerts**

`DASDKPKG011` (formerly `MSKITPKG011`, `MSKIT_PKG011`) (warning, error on CI) — the package README uses GitHub alerts (`> [!NOTE]`), which nuget.org shows as plain quotes. Use a bold lead-in such as `**Note:**`.

### DASDKPKG012

**Package README loads images from a blocked host**

`DASDKPKG012` (formerly `MSKITPKG012`, `MSKIT_PKG012`) (warning, error on CI) — the package README loads images from a host nuget.org blocks. Host them on an allowed domain (`img.shields.io`, `raw.githubusercontent.com`, …).

### DASDKPKG013

**Package version is not SemVer 2.0**

`DASDKPKG013` (formerly `MSKITPKG013`, `MSKIT_PKG013`) (warning, error on CI) — the package version is not [SemVer 2.0](https://semver.org/) (`DASDK_SemVerRegex`).

### DASDKPKG014

**Package has no repository or project URL**

`DASDKPKG014` (formerly `MSKITPKG014`, `MSKIT_PKG014`) (warning, error on CI) — no repository or project URL. Set `RepositoryUrl`, or build from a git clone whose `origin` remote Source Link can read.

### DASDKPKG015

**Package icon has the wrong format or size**

`DASDKPKG015` (formerly `MSKITPKG015`, `MSKIT_PKG015`) (warning, error on CI) — the icon is not a PNG or JPEG of `DASDK_PackageIconSize` × `DASDK_PackageIconSize` pixels (128); the size is checked on both formats.

### DASDKPKG016

**Package has no `PackageReleaseNotes`**

`DASDKPKG016` (formerly `MSKITPKG016`, `MSKIT_PKG016`) (warning, error on CI) — no `PackageReleaseNotes`. The kit fills them on `github.com` and GitLab hosts (`gitlab.com`, `DASDK_GitLabHost`), and on any host the generated readme knows with `DASDK_PackageReadmeFrom`; elsewhere set them (a link to the changelog is enough).

### DASDKPKG017

**Package README has relative links**

`DASDKPKG017` (formerly `MSKITPKG017`, `MSKIT_PKG017`) (warning, error on CI) — the package README has relative links, which break on nuget.org. Use absolute URLs, or generate the readme with `DASDK_PackageReadmeFrom`.

### DASDKPKG018

**`Copyright` contradicts the open-source licence**

`DASDKPKG018` (formerly `MSKITPKG018`, `MSKIT_PKG018`) (warning, error on CI) — the package has an open-source licence expression, but its `Copyright` says "all rights reserved". Use `Copyright (c) YEAR OWNER`.

### DASDKPKG019

**Package README contains a Mermaid diagram**

`DASDKPKG019` (formerly `MSKITPKG019`, `MSKIT_PKG019`) (warning, error on CI) — the package README contains a Mermaid diagram, which nuget.org shows as code. Link to the diagram on the repository host instead.

### DASDKPKG020

**Package readme cannot be generated as asked**

`DASDKPKG020` (formerly `MSKITPKG020`, `MSKIT_PKG020`) (warning) — the readme cannot be generated as asked: the `DASDK_PackageReadmeFrom` file is missing, a `nuget:skip` / `nuget:only` marker is unbalanced, a link leaves the repository, or links cannot be rewritten (no repository URL, an unknown host or provider, no commit). The message names the line.

### DASDKPKG021

**Generated readme loads an image from a blocked host**

`DASDKPKG021` (formerly `MSKITPKG021`, `MSKIT_PKG021`) (warning) — a generated readme loads an image from a host nuget.org does not render images from; the message names the image and its README line.

### DASDKPKG022

**Repository is private or internal**

`DASDKPKG022` (formerly `MSKITPKG022`, `MSKIT_PKG022`) (warning) — the repository is private or internal (`DASDK_RepositoryVisibility`, else GitLab's `CI_PROJECT_VISIBILITY`), so the readme's links will not open for package readers.

## Versioning

Background: [Versioning](../versioning.md).

### DASDKVER001

**`Version` is declared in the project**

`DASDKVER001` (formerly `MSKITVER001`, `MSKIT_VER001`) (error) — the csproj declares `<Version>` while a template strategy renders the version, so the value would be ignored. Remove it and declare `VersionPrefix` in `Directory.Version.props`, or set `DASDK_VersionStrategy=Manual`.

### DASDKVER002

**Version template has an unknown placeholder**

`DASDKVER002` (formerly `MSKITVER002`, `MSKIT_VER002`) (error) — a version template uses an unknown placeholder. The message lists the valid ones ([placeholders](../versioning.md#placeholders)).

### DASDKVER004

**`VersionTag` is empty**

`DASDKVER004` (formerly `MSKITVER004`, `MSKIT_VER004`) (error) — `DASDK_VersionStrategy=VersionTag` but `VersionTag` is empty. Pass `-p:VersionTag=1.2.3`, or use `ReleaseTag`.

### DASDKVER006

**Release tag is not SemVer 2.0**

`DASDKVER006` (formerly `MSKITVER006`, `MSKIT_VER006`) (error, stops restore) — a tag build whose tag, after removing a leading `v`, is not [SemVer 2.0](https://semver.org/) (`DASDK_ReleaseTagRegex`). Delete the tag and its release and tag again (`v2.1.0`, `v2.1.0-beta.1`).

### DASDKVER007

**Release tag differs from `VersionPrefix`**

`DASDKVER007` (formerly `MSKITVER007`, `MSKIT_VER007`) (warning) — the tag's `MAJOR.MINOR.PATCH` differs from the `VersionPrefix` the repository declares. Bump `VersionPrefix` after the release so branch builds sort above it; `DASDK_SkipAudit_ReleaseTagPrefix=True` silences it.

### DASDKVER008

**Deferred version packed without a run number**

`DASDKVER008` (new) (error) — `DASDK_DeferredVersion` is true and the pack has no run number, so the version is only a placeholder. Pass the number to the pack step (`DASDK_BuildNumber`, or the CI's run variables such as `CI_PIPELINE_IID` or `GITHUB_RUN_NUMBER`), or an explicit `-p:Version` ([Deferred versions](../versioning.md#deferred-versions)).

## References

Background: [reference checks](../build.md#reference-checks), [central package versions](../build.md#central-package-versions).

### DASDKDUP001

**`PackageVersion` repeats one the kit provides**

`DASDKDUP001` (formerly `MSKITDUP001`, `MSKIT_DUP001`) (error, stops restore) — `Directory.Packages.props` declares a `PackageVersion` the kit already provides. Delete the line; to pin another version set the kit's `DASDK_PackageVersion_*` property, or turn the kit's versions off with `DASDK_ImplicitPackageVersions=False`. `DASDK_SkipAudit_ImplicitPackageDuplicates=True` skips the check.

### DASDKPRE001

**Prerelease package on a stable branch**

`DASDKPRE001` (formerly `MSKITPRE001`, `MSKIT_PRE001`) (warning) — a stable-branch build references a prerelease version of a package whose id starts with `DASDK_PrereleasePackagePrefix`. Use a stable version; `DASDK_PrereleasePackageCheckAsWarning=false` makes it an error.

### DASDKRES001

**Package reference is prohibited**

`DASDKRES001` (formerly `MSKITRES001`, `MSKIT_RES001`) (error) — a referenced package is banned by an `DASDK_RestrictPackageReference` item with `Type="Error"`. Remove it or use the suggested alternative; `SkipGlobalRestriction="True"` on the one `PackageReference` turns it into a warning.

### DASDKRES002

**Package reference is discouraged**

`DASDKRES002` (formerly `MSKITRES002`, `MSKIT_RES002`) (warning) — a referenced package is discouraged by an `DASDK_RestrictPackageReference` item with `Type="Warning"`. `SkipGlobalRestriction="True"` on the reference silences it.

### DASDKRES003

**Project reference is not allowed**

`DASDKRES003` (formerly `MSKITRES003`, `MSKIT_RES003`) (error) — with `DASDK_RestrictProjectReferences=True` (or `DASDK_RestrictReferences=True`), a `ProjectReference` lacks `Allowed="True"`.

### DASDKRES004

**Package reference is not allowed**

`DASDKRES004` (formerly `MSKITRES004`, `MSKIT_RES004`) (error) — with `DASDK_RestrictPackageReferences=True` (or `DASDK_RestrictReferences=True`), a `PackageReference` lacks `Allowed="True"`.

## Shared properties

Background: [target frameworks declared once](../build.md#target-frameworks-declared-once).

### DASDKSHARED006

**`TargetFramework` repeats the shared value**

`DASDKSHARED006` (formerly `MSKITSHARED006`, `MSKIT_SHARED006`) (error) — the csproj declares the same `TargetFramework` as `Directory.Build.props`. Delete it from the csproj.

### DASDKSHARED007

**`TargetFrameworks` repeats the shared value**

`DASDKSHARED007` (formerly `MSKITSHARED007`, `MSKIT_SHARED007`) (error) — the csproj declares the same `TargetFrameworks` as `Directory.Build.props`. Delete it from the csproj.

### DASDKSHARED008

**`TargetFramework` overrides the shared value**

`DASDKSHARED008` (formerly `MSKITSHARED008`, `MSKIT_SHARED008`) (warning) — the csproj overrides the shared `TargetFramework` with another value. Remove it, or accept it with `DASDK_SkipAudit_TargetFrameworkOverride=True` in the csproj.

### DASDKSHARED009

**`TargetFrameworks` overrides the shared value**

`DASDKSHARED009` (formerly `MSKITSHARED009`, `MSKIT_SHARED009`) (warning) — the csproj overrides the shared `TargetFrameworks` with another value. Remove it, or accept it with `DASDK_SkipAudit_TargetFrameworkOverride=True`.

### DASDKSHARED010

**Both `TargetFramework` and `TargetFrameworks` are declared**

`DASDKSHARED010` (formerly `MSKITSHARED010`, `MSKIT_SHARED010`) (error) — the csproj declares both `TargetFramework` and `TargetFrameworks` (an empty `<TargetFramework></TargetFramework>` counts). Keep one.

### DASDKSHARED020

**`TreatWarningsAsErrors` differs from the shared value**

`DASDKSHARED020` (formerly `MSKITSHARED020`, `MSKIT_SHARED020`) (error, developer machines only) — the csproj's final `TreatWarningsAsErrors` differs from the shared value. Align it, or set `DASDK_SkipAudit_TreatWarningsAsErrors=True`.

## .NET SDK

Background: [Supported .NET SDKs](../sdk.md#supported-net-sdks).

### DASDKCORE004

**The .NET SDK is older than the kit supports**

`DASDKCORE004` (error) — the build runs on a .NET SDK older than the oldest SDK line the kit supports. The build stops before restore. Install a supported .NET SDK and set it as the `sdk` version in `global.json`, or pin the kit release made for the SDK you use. `DASDK_MinimumNetSdk` holds the oldest supported line; setting it lower builds on an older SDK at your own risk, untested.

## Parts

Background: [Choosing parts](../parts.md#choosing-parts).

### DASDKCORE002

**A required part is switched off**

`DASDKCORE002` (error) — `DASDK_Part_Core` or `DASDK_Part_Trunk` is set to something other than true. They carry the version engine and the repository settings every other part reads; without them a local build silently gets a CI version or no version at all. Remove the setting from `Directory.Build.props` or the command line.

## Local files

Background: [Local files and secrets](../local-files.md).

### DASDKCORE003

**Local files are in the old folder**

`DASDKCORE003` (error) — the repository keeps local-file templates in the folder of a release before 11.0 and has no `.msbuild/.local/`. That folder is `.toolkit/.local/` or `.mskit/.local/`, and the error names the one it found. The local-file templates moved to `<root>/.msbuild/.local/`; move the folder there (`git mv .toolkit/.local .msbuild/.local`), or set `DASDK_Templates` in `Directory.Build.props`, above the `Sdk.props` import, to keep it where it is. The check runs only while `DASDK_Templates` has its default and a `Locals` part is on. It is decided when the project loads and fires before any `Locals` part writes a file, so a stopped build leaves nothing in `.msbuild/.local/` or in the user-secrets folder.

## Renamed names

11.0.0 renamed the kit's public properties and items from `MSKit_<Name>` to `DASDK_<Name>` and its codes from `MSKIT<FAMILY><nnn>` to `DASDK<FAMILY><nnn>`, with no aliases. Background: [Renaming a repository](../company-modes.md#renaming-a-repository).

### DASDKCORE005

**A property is set under a name this SDK does not read**

`DASDKCORE005` (error) — a public property or item is set under a name this SDK does not read: its name from an earlier version, or, in a copy with prefixes of its own, the kit's name. The message lists each such name with the spelling to use, for example `MSKit_<Name> is now DASDK_<Name>`; in a copy made with `--property-prefix NWB_`, also `DASDK_Part_EF is now NWB_Part_EF`. Rename each where it is set, or the whole repository with `tools/rename-consumer.sh`. The check sees a property set in a project or an imported file, with `-p:` or as an environment variable (in any letter case), and an item declared in a project or an imported file. It cannot see a property set to an empty value, nor one set inside a target, and it runs only in projects that import the SDK. A code under an old prefix in `NoWarn` or `WarningsAsErrors` is not reported: it just no longer matches.

## Project types

Background: [Roslyn components](../roslyn.md).

### DASDKCORE001

**Project name matches several project types**

`DASDKCORE001` (formerly `MSKITCORE001`, `MSKIT_CORE001`) (error) — the project name matches more than one detection regex (analyzer, code fix, source generator). Rename the project, narrow a `DASDK_*ProjectNameRegex`, or set the matching `DASDK_Disable*AutoDetect=true` in `Directory.Build.props` above the kit import.

### DASDKROSLYN001

**`Project.CodeAnalyzer` part is off**

`DASDKROSLYN001` (formerly `MSKITROSLYN001`, `MSKIT_ROSLYN001`) (error) — the name matches the analyzer regex, but the `Project.CodeAnalyzer` part is off. Set `DASDK_Part_Project_CodeAnalyzer=true` above the `Sdk.props` import, or rename the project, or set `DASDK_DisableCodeAnalyzerAutoDetect=true` in `Directory.Build.props` above the kit import.

### DASDKROSLYN002

**`Project.CodeFixer` part is off**

`DASDKROSLYN002` (formerly `MSKITROSLYN002`, `MSKIT_ROSLYN002`) (error) — the name matches the code-fix regex, but `Project.CodeFixer` is off. Switch the part on ([Choosing parts](../parts.md#choosing-parts)), rename, or set `DASDK_DisableCodeFixerAutoDetect=true` in `Directory.Build.props` above the kit import.

### DASDKROSLYN003

**`Project.SourceGenerator` part is off**

`DASDKROSLYN003` (formerly `MSKITROSLYN003`, `MSKIT_ROSLYN003`) (error) — the name matches the source-generator regex, but `Project.SourceGenerator` is off. Switch the part on ([Choosing parts](../parts.md#choosing-parts)), rename, or set `DASDK_DisableSourceGeneratorAutoDetect=true` in `Directory.Build.props` above the kit import.

## Testing

Background: [Testing](../testing.md).

### DASDKTEST005

**xUnit v3 needs net8.0 or later**

`DASDKTEST005` (formerly `MSKITTEST005`, `MSKIT_TEST005`) (error) — an xUnit v3 test project targets a framework older than net8.0.

### DASDKTEST010

**Test project props imported before `DASDK_TestingFramework` is set**

`DASDKTEST010` (formerly `MSKITTEST010`, `MSKIT_TEST010`) (error) — `$(TestsProjectCommonPropsPath)` was imported before `DASDK_TestingFramework` was set. Put the `PropertyGroup` above the `Import`.

### DASDKTEST011

**`DASDK_TestingFramework` changed after the test project props import**

`DASDKTEST011` (formerly `MSKITTEST011`, `MSKIT_TEST011`) (error) — `DASDK_TestingFramework` changed after `$(TestsProjectCommonPropsPath)` was imported. Move the `PropertyGroup` above the `Import`.

### DASDKTEST012

**No wiring for the testing framework**

`DASDKTEST012` (formerly `MSKITTEST012`, `MSKIT_TEST012`) (error) — no wiring exists for the `DASDK_TestingFramework` of an explicit test project. Use `xunit.v3`, or point `DASDK_TestingFramework_CommonPropsPath` at your own props file.

### DASDKTEST013

**`IsTestsProject` is set in the project**

`DASDKTEST013` (formerly `MSKITTEST013`, `MSKIT_TEST013`) (error) — the csproj sets `IsTestsProject` directly, too late for the props-phase wiring. Rename the project to match `DASDK_TestsProjectNameRegex`, or use the explicit endpoint `$(TestsProjectCommonPropsPath)`.

### DASDKTEST014

**Test project is marked as a test helper library**

`DASDKTEST014` (formerly `MSKITTEST014`, `MSKIT_TEST014`) (error) — the name matches the test-project regex, but the project is marked as a test helper library. Rename it (`Acme.TestUtils`), narrow the regex, or drop the helper-library flag.

### DASDKTEST020

**Test library props imported before `DASDK_TestingFramework` is set**

`DASDKTEST020` (formerly `MSKITTEST020`, `MSKIT_TEST020`) (error) — `$(TestsLibProjectCommonPropsPath)` was imported before `DASDK_TestingFramework` was set.

### DASDKTEST021

**`DASDK_TestingFramework` changed after the test library props import**

`DASDKTEST021` (formerly `MSKITTEST021`, `MSKIT_TEST021`) (error) — `DASDK_TestingFramework` changed after `$(TestsLibProjectCommonPropsPath)` was imported.

### DASDKTEST022

**No helper-library wiring for the testing framework**

`DASDKTEST022` (formerly `MSKITTEST022`, `MSKIT_TEST022`) (error) — no helper-library wiring exists for `DASDK_TestingFramework`. Use `xunit.v3`, or set `DASDK_TestingFramework_LibCommonPropsPath`.

### DASDKTEST025

**`DASDK_TestingFramework` is not set**

`DASDKTEST025` (formerly `MSKITTEST025`, `MSKIT_TEST025`) (error) — a test project or helper library has no `DASDK_TestingFramework`. Set it in `Directory.Build.props` (the owner layer sets `xunit.v3`).

### DASDKTEST026

**No part that is on wires the testing framework**

`DASDKTEST026` (formerly `MSKITTEST026`, `MSKIT_TEST026`) (error) — no part that is on wires the `DASDK_TestingFramework` value. Use `xunit.v3` (part `Testing.XUnit.v3`), or set `DASDK_TestingFramework_CommonPropsPath`.

### DASDKTEST030

**`DASDK_TestsDir` is empty**

`DASDKTEST030` (formerly `MSKITTEST030`, `MSKIT_TEST030`) (warning) — `DASDK_TestsDir` is empty, so `InternalsVisibleTo` cannot be added. Set it, or turn `InternalsVisibleToAllTestsProjects` off.

### DASDKTEST031

**`DASDK_TestsDir` does not exist**

`DASDKTEST031` (formerly `MSKITTEST031`, `MSKIT_TEST031`) (warning) — `DASDK_TestsDir` points at a folder that does not exist.

## PackageAsProj

Background: [PackageAsProj](../optional-parts.md#packageasproj).

### DASDKPAP001

**Package switched to a project is still resolved from the package**

`DASDKPAP001` (formerly `MSKITPAP001`, `MSKIT_PAP001`) (error) — a package switched to a `ProjectReference` is still resolved from the package. Run `dotnet restore --force`.

### DASDKPAP002

**Package switched back from a project is not restored**

`DASDKPAP002` (formerly `MSKITPAP002`, `MSKIT_PAP002`) (error) — a package switched back from a project is not restored yet. Run `dotnet restore --force`, or set `PackageAsProj_SkipChecks=True`.
