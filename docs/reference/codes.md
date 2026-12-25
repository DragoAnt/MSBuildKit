# Code reference

Every warning and error the SDK reports, one section per code, written from `kit/kit.checks`, the source of each message too. A code is the prefix, a family and three digits with no separator (`DASDKVER006`); its section anchor is the code in lower case (`#dasdkver006`). Every message is one line: what is wrong, `Fix:` the change to make, `Or:` the alternatives, how to silence it, and the URL of its section, which is also the code's `HelpLink`; `DASDK_CodesHelpBaseUrl` names the page the URLs point at ([property reference](./properties.md#machine-ci-and-paths)). A warning is silenced with `<NoWarn>$(NoWarn);CODE</NoWarn>`; an error that may be skipped has one `DASDK_SkipAudit_<Name>` switch; any other error cannot be switched off.

Before 11.0.0 the prefix was `MSKIT`, and earlier releases put an underscore between the prefix and the family; each section names its former spellings, and `NoWarn`, `WarningsAsErrors` or `WarningsNotAsErrors` entries that use one no longer match. `da-sdk-gen rename` renames them in a repository ([Renaming a repository](../how-tos/switching-company-modes.md#renaming-a-repository)). A code is never renumbered or reused: `VER003` is reserved, and no release reported it; the codes 11.0 removed are listed in the [changelog](https://github.com/DragoAnt/MSBuildKit/blob/main/CHANGELOG.md).

| Family | Module | Codes |
| --- | --- | --- |
| [Versioning](#versioning) | Core | `VER001`, `VER002`, `VER004`, `VER006`, `VER007`, `VER008`, `VER009` |
| [References](#references) | Core | `DUP001`, `PRE001`, `RES001`, `RES005`, `RES002`, `RES003`, `RES004` |
| [Shared properties](#shared-properties) | Core | `SHARED006`, `SHARED007`, `SHARED008`, `SHARED009`, `SHARED010`, `SHARED020` |
| [Protected values](#protected-values) | Core | `OVR001`, `OVR002`, `OVR003`, `OVR004` |
| [Modules](#modules) | Core | `CORE007` |
| [Local files](#local-files) | Core | `CORE003`, `CORE006` |
| [Renamed names](#renamed-names) | Core | `CORE005` |
| [Testing](#testing) | Testing | `TEST005`, `TEST013`, `TEST014`, `TEST026`, `TEST031` |
| [Entity Framework](#entity-framework) | EF | `EF001`, `EF002`, `EF003`, `EF004`, `EF005`, `EF006`, `EF007`, `EF008`, `EF009`, `EF010`, `EF011` |

## Versioning

Background: [Versioning](./versioning.md).

### DASDKVER001

**`Version` is declared in the project**

`DASDKVER001` (formerly `MSKITVER001`, `MSKIT_VER001`) (error) — the csproj declares `<Version>` while a template strategy renders the version, so the value would be ignored.

**Fix:** Remove that line from the csproj and declare the version in Directory.Version.props: `<VersionPrefix>1.2.0</VersionPrefix>`

**Or:** Set `<DASDK_VersionStrategy>Manual</DASDK_VersionStrategy>` in Directory.Build.props above the SDK import to set the version by hand.

It cannot be switched off.

### DASDKVER002

**Version template has an unknown placeholder**

`DASDKVER002` (formerly `MSKITVER002`, `MSKIT_VER002`) (error) — a version template uses a placeholder the version engine does not know ([placeholders](./versioning.md#placeholders)).

**Fix:** Use only {prefix} {buildNumber} {pipelineId} {branchSlug} {branchTicket} {branchAspectSuffix} {buildDateUtcDash} {buildDateUtcDot} {versionTag} {releaseTag} {prNumber} {commitShaShort} where the template is set, usually Directory.Build.props: `<DASDK_VersionTemplate>{prefix}-ci.{buildNumber}</DASDK_VersionTemplate>`

It cannot be switched off.

### DASDKVER004

**`VersionTag` is empty**

`DASDKVER004` (formerly `MSKITVER004`, `MSKIT_VER004`) (error) — `DASDK_VersionStrategy=VersionTag` but `VersionTag` is empty.

**Fix:** Pass the version to this build: `dotnet build -p:VersionTag=1.2.3`

**Or:** Set `<DASDK_VersionStrategy>ReleaseTag</DASDK_VersionStrategy>` in Directory.Build.props above the SDK import to take the version from the release tag.

It cannot be switched off.

### DASDKVER006

**Release tag is not SemVer 2.0**

`DASDKVER006` (formerly `MSKITVER006`, `MSKIT_VER006`) (error) — a tag build whose tag, after removing a leading `v`, is not [SemVer 2.0](https://semver.org/) (`DASDK_ReleaseTagRegex`); it stops restore.

**Fix:** Delete the tag and its release, and tag the commit again as a version: `git tag v2.1.0` (or v2.1.0-beta.1)

**Or:** Build this tag with an explicit version: `dotnet pack -p:Version=2.1.0`

It cannot be switched off.

### DASDKVER007

**Release tag differs from `VersionPrefix`**

`DASDKVER007` (formerly `MSKITVER007`, `MSKIT_VER007`) (warning) — the tag's `MAJOR.MINOR.PATCH` differs from the `VersionPrefix` the repository declares.

**Fix:** Raise the prefix in Directory.Version.props after the release, so later builds sort above the tag: `<VersionPrefix>2.2.0</VersionPrefix>`

**Silence:** `<NoWarn>$(NoWarn);DASDKVER007</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKVER008

**Deferred version packed without a run number**

`DASDKVER008` (error) — its meaning follows the configuration of the copy.

With the variant `run-number`: **Deferred version packed without a run number**. Error: `DASDK_DeferredVersion` is true and the pack has no run number, so the version is only a placeholder ([Deferred versions](./versioning.md#deferred-versions)). **Fix:** Pass the CI run number to the pack step: `dotnet pack -p:DASDK_BuildNumber=42` **Or:** Pass an explicit version: -p:Version=1.2.3. **Or:** Set `<DASDK_DeferredVersion>false</DASDK_DeferredVersion>` in Directory.Build.props above the SDK import. It cannot be switched off.

With the variant `version-prefix`: **Deferred build packs another version than `VersionPrefix`**. Error: a copy with `deferred-version version-prefix`: a deferred build packs a version other than `VersionPrefix` (a `-p:Version`, a `<Version>`). **Fix:** Remove -p:Version from the build, or the <Version> line from the csproj or Directory.Build.props. **Or:** Build without the deferred switch (DASDK_DeferredVersion) It cannot be switched off.

### DASDKVER009

**A CI packs the developer machine's version**

`DASDKVER009` (error) — a pack with `CI=true` whose version is `9999.x`: a CI neither the GitHub nor the GitLab module knows, a tag `v9999.0.0`, or a `-p:Version`; published, it would sort above every release.

**Fix:** Pass the version to the pack step: `dotnet pack -c Release -p:Version=1.4.0`

**Or:** Give the SDK your CI's run: set `<DASDK_IsDevEnv>False</DASDK_IsDevEnv>` and <DASDK_BuildNumber> from the CI's variables in Directory.Build.props above the SDK import.

It cannot be switched off.

## References

Background: [reference checks](./build.md#reference-checks), [central package versions](./build.md#central-package-versions).

### DASDKDUP001

**`PackageVersion` repeats one the SDK provides**

`DASDKDUP001` (formerly `MSKITDUP001`, `MSKIT_DUP001`) (error) — `Directory.Packages.props` declares a `PackageVersion` the SDK already provides; it stops restore.

**Fix:** Remove those PackageVersion lines and pin another version with the named property in Directory.Build.props above the SDK import: `<DASDK_MicrosoftPackagesVersion>10.0.1</DASDK_MicrosoftPackagesVersion>`

**Or:** Turn the SDK's versions off: `<DASDK_ImplicitPackageVersions>False</DASDK_ImplicitPackageVersions>`

**Skip:** `<DASDK_SkipAudit_ImplicitPackageDuplicates>True</DASDK_SkipAudit_ImplicitPackageDuplicates>` in `Directory.Build.props` above the SDK import.

### DASDKPRE001

**Prerelease package on a stable branch**

`DASDKPRE001` (formerly `MSKITPRE001`, `MSKIT_PRE001`) (warning) — a stable-branch build references a prerelease version of a package whose id starts with `DASDK_PrereleasePackagePrefix`.

**Fix:** Set a stable version for each in Directory.Packages.props: `<PackageVersion Include="Acme.Core" Version="2.1.0" />` (or on the PackageReference)

**Or:** Make the check an error with `<WarningsAsErrors>$(WarningsAsErrors);DASDKPRE001</WarningsAsErrors>`

**Or:** Set `<DASDK_PrereleasePackagePrefix></DASDK_PrereleasePackagePrefix>` in Directory.Build.props to check no package.

**Silence:** `<NoWarn>$(NoWarn);DASDKPRE001</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKRES001

**Package reference is prohibited**

`DASDKRES001` (formerly `MSKITRES001`, `MSKIT_RES001`) (error) — a referenced package is banned by a `DASDK_RestrictPackageReference` item with `Type="Error"`.

**Fix:** Remove the `<PackageReference Include="<id>" />` line from the csproj, the csproj

**Or:** Allow this one reference on it: `<PackageReference Include="<id>" SkipGlobalRestriction="True" />` (DASDKRES005 then warns)

It cannot be switched off.

### DASDKRES005

**A banned package is allowed for one reference**

`DASDKRES005` (warning) — a package banned by a `DASDK_RestrictPackageReference` item is referenced with `SkipGlobalRestriction="True"`.

**Fix:** Replace the package, then remove the `<PackageReference Include="<id>" SkipGlobalRestriction="True" />` line from the csproj.

**Silence:** `<NoWarn>$(NoWarn);DASDKRES005</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKRES002

**Package reference is discouraged**

`DASDKRES002` (formerly `MSKITRES002`, `MSKIT_RES002`) (warning) — a referenced package is discouraged by a `DASDK_RestrictPackageReference` item with `Type="Warning"`.

**Fix:** Replace it in the csproj with the package the message names: `<PackageReference Include="Acme.Replacement" />`

**Or:** Keep this one reference and mark it: `<PackageReference Include="<id>" SkipGlobalRestriction="True" />`

**Silence:** `<NoWarn>$(NoWarn);DASDKRES002</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKRES003

**Project reference is not allowed**

`DASDKRES003` (formerly `MSKITRES003`, `MSKIT_RES003`) (error) — with `DASDK_RestrictProjectReferences=True` (or `DASDK_RestrictReferences=True`), a `ProjectReference` lacks `Allowed="True"`.

**Fix:** Add Allowed="True" to it in the csproj: `<ProjectReference Include="<id>" Allowed="True" />`

**Or:** Remove the reference.

**Or:** Drop the allow-list: `<DASDK_RestrictProjectReferences>False</DASDK_RestrictProjectReferences>`

It cannot be switched off.

### DASDKRES004

**Package reference is not allowed**

`DASDKRES004` (formerly `MSKITRES004`, `MSKIT_RES004`) (error) — with `DASDK_RestrictPackageReferences=True` (or `DASDK_RestrictReferences=True`), a `PackageReference` lacks `Allowed="True"`.

**Fix:** Add Allowed="True" to it in the csproj: `<PackageReference Include="<id>" Allowed="True" />`

**Or:** Remove the reference.

**Or:** Drop the allow-list: `<DASDK_RestrictPackageReferences>False</DASDK_RestrictPackageReferences>`

It cannot be switched off.

## Shared properties

Background: [target frameworks declared once](./build.md#target-frameworks-declared-once).

### DASDKSHARED006

**`TargetFramework` repeats the shared value**

`DASDKSHARED006` (formerly `MSKITSHARED006`, `MSKIT_SHARED006`) (error) — the csproj declares the same `TargetFramework` as `Directory.Build.props`.

**Fix:** Remove the <TargetFramework> line from the csproj

It cannot be switched off.

### DASDKSHARED007

**`TargetFrameworks` repeats the shared value**

`DASDKSHARED007` (formerly `MSKITSHARED007`, `MSKIT_SHARED007`) (error) — the csproj declares the same `TargetFrameworks` as `Directory.Build.props`.

**Fix:** Remove the <TargetFrameworks> line from the csproj

It cannot be switched off.

### DASDKSHARED008

**`TargetFramework` overrides the shared value**

`DASDKSHARED008` (formerly `MSKITSHARED008`, `MSKIT_SHARED008`) (warning) — the csproj overrides the shared `TargetFramework` with another value.

**Fix:** Remove the <TargetFramework> line from the csproj to use the shared value.

**Silence:** `<NoWarn>$(NoWarn);DASDKSHARED008</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKSHARED009

**`TargetFrameworks` overrides the shared value**

`DASDKSHARED009` (formerly `MSKITSHARED009`, `MSKIT_SHARED009`) (warning) — the csproj overrides the shared `TargetFrameworks` with another value.

**Fix:** Remove the <TargetFrameworks> line from the csproj to use the shared value.

**Silence:** `<NoWarn>$(NoWarn);DASDKSHARED009</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKSHARED010

**Both `TargetFramework` and `TargetFrameworks` are declared**

`DASDKSHARED010` (formerly `MSKITSHARED010`, `MSKIT_SHARED010`) (error) — the csproj declares both `TargetFramework` and `TargetFrameworks` (an empty `<TargetFramework></TargetFramework>` counts), and the .NET SDK then ignores `TargetFramework`.

**Fix:** Keep one in the csproj: `<TargetFrameworks>$(DASDK_TargetFrameworks_Proj)</TargetFrameworks>` for several targets, or `<TargetFramework>$(DASDK_TargetFramework_Proj)</TargetFramework>` for one.

It cannot be switched off.

### DASDKSHARED020

**`TreatWarningsAsErrors` differs from the shared value**

`DASDKSHARED020` (formerly `MSKITSHARED020`, `MSKIT_SHARED020`) (error) — on a developer machine, the csproj's final `TreatWarningsAsErrors` differs from the shared value.

**Fix:** Remove the <TreatWarningsAsErrors> line from the csproj or Directory.Build.targets.

**Skip:** `<DASDK_SkipAudit_TreatWarningsAsErrors>True</DASDK_SkipAudit_TreatWarningsAsErrors>` in `Directory.Build.props` above the SDK import.

## Protected values

A value the SDK sets for a reason, set by the repository instead: the repository's value wins, and the warning says what the SDK would have set. Background: [A value is wrong](../troubleshooting.md#a-value-is-wrong-fix-it-in-your-repository-first).

### DASDKOVR001

**The repository chooses the version strategy of a developer build**

`DASDKOVR001` (warning) — a developer build whose repository sets `DASDK_VersionStrategy` above the SDK import: the SDK would use `DevEnv` (`9999.0.0`), so a local build never looks like a release.

**Fix:** Keep it if the developer builds must carry real versions; else remove <DASDK_VersionStrategy> from Directory.Build.props and set it for CI only: `<DASDK_VersionStrategy Condition="'$(CI)'=='true'">SemVer</DASDK_VersionStrategy>`

**Silence:** `<NoWarn>$(NoWarn);DASDKOVR001</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKOVR002

**The repository makes a test project packable**

`DASDKOVR002` (warning) — a test project whose repository sets `IsPackable` above the SDK import: the SDK would make it not packable.

**Fix:** Remove <IsPackable> from Directory.Build.props, or set it in the projects that ship: `<IsPackable>True</IsPackable>`

**Silence:** `<NoWarn>$(NoWarn);DASDKOVR002</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKOVR003

**The repository makes a code-fix project packable**

`DASDKOVR003` (warning) — a Roslyn code-fix project whose repository sets `IsPackable` above the SDK import: the SDK packs a code fix inside its analyzer's package.

**Fix:** Remove <IsPackable> from Directory.Build.props; the analyzer's package carries the code fix.

**Silence:** `<NoWarn>$(NoWarn);DASDKOVR003</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKOVR004

**The repository sets `VersionPrefix` of a date-based version**

`DASDKOVR004` (warning) — `DASDK_VersionStrategy=DateBased` and the repository sets `VersionPrefix` above the SDK import: the SDK would use the build date.

**Fix:** Remove <VersionPrefix> from Directory.Build.props, or use another strategy: `<DASDK_VersionStrategy>SemVer</DASDK_VersionStrategy>`

**Silence:** `<NoWarn>$(NoWarn);DASDKOVR004</NoWarn>` in the csproj or `Directory.Build.props`.

## Modules

Background: [Choosing modules](./modules.md#choosing-modules).

### DASDKCORE007

**A part switch of an earlier release is set**

`DASDKCORE007` (error) — a `DASDK_Part_<Name>` switch of the releases before modules is set; the message names the module that replaced each part, or says it was removed.

**Fix:** Remove each where it is set (Directory.Build.props, a project file, a -p: argument or an environment variable); to turn a module off write `<DASDK_Module_EF>false</DASDK_Module_EF>` in Directory.Build.props above the SDK import.

It cannot be switched off.

## Local files

Background: [Local files and secrets](./local-files.md).

### DASDKCORE003

**Local files are in the old folder**

`DASDKCORE003` (error) — the repository keeps local-file templates in the folder of a release before 11.0 and has no `.msbuild/.local/`; it runs while `DASDK_Templates` has its default and the `Locals` module is on (the feature `Core.LegacyLocalFolders`), before any file is written.

**Fix:** Move the folder at the repository root: `git mv <value> <value>`

**Or:** Keep it and point the SDK at it in Directory.Build.props above the SDK import: `<DASDK_Templates><value></DASDK_Templates>`

It cannot be switched off.

### DASDKCORE006

**A retired folder is still there**

`DASDKCORE006` (error) — its meaning follows the configuration of the copy.

With the variant `retired`: **A retired folder is still there**. Error: a folder the SDK's configuration retires (`retired-folder`) is still at the repository root; only a generated copy reports it, under this code or the one its line gives, and the build stops before any file is written. **Fix:** Move its files at the repository root: `git mv {old} {new}` **Or:** Delete {old}/. It cannot be switched off.

With the variant `local`: **The repository folder has an earlier name**. Error: the repository has an earlier name of its own folder (`old-local-folder`) and not the new one. **Fix:** Move it at the repository root: `git mv {old} {new}` It cannot be switched off.

## Renamed names

A name set that this SDK does not read: its spelling in an earlier release, or a name the SDK's configuration retires. Background: [Renaming a repository](../how-tos/switching-company-modes.md#renaming-a-repository).

### DASDKCORE005

**A property is set under a name this SDK does not read**

`DASDKCORE005` (error) — a public property or item is set under a name this SDK does not read: its name from an earlier version, under a prefix the configuration retires (`retired-prefix`), or a name it retires one by one (`retired`); a copy can report a group under a code of its own. The check sees a property set in a project or an imported file, with `-p:` or as an environment variable, and an item declared in a project or an imported file.

**Fix:** Rename each to its new name where it is set (csproj, Directory.Build.props or .targets, a -p: argument or an environment variable) and keep its value: `<DASDK_Branch>main</DASDK_Branch>`

It cannot be switched off.

## Testing

Background: [Testing](./testing.md).

### DASDKTEST005

**xUnit v3 needs net8.0 or later**

`DASDKTEST005` (formerly `MSKITTEST005`, `MSKIT_TEST005`) (error) — an xUnit v3 test project targets a framework older than net8.0.

**Fix:** Set the target framework to net8.0 or later in the csproj: `<TargetFramework>net10.0</TargetFramework>`

**Or:** Set `<DASDK_TestingFramework>None</DASDK_TestingFramework>` in Directory.Build.props above the SDK import and reference a test framework yourself.

It cannot be switched off.

### DASDKTEST013

**`IsTestsProject` is set too late**

`DASDKTEST013` (formerly `MSKITTEST013`, `MSKIT_TEST013`) (error) — its meaning follows the configuration of the copy.

With the variant `read`: **`IsTestsProject` is set too late**. Error: `IsTestsProject` became `True` after the props phase, too late for the Microsoft.Testing.Platform wiring: set under a condition, in `Directory.Build.targets` or by another file. **Fix:** Declare it plainly in a PropertyGroup of the csproj, with no Condition: `<IsTestsProject>True</IsTestsProject>` **Or:** Import the endpoint at the top of the csproj: `<Import Project="<value>" />` **Or:** Rename the project to match DASDK_TestsProjectNameRegex (default: ends in .Tests) It cannot be switched off.

With the variant `refuse`: **`IsTestsProject` is set in the csproj**. Error: a copy with `tests-csproj-switch refuse`: a csproj sets `<IsTestsProject>` itself. **Fix:** Remove that line, and import the endpoint at the top of the csproj: `<Import Project="<value>" />` **Or:** Rename the project to match DASDK_TestsProjectNameRegex (default: ends in .Tests) It cannot be switched off.

### DASDKTEST014

**Test project is marked as a test helper library**

`DASDKTEST014` (formerly `MSKITTEST014`, `MSKIT_TEST014`) (error) — the name matches the test-project regex, but the project is marked as a test helper library.

**Fix:** Rename the csproj (and its folder), for example to Acme.TestsFixtures.csproj.

**Or:** Remove <IsTestsLibProject> from the csproj if it runs tests.

**Or:** Change <DASDK_TestsProjectNameRegex> in Directory.Build.props above the SDK import.

It cannot be switched off.

### DASDKTEST026

**The Testing module does not wire the testing framework**

`DASDKTEST026` (formerly `MSKITTEST026`, `MSKIT_TEST026`) (error) — `DASDK_TestingFramework` names a framework the Testing module does not wire.

**Fix:** Remove the setting, or reference your own framework with `<DASDK_TestingFramework>None</DASDK_TestingFramework>` in Directory.Build.props above the SDK import.

It cannot be switched off.

### DASDKTEST031

**`DASDK_TestsDir` does not exist**

`DASDKTEST031` (formerly `MSKITTEST031`, `MSKIT_TEST031`) (warning) — `DASDK_TestsDir` points at a folder that does not exist, so no `InternalsVisibleTo` is added for the test projects.

**Fix:** Point it at the folder of the test projects in Directory.Build.props: `<DASDK_TestsDir>$(MSBuildThisFileDirectory)tests</DASDK_TestsDir>`

**Or:** Set `<InternalsVisibleToAllTestsProjects>False</InternalsVisibleToAllTestsProjects>` in the csproj.

**Silence:** `<NoWarn>$(NoWarn);DASDKTEST031</NoWarn>` in the csproj or `Directory.Build.props`.

## Entity Framework

The errors the EF scripts print. Background: [EF](../how-tos/ef.md).

### DASDKEF001

**No EF init file**

`DASDKEF001` (error of the EF scripts) — the EF scripts find no init script: no `.msbuild/.init/*.ps1` above the current folder, no `ef-scripts-init.ps1` at the repository root, and no `-initFile`.

**Fix:** Create .msbuild/.init/ef-init.ps1 with: `$dbContextProj = 'src/App.Data/App.Data.csproj'; `$dbContext = 'AppDbContext'.

**Or:** Pass -initFile <path>.

It cannot be switched off.

### DASDKEF002

**An EF init script failed**

`DASDKEF002` (error of the EF scripts) — an init script of the EF scripts throws.

**Fix:** Correct that .ps1 at the line the error shows.

It cannot be switched off.

### DASDKEF003

**The EF init scripts set no DbContext**

`DASDKEF003` (error of the EF scripts) — after the init scripts, `$dbContextProj` or `$dbContext` is empty.

**Fix:** Set them in .msbuild/.init/ef-init.ps1: `$dbContextProj = 'src/App.Data/App.Data.csproj'; `$dbContext = 'AppDbContext'.

It cannot be switched off.

### DASDKEF004

**The DbContext project does not build**

`DASDKEF004` (error of the EF scripts) — `dotnet build` of `$dbContextProj` fails.

**Fix:** Fix the build errors; the scripts build with --no-restore, so restore first if packages are missing: `dotnet restore $dbContextProj`

It cannot be switched off.

### DASDKEF005

**The migration name is empty**

`DASDKEF005` (error of the EF scripts) — a script that needs a migration name got an empty one.

**Fix:** Pass one: `pwsh $PSCommandPath -migrationName AddOrders`

It cannot be switched off.

### DASDKEF006

**A dotnet ef command failed**

`DASDKEF006` (error of the EF scripts) — the `dotnet ef` command a script runs exits with an error.

**Fix:** Check the migration names against: `dotnet ef migrations list -p $dbContextProj`

It cannot be switched off.

### DASDKEF007

**The new migration file is not there**

`DASDKEF007` (error of the EF scripts) — after `dotnet ef migrations add`, no `*_<name>.cs` is under the DbContext project.

**Fix:** Run '`dotnet ef migrations add' again and read its output`; the file goes under the DbContext project: `dotnet ef migrations add $migrationName -p $dbContextProj`

It cannot be switched off.

### DASDKEF008

**The EF init files are in an old folder**

`DASDKEF008` (error of the EF scripts) — the repository keeps EF init scripts in the folder of an earlier release.

**Fix:** Move the folder at the repository root: `git mv $oldInitDir .msbuild/.init`

It cannot be switched off.

### DASDKEF009

**The `-initFile` does not exist**

`DASDKEF009` (error of the EF scripts) — `-initFile` names a file that is not there.

**Fix:** Pass the path of a .ps1 that sets `$dbContextProj and `$dbContext: -initFile ./ef-init.ps1.

**Or:** Leave -initFile out to use .msbuild/.init/*.ps1.

It cannot be switched off.

### DASDKEF010

**The `dotnet-ef` version cannot be told**

`DASDKEF010` (error of the EF scripts) — no init script sets `$efToolMajorVersion`, no `Directory.Build.props` has a `netN.0` target framework and no `global.json` has an `sdk.version`.

**Fix:** Set it in .msbuild/.init/ef-init.ps1: `$efToolMajorVersion = 10.

It cannot be switched off.

### DASDKEF011

**`dotnet-ef` does not install**

`DASDKEF011` (error of the EF scripts) — `dotnet tool update dotnet-ef` fails.

**Fix:** Check that the NuGet feed is reachable, or set a major that exists in .msbuild/.init/ef-init.ps1: `$efToolMajorVersion = 10.

It cannot be switched off.

## Catalog

The `Catalog` module (on by default, `DASDK_Module_Catalog`) gives every project the codes of this page as `DASDK_Diagnostic` items, from the same data: `Severity`, `Module`, `Title`, `HelpLink`, `Silence` and `Fix`. `dotnet msbuild -t:ListSdkDiagnostics` prints them; a copy can leave the module out (`module Catalog out`).
