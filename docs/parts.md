# Parts

The kit is split into parts, one folder each under `msbuild/` (`DragoAnt.MSBuildKit.<Part>`; the trunk is `DragoAnt.MSBuildKit`): `Sdk/msbuild/` in the SDK package, `.toolkit/msbuild/` with plain files. Default parts are on unless you switch them off; optional ones are off until you switch them on ([Choosing parts](#choosing-parts)). The list lives in `kit.parts`.

| Part | Installed | Requires | What it does | Page |
| --- | --- | --- | --- | --- |
| `Core` | default | | Developer machine or CI, solution and git roots, branch, `TargetFramework` / `TargetFrameworks` switching, Roslyn project-type detection | [Build](./build.md) |
| `Trunk` | default | | Language defaults, product and copyright, the version engine, global usings, reference and consistency checks | [Build](./build.md), [Versioning](./versioning.md) |
| `Vcs.GitHub` | default | | Reads the GitHub Actions variables: CI detection, run number, tag, pull request, repository URL | [Versioning](./versioning.md#github-actions) |
| `Vcs.GitLab` | optional | | Reads the GitLab CI variables: CI detection, pipeline number, branch, tag, merge request, repository URL, a self-hosted Source Link host | [Versioning](./versioning.md#gitlab-ci) |
| `TfmConstants` | default | | `IsNET8`, `IsNET8_OR_GREATER`, `IsNETSTANDARD` and the rest, for conditions | [Build](./build.md#target-framework-constants) |
| `Packaging` | default | | nuget.org metadata defaults, the readme generator and the `MSKITPKG` checks | [Packaging](./packaging.md) |
| `Testing` | default | `TfmConstants` | Test-project detection, Microsoft.Testing.Platform, assertions, mocking, `InternalsVisibleTo` | [Testing](./testing.md) |
| `Testing.XUnit.v3` | default | `Testing` | The xUnit v3 wiring | [Testing](./testing.md) |
| `Locals.Secrets`, `Locals.DirectorySecrets`, `Locals.Compile` | default | | Secrets and source files that stay on the developer's machine | [Local files](./local-files.md) |
| `PrivateAssets` | default | | Keeps a project's references from flowing to its dependents | [Build](./build.md#private-references) |
| `Project.RoslynComponent` | optional | | The shared base of the three below | [Roslyn](./roslyn.md) |
| `Project.CodeAnalyzer` | optional | `Project.RoslynComponent` | Analyzer projects | [Roslyn](./roslyn.md) |
| `Project.CodeFixer` | optional | `Project.RoslynComponent`, `Project.CodeAnalyzer` | Code-fix projects, packed into the analyzer's package | [Roslyn](./roslyn.md) |
| `Project.SourceGenerator` | optional | `Project.RoslynComponent` | Source-generator projects | [Roslyn](./roslyn.md) |
| `PackageAsProj` | optional | | Swap a `PackageReference` for a `ProjectReference` to debug a dependency from source | [Optional parts](./optional-parts.md#packageasproj) |
| `ProjMetadata` | optional | | Writes each project's packages and assemblies to YAML | [Optional parts](./optional-parts.md#projmetadata) |
| `EF` | optional | | Entity Framework migration scripts | [Optional parts](./optional-parts.md#ef) |

## Choosing parts

**SDK delivery.** Every part ships in the package; a property per part switches it, `MSKit_Part_<Name>`, where `<Name>` is the part name with each `.` replaced by `_`:

| Part | Property | Default |
| --- | --- | --- |
| `Core`, `Trunk`, `Vcs.GitHub`, `TfmConstants`, `Packaging` | `MSKit_Part_Core`, `MSKit_Part_Trunk`, `MSKit_Part_Vcs_GitHub`, `MSKit_Part_TfmConstants`, `MSKit_Part_Packaging` | `true` |
| `Testing`, `Testing.XUnit.v3` | `MSKit_Part_Testing`, `MSKit_Part_Testing_XUnit_v3` | `true` |
| `Locals.Compile`, `Locals.DirectorySecrets`, `Locals.Secrets`, `PrivateAssets` | `MSKit_Part_Locals_Compile`, `MSKit_Part_Locals_DirectorySecrets`, `MSKit_Part_Locals_Secrets`, `MSKit_Part_PrivateAssets` | `true` |
| `Project.RoslynComponent`, `Project.CodeAnalyzer`, `Project.CodeFixer`, `Project.SourceGenerator` | `MSKit_Part_Project_RoslynComponent`, `MSKit_Part_Project_CodeAnalyzer`, `MSKit_Part_Project_CodeFixer`, `MSKit_Part_Project_SourceGenerator` | `false` |
| `Vcs.GitLab`, `PackageAsProj`, `ProjMetadata`, `EF` | `MSKit_Part_Vcs_GitLab`, `MSKit_Part_PackageAsProj`, `MSKit_Part_ProjMetadata`, `MSKit_Part_EF` | `false` |

Set them in `Directory.Build.props` **above** the `Sdk.props` import: the kit decides which parts to load while it imports, so a value set later, or in a csproj, comes too late.

```xml
<Project>
  <PropertyGroup>
    <MSKit_Part_EF>true</MSKit_Part_EF>
    <MSKit_Part_Project_CodeFixer>true</MSKit_Part_Project_CodeFixer>
  </PropertyGroup>
  <Import Project="Sdk.props" Sdk="DragoAnt.MSBuildKit.Sdk" />
</Project>
```

Switching a part on switches on the parts it requires (the **Requires** column above): `MSKit_Part_Project_CodeFixer=true` loads `Project.RoslynComponent` and `Project.CodeAnalyzer` too, even where you set those two to `false`.

That rule also decides what switching a default part off does:

- **`TfmConstants` stays on while `Testing` is on.** The test wiring reads `IsNET8_OR_GREATER`, `IsNET8` and `IsNET9`; without them every xunit.v3 test project failed with a false `MSKITTEST005`.
- **A part another enabled part requires stays on.** `MSKit_Part_Testing=false` alone changes nothing, because `Testing.XUnit.v3` is on and requires `Testing`. Switch both off to drop the test wiring: `MSKit_Part_Testing=false` and `MSKit_Part_Testing_XUnit_v3=false`.
- **A `-p:` value is final.** `-p:MSKit_Part_EF=true` on the command line beats any value in a file, and a requirement cannot turn a part back on that `-p:` switched off.
- **`Core` and `Trunk` cannot be switched off.** The other parts rely on them: with `Core` off the kit would no longer tell a developer machine from CI, so a local build would get a CI version such as `0.1.0-ci.0`; with `Trunk` off there would be no version engine, product defaults or reference checks. `MSKit_Part_Core` or `MSKit_Part_Trunk` set to anything but `true` fails the build with [`MSKITCORE002`](./reference/codes.md#mskitcore002).
- **The switches are read per project.** A folder whose own `Directory.Build.props` sets a switch and then imports the root one gets its own selection:

```xml
<!-- tests/Directory.Build.props -->
<Project>
  <PropertyGroup>
    <MSKit_Part_EF>true</MSKit_Part_EF>
  </PropertyGroup>
  <Import Project="$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)../'))" />
</Project>
```

A switch set in a csproj body comes too late: the part does not load.

**Plain-files delivery.** The installed folders decide: `update.sh --add <Part>` / `--remove <Part>` installs or removes an optional part and records it in `kit.json` ([Install and update](./install-and-update.md#plain-files)); default parts are always installed. The `MSKit_Part_*` properties are not read there, not even from `-p:` on the command line.

`MSKit_Part_<Name>` is also what a [company SDK](./company-sdk.md) sets to give its repositories other defaults.

## Load order

`Directory.Build.props` imports the kit's `init.props` (through `Sdk.props` in SDK delivery, directly from `.toolkit/msbuild/` with plain files), which imports each enabled part's `init.props` in a fixed order; `Directory.Build.targets` imports `init.targets` the same way. A part that is off, or not installed, is skipped.

| Phase | Order |
| --- | --- |
| props | `MSKit_BeforeInitProps` → owner layer (`init.company.props`) → Core → Vcs.GitHub → Locals.Compile → Locals.DirectorySecrets → Locals.Secrets → Project.RoslynComponent → Project.CodeFixer → Project.CodeAnalyzer → Project.SourceGenerator → TfmConstants → Trunk → Packaging → Testing → Testing.XUnit.v3 → EF → PackageAsProj → Trunk `init.last.props` (version engine) → `MSKit_AfterInitProps` |
| targets | `MSKit_BeforeInitTargets` → TfmConstants → owner layer (`init.company.targets`) → Core → Locals.* → Project.CodeAnalyzer → Project.SourceGenerator → Trunk → Packaging → Testing → Testing.XUnit.v3 → the `init.last.targets` of Trunk, Project.RoslynComponent, Testing.XUnit.v3, Testing, Project.CodeAnalyzer, PrivateAssets, PackageAsProj, ProjMetadata → every part's `audit/*.targets` → `MSKit_AfterInitTargets` |

In the props phase a default is written as `<X Condition="'$(X)'==''">`, so the **first** writer wins: a value you set in `Directory.Build.props` above the kit import beats the owner layer, which beats the parts. The exception is the owner layer's `NoWarn`, which it extends unconditionally ([Customizing](./customizing.md#the-owner-layer)). The csproj body runs after all props, so a value set there wins too, except for the few properties the kit reads in the props phase (the test-project switches, `TargetFramework` detection); those pages say so. How to hook in your own files: [Customizing](./customizing.md).
