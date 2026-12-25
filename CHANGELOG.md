# Changelog

All notable changes to this project are documented here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [SemVer](https://semver.org/).

## [Unreleased]

### Breaking changes

- **The published package is neutral.** A repository that uses `DragoAnt.Build.Sdk` as it is gets no name, licence or icon, no `NoWarn`, no banned package, no `TreatWarningsAsErrors`; `IsPackable` is `false` and the stable branch is `main` ([Use the SDK as it is](./docs/how-tos/direct-use.md)). `DASDK_OwnerDefaults=true` brings the owner's defaults back; `Moq` is no longer banned in either.
- **The version comes from the release tag by default.** `DASDK_VersionStrategy` is `ReleaseTag` when nothing sets it (was `SemVer`): the release `v1.4.0` is `1.4.0`, `main` is `<VersionPrefix>-ci.<run>`, a pull request `<VersionPrefix>-pr.<n>.<run>`, with `0.0.0` for a missing `VersionPrefix`. To keep the old default, set `<DASDK_VersionStrategy Condition="'$(CI)'=='true'">SemVer</DASDK_VersionStrategy>` above the import, or `version-strategy SemVer` in a copy's configuration ([Release it](./docs/how-tos/direct-use.md#release-it)).
- **The `GitLab` module is on by default**, and a copy has every CI it names on: each module reads only its own CI's variables, and a GitLab pipeline packed `9999.0.0` without it.
- **A CI that packs `9999.x` fails** with the new `DASDKVER009`: a CI neither module knows, a tag `v9999.0.0`, or an explicit `-p:Version`.
- **A generated copy treats warnings as errors and packs nothing by default.** `warnings-as-errors`, `packable`, `stable-branches` and `version-strategy` in the configuration say otherwise; `owner-defaults none` makes a copy neutral.
- **`gen/` is flat and holds no copy of a company file.** `gen/Sdk.props`, `gen/Sdk.targets` and one folder per module replace `gen/Sdk/`, `gen/Sdk/msbuild/` and `gen/Sdk/custom/`; the package project packs the company's custom files, resources, icon and readme from where the company keeps them, so editing one needs no generate. The package keeps its layout (`Sdk/Sdk.props`, `Sdk/msbuild/<module>/`, `Sdk/custom/<path>`), and carries the icon once, at `Sdk/res/`.
- **The generated CI is one job**: `gen/ci/gitlab-ci.yml` (job `sdk`) and the composite action `gen/ci/github` restore the tool, run `generate --check`, pack `dist/` and run `verify`. The publish, pages and workflow files are gone: a company's CI file includes the job and adds its own publish job ([What a company repository contains](./docs/reference/company-repository.md#the-ci)).
- **Every check has one shape**, written from `kit/kit.checks`, the one source of each message, its section of the code reference and the docs site, and its catalog entry: one line with what is wrong, `Fix:`, `Or:`, how to silence it and the code's docs URL. A warning is silenced with `<NoWarn>$(NoWarn);CODE</NoWarn>`; an error that may be skipped has one `DASDK_SkipAudit_<Name>` switch; any other error cannot be switched off. So `DASDK_PrereleasePackageCheckAsWarning` (`DASDKPRE001` is a warning; `WarningsAsErrors` makes it an error), `DASDK_SkipAudit_ReleaseTagPrefix` and `DASDK_SkipAudit_TargetFrameworkOverride` (`NoWarn`) are gone, and setting one fails with `DASDKCORE005`. A package allowed for one reference by `SkipGlobalRestriction` warns with the new `DASDKRES005` instead of a warning under `DASDKRES001`. `tools/check-lint.sh` (run by `tools/docs-check.sh`) holds every check to the shape.
- **No build deletes a developer's `secrets.json`.** `DASDK_SecretsCleanUp` and the target `CleanupLocalSecrets` are gone: a build that was not a developer build (a CI variable or `DASDK_DeferredVersion` set on a developer's machine is enough) deleted the file in the user-secrets folder, with no copy. A build that still sets the property stops with `DASDKCORE005`; a CI that must remove the file does so in a step of its own.
- **On a CI only a packed project has `ContinuousIntegrationBuild` and `DeterministicSourcePaths`.** An app or a test project keeps real paths in its PDB, which code coverage needs; `ContinuousIntegrationBuild=true` above the import gives it to every project again.
- **Package tags are the repository's.** A project's own `PackageTags` is used as written; a project that sets none gets `DASDK_DefaultPackageTags`, the Roslyn kind's tags (`DASDK_CodeAnalyzerPackageTags`, `DASDK_SourceGeneratorPackageTags`) and the ticket of a feature-branch CI build (`DASDK_TicketPackageTag`). The Roslyn kinds no longer add their tags to a project's own.
- **A protected value the repository sets wins, with a warning:** the version strategy of a developer build (`DASDKOVR001`), `IsPackable` of a test project (`DASDKOVR002`) and of a code-fix project (`DASDKOVR003`), and `VersionPrefix` of a date-based version (`DASDKOVR004`), when set in `Directory.Build.props` above the SDK import.
- The guards (old names, old part switches, old folders, the old local-file folder) report every error and stop the build with the last one, before anything is written.
- The EF scripts read every `*.ps1` of `.msbuild/.init/` (else `ef-scripts-init.ps1` at the repository root), update `dotnet-ef` in the repository's tool manifest at the matching major instead of the global tool, and print each error under a `DASDKEF<nnn>` code with the file and exit `1`.

- **New prefixes: properties and items are `DASDK_<Name>`, codes `DASDK<FAMILY><nnn>`** (were `MSKit_` and `MSKIT`, help anchors `#mskit…`; a target name with the prefix inside it carries `DASDK`). There are no aliases: a build that still sets a property or item under its old name stops with `DASDKCORE005`, which lists each one with its new name, and an old code in `NoWarn` or `WarningsAsErrors` no longer matches. `tools/rename-consumer.sh --repo <path>` renames a repository; it also switches one between the kit's and a copy's prefixes. See [Company modes](./docs/concepts/company-modes.md).
- **The kit ships only as an SDK.** [`DragoAnt.Build.Sdk`](https://www.nuget.org/packages/DragoAnt.Build.Sdk) replaces the plain files that `update.sh` / `update.ps1` installed into `.mskit/` (0.3.0 to 0.4.0) or `.toolkit/` (earlier): there is no release zip and no update script any more. A plain-files install keeps working at its version; moving it to the SDK is one pull request, step by step in [Migrating to the SDK](./docs/how-tos/migrating-to-sdk.md).
- **Local-file templates live in `<root>/.msbuild/.local/`** instead of the kit folder's `.local/`. A repository that still has `.toolkit/.local/` or `.mskit/.local/` and no `.msbuild/.local/` fails with the new `DASDKCORE003`, before any `Locals` part writes a file, instead of building without its templates; move the folder, or set `DASDK_Templates` to keep it ([Local files](./docs/reference/local-files.md)).
- **The repository root** is the folder of the nearest `global.json` (else of the nearest `Directory.Build.props`), no longer the `.slnx` folder or the folder that holds the kit; `DASDK_SlnFileDirectory` set before the import overrides it ([The repository root](./docs/concepts/sdk.md#the-repository-root)).
- `MSKit_KitDirName` is gone with the kit folder.
- **Modules instead of parts.** The eighteen parts of the plain-files releases are eleven modules, one folder each with at most one `.props`, one `.targets` and a `res/` folder: `Core` (was `Core`, `Trunk`, `TfmConstants`), `GitHub` (`Vcs.GitHub`), `GitLab` (`Vcs.GitLab`), `CiMetadata` (new), `Locals` (`Locals.Compile`, `Locals.Secrets`), `Packaging`, `Testing` (`Testing`, `Testing.XUnit.v3`), `Roslyn` (the four `Project.*` parts), `EF`, `Microsoft` and `Families` (new). `DASDK_Module_<Module>` switches each; `Core` has none, and a module requires no other. A `DASDK_Part_<Name>` switch set anywhere fails with `DASDKCORE007`, naming the module that replaced it. `kit.parts` is now `kit.modules`. See [Modules](./docs/reference/modules.md).
- **Removed with no successor:** the `PackageAsProj`, `PrivateAssets`, `ProjMetadata` and `Locals.DirectorySecrets` parts (`Directory.PackageAsProj.targets` and `DASDK_SlnSecretsId` are no longer read); the package readme generator (`DASDK_PackageReadmeFrom`) and its inspect task; the package checks `DASDKPKG001`..`022` with their image-host lists; the diagnostic catalog (`BuildDiagnosticDescriptor` items and `docs/reference/diagnostic-catalog.md`); the project-type detection by name for Roslyn components and the audits `DASDKROSLYN001`..`003` and `DASDKPAP001`..`002`; the SDK floor check `DASDKCORE004` and `DASDK_MinimumNetSdk`; the part checks `DASDKCORE001` and `DASDKCORE002`; the test audits `DASDKTEST010`..`012`, `020`..`022` and `025`; the implicit Roslyn versions of the Roslyn components.
- **Roslyn components need the module and their own versions.** `DASDK_Module_Roslyn=true` above the import, and `PackageVersion` items for `Microsoft.CodeAnalysis.*` in `Directory.Packages.props`; the project imports `$(CodeAnalyzerCommonPropsPath)` (or the code-fixer, source-generator or component path), all naming one `Roslyn.props`. See [Roslyn](./docs/how-tos/roslyn.md).
- **Test projects:** a test project is one whose name matches `DASDK_TestsProjectNameRegex` (`*.Tests`, `*.UnitTests`, …), or one whose csproj sets `<IsTestsProject>True</IsTestsProject>`. `DASDKTEST013` now reports a test switch set after the kit decided, and `DASDKTEST026` a framework other than `xunit.v3` or `None`. See [Testing](./docs/reference/testing.md).
- **A generated copy has prefixes of its own** and carries no name of the kit; `da-sdk-gen generate` refuses a configuration that keeps `DASDK_` or `DASDK`. `package-id` is gone: the package id is `<prefix>.Sdk`.
- **No intermediate entry points.** `init.props`, `init.targets` and the owner layer `init.company.props` / `.targets` are gone: the SDK's `Sdk.props` and `Sdk.targets` list every import of their phase, in load order. The kit's own defaults as an owner (`IsPackable`, `TreatWarningsAsErrors`, `NoWarn`, the stable-branch regex, `DragoAnt.` as the prerelease prefix) are a custom file of the kit's configuration, `company/owner.props`; a copy gets none of them unless its configuration says so.
- **The retired-name checks are the configuration's.** `DASDKCORE005` guards the names under `retired-prefix` and the `retired` lines, `DASDKCORE007` the part switches `old-part-switches` lists; the kit's SDK keeps both (`retired-prefix MSKit_`, `old-part-switches all`), a copy has neither unless it asks. The guard spells every old name with a character reference.
- `DASDKTEST030` is gone: it could not fire.
- `DASDK_Diagnostic` is gone (nothing read it), and the targets `ValidateDASDKTestsDirSet` / `ValidateDASDKTestsDirExists` are `DASDK_ValidateTestsDirSet` / `DASDK_ValidateTestsDirExists`.

### Added

- `generated-folder <name>` in a copy's configuration: the folder the copy is generated into, `gen` by default. Every command and the generated CI files follow it, a changed name moves the copy (files the generator did not write stay), and in a folder with a name of its own every file says that it is generated ([The name of the generated folder](./docs/how-tos/generate-sdk.md#the-name-of-the-generated-folder)).
- `packing-files out` in a copy's configuration leaves `ci/` and `pack.sh` out of the generated folder, for a company whose own CI packs the project.
- A company file that raises a code of the SDK (an `Error` or `Warning` with that `Code`) replaces the SDK's check of that code: the SDK's own leaves the copy, and the docs site lists the code with the company's text.
- `package-versions always` in a copy's configuration: the packages of the families and of the Microsoft lists are `PackageVersion` items without central package management too.
- The feature `Core.LocalVersionCheck` holds the check `DASDKVER009`, so a copy can leave it out.
- The docs site's codes page lists the codes a company file raises, with their messages and a `<!-- doc: ... -->` comment right above the `Error` or `Warning`.
- The upgrade report names a default that changed between two generations (`TreatWarningsAsErrors`, `IsPackable`, the stable branches, the version strategy) and stops with exit 4 until the configuration says which one the copy wants.
- `custom-hooks <folder>`: four hook files (`before-sdk.props`, `after-sdk.props`, `before-sdk.targets`, `after-sdk.targets`) the SDK imports when present, so the company imports its files by hand; the checks follow their imports.
- `generate` writes `.config/dotnet-tools.json` with the tool at the exact version that generated `gen/` (a released tool only; a local build says so), and `config-version <n>` into the configuration; a key that changed since a configuration's version is reported with what to write instead.
- **One lock beside the configuration** (`sdk.lock`, or `modules.lock` for `modules.yml`): the kit and the tool that generated the copy, each module with its version, the features and the hash of every generated file. It replaces `gen/GENERATED.json`, `.manifest`, `.features` and `modules.txt`, so `gen/` holds only the package project. `generate --check` names a generated file edited by hand.
- **The configuration may be YAML**: `modules.yml` holds the same keys ([Your own copy](./docs/how-tos/generate-sdk.md#the-configuration)).
- A lock is checked before anything is deleted or moved by it, the new copy replaces the old one by a rename, `--force` never deletes a file the generator did not write, and a CRLF checkout is no hand edit.
- `da-sdk-gen rename` leaves the copy's own configuration alone, follows no link, reads property names in any case and says which file it cannot read; `verify` takes an import under a condition; a custom file may import another SDK.
- `net10.0-windows` counts as `net10.0` in every `IsNET*` constant; a design-time build of an IDE writes no file; a pack of an analyzer, alone or in a solution, builds its code-fix project first; `DASDK_ReleasesUrl` works on GitHub and takes a URL of your own.
- The `Catalog` module (on by default): a `DASDK_Diagnostic` item per code, from the same data as the messages; `dotnet msbuild -t:ListSdkDiagnostics` prints them.
- The EF module's `apply-specific-migration.ps1` (the database up or down to one migration) and `generate-migrations-sql-script.ps1` (an idempotent SQL script of the migrations after one), the features `EF.ApplySpecific` and `EF.SqlScript`.
- A copy's `retired @<item>` checks an item as an item; `retired-text` takes `%(First)` and `{list:<format>|<separator>}`; `deferred-variable` sets every name it lists when one marks a deferred build; a retired name that holds a left-out CI vendor's name is still refused; folder guards with one code and one text report once.

- [`DragoAnt.Build.Sdk`](https://www.nuget.org/packages/DragoAnt.Build.Sdk): the kit as an MSBuild project SDK. Pin it in `global.json` (`"msbuild-sdks": { "DragoAnt.Build.Sdk": "<version>" }`) and import `Sdk.props` / `Sdk.targets` from `Directory.Build.props` / `Directory.Build.targets`; no kit file is committed. The SDK is downloaded while projects load, so a clean machine needs the NuGet feed. See [SDK delivery](./docs/concepts/sdk.md) and [Getting started](./docs/quickstart.md).
- `DASDK_Module_<Module>` properties switch modules: optional modules are off and default modules on until you set them, above the `Sdk.props` import. See [Choosing modules](./docs/reference/modules.md#choosing-modules).
- Run from inside the repository, the EF scripts in the package find `ef-scripts-init.ps1` in the repository root without `-initFile` ([EF](./docs/how-tos/ef.md)).
- Module `GitLab` (`DASDK_Module_GitLab`): on GitLab CI it reads `CI_PIPELINE_ID` / `CI_PIPELINE_IID`, `CI_COMMIT_REF_NAME`, `CI_COMMIT_TAG`, `CI_MERGE_REQUEST_IID`, `CI_COMMIT_SHA` and `CI_PROJECT_URL`, so builds there get CI versions instead of `9999.0.0`, GitLab release-notes links and Source Link for a self-hosted host (`DASDK_GitLabHost`). It can stay on next to `GitHub`. See [CI modules](./docs/reference/ci.md).
- `DASDK_DeferredVersion=true` (a property or a CI variable): a CI build whose run number arrives later. Without the number the version is the CI template with build number `0`, never `9999.0.0`, and a pack fails with `DASDKVER008`. See [Deferred versions](./docs/reference/versioning.md#deferred-versions).
- The **`da-sdk-gen` tool**, [`DragoAnt.Build.Sdk.Gen`](https://www.nuget.org/packages/DragoAnt.Build.Sdk.Gen), a .NET tool of the kit's version with the kit inside it, for the maintainers of a copy (a repository that uses an SDK never needs it). `da-sdk-gen generate <sdk.conf>` writes your own copy of the SDK package project from one configuration file: prefix, owner, licence, property and code prefixes, help URL, CI vendor, the modules and the single features to include (an excluded feature leaves no file and no property), package families, property renames, retired names and prefixes, old part switches, and your own `.props` / `.targets` files and resources at four hooks in line order; every file of `company/` must be listed, and a custom file may not redefine a target or set a private property of the SDK. A copy holds nothing of a CI vendor it does not name. Generation runs the kit's source as a dotnet template (Microsoft.TemplateEngine): its names are markers (`__P__`, `__C__`, `__c__`, `__N__`), replaced plainly, and the output fails on any marker left. The output is deterministic and records the tool version, kit version, commit and a manifest of hashes in `gen/GENERATED.json`; regenerating prints an upgrade report per module and feature and exits with 4 when a removed or renamed name is still used; `--check` writes nothing, `--accept-upgrade` writes anyway, and a hand edit of `gen/` stops it with 3 unless `--force`. `da-sdk-gen scan` lists every name of the kit in a folder, and `da-sdk-gen rename` renames a repository between two pairs of prefixes (it replaces `tools/rename-consumer.sh`). The kit's own SDK is generated the same way, from `sdk.conf`. [`samples/CompanyCopy`](./samples/CompanyCopy/sdk.conf) is an example. See [Your own copy of the SDK](./docs/how-tos/generate-sdk.md).
- The tool's command is `da-sdk-gen` (the .NET tool convention, kebab-case). A copy names the command and the package id only in its tool manifest: the generated CI runs `dotnet tool run "$(sh gen/ci/tool-command.sh)"`, and `scan` reports the kit's names and the word `da` anywhere else. `retired <old> <new>|- [<code>]`, `retired-prefix <prefix> [<code>]` and `retired-env-exempt <name>...` report retired names under a company's own codes and let a name through when its value is a CI's environment variable; a name in the configuration may be written with character references, `M&#83;Kit_`. `custom-private <Name>_` reserves a namespace of private names custom files may define. `microsoft <list> <id>...` and `microsoft-lists replace` move ids between the Microsoft module's lists or replace them. The upgrade report no longer counts a name a guard item refuses as a use of it. With one Microsoft version for every target, the two packages without an 11.x release keep the .NET 10 line on net11.0.
- A `retired` line takes its name out of the `retired-prefix` group (one error, under the line's code) and may list several spellings (`old|other`); `retired-text <code> <message>` and `retired-per-name <code>...` give a code its own message and one error per name; every group reports, not only the first. `rename ... refuse` refuses a renamed property's kit spelling, which a plain `rename` no longer does. `da-sdk-gen generate` warns when a `retired-prefix` is a character or two away from a prefix it knows, and docs-check checks that every character-reference example in the docs decodes to a prefix of the kit.
- Module `CiMetadata` (default): the package's `RepositoryUrl`, and on CI `RepositoryBranch` and `RepositoryCommit`, from the CI module's variables. See [CI modules](./docs/reference/ci.md).
- Module `Microsoft` (optional): central versions of the ASP.NET Core, EF Core, `Microsoft.Extensions.*` and `System.*` packages; one property for the framework-bound packages (`DASDK_MicrosoftPackagesVersion`) and one for the runtime packages (`DASDK_MicrosoftRuntimePackagesVersion`), each overridable per target framework (`_Net8` … `_Net11`), with one release line per target framework when none is set. Module `Families` (optional): central versions of the package families a generated copy lists. See [Implicit packages](./docs/reference/implicit-packages.md).
- Features `GitLab.DeferredBuild` (a deferred build without its pipeline leaves the pipeline, branch and commit placeholders empty), `CiMetadata.Branch` and `CiMetadata.Commit` (a copy can keep the repository URL from the CI alone) and `Core.InitHooks` (the `DASDK_BeforeInitProps` family). See [CI](./docs/reference/ci.md), [Customizing](./docs/how-tos/customizing.md).
- Guides for a [company SDK](./docs/how-tos/company-sdk.md) that sets an owner, icon and defaults and imports this one, and for [migrating a repository from the plain files to the SDK](./docs/how-tos/migrating-to-sdk.md).
- `da-sdk-gen pack`, `da-sdk-gen verify` and `da-sdk-gen docs`: pack a copy with no shell, check a packed copy as a consumer receives it against its configuration (with checks of your own, `verify <file>`), and write its static docs site for GitLab or GitHub Pages, where each code's help link lands ([Your own copy of the SDK](./docs/how-tos/generate-sdk.md)). `gen/ci/` holds the CI of a copy's repository for its vendors ([What a company repository contains](./docs/reference/company-repository.md)).
- Configuration keys `copyright`, `ci-host`, `build-number counter|id`, `package-url`, `package-description`, `package-tags`, `build-only-packages`, `retired-folder` (fails a build with `<CODE>CORE006` while the folder is there), `docs-page` and `verify`.
- A copy names the repository's own folder (`local-folder`, `.msbuild` by default) and refuses its earlier names (`old-local-folder`, with the `git mv` that fixes it; `da-sdk-gen rename` moves them). The SDK writes `<folder>/README.md`, two lines and the link to the docs site, when the folder has none (`DASDK_LocalFolderReadme=false` stops it).
- `TestsProjectCommonPropsPath`: an endpoint a test project the name rule misses imports at the top of its csproj ([Testing](./docs/reference/testing.md)).
- Configuration keys `docs-url <url>`, `rename-target <target> <name>`, `deferred-text <message>`, several names on `deferred-variable`, and `{removed}` / `{list:<format>}` in `retired-text`.
- Configuration keys `local-folder-readme <file>` (the company's README text for the repository folder), `deferred-variable <name>` and `deferred-version run-number|version-prefix` (the trigger and the meaning of a deferred build), `tests-csproj-switch read|refuse`, and `package-url ci` (the SDK package's URL, branch and commit from the packing CI run). `retired-folder` and `old-local-folder` take a code, `always` or `if-new-missing`, and a text of their own (`{old}`, `{new}`); `retired <old> - <code> <what to do instead>` names the replacement per name.
- `da-sdk-gen rename --config <sdk.conf>` renames the names the configuration retires and first moves the old local-file folders (`.toolkit/.local/`, `.toolkit/.init/`, the `retired-folder` lines) to `.msbuild/`, at nested build roots too; a file the new folder has with other content stays in place (exit 4).

### Changed

- The documentation is arranged by what a reader needs: a [quickstart](./docs/quickstart.md), how-tos, concepts, reference and troubleshooting, with a site built from the same pages (`mkdocs.yml`). Pages moved into `docs/how-tos/`, `docs/concepts/` and `docs/reference/`; the [code reference](./docs/reference/codes.md) that the help links open stays where it was.
- Every warning and error says what to change: the property or file, and where to set it. `DASDKDUP001` names the property that pins each duplicated version.

- A relative `-initFile` of the EF scripts is resolved against the folder you run them in, no longer against the scripts folder, which is now inside the package cache ([EF](./docs/how-tos/ef.md)).
- The kit is numbered after the .NET SDK it is built and tested for: this release is 11.0.0, for the .NET 11 SDK, and follows 0.4.0. From now on the major and minor version follow the .NET SDK line and the patch number counts the kit's releases on it. See [Which version to pin](./docs/concepts/sdk.md#which-version-to-pin).
- Supports the .NET SDK 11 (`net8.0` to `net11.0`) and 10 (`net8.0` to `net10.0`): a kit line supports its own SDK line and the one before it, and the whole self-test runs on each, in one CI job per OS and SDK line. See [Supported .NET SDKs](./docs/concepts/sdk.md#supported-net-sdks).
- Default test package versions, one set for every supported SDK and target framework: `xunit.v3` and its packages 4.0.2 → 4.0.4, `xunit.runner.visualstudio` 4.0.1 → 4.0.2, `Microsoft.NET.Test.Sdk` 18.11.0 → 18.13.0, `Microsoft.Testing.Extensions.TrxReport` 2.5.2 → 2.5.3; `Microsoft.Testing.Extensions.CodeCoverage` stays at 18.12.0. Each `DASDK_PackageVersion_*` property still overrides its default. The Roslyn packages stay at 4.14.0, which the .NET 11 SDK compiler loads too ([Testing](./docs/reference/testing.md#package-versions), [Roslyn](./docs/how-tos/roslyn.md#package-versions)).
- `ManufacturerName` and `FullManufacturerName` in the owner layer are now defaults: a value set in `Directory.Build.props` above the kit import, or by a company SDK, wins, and `Authors`, `LegalTrademarks`, `Company` and `Copyright` follow it. Before, the owner layer overwrote them, and setting them below the import changed the two names but not the four values derived from them. See [Customizing](./docs/how-tos/customizing.md#the-owner-layer).

### Removed

- The update scripts `update.sh` / `update.ps1`, the release zip and `kit.json`; see the breaking changes above.
- The unpublished `mskit-manager` .NET tool (`manager/`, `DragoAnt.MSBuildKit.Manager`) that earlier development builds carried. The SDK's version pin, `DASDK_Module_<Module>` properties and a company SDK cover what it was planned for; see [No separate tool](./docs/how-tos/install-and-update.md#no-separate-tool).

### Fixed

- `<PackageVersion>` in a csproj is the package's version; only one from `Directory.Build.props` was, and a template strategy replaced the csproj's.
- `<PackageVersion>$(Version)</PackageVersion>` in a csproj with its own `VersionPrefix` packs that version; the package had the version from before the csproj (`1.0.0`), its assemblies the right one.
- `deferred-variable` sets the deferred switch under the name a `rename DeferredVersion` line gives it.
- `da-sdk-gen generate` refuses a `retired` name the generated SDK sets itself, naming the file and the `rename` that frees it; every build of every repository stopped on it.
- A repository that sets only `ManufacturerName` no longer carries the owner's full name in `Company` and `Copyright`; a test project no longer warns about missing XML documentation (`CS1591`).
- A Roslyn kind's tags reach the packed nuspec as separate tags (`portal roslyn code-analysis analyzer`), not one tag with semicolons. Every guard (old names, old part switches, old folders, the old local-file folder) reports, in that order, and the build stops with the last one before it writes a file; a configured old-folder guard can name a subfolder and full paths. Upgrading after removing a code a company file reports itself (`Code="..."`) needs no `--accept-upgrade`. `package-url ci` writes the repository URL with `.git` and no project URL.
- The Roslyn kinds add `roslyn;code-analysis` and their own tag after the project's tags instead of dropping them, keep the repository's `IncludeSymbols`, `NoPackageAnalysis`, `EnforceExtendedAnalyzerRules`, `DisableSharedGlobalUsings`, `IncludeBuildOutput`, `DevelopmentDependency`, `IsRoslynComponent` and `CopyLocalLockFileAssemblies`, and an analyzer is packable unless the repository says otherwise (an owner's default does not count). The four kind paths, `LocalSecrets`, `LocalSecretsTemplateDir`, `LocalSecretsTemplate`, `Year` and a DateBased CI build's `DASDK_BuildNumber` yield to the repository too, and the secrets copy starts a line of its own in a `.gitignore` without a final newline. A test checks every public property the generated SDK sets.
- A value a repository sets above the SDK import now wins everywhere: `DASDK_IsDevEnv`, `DASDK_IsGitHubCI` and `DASDK_IsGitLabCI` on CI, `DASDK_IsStableBranch`, a developer build's `DASDK_CIPipelineId`, `PackageVersion`, `DASDK_ProjectObjDir`, `DASDK_EFScriptsDir`, `DASDK_SkipAudit_TreatWarningsAsErrors` on CI, and a Roslyn component's `IsPackable` and `PackageTags` were overwritten. The values that stay the SDK's are listed in [Troubleshooting](./docs/troubleshooting.md#a-value-is-wrong-fix-it-in-your-repository-first).
- `DASDK_CopySecretsToProject` adds its line to the project's `.gitignore` instead of overwriting the file.
- A commented-out `<TargetFramework>` in a csproj or in `Directory.Build.props` no longer triggers the shared-property checks.
- An empty `PropertyGroup` in `CiMetadata.props` when both of its features are left out, and `DASDK_VcsProvider`, which nothing read, are gone.

- Release-notes links and the `DASDKVER006` fix text are no longer GitHub-only.

## [0.4.0] - 2026-11-24

### Added

- .NET 11 support: the self-test now builds, tests and packs `net11.0` on SDK 11, alone and multi-targeted with `net8.0` and `net10.0`, and CI runs on SDK 10 and SDK 11. The kit's MSBuild files did not need a change. To adopt it, install the .NET 11 SDK, set `sdk.version` in `global.json` to `11.0.100` and add `net11.0` to `TargetFrameworks` ([Getting started](./docs/quickstart.md#3-set-the-test-runner)) ([#30](https://github.com/DragoAnt/MSBuildKit/pull/30)).

## [0.3.2] - 2026-11-23

### Changed

- Newer default test package versions ([Testing](./docs/reference/testing.md)): `xunit.v3`, `xunit.v3.mtp-v2`, `xunit.v3.assert` and `xunit.v3.extensibility.core` 4.0.2, `xunit.runner.visualstudio` 4.0.1, `Microsoft.NET.Test.Sdk` 18.11.0, `Microsoft.Testing.Extensions.TrxReport` 2.5.2 and `Microsoft.Testing.Extensions.CodeCoverage` 18.12.0. A repository that sets the `MSKit_PackageVersion_*` property keeps its own version.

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

- The kit's default folder is `.mskit/` instead of `.toolkit/`: a fresh install writes `.mskit/`, and `Directory.Build.props` / `.targets` import `.mskit/msbuild/init.props` / `init.targets`. `update.sh --kit-dir NAME` (`update.ps1 -KitDir NAME`) picks another folder name, and `kit.json` records it as `kitDir`, so later runs find it. A run that finds an older `.toolkit/` install moves it to the kit folder (`git mv` when it is tracked) and rewrites `.toolkit` in `Directory.Build.props`, `Directory.Build.targets`, `.gitignore` and `.github/dependabot.yml`; it stops when both folders exist, and `--dry-run` shows the move and changes nothing. Keep `.toolkit/` with `--kit-dir .toolkit`. The release zip keeps its `.toolkit/` layout so that 0.2.1's script can install it. See [Migrating to the SDK](./docs/how-tos/migrating-to-sdk.md), which replaces that page from 11.0.0 ([#21](https://github.com/DragoAnt/MSBuildKit/pull/21)).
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
- `MSKit_DefaultPackageIconUrl`: when the kit packs its own icon, this URL is also written as `PackageIconUrl`, so clients that predate embedded icons show it; nuget.org keeps showing the embedded one. Empty by default; an owner sets it in its owner layer. `MSKITPKG008` now reports only a `PackageIconUrl` the project sets itself. See [docs/packaging.md](./docs/reference/packaging.md#package-metadata).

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
