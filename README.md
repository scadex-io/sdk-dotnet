# sdk

> Published at https://github.com/scadex-io/sdk-dotnet as a read-only mirror. Questions and bug reports are welcome in its issues; pull requests are not taken there.

The Scadex module contract: what a module for the gateway is built against.

| Project | Package | What |
| --- | --- | --- |
| `Scadex.Sdk/` | `Scadex.Sdk` | The module contract: tags, drivers, the wire format, licence grants |
| `Scadex.Sdk.AspNetCore/` | `Scadex.Sdk.AspNetCore` | The restricted endpoint contract for modules that serve API routes |

Both are versioned together by `ScadexSdkVersion` in `Directory.Build.props`. Its major.minor is what a module's `module.json`
`sdkVersion` is checked against: a module loads on a gateway with the same major and the same or a newer minor.

```bash
dotnet build Scadex.Sdk.slnx
dotnet pack Scadex.Sdk.slnx --configuration Release --output out     # a tag vX.Y.Z publishes the packages through CI
```

The gateway (`platform`) carries this repository as a git submodule at `sdk/` and builds against the source; the module repositories build
against the packages, or against `../../sdk` inside a gateway checkout.

## Test it on its own

```bash
dotnet test Scadex.Sdk.slnx        # tests/Scadex.Sdk.Tests and tests/Scadex.Sdk.AspNetCore.Tests: no gateway, no network
```

`tests/` holds the contract's own tests: the tag value and quality types and their JSON, the tag paths, the event wire format (field numbers and
the bytes on the wire), the driver contract and `ConnectionMeter`, the project layout, a guard that the records of the contract keep the
constructors an already built module was compiled with, and `MapStandardDriverEndpoints` called through a recording route builder. The test
projects are not packable: `dotnet pack Scadex.Sdk.slnx` still yields the two packages. How the gateway loads a module (the `sdkVersion` check,
the policies on a module's routes) is tested in the gateway's repository.

## Before this repository is made public

Its history was carved out of the gateway's repository. Read it for anything that is not meant to be public, and put real licence terms in
`LICENSE` (the text is a placeholder until the terms are chosen).

## Licence

Apache License 2.0: see `LICENSE` and `NOTICE`. Copyright 2026 scadex.io.
