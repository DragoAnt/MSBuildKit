# Company modes

**Choose the extension mode:** a [company SDK](./company-sdk.md) of a few lines that sets your defaults and imports `DragoAnt.Build.Sdk`, while your repositories keep the `DASDK_` properties and `DASDK` codes. It is the least to maintain and gets every fix by a version bump. Generate [your own copy](./generate-sdk.md) only when your organisation must not depend on this package at all; a copy always has prefixes of its own, so switching renames the names in every repository.

## What each mode asks of you

| | Extension mode (default) | Your own copy |
| --- | --- | --- |
| You publish | a company SDK: your defaults and two imports | the kit under your package id, from `da-sdk-gen generate` and one `sdk.conf` |
| Your builds load | your SDK and `DragoAnt.Build.Sdk` | your copy only |
| You maintain | your defaults; the kit version you import | `sdk.conf` and your custom files; regenerate from each kit release and read the upgrade report |
| A kit fix reaches you | bump the version your SDK imports and republish | regenerate from the release that has it, read the report, republish ([Regenerating](./generate-sdk.md#regenerating-and-the-upgrade-report)) |
| Property and code prefixes | the kit's: `DASDK_`, `DASDK` | yours (`property-prefix`, `code-prefix`) |
| Docs and help links | this documentation | your own, at `help-url` |

Your defaults are the same file in both modes: what a company SDK sets in `Sdk/Sdk.props` is a custom file of the copy, listed in `sdk.conf` as `custom props-before <file>`, and vice versa.

## Renaming a repository

`da-sdk-gen rename` ([the da-sdk-gen tool](./generate-sdk.md#the-da-sdk-gen-tool)) renames the kit's properties, items, codes and help anchors in a repository, and an SDK id in `global.json` and where a project names an SDK (`Sdk="..."`, `<Sdk Name="..." />`); the id in prose and changelogs stays:

```sh
da-sdk-gen rename --repo <repo> --dry-run     # list every change, write nothing
da-sdk-gen rename --repo <repo> \
  --from-property-prefix DASDK_ --from-code-prefix DASDK --to-property-prefix CTSDK_ --to-code-prefix CTSDK \
  --from-sdk Acme.Build.Sdk --to-sdk Contoso.Build.Sdk
```

- Without `--from-*` and `--to-*` it renames the names of the releases before 11.0.0 (`MSKit_`, `MSKIT`) to the kit's; a build that still uses one stops with [`DASDKCORE005`](./reference/codes.md#dasdkcore005).
- It prints each change as `file:line: old -> new` and renames whole names only: `XDASDK_Branch`, `DASDKCORE0051` and the folder name `.mskit/` stay.
- It never reads `.git`, `bin` or `obj`. A file that ships inside one of your packages (under `build/`, `buildTransitive/` or `buildMultiTargeting/`, or packed there by a project) is listed with `(review: ships in a package, not changed)`, left alone, and the run exits with 3: renaming it changes what your package's users get, so it is yours to decide.
- A second run finds nothing; running it with the prefixes swapped undoes the first.
- First it moves the local-file folders of the releases before 11.0 (`.toolkit/.local/`, `.toolkit/.init/` and the kit's own) to `.msbuild/`, at the root and at every nested build root with a `global.json`: `git mv` for a tracked file; into a `.msbuild/` that exists, file by file, dropping a file it has with the same content and leaving one with other content in place (`conflict:`, exit 4).
- **A copy's repositories:** `da-sdk-gen rename --repo <repo> --config <sdk.conf>` takes every old name from the configuration (`retired`, `retired-prefix`, `rename ... refuse`) and moves its `retired-folder` folders too, so the copy keeps no name map or rename script ([Retired names have one home](./generate-sdk.md#retired-names-have-one-home)). A name the configuration removed is listed, not changed.

## Switching from extension to copy

1. **Record the values.** From the repository root, for one project of each kind (a library, a test project):

   ```sh
   dotnet msbuild <project> -getProperty:Authors -getProperty:Company -getProperty:Copyright -getProperty:NoWarn \
     -getProperty:TargetFrameworks -getProperty:IsPackable -getProperty:DASDK_Module_EF -getProperty:DASDK_Module_Packaging \
     -getProperty:DASDK_Module_GitLab -getProperty:DASDK_PrereleasePackagePrefix -getProperty:DASDK_IsStableBranchRegex \
     -getProperty:DASDK_TestsAssertions -getProperty:DASDK_VersionStrategy \
     -getProperty:DASDK_SlnFileDirectory -getProperty:DASDK_Templates -getProperty:DASDK_TestingFramework > before.json
   ```

   Add any property your company SDK or the repository sets. Check: `before.json` lists every name with a value.
2. **Write the configuration.** Rename your company SDK's `Sdk.props` to your prefixes (`da-sdk-gen rename --repo <folder> --to-property-prefix CTSDK_ --to-code-prefix CTSDK`), list it in `sdk.conf` as `custom props-before <file>`, list the kit's own defaults you rely on (its [`company/owner.props`](../company/owner.props), renamed the same way) after it, and set the modules your company SDK switched on as `module <Name> on`. Generate, pack and publish from the kit release your company SDK imports ([Your own copy of the SDK](./generate-sdk.md)). Check: `gen/GENERATED.json` names that release.
3. **Point the repository at the copy:**

   ```sh
   da-sdk-gen rename --repo . --from-property-prefix DASDK_ --from-code-prefix DASDK \
     --to-property-prefix CTSDK_ --to-code-prefix CTSDK --from-sdk Acme.Build.Sdk --to-sdk Contoso.Build.Sdk
   ```

   Check: `global.json` pins `Contoso.Build.Sdk` at the copy's version, both `Directory.Build.*` imports name it, and `git grep Acme.Build.Sdk` finds nothing.
4. **Compare.** Run the command of step 1 again into `after.json`, with your prefix in the names. Check: the two files are the same, apart from the prefix in the names and codes. The copy stops with its `CORE005` code on a public property still spelled `DASDK_`, naming the copy's spelling (`CTSDKCORE005: … DASDK_Module_EF is now CTSDK_Module_EF`); run step 3 again and look at what it lists.
5. **Build, test and pack**, and compare the packages' `.nuspec` as in [Build and compare](./migrating-to-sdk.md#7-build-and-compare). Commit.

## Switching from copy to extension

1. **Record the values** as in step 1 above, with the copy's prefix in the names.
2. **Publish a company SDK** from the copy's custom files ([Company SDK](./company-sdk.md)), importing the kit release the copy was generated from (`gen/GENERATED.json`). Rename those files to the kit's names first: `da-sdk-gen rename --repo <copy>/company --from-property-prefix CTSDK_ --from-code-prefix CTSDK`. Check: your SDK's `Sdk.props` holds no `CTSDK_` name.
3. **Point the repository at it:**

   ```sh
   da-sdk-gen rename --repo . --from-property-prefix CTSDK_ --from-code-prefix CTSDK \
     --to-property-prefix DASDK_ --to-code-prefix DASDK --from-sdk Contoso.Build.Sdk --to-sdk Acme.Build.Sdk
   ```

   Check: `global.json` pins `Acme.Build.Sdk`, both imports name it, and `git grep CTSDK_` finds nothing.
4. **Compare** as in step 4 above, then build, test, pack and commit.

The kit's own test suite runs both switches on a fixture (`tests/company-modes.sh`): one company layer as an extension SDK and as a copy, the same 16 values on both, and every file back after the round trip.

## What a switch cannot do

- **A copy whose generated files were edited by hand.** `da-sdk-gen generate` refuses to regenerate it (exit 3) and lists the changed files, so there is no clean copy to switch to or from. Move each change into a custom file listed in `sdk.conf`, regenerate, and compare as in step 4; or pass `--force`, which discards the edits.
- **A file that ships in your packages.** The tool reports it and changes nothing there; rename it yourself if your packages' users should see the new names, and say so in your release notes.
- **A name it cannot see as a whole word**, such as a property name built from pieces (`$(Prefix)Branch`) or spelled in a generated file you do not keep in the repository. The comparison in step 4 shows its value change.
- **Settings of your organisation outside the repository**, such as CI variables (`DASDK_DeferredVersion`) or environment variables on build machines: rename them where they are set. A retired name there stops the build with `DASDKCORE005`, and a `DASDK_` name on a copy with the copy's `CORE005`; on the extension SDK a name under a copy's prefix does nothing, which step 4 reveals.
