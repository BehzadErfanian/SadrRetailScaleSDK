# Changelog

## 1.0.0 — 2026-12-16

Official release published as [v1.0.0](https://github.com/BehzadErfanian/SadrRetailScaleSDK/releases/tag/v1.0.0). The Windows Release build and smoke passed with zero warnings/errors; public tester functionality and connectivity were confirmed by the owner. Online installation, API, code examples and troubleshooting documentation were expanded after publication; no DLL change in these documentation commits.

- Model-specific PlusParameterType and TPlusParameterType enums; public API compatibility retained.
- T-PLUS hotkey writes accept one to 140 mappings; omitted keys are unchanged, zero explicitly clears a mapping. Public sample defaults unused mappings to blank and includes partial/full fixture checks.
- HighDensity heartbeat interval restored to five seconds to match firmware requirements; initial retry cooldown remains 30 seconds. Physical T-PLUS stability reported successful.
- Shortened temporary paths for durable return staging; protected consumer smoke subsequently passed.
- T-PLUS board revision displayed from valid authentication firmware string.
- Customer-independent public documentation and protected-only package; public sample smoke passed; individual legacy PLUS and deployment-specific acceptance should be verified.

## Earlier RC baseline — 2026-12-13

- Public `SadrScaleManager` API, protected Developer DLL pair, internal/public surface separation and hash verification.
- Explicit and automatic incoming connection admission, status snapshots, retry/cancellation, automatic recovery after first successful authentication, identity checks.
- Per-device operation guard: duplicate/in-flight calls return state or Busy without a new protocol cycle; combined T-PLUS product/key transfer confirms products before keys.
- Public WinForms tester, independent hotkey mappings, multi-destination commands, readback, settings, lock, clock, messages and user operations.
- Complete invoice events, automatic ACK/NoAck option; exact device/FID history and local persistent return staging with original-sale ordering. Host remains responsible for durable business storage and deduplication.
- Sample consumer projects return events onto original invoice and line IDs; partial/full return status and bounded in-memory history.
- Passive local telemetry: five-minute RTT/jitter, network and process summaries, command duration/retries, connection failure and recovery; no extra packets or per-invoice telemetry. 5 MiB segments, 50 MiB folder quota and seven-day retention.
- Protected Windows build and repeated simulator sales/return tests reported successful; telemetry reports and retention smoke passed on the owner's Windows system.
- Developer guide, physical-device acceptance checklist and local RC packaging script. Hardware/network and host database acceptance remain pending.

## Earlier development history (unreleased)

- Initialized public SDK development for SADR PLUS and T-PLUS only.
- Added direct .NET Framework 4.8 WinForms integration sample and build/staging scripts.
- Added Persian initial connection/API/migration and acceptance documentation.
- At that stage, acceptance and protected binaries were still pending.

- Moved the direct test form to standard WinForms Designer partial class and resource file; added log export and a protected-library hash gate. Sales acceptance remains pending.

- Added Designer-based lab sales inbox browser and durable consumer-save example. Requires a new protected engine candidate; no verified binary or production release yet.

- Replaced the experimental durable inbox with a simple configurable sales ACK mode and complete invoice events. Removed file storage and consumer-confirmation APIs from the sample.

- Prepared the direct integration candidate for local Windows testing: protected binary smoke mode, readback tab, full invoice detail and integration checklist.

- حذف عملیات ریست مستقل شماره فاکتور از نمونه و راهنما؛ موتور جدید این فراخوانی را رد می‌کند.

- حذف به‌روزرسانی بر اساس بارکد؛ پذیرش بارکد تکراری با PLU ID یکتا در نمونه.

- محدود کردن نمونه عمومی به گزارش رویدادهای سطح API و حذف ابزار تشخیصی ارتباط داخلی.

- Developer tester: explicit single/multiple/all compatible online scale selection for common writes; confirmation lists target IPs, per-device sequential results and session revalidation. Settings and user operations remain tied to one device. Windows build and multi-device acceptance pending.

