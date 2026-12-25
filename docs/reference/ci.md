# CI modules

Three modules read the CI a build runs on: `GitHub` and `GitLab` map their CI's variables onto the kit's properties, which the [version engine](./versioning.md) reads, and `CiMetadata` puts the repository URL, branch and commit they found into the package. Each yields to a value you set.


## GitHub

The `GitHub` module (on by default) maps the [GitHub Actions variables](https://docs.github.com/actions/reference/variables-reference#default-environment-variables) onto the kit's properties. Each one except `DASDK_IsDevEnv` and `DASDK_IsGitHubCI` yields to a value you set, which is how another CI system can drive the engine: set `DASDK_IsDevEnv=False` and the properties below from its own variables.

| Property | From |
| --- | --- |
| `DASDK_IsDevEnv` | `False` when `GITHUB_RUN_ID` is set |
| `DASDK_IsGitHubCI` | `True` when `GITHUB_ACTIONS=true` or `GITHUB_RUN_ID` is set |
| `DASDK_CIPipelineId` | `GITHUB_RUN_ID` |
| `DASDK_BuildNumber` | `GITHUB_RUN_NUMBER` (the run id would overflow a version part) |
| `DASDK_CommitSha` | `GITHUB_SHA` |
| `DASDK_IsReleaseTag`, `DASDK_ReleaseTagRaw`, `DASDK_ReleaseTag` | `GITHUB_REF_TYPE=tag`, `GITHUB_REF_NAME`, and the latter without a leading `v` |
| `DASDK_PullRequestNumber` | from `GITHUB_REF` (`refs/pull/<n>/…`) on `pull_request` / `pull_request_target` events, or from a `GITHUB_REF_NAME` of `<n>/merge` |
| `DASDK_Branch` | `GITHUB_HEAD_REF` on a pull request, else `GITHUB_REF_NAME`: Actions checks out detached, so `.git/HEAD` holds no branch |
| `DASDK_CIRepositoryUrl` | `GITHUB_SERVER_URL/GITHUB_REPOSITORY` |

## GitLab

The `GitLab` module (on by default) maps the [GitLab CI predefined variables](https://docs.gitlab.com/ci/variables/predefined_variables/) the same way. It acts only where `CI_PIPELINE_ID` is set, so it is on next to `GitHub`: each module reads only its own CI.

| Property | From |
| --- | --- |
| `DASDK_IsDevEnv` | `False` when `CI_PIPELINE_ID` is set |
| `DASDK_IsGitLabCI` | `True` when `GITLAB_CI=true` or `CI_PIPELINE_ID` is set |
| `DASDK_CIPipelineId` | `CI_PIPELINE_ID` |
| `DASDK_BuildNumber` | `CI_PIPELINE_IID`, the project's own pipeline counter; `CI_PIPELINE_ID` counts across the whole GitLab instance and outgrows a version part, as `GITHUB_RUN_ID` would |
| `DASDK_CommitSha` | `CI_COMMIT_SHA` |
| `DASDK_Branch` | `CI_COMMIT_REF_NAME` (the source branch in a merge-request pipeline; the kit makes its own slug, so `CI_COMMIT_REF_SLUG` is not read) |
| `DASDK_IsReleaseTag`, `DASDK_ReleaseTagRaw`, `DASDK_ReleaseTag` | `CI_COMMIT_TAG` set, its value, and the value without a leading `v` |
| `DASDK_PullRequestNumber` | `CI_MERGE_REQUEST_IID`, set in merge-request pipelines |
| `DASDK_CIRepositoryUrl` | `CI_PROJECT_URL` |
| `DASDK_GitLabHost` | `CI_SERVER_HOST`, else the host of `CI_PROJECT_URL`. A host other than `gitlab.com` is registered for Source Link as a `SourceLinkGitLabHost` item (with `ContentUrl` = `CI_SERVER_URL`; the feature `GitLab.SourceLinkHost`); off CI, set `DASDK_GitLabHost` yourself for a self-hosted instance |

A tag build on a GitLab host gets `PackageReleaseNotes` = `<project URL>/-/releases/<tag>`, other builds `<project URL>/-/releases`, unless `DASDK_ReleasesUrl` is set (empty leaves the link out). A minimal `.gitlab-ci.yml` for a repository that installs the kit as an SDK:

```yaml
build:
  image: mcr.microsoft.com/dotnet/sdk:11.0
  script:
    - dotnet build MyRepo.slnx -c Release
    - dotnet test --solution MyRepo.slnx -c Release --no-build
    - dotnet pack MyRepo.slnx -c Release --no-build -o artifacts
  artifacts:
    paths:
      - artifacts/
```

Branch pipelines get `<prefix>-ci.<pipeline IID>`, merge-request pipelines `<prefix>-pr.<MR IID>.<pipeline IID>` and tag pipelines the tag's version, exactly as on GitHub Actions.

### Deferred builds in a container

The feature `GitLab.DeferredBuild`: a deferred build (`DASDK_DeferredVersion=true`, [Deferred versions](./versioning.md#deferred-versions)) that runs without its pipeline (no `CI_PIPELINE_ID`, as inside a container image the pipeline builds) leaves the `{pipelineId}`, `{branchSlug}`, `{branchTicket}`, `{branchAspectSuffix}` and `{commitShaShort}` placeholders empty, so the image is the same for every pipeline; the job that packs later, with the pipeline's variables, fills them. `{buildNumber}` stays `0`, so the version stays a valid one. A developer build (no `CI_PIPELINE_ID`) has an empty `DASDK_CIPipelineId`.

## CiMetadata

The `CiMetadata` module (on by default, `DASDK_Module_CiMetadata`) writes what a CI module read into the package metadata, so a pack that runs without `.git` (a container build) still names its source, and a pack with `.git` names the same values Source Link would:

| Property | From |
| --- | --- |
| `RepositoryUrl` | `DASDK_CIRepositoryUrl` |
| `RepositoryBranch` | `DASDK_Branch` on CI, but not on a tag build (the feature `CiMetadata.Branch`) |
| `RepositoryCommit` | `DASDK_CommitSha` on CI (the feature `CiMetadata.Commit`) |

NuGet writes them into the nuspec's `repository` element when `PublishRepositoryUrl` is on ([Packaging](./packaging.md)).
