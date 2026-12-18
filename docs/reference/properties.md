# Property reference

Every property and item the kit sets or reads, grouped by topic. **Set** = a value you may set (its default is shown); **out** = a value the kit computes for you to read; setting it yourself is not supported unless the row says so. Names without the `DASDK_` prefix are the kit's own too; standard SDK properties the kit only defaults (`Nullable`, `PackageId`, …) are on the topic pages.

## Hooks

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `DASDK_BeforeInitProps`, `DASDK_AfterInitProps` | set | empty | A file imported before / after the kit's props ([Customizing](../customizing.md#hooks-around-the-kit)) |
| `DASDK_BeforeInitTargets`, `DASDK_AfterInitTargets` | set | empty | A file imported before / after the kit's targets |

## Parts

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `DASDK_Part_Core`, `DASDK_Part_Trunk`, `DASDK_Part_Vcs_GitHub`, `DASDK_Part_TfmConstants`, `DASDK_Part_Packaging`, `DASDK_Part_Testing`, `DASDK_Part_Testing_XUnit_v3`, `DASDK_Part_Locals_Compile`, `DASDK_Part_Locals_DirectorySecrets`, `DASDK_Part_Locals_Secrets`, `DASDK_Part_PrivateAssets` | set | `true` | `false` switches a default part off; `Core` and `Trunk` cannot be switched off ([`DASDKCORE002`](./codes.md#dasdkcore002)). Set above the `Sdk.props` import ([Choosing parts](../parts.md#choosing-parts)); not read with plain files |
| `DASDK_Part_Vcs_GitLab`, `DASDK_Part_Project_RoslynComponent`, `DASDK_Part_Project_CodeAnalyzer`, `DASDK_Part_Project_CodeFixer`, `DASDK_Part_Project_SourceGenerator`, `DASDK_Part_PackageAsProj`, `DASDK_Part_ProjMetadata`, `DASDK_Part_EF` | set | `false` | `true` switches an optional part on, with the parts it requires |

## Machine, CI and paths

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `DASDK_IsDevEnv` | set | `True`; `False` when `GITHUB_RUN_ID`, `CI_PIPELINE_ID` (Vcs.GitLab) or `DASDK_DeferredVersion=true` is set | Developer machine or CI ([Build](../build.md#developer-machine-or-ci)) |
| `DASDK_IsGitHubCI` | out | | `True` on GitHub Actions |
| `DASDK_IsGitLabCI` | out | | `True` on GitLab CI (Vcs.GitLab part) |
| `DASDK_GitLabHost` | set | `CI_SERVER_HOST`, else the host of `CI_PROJECT_URL` | The GitLab host: release-notes links, and a `SourceLinkGitLabHost` item when it is not `gitlab.com` ([GitLab CI](../versioning.md#gitlab-ci)) |
| `DASDK_DeferredVersion` | set | | `true`: a CI build whose run number arrives later; a pack without one fails with `DASDKVER008` ([Deferred versions](../versioning.md#deferred-versions)) |
| `DASDK_VcsProvider` | out | `GitHub`; `GitLab` on GitLab CI | The CI provider the Vcs part maps |
| `DASDK_CIPipelineId` | set | `GITHUB_RUN_ID` or `CI_PIPELINE_ID`, else `0` | `{pipelineId}` |
| `DASDK_BuildNumber` | set | `GITHUB_RUN_NUMBER` or `CI_PIPELINE_IID`, else `0` | `{buildNumber}` |
| `DASDK_CommitSha` | set | `GITHUB_SHA` on CI, else empty | `{commitShaShort}`, and the commit a generated readme pins links to when Source Link has none |
| `DASDK_Branch` | set | from GitHub Actions or `.git/HEAD`, else `unknown-branch` | [Roots, branch and commit](../build.md#roots-branch-and-commit) |
| `DASDK_IsStableBranchRegex` | set | owner layer `^(main\|release/.+)$`; kit `^(main\|master\|release/.+)$` | Branches that use `DASDK_StableVersionTemplate` and the prerelease check |
| `DASDK_IsStableBranch` | out | | `true` when `DASDK_Branch` matches |
| `DASDK_GitRoot` | set | the nearest folder with `.git` | |
| `DASDK_SlnFileDirectory` | set | the nearest `global.json` folder, else the nearest `Directory.Build.props` folder | The repository root, where the extension files are looked up; set it before the kit import to override ([The repository root](../sdk.md#the-repository-root)) |
| `DASDK_SlnFileName` | set | the `.slnx` name | |
| `DASDK_ToolkitDir`, `DASDK_ToolkitMSBuildDir` | out | | The SDK package's `Sdk/` and `Sdk/msbuild/`; absolute |
| `DASDK_ProjectObjDir` | out | | The project's `obj` folder, absolute |
| `DASDK_Templates` | set | `<root>/.msbuild/.local/` | Templates for local files ([Local files](../local-files.md)); while it has this default, a leftover `.toolkit/.local/` or `.mskit/.local/` fails the build with `DASDKCORE003` |
| `DASDK_MinimumNetSdk` | set | the oldest .NET SDK line the kit supports (`10` for kit 11.0) | A build on an older .NET SDK stops with [`DASDKCORE004`](./codes.md#dasdkcore004); lower it only to try an older SDK, untested ([Supported .NET SDKs](../sdk.md#supported-net-sdks)) |
| `DASDK_Diagnostic` | set | `false` | Reserved; nothing reads it in this version |
| `BuildDiagnosticDescriptor` | item | one per code of each part that is on | A code the kit reports, with its `Title`, `MessageFormat`, `Description`, `Category`, `DefaultSeverity` and `HelpLink`, for tools that read a build's diagnostics ([diagnostic catalog](./diagnostic-catalog.md)) |
| `DASDK_CodesHelpBaseUrl` | set | `https://github.com/DragoAnt/MSBuildKit/blob/main/docs/reference/codes.md` | The page every warning and error links to (`HelpLink`); the link adds `#` and the code in lower case ([code reference](./codes.md)). Point it at your own copy of the page |

## Versioning

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `DASDK_VersionStrategy` | set | owner layer `ReleaseTag`; kit `SemVer` | `ReleaseTag`, `SemVer`, `SemVer4`, `DateBased`, `VersionTag`, `Manual` ([Versioning](../versioning.md#other-strategies)) |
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
| `DASDK_SkipAudit_ReleaseTagPrefix` | set | empty | `True` silences `DASDKVER007` |

## Target frameworks

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `IsNET7`, `IsNET8`, `IsNET9`, `IsNET10`, `IsNET11`, `IsNET12`, `IsNET13`, `IsNET14` | out | | `True` for that `TargetFramework` ([constants](../build.md#target-framework-constants)) |
| `IsNET7_OR_GREATER`, `IsNET8_OR_GREATER`, `IsNET9_OR_GREATER`, `IsNET10_OR_GREATER`, `IsNET11_OR_GREATER`, `IsNET12_OR_GREATER`, `IsNET13_OR_GREATER`, `IsNET14_OR_GREATER` | out | | `True` for that version or later, up to `net14.0` |
| `IsNETSTANDARD20`, `IsNETSTANDARD21`, `IsNETSTANDARD` | out | | `netstandard2.0`, `netstandard2.1`, either |
| `IsNETFRAMEWORK`, `IsNETFRAMEWORK_OR_STANDARD` | out | | `net48`; `net48` or .NET Standard |
| `TargetFrameworkVersionMajor` | out | | `7` … `14` |
| `IsTfmConstantsImported` | out | | The constants file is loaded |
| `DASDK_TargetFramework_Shared`, `DASDK_TargetFrameworks_Shared` | out | | The value declared in `Directory.Build.props` ([declared once](../build.md#target-frameworks-declared-once)) |
| `DASDK_TargetFramework_Proj`, `DASDK_TargetFrameworks_Proj` | out | | The value declared in the csproj |
| `DASDK_SkipAudit_TargetFrameworkOverride` | set | empty | `True` accepts a different csproj value (`DASDKSHARED008` / `009`) |
| `DASDK_GuardXmlPeekRoutine`, `DASDK_GuardXmlPeekAudit` | set | empty (on) | `False` skips the text pre-check before parsing the csproj |

## Build defaults and reference checks

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `DASDK_IncludeCodeAnalysisGlobalUsings` | set | `True` | The kit's [global usings](../build.md#global-usings) |
| `ExcludeFromCodeCoverage` | set | `True` for test projects | Adds `[ExcludeFromCodeCoverage]` to the assembly |
| `DASDK_TreatWarningsAsErrors_Shared` | out | | `TreatWarningsAsErrors` before the csproj body |
| `DASDK_SkipAudit_TreatWarningsAsErrors` | set | `True` on CI | Skips `DASDKSHARED020` |
| `DASDK_ImplicitPackageVersions` | set | `True` | The kit's [package versions](../build.md#central-package-versions) |
| `DASDK_SkipAudit_ImplicitPackageDuplicates` | set | `False` | `True` skips `DASDKDUP001` |
| `DASDK_RestrictPackageReference` | item | `Moq` (`Type="Error"`, owner layer) | A banned (`Type="Error"`) or discouraged (`Type="Warning"`) package, with a `Message` ([reference checks](../build.md#reference-checks)) |
| `DASDK_PackageReferenceNotAllowed`, `DASDK_ProjectReferenceNotAllowed` | item | | The checks' findings; read-only |
| `DASDK_RestrictReferences` | set | `False` | Allow-list mode for both reference kinds |
| `DASDK_RestrictProjectReferences`, `DASDK_RestrictPackageReferences` | set | `DASDK_RestrictReferences` | Allow-list mode for one kind (`Allowed="True"` required) |
| `DASDK_PrereleasePackagePrefix` | set | owner layer `DragoAnt.` | Ids the prerelease check covers |
| `DASDK_PrereleasePackageCheckAsWarning` | set | `true` | `false` makes `DASDKPRE001` an error |
| `DASDK_ProjectReferenceAsPrivateAssets`, `DASDK_PackageReferenceAsPrivateAssets` | set | empty | `True` makes every reference of that kind private ([Build](../build.md#private-references)) |
| `ManufacturerName`, `FullManufacturerName` | set | `DragoAnt` (owner layer) | The owner; `Authors`, `Company`, `LegalTrademarks` and `Copyright` are derived from it in the props phase, so set it above the kit import ([Customizing](../customizing.md#the-owner-layer)) |

## Package versions

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `DASDK_PackageVersion_XunitV3`, `DASDK_PackageVersion_XunitV3Assert`, `DASDK_PackageVersion_XunitV3ExtensibilityCore`, `DASDK_PackageVersion_XunitRunnerVisualStudio`, `DASDK_PackageVersion_MicrosoftNetTestSdk`, `DASDK_PackageVersion_MicrosoftTestingExtensionsTrxReport`, `DASDK_PackageVersion_MicrosoftTestingExtensionsCodeCoverage`, `DASDK_PackageVersion_AwesomeAssertions`, `DASDK_PackageVersion_FluentAssertions`, `DASDK_PackageVersion_Shouldly`, `DASDK_PackageVersion_NSubstitute`, `DASDK_PackageVersion_NSubstituteAnalyzersCSharp` | set | [Testing](../testing.md#package-versions) | The test stack's versions |
| `DASDK_PackageVersion_MicrosoftCodeAnalysis`, `DASDK_PackageVersion_MicrosoftCodeAnalysisAnalyzers` | set | [Roslyn](../roslyn.md#package-versions) | The Roslyn versions |

## Packaging

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `IsPackable` | set | `True` (owner layer); `False` for test projects and code fixes | |
| `PackageIconPath` | set | the kit's `res/package.icon.png` (owner layer), in the SDK package's `Sdk/res/` | The icon (PNG or JPEG), packed as `icon<extension, lowercased>` |
| `DASDK_DefaultPackageIconUrl` | set | empty (off) | A URL of the same icon, written as `PackageIconUrl` next to the kit's embedded icon for older clients; ignored when the project sets `PackageIcon` or `PackageIconUrl` ([Packaging](../packaging.md#package-metadata)) |
| `DASDK_PackageIconSourcePath` | out | | The icon file the checks read |
| `DASDK_PackageReadmeSourcePath` | set | `package.readme.md`, else `README.md` next to the csproj | The README packed as `readme.md` |
| `DASDK_PackageValidationBaselineVersion` | set | empty | The release package validation compares against |
| `DASDK_DefaultReleaseNotes` | set | empty (on) | `False` turns the `PackageReleaseNotes` default off |
| `DASDK_PackageChecksAsErrors` | set | `True` on CI | The `DASDKPKG` checks as errors ([Packaging](../packaging.md#checks)) |
| `DASDK_SkipPackageChecks` | set | empty | Codes to skip, `;`-separated, or `All` |
| `DASDK_PackageDescriptionMinLength` | set | `30` | `DASDKPKG002` |
| `DASDK_PackageIconSize` | set | `128` | `DASDKPKG015` |
| `DASDK_SemVerRegex` | set | SemVer 2.0 | `DASDKPKG013` |

## Package readme

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `DASDK_PackageReadmeFrom` | set | empty (off) | The README to generate from ([Package readme](../package-readme.md#properties)) |
| `DASDK_GeneratedPackageReadmePath` | set | `obj/<Configuration>/package.readme.md` | Where the generated file goes |
| `DASDK_PackageReadmeTitle` | set | `auto` (the `PackageId`) | The first level-1 heading; empty keeps the README's |
| `DASDK_RepoProvider` | set | detected | `GitHub`, `GitLab`, `AzureDevOps`, `Bitbucket`, `Gitea` |
| `DASDK_RepoBlobUrlTemplate`, `DASDK_RepoRawUrlTemplate` | set | the provider's | File-link and image templates |
| `DASDK_ReleasesUrl`, `DASDK_IssuesUrl` | set | `auto` | The links added to the overview; empty leaves one out |
| `DASDK_RepositoryVisibility` | set | `CI_PROJECT_VISIBILITY` | `private` / `internal` raises `DASDKPKG022` |
| `DASDK_PackageReadmeAllowedImageHosts` | set | the hosts file | `;`-separated hosts that replace the file's list |
| `DASDK_PackageReadmeAllowedImageHostsFile` | set | the kit's `nuget.allowed-image-hosts.txt` | The hosts file |

## Testing

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `IsTestsProject`, `IsTestsLibProject` | out | from the name | A test project, a test helper library ([Testing](../testing.md#which-projects-are-test-projects)); set `IsTestsLibProject` directly if you like, never `IsTestsProject` |
| `DASDK_TestsProjectNameRegex` | set | `\.(Tests(\.Integration\|\.Unit)?\|IntegrationTests\|UnitTests)$` | Test-project names |
| `DASDK_TestsLibProjectNameRegex` | set | `\.(TestsSuite\|TestsFixtures\|Fixtures)$` | Helper-library names |
| `DASDK_DisableTestsProjectAutoDetect`, `DASDK_DisableTestsLibProjectAutoDetect` | set | empty | `true` turns detection off |
| `DASDK_IsTestsProjectAutoDetected`, `DASDK_IsTestsLibProjectAutoDetected` | out | | The name matched |
| `TestsProjectCommonPropsPath`, `TestsLibProjectCommonPropsPath` | out | | The explicit endpoints to `Import` |
| `DASDK_TestingFramework` | set | `xunit.v3` (owner layer) | The framework wiring |
| `DASDK_TestingFrameworkAttached` | out | | A part that is on wires the framework |
| `DASDK_TestingFramework_CommonPropsPath`, `DASDK_TestingFramework_LibCommonPropsPath` | set | the wiring part's | Your own wiring for another framework |
| `DASDK_TestsAssertions` | set | `AwesomeAssertions` | `AwesomeAssertions`, `FluentAssertions`, `Shouldly`, `None` |
| `DASDK_TestsMocking` | set | `NSubstitute` | `NSubstitute`, `None` |
| `DASDK_TestsImplicitReferences` | set | empty (on) | `False` leaves the assertion and mocking references out |
| `InternalsVisibleToAllTestsProjects` | set | `True` for non-test projects | [`InternalsVisibleTo`](../testing.md#internalsvisibleto) to every test project |
| `DASDK_TestsDir` | set | the solution folder | Where test projects are looked for |
| `DASDK_ScaffoldTestConfig` | set | empty | `True` writes starter `testconfig.json` / `xunit.runner.json` |
| `MTPTestConfigFileName`, `XunitRunnerConfigFileName` | set | `testconfig.json`, `xunit.runner.json` | Config files copied to the output |

## Roslyn components

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `IsCodeAnalyzer`, `IsCodeFixer`, `IsSourceGenerator` | set | from the name | The role ([Roslyn](../roslyn.md#wiring-a-project)) |
| `IsRoslynComponent` | out | `True` in a Roslyn project | |
| `DASDK_CodeAnalyzerProjectNameRegex`, `DASDK_CodeFixerProjectNameRegex`, `DASDK_SourceGeneratorProjectNameRegex` | set | `\.Analyzers$`, `\.CodeFixes$`, `\.SourceGenerator$` | Role names |
| `DASDK_DisableCodeAnalyzerAutoDetect`, `DASDK_DisableCodeFixerAutoDetect`, `DASDK_DisableSourceGeneratorAutoDetect` | set | empty | `true` above the kit import turns detection off |
| `DASDK_IsCodeAnalyzerAutoDetected`, `DASDK_IsCodeFixerAutoDetected`, `DASDK_IsSourceGeneratorAutoDetected` | out | | The name matched |
| `DASDK_AutoDetectedProjectType` | item | | Every role the name matched; more than one is `DASDKCORE001` |
| `DASDK_CodeAnalyzerSatelliteAttached`, `DASDK_CodeFixerSatelliteAttached`, `DASDK_SourceGeneratorSatelliteAttached` | out | | The role's part is on |
| `CodeAnalyzerCommonPropsPath`, `CodeFixerCommonPropsPath`, `SourceGeneratorCommonPropsPath`, `RoslynComponentCommonPropsPath` | out | | The props a Roslyn project imports |
| `DASDK_HasCodeFixer` | set | `True` | Look for the sibling code-fix project |
| `DASDK_CodeFixer` | set | `../<Name>.CodeFixes/<Name>.CodeFixes.csproj` | The code-fix project packed with the analyzer |
| `IncludeGenerateResultToProject`, `GenerateResultOutputPath` | set | empty, `_generated` | Write generated sources into the project |

## Local files and secrets

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `DASDK_LocalSecretsBaseDirectory` | set | the user-secrets folder | ([Local files](../local-files.md)) |
| `LocalSecretsDir` | set | `<base>/<UserSecretsId>` | A project's local folder |
| `LocalSecrets`, `LocalSecretsTemplate`, `LocalSecretsTemplateDir` | out | | `secrets.json` and its template |
| `UserSecretsLinkNamePrefix` | set | `appsettings` | The linked name, `<prefix>.UserSecrets.json` |
| `DASDK_SecretsCleanUp` | set | `True` on CI | Delete `secrets.json` |
| `DASDK_CopyUserSecretsIdToOutput`, `DASDK_CopyUserSecretsIdToPublish` | set | empty | `true` copies `secrets.json` to the build / publish output |
| `DASDK_CopySecretsToProject`, `CopySecretsToProjectFileName` | set | `false`, empty | Copy `secrets.json` into the project folder (replaces its `.gitignore`) |
| `DASDK_SlnSecretsId` | set | `DASDK_SlnFileName` | The solution's folder under the user-secrets folder |
| `DASDK_UseSlnSecretsProps`, `DASDK_UseSlnSecretsTargets` | set | `False` | Import `Directory.Secrets.props` / `.targets` |
| `LocalSlnSecretsDir`, `LocalSlnSecretsProps`, `LocalSlnSecretsTargets` | out | | Their paths |
| `DASDK_SlnSecretsCleanUp` | set | `True` on CI | Delete them |
| `LocalCompileTemplateDir` | set | `<DASDK_Templates>LocalCompile/` | Templates for `LocalCompile` items |

## Optional parts

| Name | Kind | Default | Meaning |
| --- | --- | --- | --- |
| `PackageAsProj_SkipChecks` | set | empty | `True` skips `DASDKPAP002` ([PackageAsProj](../optional-parts.md#packageasproj)) |
| `ProjMetadataOutDir` | set | empty (off) | Where the metadata YAML goes ([ProjMetadata](../optional-parts.md#projmetadata)) |
| `DASDK_EFScriptsDir` | out | | The EF scripts folder, in the package with the SDK ([EF](../optional-parts.md#ef)) |
