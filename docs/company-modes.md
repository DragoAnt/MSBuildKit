# Company modes

**Choose the extension mode:** a [company SDK](./company-sdk.md) of a few lines that sets your defaults and imports `DragoAnt.Build.Sdk`, while your repositories keep the `DASDK_` properties and `DASDK` codes. It is the least to maintain and gets every fix by a version bump. Generate [your own copy](./generate-sdk.md) only when your organisation must not depend on this package at all; a copy always has prefixes of its own, so switching renames the names in every repository.

## What each mode asks of you

| | Extension mode (default) | Your own copy |
| --- | --- | --- |
| You publish | a company SDK: your defaults and two imports | the kit under your package id, from `da-sdk-gen generate` and one `sdk.yml` |
| Your builds load | your SDK and `DragoAnt.Build.Sdk` | your copy only |
| You maintain | your defaults; the kit version you import | `sdk.yml` and `company/`; regenerate from each kit release |
| A kit fix reaches you | bump the version your SDK imports and republish | regenerate from the release that has it, read the report, republish ([Regenerating](./generate-sdk.md#regenerating)) |
| Property and code prefixes | the kit's: `DASDK_`, `DASDK` | yours (`property-prefix`, `code-prefix`) |
| Docs and help links | this documentation | your own, at `help-url` |

Your defaults are the same file in both modes: what a company SDK sets in `Sdk/Sdk.props` is `company/before-sdk.props` of the copy, and vice versa.

## Renaming a repository

The two modes differ in the names alone: `DASDK_` and `DASDK` on the extension SDK, your own prefixes on a copy, and the SDK's id in `global.json` and the two imports. `sed` changes them in a repository's tracked files:

```sh
git grep -lE 'DASDK|Acme\.Build\.Sdk' -- '*.props' '*.targets' '*.*proj' '*.yml' '*.sh' '*.ps1' .editorconfig global.json |
  xargs sed -i -e 's/DASDK/CTSDK/g' -e 's/Acme\.Build\.Sdk/Contoso.Build.Sdk/g'
```

Swap the names for the way back, and read `git diff`. A file that ships inside one of your packages (under `build/`, `buildTransitive/` or `buildMultiTargeting/`) changes what your package's users get, so it is yours to decide. Any other old name of your organisation goes into `migration.yml` ([Moving a repository](./generate-sdk.md#moving-a-repository)).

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
2. **Write the configuration.** Rename your company SDK's `Sdk.props` to your prefixes ([Renaming a repository](#renaming-a-repository)) and save it as `company/before-sdk.props`; import the kit's own defaults you rely on (its [`company/before-sdk.props`](../company/before-sdk.props), renamed the same way) from there, and set the modules your company SDK switched on to `on` under `module`. Generate, pack and publish from the kit release your company SDK imports ([Your own copy of the SDK](./generate-sdk.md)). Check: `da-sdk-gen test sdk.yml` passes.
3. **Point the repository at the copy** with the two names of [Renaming a repository](#renaming-a-repository), and pin the copy's version in `global.json`.

   Check: `global.json` pins `Contoso.Build.Sdk` at the copy's version, both `Directory.Build.*` imports name it, and `git grep Acme.Build.Sdk` finds nothing.
4. **Compare.** Run the command of step 1 again into `after.json`, with your prefix in the names. Check: the two files are the same, apart from the prefix in the names and codes. A name still spelled `DASDK_` does nothing on the copy, which this step shows.
5. **Build, test and pack**, and compare the packages' `.nuspec` as in [Build and compare](./migrating-to-sdk.md#7-build-and-compare). Commit.

## Switching from copy to extension

1. **Record the values** as in step 1 above, with the copy's prefix in the names.
2. **Publish a company SDK** from the files of the copy's `company/` ([Company SDK](./company-sdk.md)), importing the kit release the copy was generated from (`tool` in `sdk.lock`). Give those files the kit's names first. Check: your SDK's `Sdk.props` holds no `CTSDK_` name.
3. **Point the repository at it** the same way, the names swapped.

   Check: `global.json` pins `Acme.Build.Sdk`, both imports name it, and `git grep CTSDK_` finds nothing.
4. **Compare** as in step 4 above, then build, test, pack and commit.

The kit's own test suite runs both switches on a fixture (`tests/company-modes.sh`): one company layer as an extension SDK and as a copy, the same 16 values on both, and every file back after the round trip.

## What a switch cannot do

- **A copy whose generated files were edited by hand.** `da-sdk-gen generate` refuses to regenerate it (exit 3) and lists the changed files, so there is no clean copy to switch to or from. Move each change into a file of `company/`, regenerate, and compare as in step 4; or pass `--force`, which discards the edits.
- **A file that ships in your packages.** Rename it if your packages' users should see the new names, and say so in your release notes.
- **A name it cannot see as a whole word**, such as a property name built from pieces (`$(Prefix)Branch`) or spelled in a generated file you do not keep in the repository. The comparison in step 4 shows its value change.
- **Settings of your organisation outside the repository**, such as CI variables (`DASDK_DeferredVersion`) or environment variables on build machines: rename them where they are set. A name of the other mode does nothing, which step 4 reveals.
