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

## Internal laboratory archive

The existing DirectIntegration.WinForms project and older integration documents are the internal laboratory surface. They use the previous internal assembly and have not yet been migrated to the Developer Edition. They are not the supported customer API or part of the new customer package. Developer sample migration and acceptance remain pending.

The source code of the communication engine is not distributed here. Licensing and redistribution terms will be defined by SADR before official release.
