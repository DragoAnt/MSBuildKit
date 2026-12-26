# Modules

The kit is a handful of modules, one folder each under the SDK package's `Sdk/` (`DragoAnt.Build.<Module>`), each holding at most one `<Module>.props`, one `<Module>.targets` and a `res/` folder; `ImplicitPackages` also has `families/`, a file per package family. Default modules are on unless you switch them off; optional ones are off until you switch them on. The list lives in `kit.modules`.

| Module | Kind | What it does | Page |
| --- | --- | --- | --- |
| `Core` | required | Developer machine or CI, solution and git roots, branch, `TargetFramework` / `TargetFrameworks` switching, target framework constants, language and product defaults, the version engine, global usings, reference and consistency checks | [Build](./build.md), [Versioning](./versioning.md) |
| `GitHub` | default | Reads the GitHub Actions variables: CI detection, run number, branch, tag, pull request, repository URL | [CI](./ci.md) |
| `GitLab` | default | Reads the GitLab CI variables: CI detection, pipeline number, branch, tag, merge request, repository URL, a self-hosted Source Link host | [CI](./ci.md) |
| `CiMetadata` | default | The package's repository URL, branch and commit from the CI's variables | [CI](./ci.md) |
| `Locals` | default | Secrets and source files that stay on the developer's machine | [Local files](./local-files.md) |
| `Packaging` | default | nuget.org metadata defaults: readme, icon, symbols, release notes, package validation, NuGet audit | [Packaging](./packaging.md) |
| `Testing` | default | Test-project detection, Microsoft.Testing.Platform, xUnit v3, assertions, mocking, `InternalsVisibleTo` | [Testing](./testing.md) |
| `Roslyn` | optional | Analyzer, code-fix and source-generator projects | [Roslyn](../how-tos/roslyn.md) |
| `EF` | optional | Entity Framework migration scripts | [EF](../how-tos/ef.md) |
| `Parity` | optional | Compares the versions a repository declares itself with the ones the packages of its sources ask for | [Package parity](./parity.md) |
| `ImplicitPackages` | required | The versions of package families, one file each: the test packages, Microsoft's, a company's own; and the checks of a package without a version or with two | [Implicit packages](./implicit-packages.md) |

## Choosing modules

Every module ships in the package; a property per module switches it, `DASDK_Module_<Module>`: `DASDK_Module_GitHub`, `DASDK_Module_GitLab`, `DASDK_Module_CiMetadata`, `DASDK_Module_Locals`, `DASDK_Module_Packaging`, `DASDK_Module_Testing`, `DASDK_Module_Roslyn`, `DASDK_Module_EF` and `DASDK_Module_Parity`. `Core` and `ImplicitPackages` have no switch.

Set them in `Directory.Build.props` **above** the `Sdk.props` import: the kit decides which modules to load while it imports, so a value set later, or in a csproj, comes too late.

```xml
<Project>
  <PropertyGroup>
    <DASDK_Module_EF>true</DASDK_Module_EF>
    <DASDK_Module_Roslyn>true</DASDK_Module_Roslyn>
  </PropertyGroup>
  <Import Project="Sdk.props" Sdk="DragoAnt.Build.Sdk" />
</Project>
```

- **A `-p:` value is final.** `-p:DASDK_Module_EF=true` on the command line beats any value in a file.
- **The switches are read per project.** A folder whose own `Directory.Build.props` sets a switch and then imports the root one gets its own selection.

`DASDK_Module_<Module>` is also what a [company SDK](../how-tos/company-sdk.md) sets to give its repositories other defaults. A [generated copy](../how-tos/generate-sdk.md) switches modules and single **features** of a module `on` or `off`, and holds nothing of what is `off`: each page names the features of its module, such as `Core.TfmRoutine`.

## From parts to modules

Releases before modules had eighteen parts:

| Part | Now |
| --- | --- |
| `Core`, `Trunk`, `TfmConstants` | `Core` |
| `Vcs.GitHub` | `GitHub` |
| `Vcs.GitLab` | `GitLab` |
| `Locals.Compile`, `Locals.Secrets` | `Locals` |
| `Packaging` | `Packaging` |
| `Testing`, `Testing.XUnit.v3` | `Testing` |
| `Project.RoslynComponent`, `Project.CodeAnalyzer`, `Project.CodeFixer`, `Project.SourceGenerator` | `Roslyn` |
| `EF` | `EF` |
| `PackageAsProj`, `PrivateAssets`, `ProjMetadata`, `Locals.DirectorySecrets` | removed |

## Load order

`Directory.Build.props` imports the SDK's `Sdk.props`, and `Directory.Build.targets` its `Sdk.targets`; each is one flat list of every import of its phase, in load order, written by the generator from the order of `template/kit.modules` (its last column says whether a module has props, targets or both to import) and the SDK's configuration. A module that is off is skipped; a module a copy leaves out is not in the list.

| Phase | Order |
| --- | --- |
| props | the team's `company/teams/<team>.props` → `company/init.props` ([the kit's](https://github.com/DragoAnt/MSBuildKit/blob/main/company/init.props), behind `DASDK_OwnerDefaults`) → `DASDK_BeforeInitProps` → GitHub → GitLab → Core (version engine last) → CiMetadata → Locals → Packaging → Testing → EF → `DASDK_AfterInitProps` |
| targets | the team's `company/teams/<team>.targets` → `company/init.targets` → the company's `company/implicit-packages/<family>.targets` → `DASDK_BeforeInitTargets` → Core → Locals → Roslyn → Packaging → Testing → Parity → the SDK's package families → `Directory.Packages.Metadata.targets` of the repository → `DASDK_AfterInitTargets` → ImplicitPackages |

The CI modules load before Core: they map the CI's variables onto the properties Core's version engine reads. The Roslyn module's props are never imported into every project; the authoring csproj imports `Roslyn.props` itself ([Roslyn](../how-tos/roslyn.md)).

In the props phase a default is written as `<X Condition="'$(X)'==''">`, so the **first** writer wins: a value you set in `Directory.Build.props` above the kit import beats its team's, which beats the company's, which beats the modules'. Lists such as `NoWarn` add up instead ([Company and team files](../how-tos/customizing.md#company-and-team-files)). The csproj body runs after all props, so a value set there wins too, except for the few properties the kit reads in the props phase (the test-project switches, `TargetFramework` detection); those pages say so. How to hook in your own files: [Customizing](../how-tos/customizing.md).
