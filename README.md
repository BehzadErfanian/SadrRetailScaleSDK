# SADR Scale SDK

Official integration library for SADR-manufactured PLUS and T-PLUS retail scales.

**Status: Developer Edition 1.0.0 candidate — not published or accepted for production.**

Developer: **Behzad Erfanian** · SADR Group

## Developer Edition

The supported entry point is `SadrScaleSDK.SadrScaleManager` in `SadrScaleSDK.dll`. The protected companion `SadrCommunicationDiagnostics.dll` is a runtime dependency, not a developer API. Do not reference or distribute the internal SADR engine.

- Windows / C# / .NET Framework 4.8.
- PLUS and T-PLUS; no third-party scale models.
- One shared communication engine, without a bundled database or management service.
- Managed connection lifecycle, guarded operations and complete invoice events.

Read the [Developer Edition guide (Persian)](Documentation/DeveloperEdition_FA.md). Obtain only the approved protected DLL pair and trusted SHA-256 manifest from SADR after acceptance.

## Developer test application

`Samples/DirectIntegration.WinForms` now references only the public SDK. It exercises managed connect/reconnect/cancel, the public operations, invoice events and duplicate request handling. Stage the protected candidate pair with the SHA-256 manifest and run `Build/Build.ps1` on Windows / Visual Studio 2022. This also runs the public lifecycle smoke test. Common outgoing commands (products, replacement, hotkeys, product+hotkeys, clock, message, lock/unlock) allow one or more compatible online destinations or Select all. Each target is captured by IP and session, checked immediately before sequential dispatch through the same public API, and logged independently. Reads, device-specific parameters and user credentials remain single-device operations. No SDK binaries are included here. Hardware and load acceptance are still pending.

Older integration documents describe the previous internal laboratory API and are historical; use DeveloperEdition_FA.md for the supported API.

The source code of the communication engine is not distributed here. Licensing and redistribution terms will be defined by SADR before official release.
