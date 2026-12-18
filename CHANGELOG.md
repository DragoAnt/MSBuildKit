# Changelog

All notable changes to this project are documented here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [SemVer](https://semver.org/).

## [Unreleased]

### Breaking changes

- **New prefixes: properties and items are `DASDK_<Name>`, codes `DASDK<FAMILY><nnn>`** (were `MSKit_` and `MSKIT`, help anchors `#dasdk…`; a target name with the prefix inside it carries `DASDK`). There are no aliases: a build that still sets a property or item under its old name stops with `DASDKCORE005`, which lists each one with its new name, and an old code in `NoWarn` or `WarningsAsErrors` no longer matches. `tools/rename-consumer.sh --repo <path>` renames a repository; it also switches one between the kit's and a copy's prefixes. See [Company modes](./docs/company-modes.md).
- **The kit ships only as an SDK.** [`DragoAnt.MSBuildKit.Sdk`](https://www.nuget.org/packages/DragoAnt.MSBuildKit.Sdk) replaces the plain files that `update.sh` / `update.ps1` installed into `.mskit/` (0.3.0 to 0.4.0) or `.toolkit/` (earlier): there is no release zip and no update script any more. A plain-files install keeps working at its version; moving it to the SDK is one pull request, step by step in [Migrating to the SDK](./docs/migrating-to-sdk.md).
- **Local-file templates live in `<root>/.msbuild/.local/`** instead of the kit folder's `.local/`. A repository that still has `.toolkit/.local/` or `.mskit/.local/` and no `.msbuild/.local/` fails with the new `DASDKCORE003`, before any `Locals` part writes a file, instead of building without its templates; move the folder, or set `DASDK_Templates` to keep it ([Local files](./docs/local-files.md)).
- **The repository root** is the folder of the nearest `global.json` (else of the nearest `Directory.Build.props`), no longer the `.slnx` folder or the folder that holds the kit; `DASDK_SlnFileDirectory` set before the import overrides it ([The repository root](./docs/sdk.md#the-repository-root)).
- `MSKit_KitDirName` is gone with the kit folder, and the `DASDKROSLYN001`..`003` messages name the `DASDK_Part_*` property to set instead of an update script.

### Added

- [`DragoAnt.MSBuildKit.Sdk`](https://www.nuget.org/packages/DragoAnt.MSBuildKit.Sdk): the kit as an MSBuild project SDK. Pin it in `global.json` (`"msbuild-sdks": { "DragoAnt.MSBuildKit.Sdk": "<version>" }`) and import `Sdk.props` / `Sdk.targets` from `Directory.Build.props` / `Directory.Build.targets`; no kit file is committed. The SDK is downloaded while projects load, so a clean machine needs the NuGet feed. See [SDK delivery](./docs/sdk.md) and [Getting started](./docs/getting-started.md).
- `DASDK_Part_<Name>` properties switch parts (`DASDK_Part_EF`, `DASDK_Part_Project_CodeAnalyzer`, …): optional parts are off and default parts on until you set them, and a part brings the parts it requires. `Core` and `Trunk` cannot be switched off: `DASDKCORE002` fails the build. See [Choosing parts](./docs/parts.md#choosing-parts).
- Run from inside the repository, the EF scripts in the package find `ef-scripts-init.ps1` in the repository root without `-initFile` ([EF](./docs/optional-parts.md#ef)).
- Optional part `Vcs.GitLab` (`DASDK_Part_Vcs_GitLab`): on GitLab CI it reads `CI_PIPELINE_ID` / `CI_PIPELINE_IID`, `CI_COMMIT_REF_NAME`, `CI_COMMIT_TAG`, `CI_MERGE_REQUEST_IID`, `CI_COMMIT_SHA` and `CI_PROJECT_URL`, so builds there get CI versions instead of `9999.0.0`, GitLab release-notes links and Source Link for a self-hosted host (`DASDK_GitLabHost`). It can stay on next to `Vcs.GitHub`. See [GitLab CI](./docs/versioning.md#gitlab-ci).
- `DASDK_DeferredVersion=true` (a property or a CI variable): a CI build whose run number arrives later. Without the number the version is the CI template with build number `0`, never `9999.0.0`, and a pack fails with `DASDKVER008`. See [Deferred versions](./docs/versioning.md#deferred-versions).
- `tools/rebrand-sdk.sh` writes an independent copy of the SDK package project under your own package id, part-folder prefix, owner, property prefix and code prefix, with parts left out and your icon, for organisations whose builds must load only their own packages. The output is deterministic, so regenerating from a later release shows the change as a diff; the script owns `gen/` and refuses to overwrite an edit there, and your own parts and defaults live in `local/`, whose `local.props`, `after.props`, `before.targets` and `after.targets` the copy imports around the kit, outside the kit's `DASDK_BeforeInit*` / `DASDK_AfterInit*` hooks, which stay free for the repositories that use it. The MIT licence notice ships with the copy; `--omit-notice` leaves it out, records `"notice": { "omitted": true }` in `gen/REBRAND.json` and then allows the kit's names nowhere in the output. The MIT licence requires the notice in every copy unless the copyright holder has granted otherwise, which the script cannot check. The legacy local-files folders `.toolkit/.local/` and `.mskit/.local/` keep their names in every copy ([Folder names that stay](./docs/rebrand-sdk.md#folder-names-that-stay)). See [Your own copy of the SDK](./docs/rebrand-sdk.md).
- A build on a .NET SDK older than the oldest supported line (9 or earlier for this release) stops before restore with `DASDKCORE004`; `DASDK_MinimumNetSdk` holds that line. See [Supported .NET SDKs](./docs/sdk.md#supported-net-sdks).
- Guides for a [company SDK](./docs/company-sdk.md) that sets an owner, icon and defaults and imports this one, and for [migrating a repository from the plain files to the SDK](./docs/migrating-to-sdk.md).

### Changed

- A relative `-initFile` of the EF scripts is resolved against the folder you run them in, no longer against the scripts folder, which is now inside the package cache ([EF](./docs/optional-parts.md#ef)).
- The kit is numbered after the .NET SDK it is built and tested for: this release is 11.0.0, for the .NET 11 SDK, and follows 0.4.0. From now on the major and minor version follow the .NET SDK line and the patch number counts the kit's releases on it. See [Which version to pin](./docs/sdk.md#which-version-to-pin).
- Supports the .NET SDK 11 (`net8.0` to `net11.0`) and 10 (`net8.0` to `net10.0`): a kit line supports its own SDK line and the one before it, and the whole self-test runs on each, in one CI job per OS and SDK line. See [Supported .NET SDKs](./docs/sdk.md#supported-net-sdks).
- Default test package versions, one set for every supported SDK and target framework: `xunit.v3` and its packages 4.0.2 → 4.0.4, `xunit.runner.visualstudio` 4.0.1 → 4.0.2, `Microsoft.NET.Test.Sdk` 18.11.0 → 18.13.0, `Microsoft.Testing.Extensions.TrxReport` 2.5.2 → 2.5.3; `Microsoft.Testing.Extensions.CodeCoverage` stays at 18.12.0. Each `DASDK_PackageVersion_*` property still overrides its default. The Roslyn packages stay at 4.14.0, which the .NET 11 SDK compiler loads too ([Testing](./docs/testing.md#package-versions), [Roslyn](./docs/roslyn.md#package-versions)).
- `ManufacturerName` and `FullManufacturerName` in the owner layer are now defaults: a value set in `Directory.Build.props` above the kit import, or by a company SDK, wins, and `Authors`, `LegalTrademarks`, `Company` and `Copyright` follow it. Before, the owner layer overwrote them, and setting them below the import changed the two names but not the four values derived from them. See [Customizing](./docs/customizing.md#the-owner-layer).

### Removed

- The update scripts `update.sh` / `update.ps1`, the release zip and `kit.json`; see the breaking changes above.
- The unpublished `mskit-manager` .NET tool (`manager/`, `DragoAnt.MSBuildKit.Manager`) that earlier development builds carried. The SDK's version pin, `DASDK_Part_<Name>` properties and a company SDK cover what it was planned for; see [No separate tool](./docs/install-and-update.md#no-separate-tool).

### Fixed

- `Testing` now requires `TfmConstants`: with `TfmConstants` off, every xunit.v3 test project failed with a false `DASDKTEST005`.
- Release-notes links and the `DASDKVER006` fix text are no longer GitHub-only.

## [0.4.0] - 2026-11-24

### Added

- .NET 11 support: the self-test now builds, tests and packs `net11.0` on SDK 11, alone and multi-targeted with `net8.0` and `net10.0`, and CI runs on SDK 10 and SDK 11. The kit's MSBuild files did not need a change. To adopt it, install the .NET 11 SDK, set `sdk.version` in `global.json` to `11.0.100` and add `net11.0` to `TargetFrameworks` ([Getting started](./docs/getting-started.md#3-set-the-test-runner)) ([#30](https://github.com/DragoAnt/MSBuildKit/pull/30)).

## [0.3.2] - 2026-11-23

### Changed

- Newer default test package versions ([Testing](./docs/testing.md)): `xunit.v3`, `xunit.v3.mtp-v2`, `xunit.v3.assert` and `xunit.v3.extensibility.core` 4.0.2, `xunit.runner.visualstudio` 4.0.1, `Microsoft.NET.Test.Sdk` 18.11.0, `Microsoft.Testing.Extensions.TrxReport` 2.5.2 and `Microsoft.Testing.Extensions.CodeCoverage` 18.12.0. A repository that sets the `MSKit_PackageVersion_*` property keeps its own version.

## [0.3.1] - 2026-10-15

### Fixed

- `update.sh`: when a signal stopped a run (a `timeout` around the command, Ctrl+C, a closed terminal), the run removed its work folder and then carried on instead of ending. The case seen: the second run of the 0.2.1 upgrade (`sh .toolkit/update.sh`) was killed by `timeout` in the middle of the move to `.mskit/`, so the kit was moved but `Directory.Build.props` / `.targets` still imported `.toolkit/msbuild/init.*` and the repository did not build; the only message was `…/rewrite: No such file or directory`. A signal now ends the run at once with `stopped by SIGTERM …` and a non-zero exit, and a rewrite that cannot read or write a file fails the run and names the file. `update.ps1` was not affected.
- `update.sh` and `update.ps1` finish a move an earlier run left half done: when the kit is in its folder, `.toolkit/` is gone and `Directory.Build.*` still import `.toolkit/msbuild/init.*`, the run rewrites `.toolkit` in `Directory.Build.props`, `Directory.Build.targets`, `.gitignore` and `.github/dependabot.yml`. A repository left broken by 0.3.0 still holds 0.3.0's script, so it takes two runs: the first installs 0.3.1 and copies in the new script, the second repairs the imports ([#24](https://github.com/DragoAnt/MSBuildKit/pull/24)).

  ```sh
  sh .mskit/update.sh --version 0.3.1
  sh .mskit/update.sh
  ```

## [0.3.0] - 2026-10-14

### Breaking changes

- The kit's default folder is `.mskit/` instead of `.toolkit/`: a fresh install writes `.mskit/`, and `Directory.Build.props` / `.targets` import `.mskit/msbuild/init.props` / `init.targets`. `update.sh --kit-dir NAME` (`update.ps1 -KitDir NAME`) picks another folder name, and `kit.json` records it as `kitDir`, so later runs find it. A run that finds an older `.toolkit/` install moves it to the kit folder (`git mv` when it is tracked) and rewrites `.toolkit` in `Directory.Build.props`, `Directory.Build.targets`, `.gitignore` and `.github/dependabot.yml`; it stops when both folders exist, and `--dry-run` shows the move and changes nothing. Keep `.toolkit/` with `--kit-dir .toolkit`. The release zip keeps its `.toolkit/` layout so that 0.2.1's script can install it. See [Migrating to the SDK](./docs/migrating-to-sdk.md), which replaces that page from 11.0.0 ([#21](https://github.com/DragoAnt/MSBuildKit/pull/21)).
- **Upgrading from 0.2.1 takes two runs**, from the repository root. The first runs 0.2.1's script, which installs 0.3.0 into `.toolkit/` and copies in the new script; the second runs the new script, which moves `.toolkit/` to `.mskit/`. Commit after the second run.

  ```sh
  sh .toolkit/update.sh --version 0.3.0
  sh .toolkit/update.sh
  ```

  ```powershell
  pwsh .toolkit/update.ps1 -Version 0.3.0
  pwsh .toolkit/update.ps1
  ```
- Warning and error codes drop the underscore after the prefix: `MSKITVER006`, `MSKITPKG015`, and so on, with the same family and number. `NoWarn`, `WarningsAsErrors`, `WarningsNotAsErrors` and `MSKit_SkipPackageChecks` entries that name a code the old way no longer match: rename them. Each section of the [code reference](./docs/reference/codes.md) names the code's former spelling.

### Added

- Every warning and error links to its section of the [code reference](./docs/reference/codes.md) (`HelpLink`, shown by the terminal logger and IDEs). `MSKit_CodesHelpBaseUrl` points the links at another copy of the page.
- A machine-readable catalog of the codes: every part declares each code it reports as a `BuildDiagnosticDescriptor` item (`Title`, `MessageFormat`, `Description`, `Category`, `DefaultSeverity`, `HelpLink`) in its own `diagnostic.descriptors.props`, so a tool can read them with `dotnet msbuild -getItem:BuildDiagnosticDescriptor` and tell the owning part from the item's `DefiningProjectFullPath`. Each section of the [code reference](./docs/reference/codes.md) now opens with the code's title. See the [diagnostic catalog](./docs/reference/diagnostic-catalog.md).
- `MSKit_KitDirName`: the kit folder's name. The `MSKITROSLYN001`..`003` messages name the update scripts with it, so they show the folder the kit is installed in.
- `MSKit_DefaultPackageIconUrl`: when the kit packs its own icon, this URL is also written as `PackageIconUrl`, so clients that predate embedded icons show it; nuget.org keeps showing the embedded one. Empty by default; an owner sets it in its owner layer. `MSKITPKG008` now reports only a `PackageIconUrl` the project sets itself. See [docs/packaging.md](./docs/packaging.md#package-metadata).

### Changed

- For contributors: `tests/run.sh` and the new `tests/manager.sh` restore into a packages folder and an HTTP cache of their own under `dist/nuget-runs`, removed when the run ends, so a package built by a test cannot reach the machine's global-packages folder. Third-party packages a run downloads from an `https` feed move into a shared fallback folder (`dist/nuget-shared`, or `MSBUILDKIT_TESTS_NUGET_SHARED_DIR`) that later runs read; kit packages never enter it, a folder that already holds one is refused, and the machine's folder is refused there (also behind a link) and compared before and after each run. See [CONTRIBUTING.md](./CONTRIBUTING.md#nuget-packages-during-a-run). The kit itself is unchanged.
- The documentation moved from the README into [docs/](./docs/README.md), one page per topic in reading order, with a [property reference](./docs/reference/properties.md) and a [code reference](./docs/reference/codes.md) that cover everything the kit sets, reads and reports. Corrected along the way: most packaging defaults apply to every project, not only packable ones; a Roslyn project imports its role's props itself; an update rewrites more than `.toolkit/msbuild/`; any tag build is a release build.

### Fixed

- A JPEG `PackageIconPath` no longer fails `dotnet pack` with NU5046: the icon is packed as `icon.<extension>`, lowercased (`icon.jpg`), and the nuspec names that file. `MSKITPKG015` accepts a 128×128 JPEG as well as a PNG, as nuget.org does ([#11](https://github.com/DragoAnt/MSBuildKit/pull/11)).

## [0.2.1] - 2026-10-05

### Added

- `MSKit_PackageReadmeTitle`: the readme generated from `MSKit_PackageReadmeFrom` replaces the README's first level-1 heading with `# <PackageId>`, so each package of a multi-package repository is titled on its own page; a README without one gets the title as its first line. Set another title, or empty to keep the README's heading. See [docs/package-readme.md](./docs/package-readme.md) ([#8](https://github.com/DragoAnt/MSBuildKit/pull/8)).

### Fixed

- `update.sh` no longer stops halfway (`unexpected EOF`, `kit.json` left at the old version) when the update replaces it with a copy of another length, as a CRLF checkout does: the script is parsed in full before it runs, and it copies the new `update.sh` / `update.ps1` as its last step. The fix applies to updates started from this version on. An update from 0.2.0 or earlier still runs the old script: it installs the files, then stops with a `syntax error` before writing `kit.json`; run the same command once more ([#8](https://github.com/DragoAnt/MSBuildKit/pull/8)).

## [0.2.0] - 2026-10-05

### Added

- `MSKit_PackageReadmeFrom=README.md` generates each package's readme from the repository README on `dotnet pack`: relative links and images become absolute URLs pinned to the commit (GitHub, GitLab including self-hosted hosts named by `SourceLinkGitLabHost`; first drafts for Azure DevOps, Bitbucket and Gitea), `<!-- nuget:skip -->` and `<!-- nuget:only <PackageId> -->` blocks pick each package's content, and release-notes and issues links are added to the overview. Overrides: `MSKit_RepoProvider`, `MSKit_RepoBlobUrlTemplate`, `MSKit_RepoRawUrlTemplate`, `MSKit_ReleasesUrl`, `MSKit_IssuesUrl` (empty leaves the link out). See [docs/package-readme.md](./docs/package-readme.md) ([#5](https://github.com/DragoAnt/MSBuildKit/pull/5)).
- Warnings `MSKIT_PKG020` (the readme cannot be generated as asked), `MSKIT_PKG021` (an image host nuget.org does not render, with its README line) and `MSKIT_PKG022` (a private or internal repository, from `MSKit_RepositoryVisibility` or GitLab's `CI_PROJECT_VISIBILITY`).

### Changed

- nuget.org's allowed image hosts moved from a property default to `nuget.allowed-image-hosts.txt` in the Packaging part, read only on pack; `MSKit_PackageReadmeAllowedImageHosts` still replaces it.

### Fixed

- A test project with a single `<TargetFramework>` (net8.0, net9.0, net10.0) no longer fails with a false `MSKIT_TEST005`, and on net8.0/net9.0 gets `TestingPlatformDotnetTestSupport`: the TfmConstants part now evaluates `IsNETxx` again in the targets phase, after the csproj body has set the framework. The props-phase values stay for multi-targeted inner builds ([#6](https://github.com/DragoAnt/MSBuildKit/pull/6)).
- `MSKIT_PKG016` no longer fires on GitLab and the other hosts the generated readme knows: with `MSKit_PackageReadmeFrom` set, an empty `PackageReleaseNotes` defaults to the releases page the readme links (`MSKit_ReleasesUrl`). GitHub keeps its tag release page; `MSKit_DefaultReleaseNotes=False` still turns the default off ([#6](https://github.com/DragoAnt/MSBuildKit/pull/6)).

## [0.1.1] - 2026-10-04

### Fixed

- Packages ship their XML documentation file again: the `GenerateDocumentationFile` default moved to the props phase, where the SDK still honours it, so a `CS1591` gate in a consuming repository fires too.

## [0.1.0] - 2026-10-03

### Added

- Kit parts: Core, Trunk (version engine, product defaults, reference audits), Vcs.GitHub, TfmConstants, Packaging, Testing and Testing.XUnit.v3, Locals (Secrets, DirectorySecrets, Compile), PrivateAssets, and the optional PackageAsProj, Project.RoslynComponent/CodeAnalyzer/CodeFixer/SourceGenerator, ProjMetadata and EF parts.
- `ReleaseTag` version strategy: release tags become the package version (a leading `v` is removed), branches `{prefix}-ci.{run}`, pull requests `{prefix}-pr.{n}.{run}`; an invalid tag fails with `MSKIT_VER006`.
- nuget.org packaging defaults and nineteen `MSKIT_PKG` checks, warnings locally and errors on CI.
- Microsoft.Testing.Platform v2 test projects with xUnit v3, Cobertura coverage, TRX and JUnit reports.
- `update.sh` and `update.ps1`: install or update `.toolkit/` from a SHA-256 checked release zip, with optional parts and a dry run.
- `samples/MinimalLibrary`, the `tests/run.sh` self-test, and the CI and release workflows, with every action pinned to a full commit SHA.

[Unreleased]: https://github.com/DragoAnt/MSBuildKit/compare/v0.4.0...HEAD
[0.4.0]: https://github.com/DragoAnt/MSBuildKit/compare/v0.3.2...v0.4.0
[0.3.2]: https://github.com/DragoAnt/MSBuildKit/compare/v0.3.1...v0.3.2
[0.3.1]: https://github.com/DragoAnt/MSBuildKit/compare/v0.3.0...v0.3.1
[0.3.0]: https://github.com/DragoAnt/MSBuildKit/compare/v0.2.1...v0.3.0
[0.2.1]: https://github.com/DragoAnt/MSBuildKit/compare/v0.2.0...v0.2.1
[0.2.0]: https://github.com/DragoAnt/MSBuildKit/compare/v0.1.1...v0.2.0
[0.1.1]: https://github.com/DragoAnt/MSBuildKit/compare/v0.1.0...v0.1.1
[0.1.0]: https://github.com/DragoAnt/MSBuildKit/releases/tag/v0.1.0
