# Property reference

Every property and item the kit sets or reads, grouped by topic. **Set** = a value you may set (its default is shown); **out** = a value the kit computes for you to read; setting it yourself is not supported unless the row says so. Names without the `DASDK_` prefix are the kit's own too; standard SDK properties the kit only defaults (`Nullable`, `PackageId`, …) are on the topic pages.

## Hooks

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `DASDK_BeforeInitProps`, `DASDK_AfterInitProps` | set | empty | A file imported before / after the kit's props ([Customizing](../how-tos/customizing.md#hooks-around-the-kit)) |
| `DASDK_BeforeInitTargets`, `DASDK_AfterInitTargets` | set | empty | A file imported before / after the kit's targets |

## Modules

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `DASDK_Module_GitHub`, `DASDK_Module_GitLab`, `DASDK_Module_CiMetadata`, `DASDK_Module_Locals`, `DASDK_Module_Packaging`, `DASDK_Module_Testing` | set | `true` | `false` switches a default module off. Set above the `Sdk.props` import ([Choosing modules](./modules.md#choosing-modules)) |
| `DASDK_Module_Roslyn`, `DASDK_Module_EF`, `DASDK_Module_Microsoft`, `DASDK_Module_Parity` | set | `false` | `true` switches an optional module on |

## Machine, CI and paths

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `DASDK_IsDevEnv` | set | `True`; `False` when `GITHUB_RUN_ID`, `CI_PIPELINE_ID` (GitLab module) or `DASDK_DeferredVersion=true` is set | Developer machine or CI ([Build](./build.md#developer-machine-or-ci)) |
| `DASDK_IsGitHubCI` | out | | `True` on GitHub Actions |
| `DASDK_IsGitLabCI` | out | | `True` on GitLab CI (GitLab module) |
| `DASDK_CIRepositoryUrl` | set | `GITHUB_SERVER_URL/GITHUB_REPOSITORY` or `CI_PROJECT_URL` | The repository URL the CI gives; `CiMetadata` makes it the `RepositoryUrl` ([CI](./ci.md#cimetadata)) |
| `DASDK_GitLabHost` | set | `CI_SERVER_HOST`, else the host of `CI_PROJECT_URL` | The GitLab host: release-notes links, and a `SourceLinkGitLabHost` item when it is not `gitlab.com` ([GitLab](./ci.md#gitlab)) |
| `DASDK_DeferredVersion` | set | | `true`: a CI build whose run number arrives later; a pack without one fails with `DASDKVER008` ([Deferred versions](./versioning.md#deferred-versions)) |
| `DASDK_DeferredVersionMode` | set | empty | `version-prefix`: a deferred build packs `VersionPrefix`, for a later job to version ([Deferred versions](./versioning.md#deferred-versions)) |
| `DASDK_CIPipelineId` | set | `GITHUB_RUN_ID` or `CI_PIPELINE_ID`, else `0` | `{pipelineId}` |
| `DASDK_BuildNumber` | set | `GITHUB_RUN_NUMBER` or `CI_PIPELINE_IID`, else `0` | `{buildNumber}` |
| `DASDK_CommitSha` | set | `GITHUB_SHA` on CI, else empty | `{commitShaShort}`, and the commit a generated readme pins links to when Source Link has none |
| `DASDK_Branch` | set | from GitHub Actions or `.git/HEAD`, else `unknown-branch` | [Roots, branch and commit](./build.md#roots-branch-and-commit) |
| `DASDK_IsStableBranchRegex` | set | `^main$` | Branches that use `DASDK_StableVersionTemplate` and the prerelease check |
| `DASDK_IsStableBranch` | out | | `true` when `DASDK_Branch` matches |
| `DASDK_GitRoot` | set | the nearest folder with `.git` | |
| `DASDK_SlnFileDirectory` | set | the nearest `global.json` folder, else the nearest `Directory.Build.props` folder | The repository root, where the extension files are looked up; set it before the kit import to override ([The repository root](../concepts/sdk.md#the-repository-root)) |
| `DASDK_SlnFileName` | set | the `.slnx` name | |
| `DASDK_ToolkitDir`, `DASDK_ToolkitMSBuildDir` | out | | The SDK package's `Sdk/`, the folder of the modules; absolute |
| `DASDK_ProjectObjDir` | out | | The project's `obj` folder, absolute |
| `DASDK_LocalFolderReadme` | set | `true` | `false`: the SDK writes no `README.md` into the repository's `.msbuild/` folder ([Local files](./local-files.md)) |
| `DASDK_Templates` | set | `<root>/.msbuild/.local/` | Templates for local files ([Local files](./local-files.md)); while it has this default, a leftover `.toolkit/.local/` or `.mskit/.local/` fails the build with `DASDKCORE003` |
| `DASDK_CodesHelpBaseUrl` | set | `https://github.com/DragoAnt/MSBuildKit/blob/main/docs/reference/codes.md` | The page every warning and error links to (`HelpLink`); the link adds `#` and the code in lower case ([code reference](./codes.md)). Point it at your own copy of the page |

## Versioning

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `DASDK_VersionStrategy` | set | `ReleaseTag` | `ReleaseTag`, `SemVer`, `SemVer4`, `DateBased`, `VersionTag`, `Manual` ([Versioning](./versioning.md#other-strategies)) |
| `DASDK_VersionTemplate`, `DASDK_StableVersionTemplate` | set | per strategy | Branch and stable-branch templates |
| `DASDK_ReleaseVersionTemplate`, `DASDK_PullRequestVersionTemplate` | set | `ReleaseTag`: `{releaseTag}`, `{prefix}-pr.{prNumber}.{buildNumber}` | Tag-build and pull-request templates |
| `DASDK_ExplicitVersion` | out | `Version` as it was before the kit loaded | When not empty the engine renders nothing |
| `DASDK_DeclaredVersionPrefix` | out | | `VersionPrefix` as declared, before a strategy default |
| `DASDK_IsReleaseTag` | set | `True` when `GITHUB_REF_TYPE=tag` | A tag build |
| `DASDK_ReleaseTagRaw`, `DASDK_ReleaseTag` | set | `GITHUB_REF_NAME`; the same without a leading `v` | |
| `DASDK_ReleaseTagRegex` | set | SemVer 2.0 | What a valid tag looks like |
| `DASDK_IsReleaseTagValid` | out | | |
| `DASDK_PullRequestNumber` | set | from `GITHUB_REF` / `GITHUB_REF_NAME` | `{prNumber}` |
| `DASDK_BuildDateTimeUtc` | set | the environment variable of that name, else each project's own clock | One date for a whole build |

## Target frameworks

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `IsNET7`, `IsNET8`, `IsNET9`, `IsNET10`, `IsNET11`, `IsNET12`, `IsNET13`, `IsNET14` | out | | `True` for that `TargetFramework` ([constants](./build.md#target-framework-constants)) |
| `IsNET7_OR_GREATER`, `IsNET8_OR_GREATER`, `IsNET9_OR_GREATER`, `IsNET10_OR_GREATER`, `IsNET11_OR_GREATER`, `IsNET12_OR_GREATER`, `IsNET13_OR_GREATER`, `IsNET14_OR_GREATER` | out | | `True` for that version or later, up to `net14.0` |
| `IsNETSTANDARD20`, `IsNETSTANDARD21`, `IsNETSTANDARD` | out | | `netstandard2.0`, `netstandard2.1`, either |
| `IsNETFRAMEWORK`, `IsNETFRAMEWORK_OR_STANDARD` | out | | `net48`; `net48` or .NET Standard |
| `TargetFrameworkVersionMajor` | out | | `7` … `14` |
| `IsTfmConstantsImported` | out | | The constants file is loaded |
| `DASDK_TargetFramework_Shared`, `DASDK_TargetFrameworks_Shared` | out | | The value declared in `Directory.Build.props` ([declared once](./build.md#target-frameworks-declared-once)) |
| `DASDK_TargetFramework_Proj`, `DASDK_TargetFrameworks_Proj` | out | | The value declared in the csproj |
| `DASDK_GuardXmlPeekRoutine` | set | empty (on) | `False` skips the text pre-check before parsing the csproj |

## Build defaults and reference checks

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `DASDK_IncludeCodeAnalysisGlobalUsings` | set | `True` | The kit's [global usings](./build.md#global-usings) |
| `ExcludeFromCodeCoverage` | set | `True` for test projects | Adds `[ExcludeFromCodeCoverage]` to the assembly |
| `DASDK_TreatWarningsAsErrors_Shared` | out | | `TreatWarningsAsErrors` before the csproj body |
| `DASDK_ImplicitPackageVersions` | set | `True` | The kit's [package versions](./build.md#central-package-versions) |
| `DASDK_SkipErrors` | set | empty | Codes of errors to skip, `;`-separated, as a property or on one `PackageReference`; only an error whose message says `Skip:` can be skipped (`DASDKRES001`) |
| `DASDK_RestrictPackageReference` | item | none | A banned (`Type="Error"`) or discouraged (`Type="Warning"`) package, with a `Message` ([reference checks](./build.md#reference-checks)) |
| `DASDK_PackageReferenceNotAllowed`, `DASDK_ProjectReferenceNotAllowed` | item | | The checks' findings; read-only |
| `DASDK_RestrictReferences` | set | `False` | Allow-list mode for both reference kinds |
| `DASDK_RestrictProjectReferences`, `DASDK_RestrictPackageReferences` | set | `DASDK_RestrictReferences` | Allow-list mode for one kind (`Allowed="True"` required) |
| `DASDK_PrereleasePackagePrefix` | set | empty: nothing is checked | Ids the prerelease check covers |
| `DASDK_OwnerDefaults` | set | empty | `true` loads the defaults of the kit owner's own repositories ([Customizing](../how-tos/customizing.md#the-owner-layer)) |
| `DASDK_Team` | set | empty | The repository's team, whose files of `company/teams/` the SDK loads; the name in any case, above the `Sdk.props` import ([Teams](../how-tos/customizing.md#teams)) |
| `ManufacturerName`, `FullManufacturerName` | set | empty; `FullManufacturerName` is `ManufacturerName` | Who makes the packages; `Authors`, `Company`, `LegalTrademarks` and `Copyright` are derived from it in the props phase, so set it above the kit import ([Customizing](../how-tos/customizing.md#the-owner-layer)) |

## Package versions

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `DASDK_PackageVersion_XunitV3`, `DASDK_PackageVersion_XunitV3Assert`, `DASDK_PackageVersion_XunitV3ExtensibilityCore`, `DASDK_PackageVersion_XunitRunnerVisualStudio`, `DASDK_PackageVersion_MicrosoftNetTestSdk`, `DASDK_PackageVersion_MicrosoftTestingExtensionsTrxReport`, `DASDK_PackageVersion_MicrosoftTestingExtensionsCodeCoverage`, `DASDK_PackageVersion_AwesomeAssertions`, `DASDK_PackageVersion_FluentAssertions`, `DASDK_PackageVersion_Shouldly`, `DASDK_PackageVersion_NSubstitute`, `DASDK_PackageVersion_NSubstituteAnalyzersCSharp` | set | [Testing](./testing.md#package-versions) | The test stack's versions |

## Packaging

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `IsPackable` | set | `false`; `False` for test projects and code fixes | A test project or code fix is packed only by a line of its own csproj, with [`DASDKOVR002`](./codes.md#dasdkovr002) / [`DASDKOVR003`](./codes.md#dasdkovr003) |
| `PackageTags` | set | empty | A project's own tags, used as written; empty: `DASDK_DefaultPackageTags`, `DASDK_LevelPackageTags`, `team:<team>`, `DASDK_TeamPackageTags`, the Roslyn kind's tags and `DASDK_TicketPackageTag` |
| `DASDK_ScaffoldPackageFiles` | set | empty (off) | `True` writes the missing readme and changes stubs of a packed project on a developer build ([Packaging](./packaging.md#features)) |
| `DASDK_DefaultPackageTags` | set | empty | The tags of every package that sets no `PackageTags`, set once in `Directory.Build.props` |
| `DASDK_LevelPackageTags` | set | empty | The tags of the levels above the team, each put in front by the level's file ([Teams](../how-tos/customizing.md#levels-between-team-and-company)) |
| `DASDK_TeamNameTag` | set | `true` | `false` leaves out the tag `team:<team>` that the packages of a team get ([Teams](../how-tos/customizing.md#teams)) |
| `DASDK_TeamPackageTags` | set | empty | The team's own tags, after `team:<team>` ([Teams](../how-tos/customizing.md#teams)) |
| `DASDK_TicketPackageTag` | set | `ticket:ABC-123` on a branch whose name holds a ticket: no stable branch, no release tag, no deferred build | Added to the default tags |
| `PackageIconPath` | set | none | The icon (PNG or JPEG), packed as `icon<extension, lowercased>` |
| `DASDK_DefaultPackageIconUrl` | set | empty (off) | A URL of the same icon, written as `PackageIconUrl` next to the kit's embedded icon for older clients; ignored when the project sets `PackageIcon` or `PackageIconUrl` ([Packaging](./packaging.md#package-metadata)) |
| `DASDK_PackageIconSourcePath` | out | | The icon file that is packed |
| `DASDK_PackageReadmeSourcePath` | set | `package.readme.md`, else `README.md` next to the csproj | The README packed as `readme.md` |
| `DASDK_PackageValidationBaselineVersion` | set | empty | The release package validation compares against |
| `DASDK_DefaultReleaseNotes` | set | empty (on) | `False` turns the `PackageReleaseNotes` default off |
| `DASDK_ReleasesUrl` | set | `auto` | The releases page the release notes link to: `auto` takes it from the repository host, a URL is used as written, empty leaves the link out |

## Testing

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `IsTestsProject`, `IsTestsLibProject` | set | from the name | A test project, a test helper library ([Testing](./testing.md#which-projects-are-test-projects)); declare either as `True` in a csproj `PropertyGroup`, without a condition |
| `DASDK_TestsProjectNameRegex` | set | `\.(Tests(\.Integration\|\.Unit)?\|IntegrationTests\|UnitTests)$` | Test-project names |
| `DASDK_TestsLibProjectNameRegex` | set | `\.(TestsSuite\|TestsFixtures\|Fixtures)$` | Helper-library names |
| `DASDK_DisableTestsProjectAutoDetect`, `DASDK_DisableTestsLibProjectAutoDetect` | set | empty | `true` turns detection off |
| `DASDK_IsTestsProjectAutoDetected`, `DASDK_IsTestsLibProjectAutoDetected` | out | | The name matched |
| `DASDK_TestingFramework` | set | `xunit.v3` | `xunit.v3`, or `None` to reference a test framework yourself |
| `DASDK_TestsAssertions` | set | `AwesomeAssertions` | `AwesomeAssertions`, `FluentAssertions`, `Shouldly`, `None` |
| `DASDK_TestsMocking` | set | `NSubstitute` | `NSubstitute`, `None` |
| `DASDK_TestsSuitePackage` | set | empty | The id of a package of yours that brings the test stack and its versions: the kit then adds none ([Testing](./testing.md#a-test-stack-of-your-own)) |
| `DASDK_TestsImplicitReferences` | set | empty (on) | `False` leaves the assertion and mocking references out |
| `InternalsVisibleToAllTestsProjects` | set | `True` for non-test projects | [`InternalsVisibleTo`](./testing.md#internalsvisibleto) to every test project |
| `DASDK_TestsDir` | set | the solution folder | Where test projects are looked for |
| `DASDK_ScaffoldTestConfig` | set | empty | `True` writes starter `testconfig.json` / `xunit.runner.json` |
| `MTPTestConfigFileName`, `XunitRunnerConfigFileName` | set | `testconfig.json`, `xunit.runner.json` | Config files copied to the output |

## Roslyn components

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `IsCodeAnalyzer`, `IsCodeFixer`, `IsSourceGenerator` | set | from the props the csproj imports | The role ([Roslyn](../how-tos/roslyn.md#wiring-a-project)) |
| `IsRoslynComponent` | out | `True` in a Roslyn project | |
| `CodeAnalyzerCommonPropsPath`, `CodeFixerCommonPropsPath`, `SourceGeneratorCommonPropsPath`, `RoslynComponentCommonPropsPath` | out | | `Roslyn.props`, which a Roslyn project imports; the property it imports through names the role |
| `DASDK_RoslynPackageTags` | set | the kind's, from the row below | The Roslyn tags of a package that sets no `PackageTags` |
| `DASDK_CodeAnalyzerPackageTags`, `DASDK_SourceGeneratorPackageTags` | set | `roslyn;code-analysis;analyzer`, `roslyn;code-analysis;source-generator` | The kind's tags of a package that sets no `PackageTags` |
| `DASDK_HasCodeFixer` | set | `True` | Look for the sibling code-fix project |
| `DASDK_CodeFixer` | set | `../<Name>.CodeFixes/<Name>.CodeFixes.csproj` | The code-fix project packed with the analyzer |
| `IncludeGenerateResultToProject`, `GenerateResultOutputPath` | set | empty, `_generated` | Write generated sources into the project |

## Local files and secrets

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `DASDK_LocalSecretsBaseDirectory` | set | the user-secrets folder | ([Local files](./local-files.md)) |
| `LocalSecretsDir` | set | `<base>/<UserSecretsId>` | A project's local folder |
| `LocalSecrets`, `LocalSecretsTemplate`, `LocalSecretsTemplateDir` | out | | `secrets.json` and its template |
| `UserSecretsLinkNamePrefix` | set | `appsettings` | The linked name, `<prefix>.UserSecrets.json` |
| `DASDK_CopyUserSecretsIdToOutput`, `DASDK_CopyUserSecretsIdToPublish` | set | empty | `true` copies `secrets.json` to the build / publish output |
| `DASDK_CopySecretsToProject`, `CopySecretsToProjectFileName` | set | `false`, empty | Copy `secrets.json` into the project folder (and its name into `.gitignore`) |
| `LocalCompileTemplateDir` | set | `<DASDK_Templates>LocalCompile/` | Templates for `LocalCompile` items |

## EF

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `DASDK_EFScriptsDir` | out | | The EF scripts folder, in the package with the SDK ([EF](../how-tos/ef.md)) |
| `DASDK_EFApplySpecificMigrationScript`, `DASDK_EFSqlScriptScript` | out | | `apply-specific-migration.ps1` and `generate-migrations-sql-script.ps1` in it (the features `EF.ApplySpecific`, `EF.SqlScript`) |

## Implicit packages

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `DASDK_MicrosoftPackagesVersion_Net8`, `DASDK_MicrosoftPackagesVersion_Net9`, `DASDK_MicrosoftPackagesVersion_Net10`, `DASDK_MicrosoftPackagesVersion_Net11` | set | `8.0.34`, `9.0.23`, `10.0.16`, `11.0.1` | The Microsoft module's release line per target framework ([Implicit packages](./implicit-packages.md#microsoft)) |
| `DASDK_MicrosoftPackagesVersion` | set | empty | One version of the framework-bound Microsoft packages (ASP.NET Core, EF Core) for every target; a `_NetN` property still wins for its target |
| `DASDK_MicrosoftRuntimePackagesVersion` | set | `DASDK_MicrosoftPackagesVersion` | One version of the runtime packages (`Microsoft.Extensions.*`, `System.*`, `Microsoft.Bcl.*`) for every target |
| `DASDK_MicrosoftRuntimePackagesVersion_Net8`, `DASDK_MicrosoftRuntimePackagesVersion_Net9`, `DASDK_MicrosoftRuntimePackagesVersion_Net10`, `DASDK_MicrosoftRuntimePackagesVersion_Net11` | set | `10.0.16`, `9.0.23`, `10.0.16`, `11.0.1` | The runtime packages' version per target framework |

## Package parity

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `DASDK_ParitySource` | item | none | A source of versions, the first one first: `Packages` its ids, `Newer="ignore"` to report only an older version ([Package parity](./parity.md)) |
| `DASDK_ParityPair` | item | none | A package that brings another (`With`) in its own version, so an ask for that one counts for it too |
| `DASDK_ParityMicrosoft` | set | `True` | Microsoft's packages as the last source; `False` leaves them out |
