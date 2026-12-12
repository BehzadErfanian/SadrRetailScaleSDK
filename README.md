# SADR Retail Scale SDK

Official integration project for SADR-manufactured **PLUS and T-PLUS** retail scales.

**Status: development preview — not a production release.** The direct WinForms sample is under development; a configurable ACK and complete-invoice event API is demonstrated, but approved protected engine binaries and verified sales acceptance are not included yet. A protected candidate build containing SalesMode and CompleteInvoiceReceived is required.

This SDK is an alternative to installing the SADR scale management application or service. Applications can use the official communication library directly. A legacy compatibility option is planned for existing integrations; direct integration is the recommended path.

## Scope
- PLUS and T-PLUS only.
- Windows, C#, .NET Framework 4.8.
- One official communication engine, no separate protocol implementation.
- No bundled database or management service.
- No support for third-party scale models.

## Getting started
1. Obtain the approved protected (obfuscated) SDK engine DLL pair and trusted SHA-256 manifest from SADR. Never use ordinary Debug/Release or historic binaries.
2. Stage them using `Build/Stage-Libraries.ps1 -ProtectedDirectory <folder> -ProtectedHashManifest <manifest>`.
3. Open `SadrRetailScaleSDK.sln` in Visual Studio with the .NET Framework 4.8 targeting pack, or run `Build/Build.ps1`.
4. Read [the Persian setup guide](Documentation/GettingStarted_FA.md) before connecting lab scales.

[API guide](Documentation/APIReference_FA.md) · [Sales safety](Documentation/SalesReception_FA.md) · [Legacy migration](Documentation/MigrationGuide_FA.md) · [Acceptance checklist](Documentation/Acceptance_FA.md)

The source code of the communication engine is not distributed here. Only specifically approved compiled libraries may be distributed. Licensing terms will be defined by SADR before the first official release. No redistribution license is granted by this preview.

---

این پروژه فقط برای ترازوهای تولیدی صدر، مدل PLUS و T-PLUS است. روش اصلی استفاده مستقیم از DLL صدر است؛ سازگاری با واسط قدیمی در مرحله بعد تکمیل خواهد شد. این شاخه هنوز برای بهره‌برداری تجاری آماده نیست.
