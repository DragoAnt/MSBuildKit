# Versioning

The Core module computes `Version` and `PackageVersion` from a template; the GitHub or GitLab module feeds it the CI facts ([CI](./ci.md)). `VersionPrefix`, declared in `Directory.Version.props`, is the next version the repository will release.

## Release tags

`ReleaseTag` is the strategy unless you choose another; `VersionPrefix` here is `1.4.0`:

| Build | Version | Template |
| --- | --- | --- |
| Developer machine (no `GITHUB_RUN_ID`, no `CI_PIPELINE_ID`, no `DASDK_DeferredVersion`) | `9999.0.0` | always, whatever the strategy (except `Manual`). A `VersionPrefix` set above the import or in a csproj, not in `Directory.Version.props`, replaces it, with [`DASDKOVR001`](./codes.md#dasdkovr001) |
| Tag `v2.0.0`, `2.0.0`, `v2.1.0-beta.1` | `2.0.0`, `2.0.0`, `2.1.0-beta.1` | `DASDK_ReleaseVersionTemplate` = `{releaseTag}` |
| Pull request 15, run 7 | `1.4.0-pr.15.7` | `DASDK_PullRequestVersionTemplate` = `{prefix}-pr.{prNumber}.{buildNumber}` |
| A stable branch (`main`), run 7 | `1.4.0-ci.7` | `DASDK_StableVersionTemplate` = `{prefix}-ci.{buildNumber}` |
| Any other branch, run 7 | `1.4.0-ci.7` | `DASDK_VersionTemplate` = `{prefix}-ci.{buildNumber}` |

A **tag build** is any GitHub Actions run with `GITHUB_REF_TYPE=tag` (publishing a GitHub release creates one, and so does pushing a tag without a release), or a GitLab CI pipeline with `CI_COMMIT_TAG` set. A leading `v` or `V` is removed; the rest must be [SemVer 2.0](https://semver.org/), or restore fails with [`DASDKVER006`](./codes.md#dasdkver006). When the tag's `MAJOR.MINOR.PATCH` differs from `VersionPrefix`, [`DASDKVER007`](./codes.md#dasdkver007) reminds you to raise `VersionPrefix`.

**Without a `VersionPrefix`** a tag build is the tag's version all the same, with no warning; pull requests are `0.0.0-pr.15.7` and branches `0.0.0-ci.7`. `0.0.0` says that no next version is declared.

Pull requests and branches are built and packed to prove that they can be; their packages are not published. What reaches a feed is a release, or a beta you pack and push by hand with `-p:Version=1.4.0-beta.1` ([Release it](../how-tos/direct-use.md#release-it)).

The template is picked in this order: a tag build with `DASDK_ReleaseVersionTemplate` set; a pull-request build with `DASDK_PullRequestVersionTemplate` set; a stable branch (`DASDK_IsStableBranch`, [Build](./build.md#roots-branch-and-commit)) → `DASDK_StableVersionTemplate`; anything else → `DASDK_VersionTemplate`. The version is rendered twice — in the props phase, so `dotnet msbuild -getProperty:Version` answers, and again before compile and pack, so a `VersionPrefix` or template set in a csproj is honoured.

## Other strategies

Set `<DASDK_VersionStrategy>SemVer</DASDK_VersionStrategy>` in `Directory.Build.props`, above the import; a developer build stays `9999.0.0`. Any template can be overridden in `Directory.Build.props` or a csproj.

| Strategy | `VersionPrefix` default | `DASDK_VersionTemplate` | `DASDK_StableVersionTemplate` |
| --- | --- | --- | --- |
| `ReleaseTag` (the default) | `0.0.0` | `{prefix}-ci.{buildNumber}` | `{prefix}-ci.{buildNumber}` |
| `SemVer` | `1.0.0` | `{prefix}-{buildDateUtcDash}-{branchTicket}{branchAspectSuffix}` | `{prefix}` |
| `SemVer4` | `1.0.0` | `{prefix}.{buildNumber}-{buildDateUtcDash}-{branchTicket}{branchAspectSuffix}` | `{prefix}.{buildNumber}` |
| `DateBased` | the build date `yyyy.M.d` | `{prefix}.{buildNumber}-{branchTicket}{branchAspectSuffix}` | `{prefix}.{buildNumber}` |
| `VersionTag` | | `{versionTag}` | `{versionTag}` |
| `Manual` | | the engine is off: set `Version` yourself | |

Any other name stops every build, a developer's too, with [`DASDKVER012`](./codes.md#dasdkver012).

Only `ReleaseTag` defines release-tag and pull-request templates; with the others a tag or pull-request build uses the branch templates unless you set them. `DateBased` uses the run id modulo 65535 as `{buildNumber}` (never 0), unless the repository, its team or the company sets `DASDK_BuildNumber`. A `VersionPrefix` one of them sets wins over the date; the repository's, above the import or in a csproj, with [`DASDKOVR004`](./codes.md#dasdkovr004). `VersionTag` needs `-p:VersionTag=1.2.3`, else [`DASDKVER004`](./codes.md#dasdkver004).

## Placeholders

| Placeholder | Value |
| --- | --- |
| `{prefix}` | `VersionPrefix` |
| `{buildNumber}` | `DASDK_BuildNumber`: the CI run number (`GITHUB_RUN_NUMBER`), `0` locally |
| `{pipelineId}` | `DASDK_CIPipelineId`: the CI run id (`GITHUB_RUN_ID`) |
| `{releaseTag}` | the tag without its leading `v` (tag builds only) |
| `{prNumber}` | the pull request number (pull-request builds only) |
| `{branchSlug}` | the branch with every character outside `[0-9A-Za-z-]` replaced by `-` |
| `{branchTicket}` | the first `[A-Za-z]+-[0-9]+` in `{branchSlug}` (`feat/ABC-12-x` → `ABC-12`), else `{branchSlug}` |
| `{branchAspectSuffix}` | the part of `{branchSlug}` from its first `--` on, else empty |
| `{buildDateUtcDash}` | the UTC build time as `yyyyMMdd-HHmmss` |
| `{buildDateUtcDot}` | the UTC build date as `yyyy.M.d` |
| `{versionTag}` | `VersionTag` |
| `{commitShaShort}` | the first 8 characters of `DASDK_CommitSha` |

An unknown placeholder fails the build with [`DASDKVER002`](./codes.md#dasdkver002). Each project reads the clock on its own; set `DASDK_BuildDateTimeUtc` (property or environment variable) once in CI so every project of one build gets the same date.

## Setting the version yourself

- **`-p:Version=2.0.0`**, or `Version` set in `Directory.Build.props` above the kit import, always wins: the engine renders nothing (`DASDK_ExplicitVersion`). On the command line it reaches every project, so packages, assemblies and the dependencies between them agree.
- **`9999.x` is never published.** A pack with `CI=true` that would give it fails with [`DASDKVER009`](./codes.md#dasdkver009): a CI no module knows, a tag `v9999.0.0`, or `-p:Version=9999.0.0`. The check is the feature `Core.LocalVersionCheck`; a generated copy can leave it out.
- **`<Version>` in a csproj** is that project's version, package and assembly, with no suffix on any branch; [`DASDKVER001`](./codes.md#dasdkver001) warns while a template strategy is active. Declare `VersionPrefix` in `Directory.Version.props` instead, or set `DASDK_VersionStrategy=Manual`.
- **`<PackageVersion>` in a csproj or in `Directory.Build.props`** is the package's version, under every strategy; the assembly keeps the rendered `Version`. `$(Version)` there is the rendered version, with the csproj's own `VersionPrefix`.
- **`VersionPrefix` or a template in `Directory.Build.targets`** counts only above the SDK import: the version is final when the import ends, so `-getProperty:Version` prints the one a build uses.

## CI variables

The CI modules map the CI's own variables onto the properties the engine reads: run number, branch, tag, pull request, commit ([CI](./ci.md)). Another CI system drives the engine the same way: set `DASDK_IsDevEnv=False` and those properties from its own variables.

## Deferred versions

`DASDK_DeferredVersion=true` says "this is a CI build, but the run number arrives later". Set it as a property or as a CI variable of the same name; no `-p:` is needed. Typical use: a container image restores and compiles before the pipeline passes its number in, and a later step packs.

| Phase | Version |
| --- | --- |
| Deferred, no run number yet (restore, build, test) | the CI template with `{buildNumber}` `0`, for example `1.4.0-ci.0`; never `9999.0.0` |
| Deferred, run number present (`DASDK_BuildNumber`, or the CI's own variables such as `CI_PIPELINE_IID` / `GITHUB_RUN_NUMBER`) | the normal CI version, for example `1.4.0-ci.42` |
| A pack in deferred mode with no run number | fails with [`DASDKVER008`](./codes.md#dasdkver008), before any package is written |

An explicit `-p:Version` still wins and is not checked.

`DASDK_DeferredVersionMode=version-prefix` changes the meaning: a deferred build then renders no version at all, it packs `VersionPrefix` for a later job to version, and a pack of any other version fails with [`DASDKVER010`](./codes.md#dasdkver010). A company sets it for all its repositories, and can make a CI variable of its own the switch, in `company/init.props`: `<CTSDK_DeferredVersion Condition="'$(CI_VersionLater)'=='true'">true</CTSDK_DeferredVersion>`.
