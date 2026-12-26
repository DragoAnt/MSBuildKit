# Code reference

Every warning and error of DragoAnt.Build.Sdk, one section per code, written by the SDK generator from the source of each message. A message is one line: what is wrong, `Fix:` the change to make, `Or:` the alternatives, how to silence it, and the URL of its section here (`DASDK_CodesHelpBaseUrl`).

| Family | Module | Codes |
| --- | --- | --- |
| [Teams](#teams) | Core | `TEAM001` |
| [Versioning](#versioning) | Core | `VER001`, `VER002`, `VER004`, `VER006`, `VER007`, `VER008`, `VER009`, `VER010`, `VER012` |
| [Company values](#company-values) | Core | `FIX001` |
| [Rules](#rules) | Core | `RULE001` |
| [Implicit packages](#implicit-packages) | ImplicitPackages | `DUP001`, `FAM001` |
| [Packages](#packages) | Packaging | `PACK001`, `PACK002`, `PACK003` |
| [References](#references) | Core | `PRE001`, `RES001`, `RES002`, `RES003`, `RES004` |
| [Shared properties](#shared-properties) | Core | `SHARED006`, `SHARED007`, `SHARED008`, `SHARED009`, `SHARED010`, `SHARED020` |
| [Protected values](#protected-values) | Core | `OVR001`, `OVR002`, `OVR003`, `OVR004` |
| [Package parity](#package-parity) | Parity | `PAR001`, `PAR002` |
| [Local files](#local-files) | Core | `CORE003` |
| [Testing](#testing) | Testing | `TEST005`, `TEST013`, `TEST014`, `TEST026`, `TEST031`, `TEST041`, `TEST042` |
| [Entity Framework](#entity-framework) | EF | `EF001`, `EF002`, `EF003`, `EF004`, `EF005`, `EF006`, `EF007`, `EF009`, `EF010`, `EF011` |
| [Roslyn](#roslyn) | Roslyn | `ROSLYN002`, `ROSLYN003` |
| [Company checks](#company-checks) | `company/` | `CORE005` |

## Teams

The files the SDK loads for one team of the company, by its name. Background: [Teams](../how-tos/customizing.md#teams).

### DASDKTEAM001

**`DASDK_Team` names no team of this SDK**

`DASDKTEAM001` (error) — `DASDK_Team` names a team without a file in the SDK's `company/teams/`, has a character other than letters, digits, `-`, `_` and `.`, or is set below the `Sdk.props` import, where it is read too late.

**Message:** DASDK_Team='&lt;value&gt;' loads no team of DragoAnt.Build.Sdk; its teams: &lt;id&gt;.

**Fix:** Name one of them in Directory.Build.props, above the Sdk.props import: `<DASDK_Team>one-of-them</DASDK_Team>`

**Or:** Delete &lt;DASDK_Team&gt;: a repository without a team gets the company's defaults.

It cannot be switched off.

## Versioning

Background: [Versioning](./versioning.md).

### DASDKVER001

**`Version` is declared in the project**

`DASDKVER001` (warning) — the csproj declares `<Version>` while a template strategy renders the version; the csproj's value wins, with no suffix.

**Message:** the csproj sets &lt;Version&gt;$(Version)&lt;/Version&gt;, which wins over the version DASDK_VersionStrategy='&lt;value&gt;' renders.

**Fix:** Remove that line from the csproj and declare the version in Directory.Version.props: `<VersionPrefix>1.2.0</VersionPrefix>`

**Or:** Set `<DASDK_VersionStrategy>Manual</DASDK_VersionStrategy>` in Directory.Build.props above the SDK import to set every version by hand.

**Silence:** `<NoWarn>$(NoWarn);DASDKVER001</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKVER002

**Version template has an unknown placeholder**

`DASDKVER002` (error) — a version template uses a placeholder the version engine does not know ([placeholders](./versioning.md#placeholders)).

**Message:** Unknown version placeholder(s) &lt;id&gt; in DASDK_VersionTemplate='&lt;value&gt;' or its Stable, Release or PullRequest variant.

**Fix:** Use only {prefix} {buildNumber} {pipelineId} {branchSlug} {branchTicket} {branchAspectSuffix} {buildDateUtcDash} {buildDateUtcDot} {versionTag} {releaseTag} {prNumber} {commitShaShort} where the template is set, usually Directory.Build.props: `<DASDK_VersionTemplate>{prefix}-ci.{buildNumber}</DASDK_VersionTemplate>`

It cannot be switched off.

### DASDKVER004

**`VersionTag` is empty**

`DASDKVER004` (error) — `DASDK_VersionStrategy=VersionTag` but `VersionTag` is empty.

**Message:** DASDK_VersionStrategy=VersionTag, but VersionTag is empty.

**Fix:** Pass the version to this build: `dotnet build -p:VersionTag=1.2.3`

**Or:** Set `<DASDK_VersionStrategy>ReleaseTag</DASDK_VersionStrategy>` in Directory.Build.props above the SDK import to take the version from the release tag.

It cannot be switched off.

### DASDKVER006

**Release tag is not SemVer 2.0**

`DASDKVER006` (error) — a tag build of a strategy with a release template whose tag, after removing a leading `v`, is not [SemVer 2.0](https://semver.org/) (`DASDK_ReleaseTagRegex`); it stops restore.

**Message:** Release tag '&lt;value&gt;' is not a SemVer 2.0 version.

**Fix:** Delete the tag and its release, and tag the commit again as a version: `git tag v2.1.0` (or v2.1.0-beta.1)

**Or:** Build this tag with an explicit version: `dotnet pack -p:Version=2.1.0`

It cannot be switched off.

### DASDKVER007

**Release tag differs from `VersionPrefix`**

`DASDKVER007` (warning) — the tag's `MAJOR.MINOR.PATCH` differs from the `VersionPrefix` the repository declares.

**Message:** Release tag '&lt;value&gt;' is version &lt;value&gt;, but Directory.Version.props declares VersionPrefix &lt;value&gt;.

**Fix:** Raise the prefix in Directory.Version.props after the release, so later builds sort above the tag: `<VersionPrefix>2.2.0</VersionPrefix>`

**Silence:** `<NoWarn>$(NoWarn);DASDKVER007</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKVER008

**Deferred version packed without a run number**

`DASDKVER008` (error) — `DASDK_DeferredVersion` is true and the pack has no run number, so the version is only a placeholder ([Deferred versions](./versioning.md#deferred-versions)).

**Message:** DASDK_DeferredVersion=true, but '&lt;project&gt;' is packed without a run number, so version &lt;value&gt; is a placeholder.

**Fix:** Pass the CI run number to the pack step: `dotnet pack -p:DASDK_BuildNumber=42`

**Or:** Pass an explicit version: -p:Version=1.2.3.

**Or:** Set `<DASDK_DeferredVersion>false</DASDK_DeferredVersion>` in Directory.Build.props above the SDK import.

It cannot be switched off.

### DASDKVER009

**A CI packs the developer machine's version**

`DASDKVER009` (error) — a pack with `CI=true` whose version is `9999.x`: a CI no module knows, a tag `v9999.0.0`, or a `-p:Version`; published, it would sort above every release.

**Message:** '&lt;project&gt;' is packed on a CI (CI=true) as &lt;value&gt;, the version of a developer machine, which is never published.

**Fix:** Pass the version to the pack step: `dotnet pack -c Release -p:Version=1.4.0`

**Or:** Give the SDK your CI's run: set `<DASDK_IsDevEnv>False</DASDK_IsDevEnv>` and &lt;DASDK_BuildNumber&gt; from the CI's variables in Directory.Build.props above the SDK import.

It cannot be switched off.

### DASDKVER010

**Deferred build packs another version than `VersionPrefix`**

`DASDKVER010` (error) — with `DASDK_DeferredVersionMode=version-prefix`, a deferred build packs a version other than `VersionPrefix` (a `-p:Version`, a `<Version>`).

**Message:** A deferred build packs VersionPrefix '&lt;value&gt;' for a later job to version, but '&lt;project&gt;' packs Version '&lt;value&gt;'.

**Fix:** Remove -p:Version from the build, or the &lt;Version&gt; line from the csproj or Directory.Build.props.

**Or:** Build without the deferred switch (DASDK_DeferredVersion)

It cannot be switched off.

### DASDKVER012

**`DASDK_VersionStrategy` names no strategy**

`DASDKVER012` (error) — `DASDK_VersionStrategy` is none of the [strategies](./versioning.md#other-strategies), on a developer machine too, whose version does not depend on it.

**Message:** DASDK_VersionStrategy='&lt;value&gt;' is no version strategy; the strategies: &lt;id&gt;.

**Fix:** Name one of them in Directory.Build.props, above the Sdk.props import: `<DASDK_VersionStrategy>SemVer</DASDK_VersionStrategy>`

It cannot be switched off.

## Company values

A value the company fixed for every repository. Background: [Company and team files](../how-tos/customizing.md#company-and-team-files).

### DASDKFIX001

**A fixed value of the company is set again**

`DASDKFIX001` (error) — the repository, its team, the csproj or a `-p:` sets a property `company/init.props` of the SDK sets without a condition; a variable of the environment does not count, the company's value stands.

**Message:** &lt;project&gt; sets &lt;id&gt;, which company/init.props of DragoAnt.Build.Sdk fixes for every repository.

**Fix:** Delete the line that sets it, in Directory.Build.props, the csproj or a file they import, or the -p: argument.

**Or:** To let repositories choose, make it a default in company/init.props of the SDK: `<Name Condition="'<value>'==''">value</Name>`

It cannot be switched off.

## Rules

Background: [Analyzers and rule severities](../how-tos/analyzers.md).

### DASDKRULE001

**`DASDK_MicrosoftRules` names no set of rules**

`DASDKRULE001` (error) — `DASDK_MicrosoftRules` is none of `off`, `recommended` and `all`.

**Message:** DASDK_MicrosoftRules='&lt;value&gt;' is no set of Microsoft's rules; the sets: off, recommended, all.

**Fix:** Name one of them in Directory.Build.props, above the Sdk.props import: `<DASDK_MicrosoftRules>recommended</DASDK_MicrosoftRules>`

It cannot be switched off.

## Implicit packages

Background: [implicit package versions](./implicit-packages.md).

### DASDKDUP001

**The repository pins a package the SDK gives a version**

`DASDKDUP001` (warning) — the repository declares a `PackageVersion`, in `Directory.Packages.props` or a file it imports, of a package the SDK gives a version too; the repository's version wins, and the message names both files.

**Message:** &lt;id&gt; pins &lt;id&gt;, and its versions win over those of &lt;id&gt; in the SDK.&lt;id&gt;

**Fix:** Delete the `<PackageVersion Include="..." Version="..." />` line of each to take the SDK's versions.

**Or:** Pin the family by the property in brackets, in Directory.Packages.props, or turn it off there with the value off.

**Or:** Turn the SDK's versions off: `<DASDK_ImplicitPackageVersions>False</DASDK_ImplicitPackageVersions>`

**Silence:** `<NoWarn>$(NoWarn);DASDKDUP001</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKFAM001

**A package has no version**

`DASDKFAM001` (error) — a project references a package of a [family](./implicit-packages.md) whose version property is not set, or `off`, and no version comes from anywhere else (a `Version`, a `VersionOverride`, a `PackageVersion` of the repository), or `DASDK_ImplicitPackageVersions` switches every family off; one error for all of them, before the restore, a warning in a design-time build.

**Message:** No version for &lt;id&gt;: the SDK takes each from the property in brackets, which is &lt;value&gt; (NuGet alone stops with NU1010).

**Fix:** Set each in Directory.Packages.props to the release you use: &lt;id&gt;&gt;1.2.3&lt;/&lt;id&gt;&gt;'-&gt;Distinct(), ' ')&lt;value&gt;.

**Or:** Pin a package alone there: `<PackageVersion Include="..." Version="1.2.3" />`

**Or:** Remove the reference.

It cannot be switched off.

## Packages

What a package needs before it is published; read when a project is packed. Background: [Packaging](./packaging.md).

### DASDKPACK001

**A package without an owner, an address or a team**

`DASDKPACK001` (error) — a project is packed on a CI, or anywhere but on a developer machine, without an owner (`ManufacturerName`, or `Authors` other than the project's name), without a repository or project URL (after Source Link ran; a [deferred build](./versioning.md#deferred-versions) may not know it), or, where the company sets `DASDK_TeamRequired` to `true`, without a team.

**Message:** &lt;project&gt; is packed without &lt;id&gt;.

**Fix:** Set above the Sdk.props import in Directory.Build.props: &lt;id&gt;.

It cannot be switched off.

### DASDKPACK002

**A package without a licence or a description**

`DASDKPACK002` (warning) — a project is packed anywhere but on a developer machine without what a public package shows: a licence (`PackageLicenseExpression` or `PackageLicenseFile`), a `Description` of its own; a company SDK can leave each out.

**Message:** &lt;project&gt; is packed without &lt;id&gt;.

**Fix:** Add it to the csproj: `<PackageLicenseExpression>MIT</PackageLicenseExpression>` or &lt;PackageLicenseFile&gt;, `<Description>What the package is for.</Description>`

**Silence:** `<NoWarn>$(NoWarn);DASDKPACK002</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKPACK003

**The package icon does not exist**

`DASDKPACK003` (error) — a project is packed and `PackageIconPath` names a file that is not there.

**Message:** &lt;project&gt; has PackageIconPath '&lt;value&gt;', and no such file exists, so the package would have no icon.

**Fix:** Correct the path where it is set, from $(MSBuildThisFileDirectory): `<PackageIconPath>$(MSBuildThisFileDirectory)icon.png</PackageIconPath>`

**Or:** Delete the line for a package without an icon.

It cannot be switched off.

## References

Background: [reference checks](./build.md#reference-checks).

### DASDKPRE001

**Prerelease package on a stable branch**

`DASDKPRE001` (warning) — a stable-branch build uses a prerelease version of a package whose id starts with `DASDK_PrereleasePackagePrefix`: one it references, or one the restore brought into the build.

**Message:** Stable branch '&lt;value&gt;' builds the csproj with prerelease packages: &lt;id&gt;.

**Fix:** Set a stable version for each in Directory.Packages.props: `<PackageVersion Include="Acme.Core" Version="2.1.0" />` (or on the PackageReference)

**Or:** Build the prerelease on a feature branch.

**Or:** Make the check an error with `<WarningsAsErrors>$(WarningsAsErrors);DASDKPRE001</WarningsAsErrors>`

**Silence:** `<NoWarn>$(NoWarn);DASDKPRE001</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKRES001

**Package reference is prohibited**

`DASDKRES001` (error) — a referenced package is banned by a `DASDK_RestrictPackageReference` item with `Type="Error"`; `DASDK_SkipErrors` on the one reference, or as a property, skips it.

**Message:** the csproj references '&lt;id&gt;', which is banned: &lt;id&gt;

**Fix:** Remove the `<PackageReference Include="<id>" />` line from the csproj.

**Or:** Allow this one reference: `<PackageReference Include="<id>" DASDK_SkipErrors="DASDKRES001" />`

**Skip:** `<DASDK_SkipErrors>$(DASDK_SkipErrors);DASDKRES001</DASDK_SkipErrors>` in the csproj or `Directory.Build.props`.

### DASDKRES002

**Package reference is discouraged**

`DASDKRES002` (warning) — a referenced package is discouraged by a `DASDK_RestrictPackageReference` item with `Type="Warning"`.

**Message:** the csproj references '&lt;id&gt;', which is discouraged: &lt;id&gt;

**Fix:** Replace the `<PackageReference Include="<id>" />` line in the csproj as the reason says.

**Or:** Keep this one reference: `<PackageReference Include="<id>" NoWarn="DASDKRES002" />`

**Silence:** `<NoWarn>$(NoWarn);DASDKRES002</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKRES003

**Project reference is not allowed**

`DASDKRES003` (error) — with `DASDK_RestrictProjectReferences=True` (or `DASDK_RestrictReferences=True`), a `ProjectReference` lacks `Allowed="True"`.

**Message:** ProjectReference '&lt;id&gt;' is not on the allow-list of the csproj (DASDK_RestrictProjectReferences or DASDK_RestrictReferences is True).

**Fix:** Add Allowed="True" to it in the csproj: `<ProjectReference Include="<id>" Allowed="True" />`

**Or:** Remove the reference.

**Or:** Drop the allow-list: `<DASDK_RestrictProjectReferences>False</DASDK_RestrictProjectReferences>`

It cannot be switched off.

### DASDKRES004

**Package reference is not allowed**

`DASDKRES004` (error) — with `DASDK_RestrictPackageReferences=True` (or `DASDK_RestrictReferences=True`), a `PackageReference` lacks `Allowed="True"`.

**Message:** PackageReference '&lt;id&gt;' is not on the allow-list of the csproj (DASDK_RestrictPackageReferences or DASDK_RestrictReferences is True).

**Fix:** Add Allowed="True" to it in the csproj: `<PackageReference Include="<id>" Allowed="True" />`

**Or:** Remove the reference.

**Or:** Drop the allow-list: `<DASDK_RestrictPackageReferences>False</DASDK_RestrictPackageReferences>`

It cannot be switched off.

## Shared properties

Background: [target frameworks declared once](./build.md#target-frameworks-declared-once).

### DASDKSHARED006

**`TargetFramework` repeats the shared value**

`DASDKSHARED006` (warning) — the csproj declares the same `TargetFramework` as `Directory.Build.props`.

**Message:** the csproj sets &lt;TargetFramework&gt;$(DASDK_TargetFramework_Proj)&lt;/TargetFramework&gt;, the value Directory.Build.props already sets.

**Fix:** Remove the &lt;TargetFramework&gt; line from the csproj.

**Silence:** `<NoWarn>$(NoWarn);DASDKSHARED006</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKSHARED007

**`TargetFrameworks` repeats the shared value**

`DASDKSHARED007` (warning) — the csproj declares the same `TargetFrameworks` as `Directory.Build.props`.

**Message:** the csproj sets &lt;TargetFrameworks&gt;$(DASDK_TargetFrameworks_Proj)&lt;/TargetFrameworks&gt;, the value Directory.Build.props already sets.

**Fix:** Remove the &lt;TargetFrameworks&gt; line from the csproj.

**Silence:** `<NoWarn>$(NoWarn);DASDKSHARED007</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKSHARED008

**`TargetFramework` overrides the shared value**

`DASDKSHARED008` (warning) — the csproj overrides the shared `TargetFramework` with another value, which wins; a Roslyn component's own framework does not count.

**Message:** the csproj targets '&lt;value&gt;' instead of the '&lt;value&gt;' Directory.Build.props sets, and its value wins.

**Fix:** Remove `<TargetFramework>$(DASDK_TargetFramework_Proj)</TargetFramework>` from the csproj.

**Or:** Keep it when this project must target it.

**Silence:** `<NoWarn>$(NoWarn);DASDKSHARED008</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKSHARED009

**`TargetFrameworks` overrides the shared value**

`DASDKSHARED009` (warning) — the csproj overrides the shared `TargetFrameworks` with another value, which wins; a Roslyn component's own framework does not count.

**Message:** the csproj targets '&lt;value&gt;' instead of the '&lt;value&gt;' Directory.Build.props sets, and its value wins.

**Fix:** Remove `<TargetFrameworks>$(DASDK_TargetFrameworks_Proj)</TargetFrameworks>` from the csproj.

**Or:** Keep it when this project must target it.

**Silence:** `<NoWarn>$(NoWarn);DASDKSHARED009</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKSHARED010

**Both `TargetFramework` and `TargetFrameworks` are declared**

`DASDKSHARED010` (error) — the csproj declares both `TargetFramework` and `TargetFrameworks` (an empty `<TargetFramework></TargetFramework>` counts), and the .NET SDK then ignores `TargetFramework`.

**Message:** the csproj sets both TargetFramework and TargetFrameworks, and the .NET SDK then ignores TargetFramework.

**Fix:** Keep one in the csproj: `<TargetFrameworks>$(DASDK_TargetFrameworks_Proj)</TargetFrameworks>` for several targets, or `<TargetFramework>$(DASDK_TargetFramework_Proj)</TargetFramework>` for one.

It cannot be switched off.

### DASDKSHARED020

**`TreatWarningsAsErrors` differs from the shared value**

`DASDKSHARED020` (warning) — on a developer machine, a project ends with another `TreatWarningsAsErrors` than the shared value, and its value wins; on a CI the pipeline passes it.

**Message:** the csproj ends with TreatWarningsAsErrors '&lt;value&gt;' instead of the shared '&lt;value&gt;', and its value wins.

**Fix:** Remove the &lt;TreatWarningsAsErrors&gt; line from the csproj or Directory.Build.targets.

**Or:** Keep it for a project that must differ.

**Silence:** `<NoWarn>$(NoWarn);DASDKSHARED020</NoWarn>` in the csproj or `Directory.Build.props`.

## Protected values

A value the SDK sets for a reason, set by the repository instead: the repository's value wins, and the warning says what the SDK would have set. Background: [A value is wrong](../troubleshooting.md#a-value-is-wrong-fix-it-in-your-repository-first).

### DASDKOVR001

**The repository sets the version of a developer build**

`DASDKOVR001` (warning) — a developer build whose repository sets `VersionPrefix` above the SDK import or in the csproj: the SDK would use `9999.0.0`, which no published package has.

**Message:** VersionPrefix '&lt;value&gt;', set above the SDK import or in the csproj, wins over 9999.0.0, the version of every developer build, so a local package of the csproj can meet a published one.

**Fix:** Move &lt;VersionPrefix&gt; from Directory.Build.props or the csproj to Directory.Version.props, which versions the CI builds only.

**Or:** Pass -p:Version=1.2.0 for one local build.

**Silence:** `<NoWarn>$(NoWarn);DASDKOVR001</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKOVR002

**A test project is packed**

`DASDKOVR002` (warning) — a test project's csproj sets `IsPackable` or `GeneratePackageOnBuild` to `true`: the SDK packs no test project, whatever `Directory.Build.props` says.

**Message:** Test project the csproj sets IsPackable '&lt;value&gt;' / GeneratePackageOnBuild '&lt;value&gt;', and its value wins; the SDK packs no test project, as a package of tests has no consumer.

**Fix:** Remove `<IsPackable>true</IsPackable>` (and GeneratePackageOnBuild) from the csproj.

**Or:** Move what consumers need into a helper library.

**Silence:** `<NoWarn>$(NoWarn);DASDKOVR002</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKOVR003

**A code-fix project is packed on its own**

`DASDKOVR003` (warning) — the csproj of a Roslyn code-fix project makes it packable below the kind's `Import`: the SDK packs a code fix inside its analyzer's package, whatever `Directory.Build.props` says.

**Message:** Code-fix project the csproj sets IsPackable '&lt;value&gt;', and its value wins; the analyzer's package carries the code fix already, so a second package publishes the same code.

**Fix:** Remove `<IsPackable>true</IsPackable>` from the csproj.

**Silence:** `<NoWarn>$(NoWarn);DASDKOVR003</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKOVR004

**The repository sets `VersionPrefix` of a date-based version**

`DASDKOVR004` (warning) — `DASDK_VersionStrategy=DateBased` and the repository sets `VersionPrefix` above the SDK import or in the csproj: the versions render from it, not from the build date.

**Message:** VersionPrefix '&lt;value&gt;', set above the SDK import or in the csproj, wins over the build date DASDK_VersionStrategy=DateBased versions the csproj with.

**Fix:** Remove &lt;VersionPrefix&gt; from Directory.Build.props or the csproj, or use another strategy: `<DASDK_VersionStrategy>SemVer</DASDK_VersionStrategy>`

**Silence:** `<NoWarn>$(NoWarn);DASDKOVR004</NoWarn>` in the csproj or `Directory.Build.props`.

## Package parity

A version the repository declares itself, against what the packages of its sources ask for. Background: [Package parity](./parity.md).

### DASDKPAR001

**A version differs from the one a source asks for**

`DASDKPAR001` (warning) — the repository declares an older or a newer version of a package than the first [source](./parity.md) that asks for it; a source with `Newer="ignore"`, as Microsoft's packages are, reports only an older one.

**Message:** &lt;value&gt; declares &lt;value&gt; &lt;value&gt;, &lt;value&gt; than the &lt;value&gt; &lt;value&gt; asks for.

**Fix:** &lt;value&gt;`<Package<value> Include="<value>" <value>="<value>" />` in &lt;value&gt;.

**Or:** &lt;value&gt;.

**Or:** Keep the version of this one package with NoWarn="DASDKPAR001" on its line.

**Silence:** `<NoWarn>$(NoWarn);DASDKPAR001</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKPAR002

**Two sources are out of parity**

`DASDKPAR002` (warning) — a later [source](./parity.md) asks for a higher version of a package the repository declares than the first one does; restore takes the higher one, so the fix is in the later source, not in the repository.

**Message:** &lt;value&gt; asks for &lt;value&gt; &lt;value&gt;, but &lt;value&gt; for &lt;value&gt;: &lt;value&gt; is out of parity with &lt;value&gt;, and restore takes the higher version (&lt;value&gt; declares &lt;value&gt;).

**Fix:** `<PackageVersion Include="<value>" Version="<value>" />` in the repository of &lt;value&gt;, then raise it here.

**Or:** Raise &lt;value&gt; to a version that asks for &lt;value&gt; &lt;value&gt;; until then &lt;value&gt; needs &lt;value&gt; or later.

**Or:** Accept it for this one package with NoWarn="DASDKPAR002" on its line.

**Silence:** `<NoWarn>$(NoWarn);DASDKPAR002</NoWarn>` in the csproj or `Directory.Build.props`.

## Local files

Background: [Local files and secrets](./local-files.md).

### DASDKCORE003

**Local files are in the old folder**

`DASDKCORE003` (error) — the repository keeps local-file templates in the folder of a release before 11.0 and has no `.msbuild/.local/`; it runs while `DASDK_Templates` has its default and the `Locals` module is on (the feature `Core.LegacyLocalFolders`), before any file is written.

**Message:** Local-file templates are in '&lt;value&gt;', but this SDK reads '&lt;value&gt;'.

**Fix:** Move the folder at the repository root: `git mv <value> <value>`

**Or:** Keep it and point the SDK at it in Directory.Build.props above the SDK import: `<DASDK_Templates><value></DASDK_Templates>`

It cannot be switched off.

## Testing

Background: [Testing](./testing.md).

### DASDKTEST005

**xUnit v3 needs net8.0 or later**

`DASDKTEST005` (error) — an xUnit v3 test project targets a framework older than net8.0.

**Message:** Test project '&lt;project&gt;' targets &lt;value&gt;, but xunit.v3 needs net8.0 or later.

**Fix:** Set the target framework to net8.0 or later in the csproj: `<TargetFramework>net10.0</TargetFramework>`

**Or:** Set `<DASDK_TestingFramework>None</DASDK_TestingFramework>` in Directory.Build.props above the SDK import and reference a test framework yourself.

It cannot be switched off.

### DASDKTEST013

**`IsTestsProject` is set too late**

`DASDKTEST013` (error) — `IsTestsProject` became `True` after the props phase, too late for the Microsoft.Testing.Platform wiring: set under a condition, in `Directory.Build.targets` or by another file.

**Message:** '&lt;project&gt;' became a test project too late for the test-platform wiring.

**Fix:** Declare it plainly in a PropertyGroup of the csproj, with no Condition: `<IsTestsProject>True</IsTestsProject>`

**Or:** Import the endpoint at the top of the csproj: `<Import Project="<value>" />`

**Or:** Rename the project to match DASDK_TestsProjectNameRegex (default: ends in .Tests)

It cannot be switched off.

### DASDKTEST014

**A test helper library has the name of a test project**

`DASDKTEST014` (warning) — the name matches the test-project regex, but the project is marked as a test helper library; the marking wins.

**Message:** the csproj is a test helper library, but its name matches the test-project pattern '&lt;value&gt;'; the helper marking wins.

**Fix:** Rename the csproj (and its folder), for example to Acme.TestsFixtures.csproj.

**Or:** Remove the marking from the csproj if it runs tests.

**Or:** Change &lt;DASDK_TestsProjectNameRegex&gt; in Directory.Build.props above the SDK import.

**Silence:** `<NoWarn>$(NoWarn);DASDKTEST014</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKTEST026

**The Testing module does not wire the testing framework**

`DASDKTEST026` (error) — `DASDK_TestingFramework` names a framework the Testing module does not wire.

**Message:** '&lt;project&gt;' sets DASDK_TestingFramework='&lt;value&gt;'; only xunit.v3 (the default) and None are valid.

**Fix:** Remove the setting, or reference your own framework with `<DASDK_TestingFramework>None</DASDK_TestingFramework>` in Directory.Build.props above the SDK import.

It cannot be switched off.

### DASDKTEST031

**`DASDK_TestsDir` does not exist**

`DASDKTEST031` (warning) — `DASDK_TestsDir` points at a folder that does not exist, so no `InternalsVisibleTo` is added for the test projects.

**Message:** DASDK_TestsDir='&lt;value&gt;' does not exist, so no InternalsVisibleTo is added for test projects.

**Fix:** Point it at the folder of the test projects in Directory.Build.props: `<DASDK_TestsDir>$(MSBuildThisFileDirectory)tests</DASDK_TestsDir>`

**Or:** Set `<InternalsVisibleToAllTestsProjects>False</InternalsVisibleToAllTestsProjects>` in the csproj.

**Silence:** `<NoWarn>$(NoWarn);DASDKTEST031</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKTEST041

**The csproj changes what runs the tests**

`DASDKTEST041` (warning) — a test project's csproj sets `OutputType` or `UseMicrosoftTestingPlatformRunner` to another value than Microsoft.Testing.Platform needs, and its value wins.

**Message:** Test project the csproj ends with OutputType '&lt;value&gt;' and UseMicrosoftTestingPlatformRunner '&lt;value&gt;', and its values win; Microsoft.Testing.Platform needs Exe and true to run the tests.

**Fix:** Remove `<OutputType>$(OutputType)</OutputType>` and UseMicrosoftTestingPlatformRunner from the csproj.

**Or:** Mark it a helper library if it runs no tests: `<Import Project="<value>" />`

**Silence:** `<NoWarn>$(NoWarn);DASDKTEST041</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKTEST042

**No package makes the test project runnable**

`DASDKTEST042` (error) — no restored package makes a test project a Microsoft.Testing.Platform application (`IsTestingPlatformApplication`), so it would build without tests; checked just before the compiler.

**Message:** Test project the csproj references no package that makes it a Microsoft.Testing.Platform application (IsTestingPlatformApplication is '&lt;value&gt;'), so it would build without tests or fail with CS5001.

**Fix:** Add `<PackageReference Include="<value>" />` to the csproj.

**Or:** Raise that package's version when it is referenced already.

**Or:** Mark the project a helper library if it runs no tests: `<Import Project="<value>" />`

It cannot be switched off.

## Entity Framework

The errors the EF scripts print. Background: [EF](../how-tos/ef.md).

### DASDKEF001

**No EF init file**

`DASDKEF001` (error of the EF scripts) — the EF scripts find no init script: no `.msbuild/.init/*.ps1` above the current folder, no `ef-scripts-init.ps1` at the repository root, and no `-initFile`.

**Message:** No EF init script under $searchRoot (.msbuild/.init/&#42;.ps1, or ef-scripts-init.ps1 at the repository root).

**Fix:** Create .msbuild/.init/ef-init.ps1 with: `$dbContextProj = 'src/App.Data/App.Data.csproj'; `$dbContext = 'AppDbContext'.

**Or:** Pass -initFile &lt;path&gt;.

It cannot be switched off.

### DASDKEF002

**An EF init script failed**

`DASDKEF002` (error of the EF scripts) — an init script of the EF scripts throws.

**Message:** The EF init file $file failed: $_

**Fix:** Correct that .ps1 at the line the error shows.

It cannot be switched off.

### DASDKEF003

**The EF init scripts set no DbContext**

`DASDKEF003` (error of the EF scripts) — after the init scripts, `$dbContextProj` or `$dbContext` is empty.

**Message:** No `$$($missing -join ' or `$') after the init files $($initFiles -join ', ') under $searchRoot.

**Fix:** Set them in .msbuild/.init/ef-init.ps1: `$dbContextProj = 'src/App.Data/App.Data.csproj'; `$dbContext = 'AppDbContext'.

It cannot be switched off.

### DASDKEF004

**The DbContext project does not build**

`DASDKEF004` (error of the EF scripts) — `dotnet build` of `$dbContextProj` fails.

**Message:** Building $dbContextProj failed (errors above).

**Fix:** Fix the build errors; the scripts build with --no-restore, so restore first if packages are missing: `dotnet restore $dbContextProj`

It cannot be switched off.

### DASDKEF005

**The migration name is empty**

`DASDKEF005` (error of the EF scripts) — a script that needs a migration name got an empty one.

**Message:** The migration name is empty.

**Fix:** Pass one: `pwsh $PSCommandPath -migrationName AddOrders`

It cannot be switched off.

### DASDKEF006

**A dotnet ef command failed**

`DASDKEF006` (error of the EF scripts) — the `dotnet ef` command a script runs exits with an error.

**Message:** '$efCommand' failed with exit code $code (output above).

**Fix:** Correct the error it reports and run the script again; the migrations it knows: `dotnet ef migrations list -p $dbContextProj`

It cannot be switched off.

### DASDKEF007

**The new migration file is not there**

`DASDKEF007` (error of the EF scripts) — after `dotnet ef migrations add`, no `*_<name>.cs` is under the DbContext project.

**Message:** No migration file &#42;_$migrationName.cs under ${projectDir}.

**Fix:** Run '`dotnet ef migrations add' again and read its output`; the file goes under the DbContext project: `dotnet ef migrations add $migrationName -p $dbContextProj`

**Or:** Pass -removeEmptyMigration `$False when the project writes its migrations elsewhere.

It cannot be switched off.

### DASDKEF009

**The `-initFile` does not exist**

`DASDKEF009` (error of the EF scripts) — `-initFile` names a file that is not there.

**Message:** -initFile $initFile does not exist.

**Fix:** Pass the path of a .ps1 that sets `$dbContextProj and `$dbContext: -initFile ./ef-init.ps1.

**Or:** Leave -initFile out to use .msbuild/.init/&#42;.ps1.

It cannot be switched off.

### DASDKEF010

**The `dotnet-ef` version cannot be told**

`DASDKEF010` (error of the EF scripts) — no init script sets `$efToolMajorVersion`, no `Directory.Build.props` has a `netN.0` target framework and no `global.json` has an `sdk.version`.

**Message:** Cannot tell which dotnet-ef major to use under $searchRoot.

**Fix:** Set it in .msbuild/.init/ef-init.ps1: `$efToolMajorVersion = 10.

It cannot be switched off.

### DASDKEF011

**`dotnet-ef` does not install**

`DASDKEF011` (error of the EF scripts) — `dotnet tool update dotnet-ef` fails.

**Message:** Installing dotnet-ef $efToolMajorVersion.&#42; failed (output above).

**Fix:** Check that the NuGet feed is reachable, or set a major that exists in .msbuild/.init/ef-init.ps1: `$efToolMajorVersion = 10.

It cannot be switched off.

## Roslyn

What a Roslyn kind sets, changed in the csproj below its `Import`. Background: [Roslyn](../how-tos/roslyn.md).

### DASDKROSLYN002

**A Roslyn component targets another framework**

`DASDKROSLYN002` (warning) — the csproj of an analyzer, code fix or source generator targets another framework than `netstandard2.0`, and its value wins.

**Message:** Roslyn project the csproj targets '&lt;value&gt;&lt;value&gt;', and its value wins; every compiler and IDE loads analyzers and generators from netstandard2.0.

**Fix:** Remove the &lt;TargetFramework&gt; or &lt;TargetFrameworks&gt; line below the kind's Import in the csproj.

**Or:** Drop the kind's Import if the project is no analyzer or generator.

**Silence:** `<NoWarn>$(NoWarn);DASDKROSLYN002</NoWarn>` in the csproj or `Directory.Build.props`.

### DASDKROSLYN003

**A Roslyn component is packed another way**

`DASDKROSLYN003` (warning) — the project ends with another `IncludeBuildOutput`, `DevelopmentDependency` or `IsRoslynComponent` than the kind sets, and its value wins.

**Message:** Roslyn project the csproj ends with IncludeBuildOutput '&lt;value&gt;', DevelopmentDependency '&lt;value&gt;', IsRoslynComponent '&lt;value&gt;', and its values win; the SDK sets False, True, True, so the dll ships in analyzers/dotnet/cs and never as a dependency of the consumer.

**Fix:** Remove the lines that set them from the csproj, e.g. `<IncludeBuildOutput>$(IncludeBuildOutput)</IncludeBuildOutput>`

**Silence:** `<NoWarn>$(NoWarn);DASDKROSLYN003</NoWarn>` in the csproj or `Directory.Build.props`.

## Company checks

The checks of `company/`, from the message and the comment above each.

### DASDKCORE005

<a id="DASDKCORE005"></a>`DASDKCORE005` (error) — a property or item is set under a name of a release before 11.0.0, which the SDK no longer reads. The check sees a property set in a project file, an imported file, a `-p:` argument or an environment variable.

**Message:** Names of releases before 11.0.0 are set and ignored: &lt;id&gt;.

**Fix:** Change each where it is set (csproj, Directory.Build.props or .targets, a -p: argument or an environment variable); dnx DragoAnt.Build.Sdk.Tool migrate . does it.

It cannot be switched off.

**Defined in:** `company/init.targets`
