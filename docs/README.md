# DragoAnt.Build.Sdk documentation

Read in this order; each page stands on its own, so jump to the one you need.

| # | Page | Read it to |
| --- | --- | --- |
| | [Use the SDK as it is](./direct-use.md) | one repository, three files: the complete minimal setup, the author properties and the module switches |
| 1 | [Getting started](./getting-started.md) | install the kit, build, test and pack a first library |
| 2 | [SDK delivery](./sdk.md) | know how the SDK is found, pinned and updated, and where the repository root is |
| 3 | [Install and update](./install-and-update.md) | move to another version, switch modules on and off, try a local build |
| 4 | [Modules](./modules.md) | see what each module and feature does, switch modules on and off, and the order they load in |
| 5 | [Core: build defaults and checks](./build.md) | know the language defaults, the owner layer, target-framework rules and reference audits |
| 6 | [Versioning](./versioning.md) | control how package versions are computed |
| 7 | [CI modules](./ci.md) | read the version and repository metadata from GitHub Actions or GitLab CI |
| 8 | [Locals: local files and secrets](./local-files.md) | keep secrets and machine-only source files out of the repository |
| 9 | [Packaging](./packaging.md) | understand the nuget.org defaults and the packaging features |
| 10 | [Implicit packages](./implicit-packages.md) | let the kit pin Microsoft packages and your own package families |
| 11 | [Testing](./testing.md) | set up test projects, assertions, mocking and coverage |
| 12 | [Roslyn components](./roslyn.md) | build analyzers, code fixes and source generators |
| 13 | [EF migrations](./ef.md) | run Entity Framework migrations from scripts |
| 14 | [Customizing](./customizing.md) | change the owner, import your own files, override a default |
| 15 | [Company SDK](./company-sdk.md) | publish your own SDK with your owner, icon and defaults on top of this one |
| 16 | [Your own copy of the SDK](./generate-sdk.md) | generate the kit under your own names from one configuration file, and read the upgrade report; pack, verify and document it |
|    | [What a company repository contains](./company-repository.md) | lay out the repository of your copy and its CI for GitLab or GitHub |
| 17 | [Company modes](./company-modes.md) | choose between a company SDK and a copy, rename a repository, and switch between the two |
| 18 | [Troubleshooting](./troubleshooting.md) | fix a failing build or update |
| 19 | [Code reference](./reference/codes.md) | look up any warning or error the kit reports |
| 20 | [Property reference](./reference/properties.md) | look up any property the kit sets or reads |
| 21 | [Migrating to the SDK](./migrating-to-sdk.md) | move a repository from the plain-files kit of 0.4.0 and earlier (`.mskit/` or `.toolkit/`) to the SDK |
| 22 | [Migrating from MSBuild.Routine](./migrating-from-msbuild-routine.md) | move a repository off the older submodule |

Contributing to the kit itself: [CONTRIBUTING.md](../CONTRIBUTING.md).
