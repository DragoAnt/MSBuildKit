# Changelog

All notable changes to this project are documented here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [SemVer](https://semver.org/).

## [Unreleased]

### Breaking changes

- **A copy is generated into `Sdk/`, the same folder as in its package.** The key `generated-folder` is gone; delete `gen/` (or your folder) and the lock, and generate. Every file there says that it is generated.
- **A module or feature of a copy is `on`, or `off` and not generated**; `out` is refused. Before, `module: off` shipped the module switched off: write `on`, and `<CTSDK_Module_EF Condition="'$(CTSDK_Module_EF)'==''">false</CTSDK_Module_EF>` in `company/init.props` ([Modules and features](./docs/how-tos/generate-sdk.md#modules-and-features)). An optional module the configuration does not name is not in the copy.
- **`generate` writes the reference pages too**, `Sdk/docs/codes.md` and `properties.md`, and `da-sdk docs` is gone. They are not packed, and they name nothing a copy has switched off ([The reference pages](./docs/how-tos/generate-sdk.md#the-reference-pages)).
- **`generate` writes the finished README of a repository's own folder**, from `company/folder-readme.md` or the kit's text; a build only copies it.
- **A generated `.props` or `.targets` file carries no comments of the kit's source** but the few that explain a value somebody meets in a build problem; the others are in `template/` of the package.
- **The checks run in three targets**, `_DASDK_CheckProject`, `_DASDK_CheckBuild` and `_DASDK_CheckPackage`, in place of one per check (`RestrictPackageReferenceAudit`, `SharedPropertiesProjectAudit`, `ValidateReleaseTag`, `ValidateTestApplication` and the like): a build that names one of those names the new one. Codes, texts and conditions are the same; warnings show before the first error of their target.
- **`da-sdk migrate --migration <file>`** names the `migration.yml` itself, in place of `--config`.
- **A value `company/init.props` sets without a condition is fixed.** A repository, a csproj or a `-p:` that sets it again stops with the new `DASDKFIX001`, a variable of the environment is ignored, and `generate` refuses a team or another company file that sets it, and a fixed value the SDK itself changes later, such as `IsPackable` or `NoWarn`. Before, such a line won in silence. For a default keep the condition `'$(X)'==''` ([Company and team files](./docs/how-tos/customizing.md#company-and-team-files)).
- **`company/init.props` names `ManufacturerName`**, or `generate` and `test` stop.
- **A package that is packed on a CI needs an owner and a repository or project URL** (`DASDKPACK001`); without a licence or a description of its own it warns (`DASDKPACK002`, two features a company can switch off). `DASDK_TeamRequired=true` in `company/init.props` asks for the team too. A `PackageIconPath` that does not exist stops the pack (`DASDKPACK003`), where the icon was left out in silence ([What a package needs](./docs/reference/packaging.md#what-a-package-needs)).
- **An unknown `DASDK_VersionStrategy` stops every build** (`DASDKVER012`); a developer's passed before, and the CI failed with `MSB4044`.
- **Package versions are families with one set of rules**, in the new required module `ImplicitPackages` ([Implicit package versions](./docs/reference/implicit-packages.md)). The module `Microsoft` is gone (`DASDK_Module_Microsoft`, and `Microsoft: on` in `sdk.yml`): its packages are on when `DASDK_MicrosoftPackagesVersion` is set, and `DASDK_MicrosoftTestedVersions=true` brings the versions it had by default. A company's lists move from `company/init.targets` to `company/implicit-packages/<family>.targets`, without conditions. The value `off` switches a family off. The feature `Core.ImplicitVersionsAudit` is gone; `NoWarn` silences `DASDKDUP001`.
- **Gone, as nothing read them:** `DASDK_ToolkitDir`, `DASDK_ToolkitMSBuildDir`, `DASDK_SlnFileName`, `DASDK_IsGitHubCI`, `DASDK_IsGitLabCI` and the switch `DASDK_GuardXmlPeekRoutine`.
- **The tool and the SDK have versions of their own** ([The tool and the content](./docs/how-tos/generate-sdk.md#the-tool-and-the-content)). `DragoAnt.Build.Sdk.Tool` starts again at 1.0.0 and no longer carries what it generates from: that is the package `DragoAnt.Build.Sdk`, at the exact version the new key `sdk` of `sdk.yml` pins, fetched by an ordinary NuGet restore. A copy made with a prerelease of 11.0.0: add `sdk: <version>`, install the tool 1.0.0, delete the lock and run `generate --force`. The lock names both versions.
- **`da-sdk generate` refuses company files a build would not read as meant:** a name the SDK looks for in another case (`Init.props`, `Teams/`), a `.props` or `.targets` right in `company/` that no other company file names (an old `before-sdk.props`), a target defined in two files one repository loads, and a `team` in `sdk.yml` without a file ([Company files](./docs/how-tos/generate-sdk.md#company-files)).
- **A date-based version takes `VersionPrefix` and `DASDK_BuildNumber` of a team or the company too**, not only the repository's. A company that set the number for other strategies puts `'$(DASDK_VersionStrategy)'!='DateBased'` into its condition to keep the run id modulo 65535.
- **Package tags add up in `PackageTags`:** a repository, a team, a level above it and the company each write `<PackageTags>$(PackageTags);shop</PackageTags>`, and the SDK adds none of its own; a team's file writes `team:<team>`. `DASDK_DefaultPackageTags` and `DASDK_TeamPackageTags` are gone. A csproj that writes its own replaces them all, one that writes `$(PackageTags);api` adds ([Teams](./docs/how-tos/customizing.md#teams)).
- **The published package is neutral.** A repository that uses `DragoAnt.Build.Sdk` as it is gets no name, licence or icon, no `NoWarn`, no banned package, no `TreatWarningsAsErrors`; `IsPackable` is `false` and the stable branch is `main` ([Use the SDK as it is](./docs/how-tos/direct-use.md)). `DASDK_OwnerDefaults=true` brings the owner's defaults back; `Moq` is no longer banned in either.
- **The version comes from the release tag by default.** `DASDK_VersionStrategy` is `ReleaseTag` when nothing sets it (was `SemVer`): the release `v1.4.0` is `1.4.0`, `main` is `<VersionPrefix>-ci.<run>`, a pull request `<VersionPrefix>-pr.<n>.<run>`, with `0.0.0` for a missing `VersionPrefix`. To keep the old default, set `<DASDK_VersionStrategy>SemVer</DASDK_VersionStrategy>` above the import, or the same in a copy's `company/init.props` ([Release it](./docs/how-tos/direct-use.md#release-it)).
- **The `GitLab` module is on by default**, and a copy has every CI it names on: each module reads only its own CI's variables, and a GitLab pipeline packed `9999.0.0` without it.
- **A CI that packs `9999.x` fails** with the new `DASDKVER009`: a CI neither module knows, a tag `v9999.0.0`, or an explicit `-p:Version`.
- **A company's values are properties, not keys.** `company/init.props` holds them, each once: the owner, licence, copyright, warnings as errors, `IsPackable`, version strategy, stable branches, the GitLab host, the build number, a deferred build's mode (`DASDK_DeferredVersionMode`, a wrong version now `DASDKVER010`), the SDK package's description and tags. The keys `manufacturer`, `full-manufacturer`, `license`, `copyright`, `ci-host`, `build-number`, `deferred-version`, `version-strategy`, `stable-branches`, `warnings-as-errors`, `packable`, `owner-defaults`, `package-description` and `package-tags` are unknown now. A copy without the file is neutral; the first `generate` of a new company writes one to fill in.
- **`company/init.props` and `company/init.targets` replace the four files `before-sdk.*` and `after-sdk.*`** ([Company and team files](./docs/how-tos/customizing.md#company-and-team-files)).
- **The repository's value wins, with a warning that `NoWarn` silences and `WarningsAsErrors` makes strict;** an error is left only where the build would come out wrong. Warnings now: `DASDKDUP001` (the version `Directory.Packages.props` pins wins), `DASDKSHARED006`, `007` and `020`, `DASDKTEST014`. `DASDKPRE001` reads the packages of the build, transitive ones too, not every central version. New: `DASDKTEST041` (the csproj changes the test runner), `DASDKTEST042` (no package makes a test project runnable), `DASDKROSLYN002` and `003` (the csproj changes what a Roslyn kind sets). `NoWarn` and `WarningsAsErrors` hold in the outer build of a multi-target project too.
- **Every check has one shape**, written from `template/kit.checks`, the one source of each message and its section of the code reference: one line with what is wrong, `Fix:`, `Or:`, how to silence it and the code's docs URL. A warning is silenced with `<NoWarn>$(NoWarn);CODE</NoWarn>`; an error that may be skipped (`DASDKRES001`) is skipped by its code in `DASDK_SkipErrors`, a property or metadata of the one `PackageReference`; any other error cannot be switched off. So every `DASDK_SkipAudit_*` switch and `SkipGlobalRestriction` are gone, and `DASDK_PrereleasePackageCheckAsWarning` (`DASDKPRE001` is a warning; `WarningsAsErrors` makes it an error); setting one fails with `DASDKCORE005`. `tools/check-lint.sh` (run by `tools/docs-check.sh`) holds every check to the shape.
- **No build deletes a developer's `secrets.json`.** `DASDK_SecretsCleanUp` and the target `CleanupLocalSecrets` are gone: a build that was not a developer build (a CI variable or `DASDK_DeferredVersion` set on a developer's machine is enough) deleted the file in the user-secrets folder, with no copy. A build that still sets the property stops with `DASDKCORE005`; a CI that must remove the file does so in a step of its own.
- **On a CI only a packed project has `ContinuousIntegrationBuild` and `DeterministicSourcePaths`.** An app or a test project keeps real paths in its PDB, which code coverage needs; `ContinuousIntegrationBuild=true` above the import gives it to every project again.
- **A developer build is `9999.0.0` whatever strategy the repository sets,** except `Manual`.
- **Only a packed project gets `GenerateDocumentationFile` and `PublishRepositoryUrl`;** any other leaves them to its packages.
- **Package tags are the project's.** `PackageTags` of a csproj is used as written; a project whose csproj sets none also gets the Roslyn kind's tags (`DASDK_CodeAnalyzerPackageTags`, `DASDK_SourceGeneratorPackageTags`) and the ticket of a feature branch as `ticket:<ticket>` (`DASDK_TicketPackageTag`). The Roslyn kinds no longer add their tags to a project's own.
- **A protected value the repository sets wins, with a warning:** `Version` in a csproj (`DASDKVER001`, an error before), `VersionPrefix` of a developer build (`DASDKOVR001`) and of a date-based version (`DASDKOVR004`), when set in `Directory.Build.props` above the SDK import or in a csproj; `IsPackable` of a test project (`DASDKOVR002`) and of a code-fix project (`DASDKOVR003`), when its own csproj sets it. A repository-wide `IsPackable` packs neither.
- The EF scripts read every `*.ps1` of `.msbuild/.init/` (else `ef-scripts-init.ps1` at the repository root), update `dotnet-ef` in the repository's tool manifest at the matching major instead of the global tool, and print each error under a `DASDKEF<nnn>` code with the file and exit `1`.

- **New prefixes: properties and items are `DASDK_<Name>`, codes `DASDK<FAMILY><nnn>`** (were `MSKit_` and `MSKIT`, help anchors `#mskit…`; a target name with the prefix inside it carries `DASDK`). There are no aliases: a build that still sets a property or item under its old name stops with `DASDKCORE005`, which lists each one with its new name, and an old code in `NoWarn` or `WarningsAsErrors` no longer matches. `da-sdk migrate .` changes them in a repository ([Migrating to the SDK](./docs/how-tos/migrating-to-sdk.md)).
- **The kit ships only as an SDK.** [`DragoAnt.Build.Sdk`](https://www.nuget.org/packages/DragoAnt.Build.Sdk) replaces the plain files that `update.sh` / `update.ps1` installed into `.mskit/` (0.3.0 to 0.4.0) or `.toolkit/` (earlier): there is no release zip and no update script any more. A plain-files install keeps working at its version; moving it to the SDK is one pull request, step by step in [Migrating to the SDK](./docs/how-tos/migrating-to-sdk.md).
- **Local-file templates live in `<root>/.msbuild/.local/`** instead of the kit folder's `.local/`. A repository that still has `.toolkit/.local/` or `.mskit/.local/` and no `.msbuild/.local/` fails with the new `DASDKCORE003`, before any `Locals` part writes a file, instead of building without its templates; move the folder, or set `DASDK_Templates` to keep it ([Local files](./docs/reference/local-files.md)).
- **The repository root** is the folder of the nearest `global.json` (else of the nearest `Directory.Build.props`), no longer the `.slnx` folder or the folder that holds the kit; `DASDK_SlnFileDirectory` set before the import overrides it ([The repository root](./docs/concepts/sdk.md#the-repository-root)).
- `MSKit_KitDirName` is gone with the kit folder.
- **Modules instead of parts.** The eighteen parts of the plain-files releases are ten modules, one folder each with at most one `.props`, one `.targets` and a `res/` folder: `Core` (was `Core`, `Trunk`, `TfmConstants`), `GitHub` (`Vcs.GitHub`), `GitLab` (`Vcs.GitLab`), `CiMetadata` (new), `Locals` (`Locals.Compile`, `Locals.Secrets`), `Packaging`, `Testing` (`Testing`, `Testing.XUnit.v3`), `Roslyn` (the four `Project.*` parts), `EF` and `Microsoft` (new). `DASDK_Module_<Module>` switches each; `Core` has none, and a module requires no other.
- **Removed with no successor:** the `PackageAsProj`, `PrivateAssets`, `ProjMetadata` and `Locals.DirectorySecrets` parts (`Directory.PackageAsProj.targets` and `DASDK_SlnSecretsId` are no longer read); the package readme generator (`DASDK_PackageReadmeFrom`) and its inspect task; the package checks `DASDKPKG001`..`022` with their image-host lists; the diagnostic catalog (`BuildDiagnosticDescriptor` items and `docs/reference/diagnostic-catalog.md`); the project-type detection by name for Roslyn components and the audit `DASDKROSLYN001` and `DASDKPAP001`..`002`; the SDK floor check `DASDKCORE004` and `DASDK_MinimumNetSdk`; the part checks `DASDKCORE001` and `DASDKCORE002`; the test audits `DASDKTEST010`..`012`, `020`..`022` and `025`; the implicit Roslyn versions of the Roslyn components.
- **Roslyn components need the module and their own versions.** `DASDK_Module_Roslyn=true` above the import, and `PackageVersion` items for `Microsoft.CodeAnalysis.*` in `Directory.Packages.props`; the project imports `$(CodeAnalyzerCommonPropsPath)` (or the code-fixer, source-generator or component path), all naming one `Roslyn.props`. See [Roslyn](./docs/how-tos/roslyn.md).
- **Test projects:** a test project is one whose name matches `DASDK_TestsProjectNameRegex` (`*.Tests`, `*.UnitTests`, …), or one whose csproj sets `<IsTestsProject>True</IsTestsProject>`. `DASDKTEST013` now reports a test switch set after the kit decided, and `DASDKTEST026` a framework other than `xunit.v3` or `None`. See [Testing](./docs/reference/testing.md).
- **No intermediate entry points.** The kit's own `init.props`, `init.targets` and the owner layer `init.company.props` / `.targets` are gone: the SDK's `Sdk.props` and `Sdk.targets` list every import of their phase, in load order. The kit's own defaults as an owner (`IsPackable`, `TreatWarningsAsErrors`, `NoWarn`, the stable-branch regex, `DragoAnt.` as the prerelease prefix) are its `company/before-sdk.props`, behind `DASDK_OwnerDefaults`.
- `DASDKTEST030` is gone: it could not fire.
- The targets `ValidateDASDKTestsDirSet` / `ValidateDASDKTestsDirExists` are `DASDK_ValidateTestsDirSet` / `DASDK_ValidateTestsDirExists`.

- **The SDK packs itself, and `company/` holds everything of the company.** The package has the layout of the repository, `Sdk/` with a folder per module and `company/` beside it; `Sdk/msbuild/`, `Sdk/custom/` and `Sdk/res/` are gone. A copy's package project imports the generated SDK, so its authors, copyright, licence, icon and repository come from there. The icon is `company/package.icon.png` and the text of the local folder's README `company/folder-readme.md`: the configuration keys `icon`, `local-folder-readme`, `package-props` and `package-url` are gone, and a copy without an icon has none, not the kit's ([Company files](./docs/how-tos/generate-sdk.md#company-files)).

### Added

- `DASDKFAM001`: a project references a package of a family that is off, or with every family off, and no version comes from anywhere; one error with all of them and the properties to set, or the switch, in place of NuGet's `NU1010`.
- In an IDE's design-time build every error of the SDK is a warning, so a project keeps its packages and references.
- `da-sdk test` reads what `company/` holds and checks that it arrives: values, teams, tags, levels, package lists, bans, the owner and the repository of the package ([Testing a copy](./docs/how-tos/generate-sdk.md#testing-a-copy)).
- The features `Testing.Stack` and `ImplicitPackages.MicrosoftVersions`: off, a copy holds no package version at all.
- `da-sdk update <config> [<version>]` pins the newest stable content, or the one named, and generates; `sdk.yml` stays as it was when that fails.
- A content states the oldest tool that reads it (`template/tool-version`, and the package tag `da-sdk-tool-<version>`); an older tool writes nothing and names the command that updates it.
- The key `team` of `sdk.yml`: the team the SDK's own package belongs to.
- **Teams.** `DASDK_Team` in a repository loads `company/teams/<team>.props`, `.targets` and `.globalconfig` of the SDK, before the company's: repository over team over company over SDK. A name that is no team stops with `DASDKTEAM001`, which lists them; a level between team and company is an import at the end of the team's file ([Teams](./docs/how-tos/customizing.md#teams)).
- **`company/init.globalconfig`** sets rule severities in every C# project, a team's file above it and an `.editorconfig` above both ([Rule severities](./docs/how-tos/customizing.md#rule-severities)).
- **Microsoft's code-quality rules by one property.** `DASDK_MicrosoftRules` is `off`, `recommended` or `all` (the feature `Core.MicrosoftRules`), set by the company, a chapter, a team or a repository; what a set adds stays a warning under `TreatWarningsAsErrors`, and test projects have no `CA1707`. Unset, nothing changes. Another word stops with `DASDKRULE001` ([Analyzers and rule severities](./docs/how-tos/analyzers.md)).
- **A chapter has a rule file too**, which its `.props` includes. `da-sdk generate` refuses a rule file that does not win over the level above it, two of one repository on the same `global_level` (the compiler drops both), a number outside `0` to `99`, and a file no build reads. The numbers in the docs are now `10` for the company and `40` for a team.
- The optional module `Parity` (`DASDK_Module_Parity=true`): a build compares the package versions a repository declares itself with the ones its sources, `DASDK_ParitySource` items, ask for, and reports an older or newer one (`DASDKPAR001`) and two sources that disagree (`DASDKPAR002`). Microsoft's packages are a source from the start, for a stale `PackageVersion` that no project references ([Package parity](./docs/reference/parity.md)).
- `DASDKDUP001` names the file of the repository and the file of the SDK that give a package a version, one warning per pair. A `PackageVersion` is the SDK's when a file of the SDK defines it; the `ControlledBy` metadata is gone.
- `DASDK_ScaffoldPackageFiles=True` writes the missing `package.readme.md` of a packed project on a developer build, and `PackageChangesFileEnabled=true` packs its `package.CHANGES.md` ([Packaging](./docs/reference/packaging.md#features)). `Description` defaults to the project name. `DASDK_RoslynPackageTags` sets the Roslyn tags of either kind.
- `DASDK_TestsSuitePackage` names a package of yours that brings the test stack: the kit adds no reference or version of it ([Testing](./docs/reference/testing.md#a-test-stack-of-your-own)). `TestsLibProjectCommonPropsPath` marks a test helper library by an import. A test package a project references itself stays as it is written.
- A company file that raises a code of the SDK (an `Error` or `Warning` with that `Code`), when a build can reach it, replaces the SDK's check of that code: the SDK's own leaves the copy, and the docs site lists the code with the company's text.
- The feature `Core.LocalVersionCheck` holds the check `DASDKVER009`, so a copy can leave it out.
- `net10.0-windows` counts as `net10.0` in every `IsNET*` constant; a design-time build of an IDE writes no file; a pack of an analyzer, alone or in a solution, builds its code-fix project first; `DASDK_ReleasesUrl` works on GitHub and takes a URL of your own.
- The EF module's `apply-specific-migration.ps1` (the database up or down to one migration) and `generate-migrations-sql-script.ps1` (a SQL script of the migrations after one, `-idempotent` for any database), the features `EF.ApplySpecific` and `EF.SqlScript`.

- [`DragoAnt.Build.Sdk`](https://www.nuget.org/packages/DragoAnt.Build.Sdk): the kit as an MSBuild project SDK. Pin it in `global.json` (`"msbuild-sdks": { "DragoAnt.Build.Sdk": "<version>" }`) and import `Sdk.props` / `Sdk.targets` from `Directory.Build.props` / `Directory.Build.targets`; no kit file is committed. The SDK is downloaded while projects load, so a clean machine needs the NuGet feed. See [SDK delivery](./docs/concepts/sdk.md) and [Getting started](./docs/quickstart.md).
- `DASDK_Module_<Module>` properties switch modules: optional modules are off and default modules on until you set them, above the `Sdk.props` import. See [Choosing modules](./docs/reference/modules.md#choosing-modules).
- Run from inside the repository, the EF scripts in the package find `ef-scripts-init.ps1` in the repository root without `-initFile` ([EF](./docs/how-tos/ef.md)).
- Module `GitLab` (`DASDK_Module_GitLab`): on GitLab CI it reads `CI_PIPELINE_ID` / `CI_PIPELINE_IID`, `CI_COMMIT_REF_NAME`, `CI_COMMIT_TAG`, `CI_MERGE_REQUEST_IID`, `CI_COMMIT_SHA` and `CI_PROJECT_URL`, so builds there get CI versions instead of `9999.0.0`, GitLab release-notes links and Source Link for a self-hosted host (`DASDK_GitLabHost`). It can stay on next to `GitHub`. See [CI modules](./docs/reference/ci.md).
- `DASDK_DeferredVersion=true` (a property or a CI variable): a CI build whose run number arrives later. Without the number the version is the CI template with build number `0`, never `9999.0.0`, and a pack fails with `DASDKVER008`. See [Deferred versions](./docs/reference/versioning.md#deferred-versions).
- **A company's own copy of the SDK, from one YAML file.** The `da-sdk` tool, [`DragoAnt.Build.Sdk.Tool`](https://www.nuget.org/packages/DragoAnt.Build.Sdk.Tool), a .NET tool, writes an independent package project under names of the company's own (`da-sdk generate sdk.yml`): its prefixes, defaults, modules and features ([Your own copy of the SDK](./docs/how-tos/generate-sdk.md)).
  - `company/` holds the company's own MSBuild, packed whole; the SDK imports `init.props` and `init.targets` of it, after the files of the repository's team, `teams/<team>.*`. A company check with a code of the SDK replaces the SDK's.
  - A small lock beside the configuration holds the tool and the hash of each generated file, so a file changed by hand is never overwritten in silence; `--check` fails when the copy is not what the tool generates.
  - `da-sdk test` is the one command of the copy's CI: the generated files, the package as a repository receives it, the shape and docs of every check, and the company's own test projects.
  - `codes.md` and `properties.md` document the copy, the company's checks, scripts and properties included, for MkDocs or any Markdown engine; `da-sdk pack` packs it.
- **`da-sdk migrate`** moves a git repository to an SDK as one `migration.yml` says: folders, names, check codes, switches and package-reference attributes. Without one it moves one from the releases before 11.0.0 to `DragoAnt.Build.Sdk`. It lists files that ship in a package and changes nothing there, and `--dry-run` prints every change.
- Module `CiMetadata` (default): the package's `RepositoryUrl`, and on CI `RepositoryBranch` and `RepositoryCommit`, from the CI module's variables. See [CI modules](./docs/reference/ci.md).
- Module `Microsoft` (optional): central versions of the ASP.NET Core, EF Core, `Microsoft.Extensions.*` and `System.*` packages; one property for the framework-bound packages (`DASDK_MicrosoftPackagesVersion`) and one for the runtime packages (`DASDK_MicrosoftRuntimePackagesVersion`), each overridable per target framework (`_Net8` … `_Net11`), with one release line per target framework when none is set. See [Implicit packages](./docs/reference/implicit-packages.md).
- Features `GitLab.DeferredBuild` (a deferred build without its pipeline leaves the pipeline, branch and commit placeholders empty), `CiMetadata.Branch` and `CiMetadata.Commit` (a copy can keep the repository URL from the CI alone) and `Core.InitHooks` (the `DASDK_BeforeInitProps` family). See [CI](./docs/reference/ci.md), [Customizing](./docs/how-tos/customizing.md).
- Guides for a [company SDK](./docs/how-tos/company-sdk.md) that sets an owner, icon and defaults and imports this one, and for [migrating a repository from the plain files to the SDK](./docs/how-tos/migrating-to-sdk.md).
- `TestsProjectCommonPropsPath`: an endpoint a test project the name rule misses imports at the top of its csproj ([Testing](./docs/reference/testing.md)).

### Changed

- The version is final when a project is evaluated: `-getProperty:Version` prints the one a csproj's `VersionPrefix` or template gives, and the target `RenderVersionFromTemplate` is gone. A `VersionPrefix` or template set in `Directory.Build.targets` below the SDK import no longer counts.
- `IsNET<n>_OR_GREATER` and `TargetFrameworkVersionMajor` know frameworks above `net14.0`.
- The search for the test projects that `InternalsVisibleTo` names runs when a project compiles, no longer at every evaluation of every project.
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

- **A comment in a csproj no longer makes a Roslyn kind:** a project whose comment names `$(CodeFixerCommonPropsPath)` was a code-fix project, and not packed.
- `Directory.Version.props` in a folder below the repository root, such as `src/`, is read when the root has none; it was ignored in silence.
- `DASDKPRE001` does not name a project of the repository that another project brings.
- A package asks for a project it references at the version that project is packed at. With a `VersionPrefix` in the referenced csproj, `pack --no-build` wrote the version from before the csproj (`1.0.0` for a package `2.0.0`).
- A pull request whose source branch is a stable one (`main` of a fork) no longer gets a stable version.
- A `VersionPrefix` set above the import with `DateBased` versions the packages; the check said so, the version stayed the date.
- Adding a migration `Orders` no longer deletes an empty `Sync_Orders`.
- `<PackageVersion>` in a csproj is the package's version; only one from `Directory.Build.props` was, and a template strategy replaced the csproj's.
- `<PackageVersion>$(Version)</PackageVersion>` in a csproj with its own `VersionPrefix` packs that version; the package had the version from before the csproj (`1.0.0`), its assemblies the right one.
- A repository that sets only `ManufacturerName` no longer carries the owner's full name in `Company` and `Copyright`; a test project no longer warns about missing XML documentation (`CS1591`).
- A Roslyn kind's tags reach the packed nuspec as separate tags (`shop roslyn code-analysis analyzer`), not one tag with semicolons.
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
