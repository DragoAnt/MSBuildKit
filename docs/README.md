# MSBuildKit documentation

Read in this order; each page stands on its own, so jump to the one you need.

| # | Page | Read it to |
| --- | --- | --- |
| 1 | [Getting started](./getting-started.md) | install the kit, build, test and pack a first library |
| 2 | [SDK delivery](./sdk.md) | know how the SDK is found, pinned and updated, and where the repository root is |
| 3 | [Install and update](./install-and-update.md) | move to another version, switch parts on and off, try a local build |
| 4 | [Parts](./parts.md) | see what each part does, switch parts on and off, and the order they load in |
| 5 | [Build defaults and checks](./build.md) | know the language defaults, the owner layer, CI detection, target-framework rules and reference audits |
| 6 | [Versioning](./versioning.md) | control how package versions are computed |
| 7 | [Local files and secrets](./local-files.md) | keep secrets and machine-only source files out of the repository |
| 8 | [Optional parts](./optional-parts.md) | debug a dependency from source, list a project's packages, run Entity Framework migrations |
| 9 | [Packaging](./packaging.md) | understand the nuget.org defaults and the `DASDKPKG` checks |
| 10 | [Package readme](./package-readme.md) | generate every package's readme from the repository README |
| 11 | [Testing](./testing.md) | set up test projects, assertions, mocking and coverage |
| 12 | [Roslyn components](./roslyn.md) | build analyzers, code fixes and source generators |
| 13 | [Customizing](./customizing.md) | change the owner, import your own files, override a default |
| 14 | [Company SDK](./company-sdk.md) | publish your own SDK with your owner, icon and defaults on top of this one |
| 15 | [Your own copy of the SDK](./rebrand-sdk.md) | publish the kit under your own names when your builds cannot load a third-party SDK |
| 16 | [Company modes](./company-modes.md) | choose between a company SDK and a copy, rename a repository, and switch between the two |
| 17 | [Troubleshooting](./troubleshooting.md) | fix a failing build or update |
| 18 | [Code reference](./reference/codes.md) | look up any warning or error the kit reports |
| 19 | [Property reference](./reference/properties.md) | look up any property the kit sets or reads |
| 20 | [Diagnostic catalog](./reference/diagnostic-catalog.md) | read the kit's codes from a tool, or add your own to the catalog |
| 21 | [Migrating to the SDK](./migrating-to-sdk.md) | move a repository from the plain-files kit of 0.4.0 and earlier (`.mskit/` or `.toolkit/`) to the SDK |
| 22 | [Migrating from MSBuild.Routine](./migrating-from-msbuild-routine.md) | move a repository off the older submodule |

Contributing to the kit itself: [CONTRIBUTING.md](../CONTRIBUTING.md).
