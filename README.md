# SADR Scale SDK

Official integration library for SADR PLUS and T-PLUS retail scales.

**Developer Edition 1.0.0 — Release Candidate, 2026-12-16. Protected Windows build and public tester smoke passed; hardware connectivity and features verified by the project owner. Downloadable RC package pending upload.**

Developer: **Behzad Erfanian** · SADR Group

## Start here

- [Getting started (Persian)](Documentation/GettingStarted_FA.md) — installation and first connection.
- [API reference (Persian)](Documentation/APIReference_FA.md) — public manager methods.
- [Developer guide (Persian)](Documentation/DeveloperEdition_FA.md) — supported API, integration, sales/returns, diagnostics and migration.
- [Hardware acceptance checklist (Persian)](Documentation/Acceptance_RC_FA.md) — remaining release tests.
- [Changelog](CHANGELOG.md) — current candidate changes.

Windows / C# / .NET Framework 4.8. Reference only `SadrScaleSDK.dll`; the protected companion `SadrCommunicationDiagnostics.dll` must accompany it at runtime. Do not combine with the internal engine or previous integration DLLs. No SADR application, service or SQL database is required. PLUS and T-PLUS only; hotkey mapping is T-PLUS specific.

One `SadrScaleManager` per listening endpoint owns connection/recovery, command admission and invoice notification. Use a single subscription per application; identify sales by DeviceId and stable FID, not the wire receipt number. A return updates original line IDs. The consumer owns its business database and deduplication.

## Samples and build

`Samples/DirectIntegration.WinForms` uses the public API exclusively. It demonstrates explicit/automatic registration, duplicate-operation handling, multi-scale command selection, incremental T-PLUS hotkey writes, complete invoice events, return matching and passive telemetry. The sample retains up to 50,000 sales in memory (2,000 visible); it is not a production database.

Stage the approved protected DLL pair and SHA-256 manifest via `Build/Stage-Libraries.ps1`, then run `Build/Build.ps1` with Visual Studio/MSBuild and the .NET Framework 4.8 targeting pack. Build verifies the protected hashes and runs the consumer smoke suite. No SDK binaries are committed. `Build/Package-DeveloperRC.ps1` creates a local, allowlisted candidate ZIP after that build; it does not publish a release.

## Acceptance status

The protected Windows build, simulator exercises (including repeated sales and returns), return display, telemetry reports and isolated telemetry retention/rotation test have been reported successful by the project owner on 2026-12-13. Physical T-PLUS integration and recovery have subsequently been reported successful on 2026-12-16. The updated public sample built with zero warnings and errors, passed its smoke suite, and its connectivity and functionality were reported successful by the owner on 2026-12-16. Separate model-specific legacy PLUS results, customer database integration, large-scale network/load behavior and telemetry A/B overhead are not certified by these reports. No blanket production acceptance is claimed.

Older integration documents describing the internal laboratory API are historical; the Developer Edition guide is the authoritative public contract. Licensing and redistribution terms are to be confirmed by SADR before official release.

## فارسی

بسته توسعه رسمی ترازوهای فروشگاهی صدر، فقط مدل‌های PLUS و T-PLUS، برای اتصال نرم‌افزارهای فروشگاهی، مالی و ERP. ارتباط مستقیم با API عمومی روش پیشنهادی است؛ سازگاری باینری با DLLهای قدیمی تضمین نمی‌شود. موتور داخلی، کلیدهای امضا و سورس اختصاصی مشتری در بسته عمومی قرار ندارند. برای شروع [راهنمای فارسی](Documentation/GettingStarted_FA.md) را مطالعه کنید. فایل ZIP قابل دانلود پس از بارگذاری در بخش Releases ارائه می‌شود.
