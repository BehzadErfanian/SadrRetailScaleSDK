# راه‌اندازی SDK صدر از صفر تا اولین اتصال

[صفحه اصلی](../README.md) | [نمونه کدها](CodeExamples_FA.md) | [راهنمای Tester](TesterGuide_FA.md) | [عیب‌یابی](Troubleshooting_FA.md)

نسخه رسمی 1.0.0 — PLUS و T-PLUS، Windows 10/11، .NET Framework 4.8. برای کامپایل Visual Studio با workload توسعه دسکتاپ .NET و Developer Pack 4.8 لازم است؛ برای اجرای Tester فقط Runtime 4.8 لازم است. نرم‌افزار SadrScales و SQL Server لازم نیستند.

## ۱. دانلود و استخراج

از [Release 1.0.0](https://github.com/BehzadErfanian/SadrRetailScaleSDK/releases/tag/v1.0.0) فایل [SadrScaleSDK-1.0.0.zip](https://github.com/BehzadErfanian/SadrRetailScaleSDK/releases/download/v1.0.0/SadrScaleSDK-1.0.0.zip) را دریافت کنید؛ فایل خودکار Source code این کتابخانه‌های باینری را ندارد. ZIP را کامل استخراج کنید.

```text
Libraries/
  SadrScaleSDK.dll
  SadrCommunicationDiagnostics.dll
  SHA256SUMS-approved.txt
Tester/
  SadrRetailScaleTester.exe
  SadrScaleSDK.dll
  SadrCommunicationDiagnostics.dll
Samples/DirectIntegration.WinForms/
Documentation/
Build/
SHA256SUMS.txt
```

ممکن است مستندات داخل ZIP به تاریخ ساخت آن تعلق داشته باشند؛ مستندات آنلاین main مرجع به‌روز راه‌اندازی است. هر دو DLL باید از همان بسته باشند. برای بررسی هش‌ها، PowerShell را در ریشه پوشه استخراج‌شده باز کنید:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build\Verify-Libraries.ps1
```

این بررسی بر اساس manifest همراه بسته است و جایگزین اعتماد به ناشر نیست.

## ۲. آماده‌سازی شبکه

ترازو TCP Client است و SDK روی کامپیوتر میزبان TCP Listener ایجاد می‌کند؛ Connect در SDK اتصال TCP خروجی به IP ترازو نیست.

```text
Scale 192.168.1.100 ── TCP ──> Host 192.168.1.10:5000
Scale 192.168.1.101 ── TCP ──> Host 192.168.1.10:5000
```

آدرس‌ها نمونه هستند. با `ipconfig` آدرس IPv4 کارت شبکه متصل به ترازو را پیدا کنید. به هر ترازو IP یکتا اختصاص دهید و در تنظیمات شبکه خود ترازو Server IP را برابر IP کامپیوتر و Server Port را برابر پورت شنونده (مثلاً 5000) قرار دهید. IP ترازو با IP سرور متفاوت است. برای چند ترازو یک شنونده کافی است. شبکه و مسیر دسترسی باید درست باشند. در Firewall ویندوز، TCP ورودی پورت انتخاب‌شده را فقط برای برنامه/شبکه مورد اعتماد مجاز کنید؛ Firewall را خاموش نکنید و پورت را در اینترنت عمومی منتشر نکنید.

روی PowerShell، اشغال بودن پورت را بررسی کنید:

```powershell
Get-NetTCPConnection -LocalPort 5000 -State Listen -ErrorAction SilentlyContinue
```

قبل از Start نباید نرم‌افزار دیگری همان endpoint را اشغال کرده باشد. برای آزمون از ترازوی آزمایشگاهی استفاده کنید؛ ACK و تغییر تنظیمات ممکن است بر داده واقعی اثر بگذارند.

## ۳. اجرای برنامه آزمایشی (بدون کامپایل)

![ترازوی T-PLUS متصل در برنامه آزمایشی](Images/01-connections.png)

از پوشه Tester فایل SadrRetailScaleTester.exe را اجرا کنید؛ DLLها را جدا نکنید. پورت 5000 (یا پورت واقعی)، پروفایل Standard و ACK خودکار را انتخاب کنید. اگر پذیرش خودکار فعال است، پس از «شروع سرور» ترازو با اتصال ورودی پذیرفته می‌شود. در حالت دستی، IP خود ترازو را وارد و «درخواست اتصال» را بزنید. وضعیت Connected یعنی احراز هویت موفق؛ صرف مشاهده اتصال TCP کافی نیست.

در تب ترازوها ردیف صحیح را انتخاب کنید و «دریافت مشخصات ترازو» را بزنید. سپس در تب کالا «دریافت کالا» و در تب ۵ «تنظیمات ترازو»، «دریافت تنظیمات» را انجام دهید. قبل از ارسال تغییر، مقصد و مدل را بررسی کنید. برای آزمون‌های بعدی [راهنمای هشت تب Tester](TesterGuide_FA.md) را دنبال کنید.

## ۴. اولین پروژه مستقل C#

در Visual Studio یک Console App (.NET Framework) با Target Framework 4.8 و C# 7.3 یا بالاتر ایجاد کنید. پوشه Libraries بسته را کنار پروژه کپی کنید. از Add Reference > Browse، فقط SadrScaleSDK.dll را Reference کنید و Copy Local=True باشد. برای SadrCommunicationDiagnostics.dll یا Reference با Copy Local=True اضافه کنید یا به عنوان فایل Content با Copy to Output Directory=Copy if newer قرار دهید؛ هر دو باید کنار exe باشند. از ترکیب DLL قدیمی یا Internal خودداری کنید.

کد کامل Program.cs در [نمونه اولین اتصال](CodeExamples_FA.md) را کپی کنید، IP را مطابق ترازو تنظیم و Build/Run کنید. Tester را قبل از Run ببندید تا پورت آزاد باشد. پس از اتصال موفق، نمونه کالاها را فقط می‌خواند و فروش دریافتی را برای نمایش آزمایشگاهی گزارش می‌کند؛ دیتابیس مالی ندارد.

برای برنامه WinForms نیز همین DLLها را اضافه کنید. یک Manager مشترک در سطح برنامه نگه دارید، Eventها را قبل از Open ثبت کنید، عملیات async را await کنید، UI را با BeginInvoke به‌روزرسانی کنید و در خروج Dispose را صدا بزنید. جزئیات [نمونه کدها](CodeExamples_FA.md) و [قرارداد کامل](DeveloperEdition_FA.md).

## ۵. کامپایل سورس Tester

اگر بسته ZIP را استخراج کرده‌اید، در ریشه آن:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build\Build.ps1
```

اگر سورس را از GitHub clone کرده‌اید، DLLها در Git نیستند. ابتدا ZIP رسمی را استخراج کنید. در PowerShell:

```powershell
git clone https://github.com/BehzadErfanian/SadrRetailScaleSDK.git
cd SadrRetailScaleSDK
$sdk = 'C:\SDK\SadrScaleSDK-1.0.0\Libraries' # مسیر واقعی استخراج
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build\Stage-Libraries.ps1 -ProtectedDirectory $sdk -ProtectedHashManifest "$sdk\SHA256SUMS-approved.txt"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build\Build.ps1
```

مسیر $sdk را به مسیر واقعی تغییر دهید. خروجی exe در Samples/DirectIntegration.WinForms/bin/Release و گزارش Smoke در artifacts/DeveloperSmoke.txt است. فایل DirectIntegration.WinForms.csproj را در Visual Studio باز کنید؛ TesterForm.cs از View Designer قابل ویرایش است. Build پوشه bin/obj را بازسازی می‌کند؛ لاگ‌های لازم را پیش از آن ذخیره کنید.

## ۶. آماده‌سازی استفاده واقعی

پس از تست اتصال، خواندن، ارسال کالا، تنظیمات و دریافت فروش با مدل/فریمور هدف، منطق ذخیره تجاری را اضافه کنید: DeviceId + FID برای یکتایی فروش، ID قلم برای مرجوعی، ثبت پایدار و کنترل تکرار. ACK شبکه ثبت موفق مالی نیست. تست قطع و وصل، بار متناسب با تعداد دستگاه‌ها و بازیابی فروش ضروری است. [راهنمای فروش](SalesReception_FA.md) و [چک‌لیست پذیرش](Acceptance_RC_FA.md) را ببینید.

در پایان نصب و در صورت خطا، [عیب‌یابی](Troubleshooting_FA.md) را دنبال کنید.
