# Migrating from plain files to the SDK

A repository that installed the kit into `.toolkit/` with `update.sh` moves to [SDK delivery](./sdk.md) in one pull request. The kit's behaviour does not change, with one exception: the repository root no longer follows the `.slnx` folder but the nearest `global.json` ([The repository root](./sdk.md#the-repository-root)). Work on a branch, and build and pack once **before** you start so you have something to compare with.

## 1 Record where you are

```sh
cat .toolkit/kit.json                      # the kit version and your optional parts
sh .toolkit/update.sh --dry-run            # files under .toolkit/msbuild/ that differ from that release
dotnet pack MyRepo.slnx -c Release -o artifacts/before
```

`--dry-run` reinstalls nothing; it lists what a reinstall of the pinned version would change. Any file it lists is a local edit to the kit. The SDK has no place for edits inside the kit, so move each one to a [hook or an override](./customizing.md) first, or to a [company SDK](./company-sdk.md) if it is an owner change, and rebuild until the list is empty.

## 2 Pin the SDK

Add `msbuild-sdks` to `global.json` at the repository root (create the file if there is none):

```json
{
  "sdk": { "version": "11.0.100", "rollForward": "latestFeature" },
  "msbuild-sdks": { "DragoAnt.MSBuildKit.Sdk": "11.0.0" },
  "test": { "runner": "Microsoft.Testing.Platform" }
}
```

Use the kit version from `kit.json`: move to the same version first, compare (step 7), and upgrade to a later version as a separate step afterwards. A later version can change behaviour, and the comparison would no longer show only the delivery change. The SDK exists from 11.0.0 on ([Which version to pin](./sdk.md#which-version-to-pin)); if your `kit.json` names an earlier version (the last plain-files release is 0.4.0), move the plain files to 11.0.0 first with `update.sh --version 11.0.0`, check that build, and only then change the delivery. The folder of this `global.json` is the repository root from now on ([The repository root](./sdk.md#the-repository-root)).

## 3 Replace the two imports

```xml
<!-- Directory.Build.props: was <Import Project="$(MSBuildThisFileDirectory).toolkit/msbuild/init.props" /> -->
<Import Project="Sdk.props" Sdk="DragoAnt.MSBuildKit.Sdk" />

<!-- Directory.Build.targets: was <Import Project="$(MSBuildThisFileDirectory).toolkit/msbuild/init.targets" /> -->
<Import Project="Sdk.targets" Sdk="DragoAnt.MSBuildKit.Sdk" />
```

Everything you set above and below the old imports stays where it is.

## 4 Turn your optional parts into properties

Each name in the `parts` array of `kit.json` becomes a property above the `Sdk.props` import, the dots replaced by underscores:

```xml
<!-- kit.json had "parts": ["PackageAsProj", "Project.CodeFixer"] -->
<PropertyGroup>
  <MSKit_Part_PackageAsProj>true</MSKit_Part_PackageAsProj>
  <MSKit_Part_Project_CodeFixer>true</MSKit_Part_Project_CodeFixer>
</PropertyGroup>
```

Parts they require come with them, as with `update.sh --add` ([Choosing parts](./parts.md#choosing-parts)).

## 5 Delete the vendored kit

```sh
git rm -r .toolkit/msbuild .toolkit/res
git rm .toolkit/kit.json .toolkit/kit.parts .toolkit/update.sh .toolkit/update.ps1
```

**Keep `.toolkit/.local/`**: it holds your local-file templates, and the SDK reads them from the same place ([Local files](./local-files.md)). If `.toolkit/res/` holds an icon of your own that `PackageIconPath` points at, move it elsewhere in the repository and point `PackageIconPath` there before you delete the folder.

## 6 Fix what pointed into `.toolkit/`

Search the repository, its scripts and its CI workflows for `.toolkit/msbuild`, `.toolkit/res`, `kit.json` and `update.sh`:

| Was | Now |
| --- | --- |
| `pwsh .toolkit/msbuild/DragoAnt.MSBuildKit.EF/scripts/<script>.ps1` | the same script in the package: `MSKit_EFScriptsDir` holds its folder; run from inside the repository it finds `ef-scripts-init.ps1` in the root as before ([EF](./optional-parts.md#ef)) |
| a CI step that runs `update.sh` or checks `kit.json` | nothing; the version is in `global.json` |
| `$(MSKit_ToolkitMSBuildDir)` or `.toolkit/msbuild/` in your own MSBuild files | the kit's path properties ([property reference](./reference/properties.md#machine-ci-and-paths)), which point into the package |

## 7 Build and compare

Close and reopen the solution in your IDE, then:

```sh
dotnet build MyRepo.slnx -c Release
dotnet test --solution MyRepo.slnx -c Release
dotnet pack MyRepo.slnx -c Release -o artifacts/after
dotnet msbuild src/MyLibrary/MyLibrary.csproj -getProperty:MSKit_Delivery
```

`MSKit_Delivery` prints `Sdk`. Compare the `.nuspec` inside each package in `artifacts/before` and `artifacts/after`: apart from the `repository` element's `commit` and `branch` attributes, which follow the checkout, they should match. A CI runner now downloads the SDK on its first build, so its NuGet feed must be reachable; cache the NuGet global-packages folder between runs if your CI caches restores.

## Going back

Revert the pull request, or install the plain files again as on a new repository, with `--version` and an `--add` for each part, and restore the two `.toolkit/msbuild/` imports ([Install and update](./install-and-update.md#first-install)).
