# Company modes

**Choose the extension mode with the kit's prefix:** a [company SDK](./company-sdk.md) of a few lines that sets your defaults and imports `DragoAnt.MSBuildKit.Sdk`, while your repositories keep the `DASDK_` properties and `DASDK` codes. It is the least to maintain and gets every fix by a version bump. Generate [an independent copy](./rebrand-sdk.md) only when your organisation must not depend on this package at all; if you do, **keep the prefix**: a copy with `DASDK_` and `DASDK` needs no rename in any repository, now or when you switch back.

## What each mode asks of you

| | Extension mode (default) | Independent copy |
| --- | --- | --- |
| You publish | a company SDK: your defaults and two imports | the whole kit under your package id, from `tools/rebrand-sdk.sh` |
| Your builds load | your SDK and `DragoAnt.MSBuildKit.Sdk` | your copy only |
| You maintain | your defaults; the kit version you import | the copy: regenerate it from each kit release, review the diff, keep your changes in `local/` |
| A kit fix reaches you | bump the version your SDK imports and republish | regenerate from the release that has it, review, republish ([Taking a new release](./rebrand-sdk.md#taking-a-new-release)) |
| Property and code prefixes | the kit's: `DASDK_`, `DASDK` | the kit's if you keep them (recommended), or yours |
| Docs and help links | this documentation | this documentation if you keep the prefixes; otherwise your own copy of the code reference (`--help-url`) |

Your defaults are the same file in both modes: what a company SDK sets in `Sdk/Sdk.props` goes into a copy's `local/local.props`, and vice versa.

## Renaming a repository

`tools/rename-consumer.sh`, in a clone of the kit, renames the kit's properties, items, codes and help anchors in a repository, and an SDK id in `global.json` and where a project names an SDK (`Sdk="..."`, `<Sdk Name="..." />`); the id in prose and changelogs stays:

```sh
sh kit/tools/rename-consumer.sh --repo <repo> --dry-run     # list every change, write nothing
sh kit/tools/rename-consumer.sh --repo <repo> \
  --from-property-prefix DASDK_ --from-code-prefix DASDK --to-property-prefix CTB_ --to-code-prefix CTB \
  --from-sdk Acme.MSBuildKit.Sdk --to-sdk Contoso.Build.Sdk
```

- Without `--from-*` and `--to-*` it renames the names of the releases before 11.0.0 (`MSKit_`, `MSKIT`) to the kit's; a build that still uses one stops with [`DASDKCORE005`](./reference/codes.md#dasdkcore005).
- It prints each change as `file:line: old -> new` and renames whole names only: `XDASDK_Branch`, `DASDKPKG0011` and the folder name `.mskit/` stay.
- It never reads `.git`, `bin` or `obj`. A file that ships inside one of your packages (under `build/`, `buildTransitive/` or `buildMultiTargeting/`, or packed there by a project) is listed with `(review: ships in a package, not changed)`, left alone, and the run exits with 3: renaming it changes what your package's users get, so it is yours to decide.
- A second run finds nothing; running it with the prefixes swapped undoes the first.

## Switching from extension to copy

1. **Record the values.** From the repository root, for one project of each kind (a library, a test project):

   ```sh
   dotnet msbuild <project> -getProperty:Authors -getProperty:Company -getProperty:Copyright -getProperty:NoWarn \
     -getProperty:TargetFrameworks -getProperty:IsPackable -getProperty:DASDK_Part_EF -getProperty:DASDK_Part_Packaging \
     -getProperty:DASDK_Part_Vcs_GitLab -getProperty:DASDK_PrereleasePackagePrefix -getProperty:DASDK_IsStableBranchRegex \
     -getProperty:DASDK_SkipPackageChecks -getProperty:DASDK_PackageDescriptionMinLength -getProperty:DASDK_VersionStrategy \
     -getProperty:DASDK_SlnFileDirectory -getProperty:DASDK_Templates -getProperty:DASDK_TestingFramework > before.json
   ```

   Add any property your company SDK or the repository sets. Check: `before.json` lists every name with a value.
2. **Generate the copy** with `tools/rebrand-sdk.sh` from the kit release your company SDK imports, keeping the prefixes (no `--property-prefix`, no `--code-prefix`); move your company SDK's settings into `local/local.props`; pack and publish it ([Your own copy of the SDK](./rebrand-sdk.md)). Check: `gen/REBRAND.json` names that release, and `propertyPrefix` is `DASDK_`.
3. **Point the repository at the copy:**

   ```sh
   sh kit/tools/rename-consumer.sh --repo . --from-property-prefix DASDK_ --from-code-prefix DASDK \
     --to-property-prefix DASDK_ --to-code-prefix DASDK --from-sdk Acme.MSBuildKit.Sdk --to-sdk Contoso.Build.Sdk
   ```

   With prefixes of your own, give them as `--to-property-prefix` and `--to-code-prefix`. Check: `global.json` pins `Contoso.Build.Sdk` at the copy's version, both `Directory.Build.*` imports name it, and `git grep Acme.MSBuildKit.Sdk` finds nothing.
4. **Compare.** Run the command of step 1 again into `after.json` (with your prefixes in the names, if you changed them). Check: the two files are the same, apart from the prefix in the names and codes. A copy with prefixes of its own stops with its `CORE005` code on a public property still spelled `DASDK_`, naming the copy's spelling (`NWBCORE005: … DASDK_Part_EF is now NWB_Part_EF`); run step 3 again with the prefixes and look at what it lists.
5. **Build, test and pack**, and compare the packages' `.nuspec` as in [Build and compare](./migrating-to-sdk.md#7-build-and-compare). Commit.

## Switching from copy to extension

1. **Record the values** as in step 1 above, with the copy's prefixes in the names.
2. **Publish a company SDK** with the settings of the copy's `local/` ([Company SDK](./company-sdk.md)), importing the kit release the copy was generated from (`gen/REBRAND.json`). With prefixes of your own, rename that file to the kit's first: `rename-consumer.sh --repo <copy>/local --from-property-prefix CTB_ --from-code-prefix CTB`. Check: your SDK's `Sdk.props` holds no `CTB_` name.
3. **Point the repository at it:**

   ```sh
   sh kit/tools/rename-consumer.sh --repo . --from-property-prefix CTB_ --from-code-prefix CTB \
     --to-property-prefix DASDK_ --to-code-prefix DASDK --from-sdk Contoso.Build.Sdk --to-sdk Acme.MSBuildKit.Sdk
   ```

   With the kit's prefixes kept, give `DASDK_` and `DASDK` on both sides. Check: `global.json` pins `Acme.MSBuildKit.Sdk`, both imports name it, and `git grep CTB_` finds nothing.
4. **Compare** as in step 4 above, then build, test, pack and commit.

The kit's own test suite runs both switches on a fixture (`tests/company-modes.sh`): one company layer as an extension SDK and as a copy, the same 17 values on both, and every file back after the round trip.

## What a switch cannot do

- **A copy whose generated files were edited by hand.** `tools/rebrand-sdk.sh` refuses to regenerate it (exit 3) and lists the changed files, so there is no clean copy to switch to or from. Move each change into `local/` (a value into `local/local.props`, a target into `local/before.targets` or `local/after.targets`), regenerate, and compare as in step 4; or pass `--force`, which discards the edits.
- **A file that ships in your packages.** The tool reports it and changes nothing there; rename it yourself if your packages' users should see the new names, and say so in your release notes.
- **A name it cannot see as a whole word**, such as a property name built from pieces (`$(Prefix)Branch`) or spelled in a generated file you do not keep in the repository. The comparison in step 4 shows its value change.
- **Settings of your organisation outside the repository**, such as CI variables (`DASDK_DeferredVersion`) or environment variables on build machines: rename them where they are set. A retired name there stops the build with `DASDKCORE005`, and a `DASDK_` name on a copy with prefixes of its own with the copy's `CORE005`; on the extension SDK a name under a copy's prefix does nothing, which step 4 reveals.
