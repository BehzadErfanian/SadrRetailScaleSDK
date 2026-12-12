# SADR Retail Scale SDK

Official integration project for SADR-manufactured **PLUS and T-PLUS** retail scales.

**Status: development preview — not a production release.** The direct WinForms sample is under development; current engine binaries and verified sales acceptance are not included yet.

This SDK is an alternative to installing the SADR scale management application or service. Applications can use the official communication library directly. A legacy compatibility option is planned for existing integrations; direct integration is the recommended path.

## Scope
- PLUS and T-PLUS only.
- Windows, C#, .NET Framework 4.8.
- One official communication engine, no separate protocol implementation.
- No bundled database or management service.
- No support for third-party scale models.

## Getting started
1. Obtain the approved SDK engine DLL pair from SADR (not an older integration package).
2. Place the files in `Libraries/` using `Build/Stage-Libraries.ps1`.
3. Open `SadrRetailScaleSDK.sln` in Visual Studio with the .NET Framework 4.8 targeting pack, or run `Build/Build.ps1`.
4. Read [the Persian setup guide](Documentation/GettingStarted_FA.md) before connecting lab scales.

[API guide](Documentation/APIReference_FA.md) · [Sales safety](Documentation/SalesReception_FA.md) · [Legacy migration](Documentation/MigrationGuide_FA.md) · [Acceptance checklist](Documentation/Acceptance_FA.md)

The source code of the communication engine is not distributed here. Only specifically approved compiled libraries may be distributed. Licensing terms will be defined by SADR before the first official release. No redistribution license is granted by this preview.

---

این پروژه فقط برای ترازوهای تولیدی صدر، مدل PLUS و T-PLUS است. روش اصلی استفاده مستقیم از DLL صدر است؛ سازگاری با واسط قدیمی در مرحله بعد تکمیل خواهد شد. این شاخه هنوز برای بهره‌برداری تجاری آماده نیست.
