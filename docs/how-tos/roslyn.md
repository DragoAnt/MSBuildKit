# Building Roslyn components

The optional `Roslyn` module builds [Roslyn](https://github.com/dotnet/roslyn) analyzers, code fixes and source generators and packs them the way the compiler loads them. Switch it on above the `Sdk.props` import ([Choosing modules](../reference/modules.md#choosing-modules)):

```xml
<!-- Directory.Build.props, above the Sdk.props import -->
<PropertyGroup>
  <DASDK_Module_Roslyn>true</DASDK_Module_Roslyn>
</PropertyGroup>
```

## Wiring a project

The module never touches a project that does not ask for it: an authoring project imports the module's props itself, and the property it imports through names its role.

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <Import Project="$(CodeAnalyzerCommonPropsPath)" />
  <PropertyGroup>
    <Description>Analyzers that catch misuse of the Acme masking API at compile time.</Description>
  </PropertyGroup>
</Project>
```

| Project | Import |
| --- | --- |
| analyzer (`IsCodeAnalyzer`) | `$(CodeAnalyzerCommonPropsPath)` |
| code fix (`IsCodeFixer`) | `$(CodeFixerCommonPropsPath)` |
| source generator (`IsSourceGenerator`) | `$(SourceGeneratorCommonPropsPath)` |
| any other Roslyn component | `$(RoslynComponentCommonPropsPath)` |

All four name the same `Roslyn.props`; the kit reads which one the csproj names. Setting the role property above the import works as well: `<IsSourceGenerator>true</IsSourceGenerator>` with `$(RoslynComponentCommonPropsPath)`. The project's name plays no part. Set your own `Description`: the analyzer's default is "Code analyzers description".

## Roslyn settings by role

Every role:

| Setting | Value |
| --- | --- |
| `TargetFramework` | `netstandard2.0` (a shared `TargetFrameworks` is cleared, and the `DASDKSHARED006` to `009` warnings are skipped) |
| `IsRoslynComponent`, `EnforceExtendedAnalyzerRules`, `DevelopmentDependency` | `True` |
| `IsPackable` | `True` |
| `IncludeBuildOutput`, `IncludeSymbols` | `False`: the dll goes to `analyzers/dotnet/cs/`, not `lib/` |
| `NoPackageAnalysis` | `True` |
| `NoWarn` | adds `RS1036` |
| `PackageTags` | `roslyn;code-analysis` |
| references | `Microsoft.CodeAnalysis.Common`, `Microsoft.CodeAnalysis.CSharp` (private) |

| Role | Adds |
| --- | --- |
| analyzer | `PackageTags` `analyzer`; packs the dll, its PDB and `AnalyzerReleases.Shipped.md` / `.Unshipped.md` (when present) into `analyzers/dotnet/cs/`; packs the sibling code-fix dll into the same package |
| code fix | `IsPackable=False` (it ships inside the analyzer's package; a repository-wide `IsPackable` does not count, a line below the import does, with [`DASDKOVR003`](../reference/codes.md#dasdkovr003)); `Microsoft.CodeAnalysis.Workspaces.Common` |
| source generator | `PackageTags` `source-generator`; `Microsoft.CodeAnalysis.Analyzers`; packs the dll and PDB into `analyzers/dotnet/cs/` |

A value of the csproj below the import wins: another target framework warns with [`DASDKROSLYN002`](../reference/codes.md#dasdkroslyn002), another `IncludeBuildOutput`, `DevelopmentDependency` or `IsRoslynComponent` with [`DASDKROSLYN003`](../reference/codes.md#dasdkroslyn003).

Analyzer and source-generator projects get no [global usings](../reference/build.md#global-usings). The analyzer never references `Workspaces` — that would trip RS1038 from [Microsoft.CodeAnalysis.Analyzers](https://github.com/dotnet/roslyn-analyzers) — which is why code fixes live in their own project.

## Analyzer and code fix in one package

An analyzer named `Acme.Analyzers` looks for `../Acme.CodeFixes/Acme.CodeFixes.csproj` and packs its dll next to its own. `DASDK_CodeFixer` points at another project; `DASDK_HasCodeFixer=False` turns the lookup off. There is deliberately no `ProjectReference` between the two (NuGet would reject the cycle), so build the solution before packing with `--no-build`.

## Using an analyzer from the same repository

A `ProjectReference` with `IsAnalyzer="True"` is turned into an analyzer reference (`OutputItemType="Analyzer"`, `ReferenceOutputAssembly="false"`):

```xml
<ProjectReference Include="../Acme.Analyzers/Acme.Analyzers.csproj" IsAnalyzer="True" />
```

## Seeing generated code

A source generator project with `IncludeGenerateResultToProject=true` (the feature `Roslyn.GeneratedFiles`) writes the generated files to `_generated/` in the project (`GenerateResultOutputPath`) and keeps them out of the compile, so they can be committed and reviewed.

## Package versions

The module pins no Roslyn version: with Central Package Management the repository declares `Microsoft.CodeAnalysis.Common`, `Microsoft.CodeAnalysis.CSharp`, `Microsoft.CodeAnalysis.Workspaces.Common` and `Microsoft.CodeAnalysis.Analyzers` itself. An analyzer runs in the compiler of the repository that consumes it, so choose the version of the oldest compiler your consumers build with: `4.14.0` loads in the .NET 9.0.300, .NET 10 and .NET 11 SDK compilers and Visual Studio 17.14+.
