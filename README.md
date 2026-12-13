# SADR Scale SDK

Official integration library for SADR PLUS and T-PLUS retail scales.

**Developer Edition 1.0.0 — Release Candidate, 2026-12-13. Not yet published or approved for production.**

Developer: **Behzad Erfanian** · SADR Group

## Start here

- [Developer guide (Persian)](Documentation/DeveloperEdition_FA.md) — supported API, integration, sales/returns, diagnostics and migration.
- [Hardware acceptance checklist (Persian)](Documentation/Acceptance_RC_FA.md) — remaining release tests.
- [Changelog](CHANGELOG.md) — current candidate changes.

Windows / C# / .NET Framework 4.8. Reference only `SadrScaleSDK.dll`; the protected companion `SadrCommunicationDiagnostics.dll` must accompany it at runtime. Do not combine with the internal engine or previous integration DLLs. No SADR application, service or SQL database is required. PLUS and T-PLUS only; hotkey mapping is T-PLUS specific.

One `SadrScaleManager` per listening endpoint owns connection/recovery, command admission and invoice notification. Use a single subscription per application; identify sales by DeviceId and stable FID, not the wire receipt number. A return updates original line IDs. The consumer owns its business database and deduplication.

## Samples and build

`Samples/DirectIntegration.WinForms` uses the public API exclusively. It demonstrates explicit/automatic registration, duplicate-operation handling, multi-scale command selection, complete invoice events, return matching and passive telemetry. The sample retains up to 50,000 sales in memory (2,000 visible); it is not a production database.

Stage the approved protected DLL pair and SHA-256 manifest via `Build/Stage-Libraries.ps1`, then run `Build/Build.ps1` with Visual Studio/MSBuild and the .NET Framework 4.8 targeting pack. Build verifies the protected hashes and runs the consumer smoke suite. No SDK binaries are committed. `Build/Package-DeveloperRC.ps1` creates a local, allowlisted candidate ZIP after that build; it does not publish a release.

## Acceptance status

The protected Windows build, simulator exercises (including repeated sales and returns), return display, telemetry reports and isolated telemetry retention/rotation test have been reported successful by the project owner on 2026-12-13. Physical PLUS/T-PLUS acceptance, actual network/load behavior, host database integration and telemetry A/B overhead remain to be verified. No production acceptance is claimed.

Older integration documents describing the internal laboratory API are historical; the Developer Edition guide is the authoritative public contract. Licensing and redistribution terms are to be confirmed by SADR before official release.
