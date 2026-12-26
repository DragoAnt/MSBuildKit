# Testing defaults

The `Testing` module (on by default, `DASDK_Module_Testing`) turns a project into a test project by its name or by one property in its csproj: [Microsoft.Testing.Platform](https://learn.microsoft.com/dotnet/core/testing/microsoft-testing-platform-intro) v2, [xUnit v3](https://xunit.net/docs/getting-started/v3/microsoft-testing-platform), code coverage and TRX reports, an assertion library, [NSubstitute](https://nsubstitute.github.io/), and `InternalsVisibleTo` from the code under test. A test project only references what it tests.

## Which projects are test projects

| Kind | Name matches | Becomes |
| --- | --- | --- |
| test project | `DASDK_TestsProjectNameRegex`, default `\.(Tests(\.Integration\|\.Unit)?\|IntegrationTests\|UnitTests)$`: `Acme.Tests`, `Acme.Tests.Unit`, `Acme.Tests.Integration`, `Acme.UnitTests`, `Acme.IntegrationTests` | `IsTestsProject=True`: an executable test host, not packed unless its own csproj says so ([`DASDKOVR002`](./codes.md#dasdkovr002)) |
| test helper library | `DASDK_TestsLibProjectNameRegex`, default `\.(TestsSuite\|TestsFixtures\|Fixtures)$` | `IsTestsLibProject=True`: shared fixtures and base classes with the assertion and xUnit libraries, not runnable |

Detection runs in the props phase, because the test framework's own targets read the result before `Directory.Build.targets`. A project whose name does not match declares its kind in its csproj, plainly, in a `PropertyGroup` without a condition; the kit reads that from the csproj text before the body is evaluated:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <IsTestsProject>True</IsTestsProject>
  </PropertyGroup>
</Project>
```

`<IsTestsLibProject>True</IsTestsLibProject>` does the same for a helper library. A project the name rule misses can also import the endpoint at the top of its csproj, `<Import Project="$(TestsProjectCommonPropsPath)" />`: it becomes a runnable test project wired as if the name said so; `$(TestsLibProjectCommonPropsPath)` makes it a helper library. A helper library whose name matches the test-project regex warns with [`DASDKTEST014`](./codes.md#dasdktest014). A test project whose `IsTestsProject` becomes `True` any other way (under a condition, from `Directory.Build.targets`) fails with [`DASDKTEST013`](./codes.md#dasdktest013). Override either regex in `Directory.Build.props`, or switch detection off with `DASDK_DisableTestsProjectAutoDetect=true` / `DASDK_DisableTestsLibProjectAutoDetect=true`.

## What a test project gets

The packages below and their versions are the feature `Testing.Stack`; without it a copy adds none, for a company whose own package brings them.

- **Runner:** `OutputType=Exe` (a csproj that sets another value keeps it, with the warning [`DASDKTEST041`](./codes.md#dasdktest041)), `EnableMicrosoftTestingPlatform=True`, `xunit.v3.mtp-v2`, [`Microsoft.Testing.Extensions.CodeCoverage`](https://learn.microsoft.com/dotnet/core/testing/microsoft-testing-platform-extensions-code-coverage) and [`Microsoft.Testing.Extensions.TrxReport`](https://learn.microsoft.com/dotnet/core/testing/microsoft-testing-platform-extensions-test-reports). On net8.0 and net9.0 `TestingPlatformDotnetTestSupport=True` bridges SDK 8/9 `dotnet test` to it. `EnableMicrosoftTestingPlatform=False` falls back to [VSTest](https://learn.microsoft.com/dotnet/core/testing/unit-testing-platform-vs-vstest) (`Microsoft.NET.Test.Sdk`, `xunit.runner.visualstudio`, `xunit.v3`).
- **Exit code:** `TestingPlatformCommandLineArguments` defaults to `--ignore-exit-code 8`, so a project whose tests are all skipped does not fail the run.
- **Libraries** (the feature `Testing.Assertions`): the assertion library of `DASDK_TestsAssertions` and the mocking library of `DASDK_TestsMocking`, as package references with global usings, plus `global using Xunit` and `System.Diagnostics.CodeAnalysis`. `DASDK_TestsImplicitReferences=False` leaves all of them out.
- **Coverage:** `ExcludeFromCodeCoverage=True`, so the test assembly itself is not counted.
- **Config files:** `testconfig.json` (`MTPTestConfigFileName`) and `xunit.runner.json` (`XunitRunnerConfigFileName`) next to the csproj are copied to the output. `DASDK_ScaffoldTestConfig=True` writes starter files on a developer build when they are missing (the feature `Testing.Scaffold`).

| Property | Default | Values |
| --- | --- | --- |
| `DASDK_TestingFramework` | `xunit.v3` | `xunit.v3`, or `None` to reference a test framework yourself |
| `DASDK_TestsAssertions` | `AwesomeAssertions` | [`AwesomeAssertions`](https://awesomeassertions.org/), [`FluentAssertions`](https://fluentassertions.com/) (pinned to `[7.2.2]`, the last version under the Apache licence), [`Shouldly`](https://docs.shouldly.org/), `None` |
| `DASDK_TestsMocking` | `NSubstitute` | `NSubstitute` (with [NSubstitute.Analyzers](https://github.com/nsubstitute/NSubstitute.Analyzers)), `None` |

A test project no package makes runnable (`IsTestingPlatformApplication` is not `true`) stops before the compiler with [`DASDKTEST042`](./codes.md#dasdktest042). A reference of the project's own to any of these packages stays as it is written.

## A test stack of your own

A company often has one package that brings xUnit, the runner extensions, the assertion and the mocking library with their versions. Name it above the SDK import, and the kit adds no reference and no version of them; the switches, the usings and the checks stay, and `DASDKTEST042` names your package in its fix:

```xml
<DASDK_TestsSuitePackage>Acme.Tests.Suite</DASDK_TestsSuitePackage>
```

Each test project references the package itself. With VSTest the kit still adds `Microsoft.NET.Test.Sdk` and `xunit.runner.visualstudio`.

## Running

Add the runner to `global.json` (`"test": { "runner": "Microsoft.Testing.Platform" }`), then:

```sh
dotnet test --solution MyRepo.slnx -c Release --coverage --coverage-output-format cobertura --report-trx --report-xunit-junit --results-directory TestResults
```

`--coverage` comes from the code-coverage extension, `--report-trx` from the TRX extension, `--report-xunit-junit` from xUnit itself.

## `InternalsVisibleTo`

The feature `Testing.InternalsVisibleTo`: every project that is neither a test project nor a helper library exposes its internals to **every** test project and helper library found under `DASDK_TestsDir` (default: the solution folder, else the git root), and to `DynamicProxyGenAssembly2`, so NSubstitute can mock internal types. `InternalsVisibleToAllTestsProjects=False` in a csproj turns it off for that project. [`DASDKTEST031`](./codes.md#dasdktest031) warns when `DASDK_TestsDir` names a folder that does not exist.

## Package versions

The kit provides these versions, one set for every supported .NET SDK and target framework ([Implicit package versions](./implicit-packages.md)); override one with its property:

| Package | Property | Version |
| --- | --- | --- |
| `xunit.v3`, `xunit.v3.mtp-v2` | `DASDK_PackageVersion_XunitV3` | `4.0.4` |
| `xunit.v3.assert` | `DASDK_PackageVersion_XunitV3Assert` | `DASDK_PackageVersion_XunitV3` |
| `xunit.v3.extensibility.core` | `DASDK_PackageVersion_XunitV3ExtensibilityCore` | `DASDK_PackageVersion_XunitV3` |
| `xunit.runner.visualstudio` | `DASDK_PackageVersion_XunitRunnerVisualStudio` | `4.0.2` |
| `Microsoft.NET.Test.Sdk` | `DASDK_PackageVersion_MicrosoftNetTestSdk` | `18.13.0` |
| `Microsoft.Testing.Extensions.TrxReport` | `DASDK_PackageVersion_MicrosoftTestingExtensionsTrxReport` | `2.5.3` |
| `Microsoft.Testing.Extensions.CodeCoverage` | `DASDK_PackageVersion_MicrosoftTestingExtensionsCodeCoverage` | `18.12.0` |
| `AwesomeAssertions` | `DASDK_PackageVersion_AwesomeAssertions` | `9.6.0` |
| `FluentAssertions` | `DASDK_PackageVersion_FluentAssertions` | `[7.2.2]` |
| `Shouldly` | `DASDK_PackageVersion_Shouldly` | `4.3.0` |
| `NSubstitute` | `DASDK_PackageVersion_NSubstitute` | `6.2.0` |
| `NSubstitute.Analyzers.CSharp` | `DASDK_PackageVersion_NSubstituteAnalyzersCSharp` | `1.0.17` |

## Checks

| Code | When |
| --- | --- |
| [`DASDKTEST005`](./codes.md#dasdktest005) | an xUnit v3 test project targets a framework older than net8.0 |
| [`DASDKTEST013`](./codes.md#dasdktest013) | `IsTestsProject` became `True` too late for the props-phase wiring |
| [`DASDKTEST014`](./codes.md#dasdktest014) | a project named like a test project is marked as a helper library |
| [`DASDKTEST026`](./codes.md#dasdktest026) | `DASDK_TestingFramework` is neither `xunit.v3` nor `None` |
