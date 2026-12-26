# DragoAnt.Build.Sdk documentation

Build, version, test and pack .NET libraries with one shared MSBuild SDK. New here: start with the [quickstart](./quickstart.md).

## How-tos

| Page | Read it to |
| --- | --- |
| [Using the SDK in one repository](./how-tos/direct-use.md) | copy the complete minimal setup, with the release workflows |
| [Installing and updating the SDK](./how-tos/install-and-update.md) | move to another version, or try a local build of the kit |
| [Customizing the defaults](./how-tos/customizing.md) | change the owner, import your own files, override a default |
| [Analyzers and rule severities](./how-tos/analyzers.md) | switch on Microsoft's rules, set severities per level, bring an analyzer package |
| [Building Roslyn components](./how-tos/roslyn.md) | build analyzers, code fixes and source generators |
| [Running EF migrations from scripts](./how-tos/ef.md) | add, apply and script Entity Framework migrations |
| [Publishing a company SDK](./how-tos/company-sdk.md) | put your owner, icon and defaults on top of this SDK |
| [Generating your own copy of the SDK](./how-tos/generate-sdk.md) | generate the kit under your own names from one configuration file |
| [Switching between company modes](./how-tos/switching-company-modes.md) | rename a repository, and move it between a company SDK and a copy |
| [Migrating to the SDK](./how-tos/migrating-to-sdk.md) | leave the plain-files kit of 0.4.0 and earlier (`.mskit/` or `.toolkit/`) |
| [Migrating from MSBuild.Routine](./how-tos/migrating-from-msbuild-routine.md) | leave the older submodule |

## Concepts

| Page | Read it to |
| --- | --- |
| [SDK delivery](./concepts/sdk.md) | know how the SDK is found and pinned, and where the repository root is |
| [Company modes](./concepts/company-modes.md) | choose between a company SDK and a copy |

## Reference

| Page | Look up |
| --- | --- |
| [Modules](./reference/modules.md) | what each module does, its switch, and the load order |
| [Core: build defaults and checks](./reference/build.md) | language defaults, target-framework rules, reference checks |
| [Versioning](./reference/versioning.md) | how package versions are computed |
| [CI modules](./reference/ci.md) | what is read from GitHub Actions and GitLab CI |
| [Locals: local files and secrets](./reference/local-files.md) | where secrets and machine-only source files live |
| [Packaging defaults](./reference/packaging.md) | the nuget.org metadata the SDK sets |
| [Implicit package versions](./reference/implicit-packages.md) | package families: the test packages, Microsoft's, a company's own |
| [Package parity](./reference/parity.md) | a repository's own versions against the ones its packages ask for |
| [Testing defaults](./reference/testing.md) | test projects, assertions, mocking and coverage |
| [Contents of a company repository](./reference/company-repository.md) | the files and the CI of a copy |
| [Property reference](./reference/properties.md) | every property the kit sets or reads |
| [Code reference](./reference/codes.md) | every warning and error the kit reports |

## Troubleshooting

[Troubleshooting DragoAnt.Build.Sdk](./troubleshooting.md) lists symptoms with their cause and fix.

Contributing to the kit itself: [CONTRIBUTING.md](https://github.com/DragoAnt/MSBuildKit/blob/main/CONTRIBUTING.md).
