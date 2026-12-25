# Using the SDK in one repository

One repository, for example a small project of your own, uses the published [`DragoAnt.Build.Sdk`](https://www.nuget.org/packages/DragoAnt.Build.Sdk) directly: no configuration file, no tool, no generated copy. `global.json` names the version, two files import it, and a few properties say who you are and which modules you want.

The package is neutral. What you build with it carries your name or none, never the name, licence or icon of the kit's owner, and it adds no rule about your code.

## The files

All of them, for one library with its tests. For a single project, leave the `tests` folder out and put the project next to `global.json`; the first three files stay the same.

`global.json`:

```json
{
  "sdk": { "version": "11.0.100", "rollForward": "latestFeature" },
  "msbuild-sdks": { "DragoAnt.Build.Sdk": "11.0.0" },
  "test": { "runner": "Microsoft.Testing.Platform" }
}
```

`Directory.Build.props`:

```xml
<Project>
  <PropertyGroup>
    <ManufacturerName>Jane Doe</ManufacturerName>
    <PackageLicenseExpression>Apache-2.0</PackageLicenseExpression>
  </PropertyGroup>
  <Import Project="Sdk.props" Sdk="DragoAnt.Build.Sdk" />
</Project>
```

`Directory.Build.targets`:

```xml
<Project>
  <Import Project="Sdk.targets" Sdk="DragoAnt.Build.Sdk" />
</Project>
```

`src/Tiny/Tiny.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <IsPackable>true</IsPackable>
    <Description>Adds two numbers.</Description>
  </PropertyGroup>
</Project>
```

`src/Tiny/Adder.cs`:

```csharp
namespace Tiny;

/// <summary>Adds numbers.</summary>
public static class Adder
{
    /// <summary>The sum of two numbers.</summary>
    public static int Add(int a, int b) => a + b;
}
```

`tests/Tiny.Tests/Tiny.Tests.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="../../src/Tiny/Tiny.csproj" />
  </ItemGroup>
</Project>
```

`tests/Tiny.Tests/AdderTests.cs`:

```csharp
namespace Tiny.Tests;

public class AdderTests
{
    [Fact]
    public void Adds() => Assert.Equal(3, Adder.Add(1, 2));
}
```

`Tiny.slnx`:

```xml
<Solution>
  <Project Path="src/Tiny/Tiny.csproj" />
  <Project Path="tests/Tiny.Tests/Tiny.Tests.csproj" />
</Solution>
```

```sh
dotnet build Tiny.slnx -c Release
dotnet test --solution Tiny.slnx -c Release
dotnet pack Tiny.slnx -c Release -o artifacts
```

It works with or without a git repository, a remote and a `Directory.Packages.props`. The kit's self-test builds, tests and packs exactly these files against the packed SDK.

## Say who you are

Set these in `Directory.Build.props`, above the import:

| Property | Needed | Gives your packages |
| --- | --- | --- |
| `ManufacturerName` | yes, to publish | `Authors`, `Company`, `Copyright` and `LegalTrademarks`; without it `Authors` is the assembly name, as in any .NET project |
| `PackageLicenseExpression` or `PackageLicenseFile` | yes, to publish | the licence; without it the package has none |
| `FullManufacturerName` | when it differs from the short name | `Company` and `Copyright` |
| `PackageIconPath` | no | the package icon, a PNG or JPEG of yours |
| `Copyright`, `Authors`, `Company`, `PackageProjectUrl` | no | the value you write, as it is |

And in the csproj of each library you publish: `IsPackable` `true`, a `Description`, and a `package.readme.md` beside it ([Packaging](../reference/packaging.md)).

## Release it

Nothing to configure. Only a release, or a beta you push by hand, reaches nuget.org; what a pull request or `main` packs proves that packing works and stays in the run.

| What you do | Version of the packages | With no `VersionPrefix` | Published |
| --- | --- | --- | --- |
| Build on your machine | `9999.0.0` | `9999.0.0` | never |
| Open pull request 15 | `1.4.0-pr.15.<run>` | `0.0.0-pr.15.<run>` | no |
| Push to `main` | `1.4.0-ci.<run>` | `0.0.0-ci.<run>` | no |
| Publish the GitHub release `v1.4.0` | `1.4.0` | `1.4.0` | by `release.yml` |
| Pack a beta by hand | `1.4.0-beta.1` | `1.4.0-beta.1` | by you |

`VersionPrefix` is the version you release next (`<VersionPrefix>1.4.0</VersionPrefix>` in `Directory.Version.props`). You need none: a release takes its version from its tag, and `0.0.0` on the other builds says that no next version is declared. GitLab CI gives the same versions for a merge request, `main` and a tag.

`.github/workflows/ci.yml`:

```yaml
name: ci

on:
  push:
    branches:
      - main
  pull_request:

permissions:
  contents: read

concurrency:
  group: ci-${{ github.ref }}
  cancel-in-progress: ${{ github.event_name == 'pull_request' }}

jobs:
  build:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v7
      - uses: actions/setup-dotnet@v6
        with:
          global-json-file: global.json
      - run: dotnet build -c Release
      - run: dotnet test --solution Tiny.slnx -c Release --no-build
      - run: dotnet pack -c Release --no-build
```

`.github/workflows/release.yml`:

```yaml
name: release

on:
  release:
    types:
      - published

permissions:
  contents: read

concurrency:
  group: release-${{ github.event.release.tag_name }}
  cancel-in-progress: false

jobs:
  version:
    runs-on: ubuntu-latest
    outputs:
      version: ${{ steps.version.outputs.version }}
    steps:
      - name: Validate tag
        id: version
        env:
          TAG: ${{ github.event.release.tag_name }}
          PRERELEASE: ${{ github.event.release.prerelease }}
        run: |
          version="${TAG#[vV]}"
          ident='(0|[1-9][0-9]*|[0-9]*[A-Za-z-][0-9A-Za-z-]*)'
          semver="^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(-$ident(\.$ident)*)?$"
          if ! [[ "$version" =~ $semver ]]; then
            echo "::error::release tag '$TAG' is not a SemVer version (vMAJOR.MINOR.PATCH[-prerelease], no build metadata)"
            exit 1
          fi
          if [[ "$version" == 9999.* ]]; then
            echo "::error::9999.x is the local development version and is never published"
            exit 1
          fi
          if [[ "$PRERELEASE" == "true" && "$version" != *-* ]]; then
            echo "::error::the release is marked pre-release but '$TAG' has no -suffix"
            exit 1
          fi
          if [[ "$PRERELEASE" != "true" && "$version" == *-* ]]; then
            echo "::error::'$TAG' is a pre-release version; tick 'Set as a pre-release' on the release"
            exit 1
          fi
          echo "version=$version" >> "$GITHUB_OUTPUT"

  build:
    needs: version
    runs-on: ubuntu-latest
    env:
      VERSION: ${{ needs.version.outputs.version }}
    steps:
      - uses: actions/checkout@v7
      - uses: actions/setup-dotnet@v6
        with:
          global-json-file: global.json
      - run: dotnet build -c Release "-p:Version=$VERSION"
      - run: dotnet test --solution Tiny.slnx -c Release --no-build
      - run: dotnet pack -c Release --no-build "-p:Version=$VERSION" -o packages
      - uses: actions/upload-artifact@v7
        with:
          name: packages
          path: packages
          if-no-files-found: error

  publish:
    needs: build
    runs-on: ubuntu-latest
    environment:
      name: nuget
    permissions:
      id-token: write
    steps:
      - uses: actions/download-artifact@v8
        with:
          name: packages
          path: packages
      - name: NuGet login (trusted publishing)
        id: login
        uses: NuGet/login@v1
        with:
          user: ${{ vars.NUGET_USER }}
      - name: Push
        env:
          KEY: ${{ steps.login.outputs.NUGET_API_KEY }}
        run: dotnet nuget push "packages/*.nupkg" --api-key "$KEY" --source https://api.nuget.org/v3/index.json --skip-duplicate
```

Once per repository: set the variable `NUGET_USER` to your nuget.org account, and add a [trusted-publishing policy](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing) there for this repository, `release.yml` and the environment `nuget`. Pin the actions to a commit when you publish for others.

**A beta by hand**, from your machine:

```sh
dotnet pack -c Release -p:Version=1.4.0-beta.1
dotnet nuget push "src/**/bin/Release/*.1.4.0-beta.1.nupkg" --source https://api.nuget.org/v3/index.json --api-key <key>
```

Every package, assembly and dependency between your projects gets that version. Keep the version in the push pattern: the `9999.0.0` packages of ordinary local builds lie in the same folders, and nuget.org never lets go of a version. On a CI the SDK stops such a pack itself ([`DASDKVER009`](../reference/codes.md#dasdkver009)); a push from your machine it cannot see.

## What it sets, and what it leaves to you

| Default | Value | To change it |
| --- | --- | --- |
| `IsPackable` | `false`: `dotnet pack` makes a package only of a project that asks for it | `true` in the csproj, or in `Directory.Build.props` for every project but the tests |
| `TreatWarningsAsErrors` | not set | your own `Directory.Build.props` |
| Stable branch | `main` | `DASDK_IsStableBranchRegex`, for example `^(main\|release/.+)$` |
| Version | the release tag's, see [Release it](#release-it) | `DASDK_VersionStrategy`, [set for CI only](../reference/versioning.md#other-strategies) |
| Banned packages | none | [`DASDK_RestrictPackageReference`](../reference/build.md#reference-checks) items |
| XML documentation file | on, so the compiler reports a public member without a comment (`CS1591`) | `<NoWarn>$(NoWarn);CS1591</NoWarn>` or `<GenerateDocumentationFile>false</GenerateDocumentationFile>` |

## Switch modules

`true` or `false` in `Directory.Build.props`, above the import. `Core` is always on.

| Switch | Default | The module |
| --- | --- | --- |
| `DASDK_Module_GitHub` | `true` | reads the GitHub Actions run: number, branch, tag, pull request |
| `DASDK_Module_GitLab` | `true` | the same for GitLab CI |
| `DASDK_Module_CiMetadata` | `true` | repository URL, branch and commit in the package, from the CI |
| `DASDK_Module_Locals` | `true` | secrets and source files that stay on your machine |
| `DASDK_Module_Packaging` | `true` | readme, icon, symbols, release notes, package validation, NuGet audit |
| `DASDK_Module_Testing` | `true` | a project named `*.Tests` is an xUnit v3 test project with its packages; off, a test project brings its own |
| `DASDK_Module_Roslyn` | `false` | analyzers, code fixes, source generators |
| `DASDK_Module_EF` | `false` | Entity Framework migration scripts |
| `DASDK_Module_Microsoft` | `false` | central versions of the Microsoft packages |
| `DASDK_Module_Families` | `false` | central versions of package families of your own |
| `DASDK_Module_Catalog` | `true` | the list of every warning and error the SDK can report |

Each is described in [Modules](../reference/modules.md). When several repositories need the same values, put them into [a company SDK](./company-sdk.md) instead of repeating them.
