# Sadr Scale SDK — Developer Edition

Developer: **Behzad Erfanian**  
Company: SADR Group  
SDK version: 1.0.0 (development candidate, not published)  
Platform: Windows / .NET Framework 4.8  
Scale models: PLUS and T-PLUS

## کتابخانه‌ها

فقط دو فایل تأییدشده `SadrScaleSDK.dll` و `SadrCommunicationDiagnostics.dll` را کنار برنامه قرار دهید. Reference برنامه فقط به SadrScaleSDK نیاز دارد؛ فایل دوم وابستگی اجرایی است. هیچ کتابخانه Internal، PDB، سورس موتور یا فایل‌های staging نباید در بسته مشتری قرار گیرد. هش فایل‌ها را با manifest تحویلی صدر تطبیق دهید.

در Developer Edition نقطه ورود عمومی `SadrScaleManager` در namespace `SadrScaleSDK` است. جزئیات TCP، Thread، صف، فرمان خام، Runtime صدر و Diagnostics داخلی قابل فراخوانی مستقیم از برنامه مصرف‌کننده نیستند. موتور مشترک است؛ خروجی Internal و Developer را در یک برنامه ترکیب نکنید.

## شروع ارتباط

```csharp
using System.Net;
using System.Threading;
using SadrScaleSDK;

var manager = new SadrScaleManager
{
    Port = 5000,
    NetworkProfile = ScaleNetworkProfile.HighDensity,
    ErrorLogEnabled = true,
    ErrorLogCompactMode = true
};

manager.ConnectionStateChanged += state => { /* Update status UI */ };
manager.InvoiceReceived += (state, invoice) => { /* Persist/deduplicate */ };
manager.Open();

var address = IPAddress.Parse("192.168.1.100");
var result = await manager.ConnectAsync(address, cancellationToken);
```

پس از اولین موفقیت DLL مسئول بازیابی است. اگر Connect اولیه Timeout شد، مصرف‌کننده در چرخه اولیه قابل لغو خود، یک بار ReconnectAsync را برای تلاش بعدی درخواست می‌کند و نتیجه می‌گیرد. DLL فاصله لازم را اعمال می‌کند. در صورت لغو، شکست احراز هویت یا Disconnect، حلقه اولیه ادامه پیدا نکند. پس از Connected دیگر Reconnect از طرف مصرف‌کننده لازم نیست. عملیات Connect تکراری وضعیت جاری را بازمی‌گرداند. Disconnect مقصد را از مدیریت خودکار حذف می‌کند؛ Close و Dispose درخواست‌های فعال را متوقف می‌کنند.

## متدها

| گروه | API |
|---|---|
| چرخه عمر | Open, Close, Dispose, IsOpen |
| اتصال | ConnectAsync, ReconnectAsync, Disconnect, GetConnectionState |
| کالا | SendProductsAsync, ReadProductsAsync |
| کلید سریع T-PLUS | SendHotkeysAsync, ReadHotkeysAsync, SendProductsAndHotkeysAsync |
| تنظیمات | SendParametersAsync, ReadParametersAsync, SetDateTimeAsync |
| قفل | LockAsync, UnlockAsync |
| پیام | ShowMessageAsync |
| کاربران | ReadUserAsync, WriteUserAsync, SetUsernameAsync, ChangePasswordAsync |
| فروش | InvoiceReceived, AutomaticSalesAck |
| وضعیت | ConnectionStateChanged |
| لاگ | ErrorLogEnabled, ErrorLogCompactMode, LogFolder |
| مشخصات | Version, NetworkProfile, Port |

تمام عملیات دارای ScaleOperationResult هستند؛ Busy و NotReady بلافاصله برمی‌گردند و عملیات جدیدی برای بعد صف نمی‌شود. موفقیت انتقال به تأیید معتبر ترازو وابسته است. Data برای دریافت کالا/کلید/تنظیمات/کاربر به ترتیب List<PLU>، List<HotkeyMapping>، List<Parameter>، DeviceUser است. تغییر رمز فعلاً ResponseReceived می‌دهد تا معنی پاسخ سخت‌افزار تأیید شود. نتیجه PartialSuccess در ارسال ترکیبی به معنی موفقیت مرحله کالا و شکست کلید است.

InvoiceReceived فاکتور کامل و هویت نشست مبدأ را ارائه می‌کند. ذخیره‌سازی و جلوگیری از ثبت تکراری فروش وظیفه مصرف‌کننده است؛ AutomaticSalesAck پیش‌فرض true است و ACK به معنی ثبت تجاری مصرف‌کننده نیست. رویدادها ممکن است روی Thread ارتباطی باشند؛ UI را با BeginInvoke تغییر دهید و Handler طولانی یا مسدودکننده ننویسید.

تنظیمات لاگ در سطح Process هستند. خاموش کردن ErrorLogEnabled رفتار ارتباط را تغییر نمی‌دهد. فایل‌های لاگ قبل از ارسال برای پشتیبانی از نظر داده حساس بررسی شوند.

## وضعیت پذیرش

این قرارداد کاندید توسعه است. Build و Smoke خروجی واقعی، آزمون سخت‌افزاری و بار، و انتقال برنامه تست WinForms موجود به Developer Edition باید انجام شوند. نمونه DirectIntegration.WinForms قدیمی فقط نمونه آزمایشگاهی Internal است و جزء API یا بسته نهایی Developer نیست. پروژه اختصاصی آدریان از SadrScaleManager استفاده خواهد کرد.
