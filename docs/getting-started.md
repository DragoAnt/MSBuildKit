# Getting started

From an empty repository to a packed library with passing tests. You need the [.NET SDK](https://dotnet.microsoft.com/download) 8 or later (the kit's own CI uses 10) and access to nuget.org, or a feed that mirrors it.

This page installs the kit as an [MSBuild SDK](./sdk.md). To keep every kit file in your repository instead, install the plain files ([Install and update](./install-and-update.md#plain-files)) in place of the `msbuild-sdks` entry and the two `Sdk` imports of step 1; the rest of this page is the same for both.

## 1 Install

Create `global.json` at the repository root. It pins the .NET SDK, the kit and the test runner:

```json
{
  "sdk": { "version": "11.0.100", "rollForward": "latestFeature" },
  "msbuild-sdks": { "DragoAnt.MSBuildKit.Sdk": "11.0.0" },
  "test": { "runner": "Microsoft.Testing.Platform" }
}
```

The version in `msbuild-sdks` is exact; the [releases page](https://github.com/DragoAnt/MSBuildKit/releases) lists the versions. `"test"` makes `dotnet test` run on [Microsoft.Testing.Platform](https://learn.microsoft.com/dotnet/core/testing/microsoft-testing-platform-intro), which the kit's test projects use.

Import the kit from two files next to it:

```xml
<!-- Directory.Build.props -->
<Project>
  <Import Project="Sdk.props" Sdk="DragoAnt.MSBuildKit.Sdk" />
</Project>
```

```xml
<!-- Directory.Build.targets -->
<Project>
  <Import Project="Sdk.targets" Sdk="DragoAnt.MSBuildKit.Sdk" />
</Project>
```

and, if you keep package versions in one place, turn on [central package management](https://learn.microsoft.com/nuget/consume-packages/central-package-management) in `Directory.Packages.props`; the kit works with it or without it:

```xml
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
  </PropertyGroup>
</Project>
```

Commit the files. The first build downloads the SDK package into the NuGet global-packages folder; later builds use that copy ([How MSBuild finds the SDK](./sdk.md#how-msbuild-finds-the-sdk)).

## 2 Declare the next version

Next to `Directory.Build.props`, create `Directory.Version.props`:

```xml
<Project>
  <PropertyGroup>
    <VersionPrefix>1.4.0</VersionPrefix>
  </PropertyGroup>
</Project>
```

`VersionPrefix` is the version the repository will release next. Release builds take their version from the tag, branch and pull-request builds from this prefix ([Versioning](./versioning.md)).

## 3 Projects

A library needs a description and tags, nothing else; licence, icon, README, Source Link and symbols come from the kit:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFrameworks>net8.0;net10.0;net11.0</TargetFrameworks>
    <Description>What the package does and what sets it apart, in one or two sentences.</Description>
    <PackageTags>json;masking;logging</PackageTags>
  </PropertyGroup>
</Project>
```

Add a `package.readme.md` next to it, or generate every readme from the repository README ([Package readme](./package-readme.md)).

A project whose name ends in `.Tests` is a test project: [xUnit v3](https://xunit.net/), an assertion library, [NSubstitute](https://nsubstitute.github.io/) and coverage are wired in, so it only references the code it tests:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <ProjectReference Include="../../src/Acme.Masking/Acme.Masking.csproj" />
  </ItemGroup>
</Project>
```

With [central package management](https://learn.microsoft.com/nuget/consume-packages/central-package-management), leave the test packages out of `Directory.Packages.props`: the kit provides their versions ([`MSKITDUP001`](./reference/codes.md#mskitdup001) reports a duplicate).

## 4 Build, test, pack

```sh
dotnet build MyRepo.slnx -c Release
dotnet test --solution MyRepo.slnx -c Release --coverage --coverage-output-format cobertura --report-trx --report-xunit-junit --results-directory TestResults
dotnet pack MyRepo.slnx -c Release -o artifacts
```

On your machine the version is `9999.0.0` and the package checks are warnings; on GitHub Actions, and on GitLab CI with the Vcs.GitLab part on, the version comes from the run ([Versioning](./versioning.md#ci-variables)) and the checks are errors ([Packaging](./packaging.md)).

## A complete example

[`samples/MinimalLibrary`](../samples/MinimalLibrary) is a repository with one library and one test project that passes every check; it uses plain-files delivery. The kit's self-test installs the kit into it with `update.sh` and builds, tests and packs it on Linux and Windows, then converts a copy to SDK delivery (the `global.json` entry and the two `Sdk` imports from step 1) and runs the same build, tests and pack against a locally packed SDK.

## Next

- [SDK delivery](./sdk.md): how the SDK is resolved, pinned and updated, and where the repository root is.
- [Parts](./parts.md): what each part does and how to switch an optional one on.
- [Customizing](./customizing.md): another owner name, your own files around the kit, a default you want changed.
- [Troubleshooting](./troubleshooting.md) when a build or an update fails.
