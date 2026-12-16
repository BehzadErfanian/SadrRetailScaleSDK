# SADR Scale SDK — Developer Edition

Official Windows SDK for integrating **SADR PLUS and T-PLUS** retail scales with POS, accounting, ERP and retail applications.

**Version 1.0.0 · Released 16 December 2026 · Developer: Behzad Erfanian · SADR Group**

[Download SDK 1.0.0 (ZIP)](https://github.com/BehzadErfanian/SadrRetailScaleSDK/releases/download/v1.0.0/SadrScaleSDK-1.0.0.zip) | [Release notes](https://github.com/BehzadErfanian/SadrRetailScaleSDK/releases/tag/v1.0.0)

## Start here | شروع کار

| Guide | Purpose |
|---|---|
| [راهنمای نصب و اولین اتصال](Documentation/GettingStarted_FA.md) | Download, extract, verify, configure the network, run the tester and build your first C# application |
| [نمونه کدهای کاربردی](Documentation/CodeExamples_FA.md) | Connection, products, hotkeys, parameters, users, messages, sales and recovery |
| [راهنمای برنامه آزمایشی](Documentation/TesterGuide_FA.md) | All eight WinForms tabs, safe test sequence |
| [مرجع API](Documentation/APIReference_FA.md) | Supported signatures and operation results |
| [دریافت فروش و مرجوعی](Documentation/SalesReception_FA.md) | Stable FID, receipt identity, idempotency, return matching |
| [عیب‌یابی](Documentation/Troubleshooting_FA.md) | Network, DLLs, busy/timeout, logs and support |
| [قرارداد کامل SDK](Documentation/DeveloperEdition_FA.md) | Lifecycle, concurrency, diagnostics and limitations |
| [مهاجرت از DLL قدیمی](Documentation/MigrationGuide_FA.md) | Migration to the public API |

## Quick start

![SADR Scale SDK WinForms tester — authenticated scale](Documentation/Images/01-connections.png)

1. Download the ZIP from Releases (not GitHub's automatic Source code archive).
2. Extract the entire package. Run `Tester/SadrRetailScaleTester.exe` on Windows with .NET Framework 4.8.
3. Configure each lab scale to connect to the host computer's IPv4 address and listening port (default TCP 5000); allow inbound TCP only on the trusted network.
4. Start the tester's server and select an authenticated scale. Test non-destructive reads before writes.
5. For your own application, reference `Libraries/SadrScaleSDK.dll` and place both DLLs from Libraries next to the executable. Use the public namespace `SadrScaleSDK` and one shared `SadrScaleManager`.

```csharp
using System.Net;
using SadrScaleSDK;

// Inside an async method; keep manager alive for the lifetime of the host.
var manager = new SadrScaleManager { Port = 5000, AutoConnectEnabled = false };
manager.ConnectionStateChanged += s => { /* Update state asynchronously */ };
manager.InvoiceReceived += (s, invoice) => { /* Hand off to durable host storage */ };
manager.Open();
var address = IPAddress.Parse("192.168.1.100");
var state = await manager.ConnectAsync(address);
if (state.IsConnected)
{
    var result = await manager.ReadProductsAsync(address);
    // Inspect result.IsSuccessful and result.Data.
}
// At application shutdown: manager.Dispose();
```

## Requirements and scope

Windows 10/11, .NET Framework 4.8 (Developer Pack for compiling), C#; network connectivity between host and scales. No SADR management application or SQL Server is required. Only PLUS and T-PLUS are supported; independent hotkey mappings are T-PLUS only. Do not mix internal or older communication libraries with this SDK.

The full [WinForms sample](Samples/DirectIntegration.WinForms) demonstrates all major operations. It is an educational consumer, not a financial database. Host applications own durable sales storage, deduplication (DeviceId + FID), business returns, and load validation. Never treat network ACK as proof of business posting.

## Building the sample from the repository

The repository contains public sample source and documentation, not the protected DLLs. Extract the release package and stage its Libraries using `Build/Stage-Libraries.ps1` with its approved manifest, then run `Build/Build.ps1`. See [step-by-step instructions](Documentation/GettingStarted_FA.md). No private engine source or signing keys are distributed.

## Release and support

Windows Release build: zero errors/warnings; automated smoke and owner-reported physical connectivity/function tests passed on 16 December 2026. Individual firmware and production deployment, high-density load and customer database acceptance remain site-specific. See [acceptance record](Documentation/Acceptance_RC_FA.md) and [changelog](CHANGELOG.md). The published ZIP is the binary release; online documentation may receive corrections after release. For support, use [GitHub Issues](https://github.com/BehzadErfanian/SadrRetailScaleSDK/issues) without passwords, customer sales, or sensitive logs. Distribution and licensing terms are subject to SADR's authorization.

## فارسی

SDK رسمی ترازوهای فروشگاهی صدر برای اتصال مستقیم به نرم‌افزارهای فروشگاهی، مالی و حسابداری، بدون نیاز به نرم‌افزار مدیریت ترازو صدر. ابتدا [بسته نسخه ۱.۰.۰](https://github.com/BehzadErfanian/SadrRetailScaleSDK/releases/download/v1.0.0/SadrScaleSDK-1.0.0.zip) را دریافت و [راهنمای مرحله‌به‌مرحله](Documentation/GettingStarted_FA.md) را اجرا کنید. سپس [نمونه کدها](Documentation/CodeExamples_FA.md) را در پروژه خود به کار ببرید. سورس موتور ارتباطی و نسخه اختصاصی مشتریان در این ریپو ارائه نمی‌شوند.
