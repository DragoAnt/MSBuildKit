# Company modes

**Choose the extension mode:** a [company SDK](../how-tos/company-sdk.md) of a few lines that sets your defaults and imports `DragoAnt.Build.Sdk`, while your repositories keep the `DASDK_` properties and `DASDK` codes. It is the least to maintain and gets every fix by a version bump. Generate [your own copy](../how-tos/generate-sdk.md) only when your organisation must not depend on this package at all; a copy always has prefixes of its own, so switching renames the names in every repository.

## What each mode asks of you

| | Extension mode (default) | Your own copy |
| --- | --- | --- |
| You publish | a company SDK: your defaults and two imports | the kit under your package id, from `da-sdk generate` and one `sdk.yml` |
| Your builds load | your SDK and `DragoAnt.Build.Sdk` | your copy only |
| You maintain | your defaults; the kit version you import | `sdk.yml` and `company/`; regenerate from each kit release |
| A kit fix reaches you | bump the version your SDK imports and republish | regenerate from the release that has it, read the diff, republish ([Regenerating](../how-tos/generate-sdk.md#regenerating)) |
| Property and code prefixes | the kit's: `DASDK_`, `DASDK` | yours (`property-prefix`, `code-prefix`) |
| Docs and help links | this documentation | your own, at `help-url` |

Your defaults are the same file in both modes: what a company SDK sets in `Sdk/Sdk.props` is `company/before-sdk.props` of the copy, and vice versa.

**The trade-off:** a copy is yours to carry. It receives no fix until you regenerate it from a later release.

## Next steps

- [Publishing a company SDK](../how-tos/company-sdk.md): the extension mode.
- [Generating your own copy of the SDK](../how-tos/generate-sdk.md): the copy.
- [Switching between company modes](../how-tos/switching-company-modes.md): move a repository from one to the other.
