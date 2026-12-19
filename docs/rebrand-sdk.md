# Your own copy of the SDK

Some organisations cannot build on a third-party SDK package: every package their builds load must be their own. `tools/rebrand-sdk.sh` writes an independent copy of the kit's SDK package project under names you choose (package id, part folders, property and code prefixes, owner) that you pack, publish and maintain yourself. A [company SDK](./company-sdk.md) is the other route: a thin package of yours that sets your defaults and imports this one.

## Which route

| | Company SDK | Your own copy |
| --- | --- | --- |
| What you publish | a few lines of your defaults | the whole kit under your names |
| What your builds load | your package and this one | your package only |
| A fix in the kit | change one version and republish | regenerate from the new release, review the diff, republish |
| Names in builds | `DASDK_*` properties, `DASDK*` codes | your prefixes, or the kit's if you keep them |

**Keep the prefixes.** A copy that keeps `DASDK_` and `DASDK` (no `--property-prefix`, no `--code-prefix`) needs no rename in any repository, now or when you switch back, and this documentation stays yours. Which mode to choose, and the steps to switch either way: [Company modes](./company-modes.md).

**The trade-off:** a copy is yours to carry. It receives no fix until you regenerate it from a later release, and a change you make to the generated files is lost on the next regeneration unless it lives in `local/` (below). Pick the company SDK unless the third-party package itself is the problem.

## Generating

Run the script of a kit checkout at the release you want, for example a tag:

```sh
git clone https://github.com/DragoAnt/MSBuildKit.git kit && git -C kit checkout v11.0.0
sh kit/tools/rebrand-sdk.sh --out contoso-build-sdk \
  --package-id Contoso.Build.Sdk --prefix Contoso.Build \
  --manufacturer Contoso --full-manufacturer "Contoso Ltd" \
  --help-url https://build.contoso.example/codes.md \
  --without Vcs.GitHub --icon contoso.png
sh contoso-build-sdk/gen/pack.sh 1.0.0 contoso-build-sdk/dist
```

| Argument | What it replaces |
| --- | --- |
| `--out <dir>` (required) | the folder of your package project; the script writes `<dir>/gen/` and creates `<dir>/local/local.props` |
| `--package-id <Id>` (required) | the package id `DragoAnt.MSBuildKit.Sdk` |
| `--prefix <Prefix>` (required) | the part-folder prefix `DragoAnt.MSBuildKit`: `Contoso.Build.Core`, `Contoso.Build.Packaging`, … Its first segment, `Contoso.`, becomes the default prerelease-check prefix (`DASDK_PrereleasePackagePrefix`) |
| `--manufacturer`, `--full-manufacturer` (required) | the owner-layer defaults `ManufacturerName` and `FullManufacturerName`, which give `Authors`, `Company` and `Copyright` ([owner layer](./customizing.md#the-owner-layer)) |
| `--property-prefix <Name_>` | the property prefix `DASDK_` (and `DASDK` inside target names); default: kept, which is the simple choice. A new prefix ends with `_` and must not contain `DASDK` or the prefix before 11.0.0, `MSKit_`. Independent of `--code-prefix`: either can change alone |
| `--code-prefix <CODE>` | the code prefix `DASDK` (with `CTB`: `CTBPKG001`, `CTBCORE002`, and the `#ctbpkg001` help anchors); default: kept. Independent of `--property-prefix`; must not contain `DASDK` or `MSKIT` |
| `--help-url <url>` | the code reference the help links point at (`DASDK_CodesHelpBaseUrl`); default: none, so a link is only `#<code>` until you set the property |
| `--without <Part>` | leaves a part out (repeat it for more); a part that another part requires, `Core` and `Trunk` are refused |
| `--icon <file.png>` | the default package icon; default: the kit's |
| `--omit-notice` | leaves the licence notice out ([The licence](#the-licence)) |
| `--force` | regenerates `gen/` even where you changed it |

Every other mention of the kit's owner name becomes the first segment of `--prefix`. Names are letters, digits, `_` and `.`; owner names add spaces and `. , ( ) -`; a new name must not contain an old one.

## What cannot be renamed

The script fails with exit code 2, names the file and line, and writes nothing, when the output would still carry the kit's names:

- **a link to the kit's own project** (a URL with the owner name in it) other than the code reference, which `--help-url` replaces: renaming it would point the link at a project that does not exist;
- **a remaining `MSBuildKit`, owner name or replaced prefix** in any case, in a file name or a file's content, the icon's bytes included; the prefix before 11.0.0, `MSKit_`, appears only in the Core part's `renamed.properties.targets`, which reports it as [`DASDKCORE005`](./reference/codes.md#dasdkcore005) under the copy's names. With a prefix of your own, the same file also stops a build that sets a public property under the kit's prefix and names your spelling, for example `NWBCORE005: Set under names this SDK does not read, renamed in an earlier version or used by the SDK it was made from: DASDK_Part_EF is now NWB_Part_EF.`; it writes the kit's prefix with a character reference (`&#68;ASDK_`), so the copy holds it nowhere;
- **the literal folder name `.mskit/`**, which a rename would turn into a folder no repository ever had ([Folder names that stay](#folder-names-that-stay)).

A release of the kit that adds such a mention needs a newer script; the failure is the signal. One file keeps the owner's name on purpose: the licence notice (below).

## Folder names that stay

Before 11.0 the local-file templates lived in `.toolkit/.local/` or `.mskit/.local/`, and a repository that still has one of them fails with [`DASDKCORE003`](./reference/codes.md#dasdkcore003) until they move. These names are folders on disk, not the kit's brand, so every copy keeps them as they are: a copy with `--code-prefix CTB` still looks for `.mskit/.local/`, never for a `.ctb/.local/` that no repository ever had, and names the folder it found in its `CTBCORE003`.

The kit puts the second name together from two pieces when a project loads (in the Core part's `core.locals.props`), so the copy holds the old name nowhere and the check above stays strict for everything else.

The copy keeps this check because an organisation that generates one has often used this kit before. If your repositories kept templates in a folder of another toolkit, add a check of your own for it in `local/before.targets`: it is imported before the kit's targets, so its `InitialTargets` run before any `Locals` part writes a file.

## Output and regeneration

```text
contoso-build-sdk/
  gen/                      rewritten on every run
    Contoso.Build.Sdk.csproj
    pack.sh
    README.md
    REBRAND.json
    THIRD-PARTY-NOTICES.txt
    Sdk/Sdk.props, Sdk/Sdk.targets, Sdk/kit.parts, Sdk/msbuild/**, Sdk/res/**
    .manifest
  local/                    yours
    local.props             created once
    after.props, before.targets, after.targets   optional
```

- **`gen/` belongs to the script.** Every run replaces it whole. `gen/.manifest` holds the SHA-256 of every file the last run wrote; if a file there was changed, added or removed since, the run lists each one, writes nothing and exits with 3. Move the change to `local/`, or pass `--force` to discard it. `gen/bin/` and `gen/obj/` are ignored.
- **`local/` belongs to you.** The script creates `local/local.props` when it is missing and never touches the folder otherwise. The package carries it as `Sdk/local/`, and `Sdk/Sdk.props` imports `local.props` before the kit, so a value set there with a condition is a default your repositories can still override, as in a [company SDK](./company-sdk.md#sdksdkprops). Parts of your own go in folders next to it, imported from it.
- **Package settings of your own** go into `local/package.props`, which the generated project imports, and a readme of your own into `local/README.md`, which replaces the generated one in the package.

### Your hooks around the kit

Four file names in `local/` are the organisation's hooks. Each is imported when it exists; there is nothing to switch on:

| File | Imported |
| --- | --- |
| `local/local.props` | by `Sdk/Sdk.props`, before the kit's props |
| `local/after.props` | by `Sdk/Sdk.props`, after the kit's props |
| `local/before.targets` | by `Sdk/Sdk.targets`, before the kit's targets, so ahead of the packaging and test parts |
| `local/after.targets` | by `Sdk/Sdk.targets`, after the kit's targets |

They do not use the kit's public hooks, `DASDK_BeforeInitProps`, `DASDK_AfterInitProps`, `DASDK_BeforeInitTargets` and `DASDK_AfterInitTargets` (under your property prefix in the copy): those stay free for the repositories that use your SDK. Setting one of them from `local/` would take it from those repositories, and a repository that set it itself would silently switch your file off. With both in use, a build imports, in each phase:

1. your `local/local.props` (props) or `local/before.targets` (targets);
2. the repository's before hook;
3. the kit;
4. the repository's after hook;
5. your `local/after.props` or `local/after.targets`.

Your files enclose the repository's hooks. The repository still has the last word: whatever its `Directory.Build.props` and `Directory.Build.targets` hold after the import line comes after all of it.

Fixed file names were chosen over generated stub files or properties: a file that exists is wired, one that does not costs nothing, and there is no property for anyone to overwrite.

### Everything else

Anything else in `--out`, such as `.git` or your CI files, is never read or written.

## Taking a new release

The output is deterministic: the same release and arguments give byte-identical files, with no dates in them. So a regeneration shows exactly what a release changed:

1. Keep `--out` in a repository of yours and commit it.
2. Check out the new release in the kit clone.
3. Run its `tools/rebrand-sdk.sh` with the arguments in `gen/REBRAND.json` (`command` holds them, with the output folder and icon path as placeholders; `iconSha256` identifies the icon).
4. Review `git diff -- gen/` against the [changelog](../CHANGELOG.md), build one of your repositories against a locally packed copy ([Testing a local build](./sdk.md#testing-a-local-build)), then commit, pack with `gen/pack.sh <version>` and publish.

`gen/REBRAND.json` records what the copy came from: the kit commit, `git describe` of it, whether that checkout had uncommitted changes to the kit, and every argument.

## The licence

The kit is under the [MIT licence](../LICENSE). It permits using, copying, modifying, merging, publishing, distributing, sublicensing and selling copies, renamed ones included, on one condition: "The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software." The licence asks nothing else: no attribution in names, documentation or builds. The software comes "as is", without warranty.

So the copy keeps that notice: `gen/THIRD-PARTY-NOTICES.txt` is the kit's `LICENSE`, unchanged, and the generated project packs it at the package root. It is the one file that names the kit's copyright holder. Keep it in the package and in any other copy you distribute; your own licence terms for your changes go beside it, for example in `local/package.props`.

### Leaving the notice out

`--omit-notice` takes no value. With it:

- `gen/THIRD-PARTY-NOTICES.txt` is not written, and neither the project nor the readme names it, so the package carries no notice;
- no file is exempt from the name check: no file name or content may hold the project or owner name; the old property and code prefixes remain only if you kept them;
- `gen/REBRAND.json` records `"notice": { "omitted": true }`, and its `command` repeats `--omit-notice`, so a regeneration keeps it.

The MIT licence requires the notice in every copy unless the copyright holder has granted otherwise, and the script cannot check whether that is so. The generated project still declares `PackageLicenseExpression` MIT; set your own licence in `local/package.props`.
