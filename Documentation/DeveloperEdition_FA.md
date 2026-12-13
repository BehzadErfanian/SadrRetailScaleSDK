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
    AutoConnectEnabled = false, // Explicit IP registration (Adrian)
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

## اتصال خودکار یا ثبت صریح

AutoConnectEnabled به‌صورت پیش‌فرض false است. برای آدریان false باقی بماند؛ تنها IPهایی که مصرف‌کننده با ConnectAsync ثبت کرده وارد چرخه مدیریت می‌شوند. برای برنامه عمومی مقدار true را قبل از Open تنظیم کنید؛ اتصال TCP ورودی ترازو به IP و پورت سرور خودکار وارد همان احراز هویت و مدیریت عملیات Managed می‌شود. این حالت هیچ اسکن شبکه یا ارسال Broadcast انجام نمی‌دهد و نیاز به وارد کردن IP دستی ندارد. در هر دو حالت پس از اولین اتصال موفق، بازیابی خودکار فعال است.

Disconnect و لغو ثبت اولیه مانع پذیرش مجدد خودکار همان IP در نشست جاری سرور می‌شوند؛ ConnectAsync/ReconnectAsync صریح این محدودیت را برمی‌دارد. شکست احراز هویت اولیه نیز برای همان نشست به ثبت مجدد صریح نیاز دارد. Timeout اولیه تابع فاصله تلاش مجدد موجود است. Close/Open جدید فهرست منع پذیرش خودکار را پاک می‌کند. شناسایی مقصد مانند حالت Managed دستی بر اساس IP است؛ برای هر ترازو IP مجزا لازم است. گزینه عمومی در برنامه تست پیش‌فرض فعال است.

در حالت عمومی با AutoConnectEnabled=true، اگر نشست قبلی پایان یافته باشد، یک ترازوی جایگزین در همان IP با DeviceId جدید پس از احراز هویت کامل پذیرفته می‌شود. رویداد Connected با Reason=DeviceIdentityReplaced، شناسه و SessionId جدید و ReconnectCount=0 منتشر می‌شود. این رفتار به معنی انتقال عملیات، تنظیمات یا هویت فروش ترازو قبلی نیست. در حالت AutoConnectEnabled=false (آدریان)، بازیابی همچنان به DeviceId قبلی مقید است؛ برای تعویض عمدی دستگاه ابتدا Disconnect و سپس ConnectAsync صریح انجام شود.

## متدها

| گروه | API |
|---|---|
| چرخه عمر | Open, Close, Dispose, IsOpen |
| اتصال | AutoConnectEnabled, ConnectAsync, ReconnectAsync, Disconnect, GetConnectionState |
| کالا | SendProductsAsync, ReadProductsAsync |
| کلید سریع T-PLUS | SendHotkeysAsync, ReadHotkeysAsync, SendProductsAndHotkeysAsync |
| تنظیمات | SendParametersAsync, ReadParametersAsync, SetDateTimeAsync |
| قفل | LockAsync, UnlockAsync |
| پیام | ShowMessageAsync |
| کاربران | ReadUserAsync, WriteUserAsync, SetUsernameAsync, ChangePasswordAsync |
| فروش | InvoiceReceived, AutomaticSalesAck |
| وضعیت | ConnectionStateChanged, DroppedConnectionNotifications |
| ایمنی رویداد | DroppedInvoiceNotifications, EventHandlerFailures |
| لاگ | ErrorLogEnabled, ErrorLogCompactMode, LogFolder |
| مشخصات | Version, NetworkProfile, Port |

تمام عملیات دارای ScaleOperationResult هستند؛ Busy و NotReady بلافاصله برمی‌گردند و عملیات جدیدی برای بعد صف نمی‌شود. موفقیت انتقال به تأیید معتبر ترازو وابسته است. Data برای دریافت کالا/کلید/تنظیمات/کاربر به ترتیب List<PLU>، List<HotkeyMapping>، List<Parameter>، DeviceUser است. تغییر رمز فعلاً ResponseReceived می‌دهد تا معنی پاسخ سخت‌افزار تأیید شود. نتیجه PartialSuccess در ارسال ترکیبی به معنی موفقیت مرحله کالا و شکست کلید است.

### ترتیب فروش و مرجوعی PLUS/T-PLUS

در مرجوعی فیزیکی، Factor_Number برابر FID فروش اصلی است و Factor_Barcode معمولاً خالی است. در فروش عادی، FID پایدار از Factor_Barcode استخراج می‌شود و ممکن است با Factor_Number (شماره رسید) متفاوت باشد. تطبیق در SDK بر اساس DeviceId و FID پایدار انجام می‌شود، نه IP، SessionId یا شماره رسید. مرجوعی کامل قبل از فروش اصلی در حافظه نگه داشته می‌شود؛ پس از ارسال Event فروش به مصرف‌کننده، Event مرجوعی‌های منتظر همان فروش به ترتیب ورود منتشر می‌شود. ACK پروتکل طبق سیاست قبلی صادر می‌شود تا ترازو بتواند ارسال فروش اصلی را ادامه دهد. این تضمین ترتیب فراخوانی است، نه تضمین ثبت تجاری یا موفقیت Handler.

- PendingReturnNotifications: تعداد اسناد کامل مرجوعی منتظر.
- GetPendingReturnReferences(): تصویر مستقل از DeviceId و FIDهای اصلی موردنیاز.
- RegisterKnownSale(deviceId, originalSaleFid): اعلام صریح اینکه فروش اصلی قبلاً در ذخیره‌ساز مصرف‌کننده موجود است. true فقط به معنی پذیرش درخواست در صف Event است؛ false یعنی سرور بسته است یا صف پر است. این متد هیچ فرمان شبکه‌ای نمی‌فرستد.
- مرجوعی‌های مستقل با همان FID نگه داشته می‌شوند؛ SDK آن‌ها را فقط بر اساس FID یکی نمی‌کند. کنترل تکرار تجاری در مصرف‌کننده باقی می‌ماند.
- حافظه وابستگی محدود به ۸۱۹۲ مرجوعی و شاخص آخرین ۱۰۰۰۰۰ فروش شناخته‌شده است. در Close/Dispose پاک می‌شود؛ در صورت سرریز یا پاک شدن مرجوعی در انتظار، شمارنده DroppedInvoiceNotifications افزایش پیدا می‌کند. این نسخه حافظه‌ای است، نه صف پایدار. پیش از استفاده‌ای که عدم از دست رفتن اسناد بعد از ACK الزام است، باید راهکار ثبت پایدار و بازیابی طراحی و تست شود.
- ID هر CanceledItem شناسه ردیف فروش اصلی است. مقادیر اقتصادی ناقص یا صفر Wire به‌عنوان مبلغ واقعی مرجوعی تفسیر نشوند؛ مصرف‌کننده باید با اطلاعات فروش اصلی تطبیق دهد. SDK داده مالی ساختگی تولید نمی‌کند.

InvoiceReceived فاکتور کامل و هویت نشست مبدأ را ارائه می‌کند. ذخیره‌سازی و جلوگیری از ثبت تکراری فروش وظیفه مصرف‌کننده است؛ AutomaticSalesAck پیش‌فرض true است و ACK به معنی ثبت تجاری مصرف‌کننده نیست. false فقط بدون ACK (آزمون تکرار فروش) است. ApplicationManaged در نسخه داخلی باقی مانده و در API عمومی وجود ندارد.

## ایمنی Thread و Event

دو Worker پس‌زمینه مستقل در هر Manager برای اعلان وضعیت و فروش ایجاد می‌شوند؛ Handler خارجی روی Thread شبکه/پروتکل اجرا نمی‌شود. Handlerها در هر کانال به ترتیب اجرا می‌شوند و خطای یکی مانع اجرای Handler بعدی نیست. برای هر فاکتور نسخه مستقل داده به هر Handler داده می‌شود. Handler طولانی همچنان می‌تواند کانال خودش را معطل کند، نه Thread ارتباطی یا کانال دیگر. UI باید با BeginInvoke یا صف کوتاه و محدود به Thread رابط منتقل شود؛ از Invoke همگام، Wait/Result روی UI یا عملیات طولانی در Handler اجتناب کنید.

صف وضعیت 4096 و صف فاکتور 8192 اعلان ظرفیت دارد. در سرریز وضعیت قدیمی حذف می‌شود؛ وضعیت جاری را از GetConnectionState بخوانید. در سرریز فروش، اعلان جدید پذیرفته نمی‌شود تا شبکه و RAM مختل نشوند؛ DroppedInvoiceNotifications افزایش می‌یابد. این شمارنده، DroppedConnectionNotifications و EventHandlerFailures تجمعی‌اند و باید مانیتور شوند. در حالت ACK خودکار ممکن است اعلان حذف‌شده قبلاً ACK شده باشد؛ این نسخه صف دائمی یا تضمین تحویل تجاری ندارد. افزایش شمارنده فروش یک خطای عملیاتی مهم است و باید گزارش و تطبیق فروش انجام شود. Handler سریع، ذخیره‌سازی مطمئن در مصرف‌کننده و تست ظرفیت قبل از بهره‌برداری ضروری است.

Close اعلان‌های منتظر را حذف و شمارنده‌ها را افزایش می‌دهد؛ Dispose کارگران بیکار را متوقف می‌کند و هرگز منتظر Handler مسدودشده نمی‌ماند. کد خارجی که قبلاً اجرا شده به زور متوقف نمی‌شود. Close/Open روی همان Manager کارگر اضافی ایجاد نمی‌کند. در پایان استفاده Dispose کنید. تضمین توقف یا مهار کد دلخواهی که در Process مصرف‌کننده اجرا می‌شود ممکن نیست.

تنظیمات لاگ در سطح Process هستند. خاموش کردن ErrorLogEnabled رفتار ارتباط را تغییر نمی‌دهد. فایل‌های لاگ قبل از ارسال برای پشتیبانی از نظر داده حساس بررسی شوند.

## وضعیت پذیرش

این قرارداد کاندید توسعه است. نمونه DirectIntegration.WinForms به API عمومی منتقل شده است. Build و Smoke واقعی خروجی محافظت‌شده و آزمون سخت‌افزاری و بار هنوز باید انجام شوند. پروژه اختصاصی آدریان بعد از پذیرش همین SDK از SadrScaleManager استفاده خواهد کرد.

## ساخت برنامه تست روی Windows

۱. در ریپوی خصوصی SadrScales شاخه feature/retail-sdk-sales را دریافت کنید و از ریشه پروژه اجرا کنید: `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build\Build-ScaleEditions.ps1`. پوشه Developer در artifacts/ScaleEditions حاوی دو DLL محافظت‌شده و SHA256SUMS.txt خواهد بود.

۲. در ریشه این ریپو شاخه develop را دریافت کنید. `Build\Stage-Libraries.ps1` را با ProtectedDirectory و ProtectedHashManifest خروجی مرحله اول اجرا کنید، سپس `Build\Build.ps1` را اجرا کنید. گزارش Smoke در artifacts/DeveloperSmoke.txt و فایل برنامه در Samples/DirectIntegration.WinForms/bin/Release/SadrRetailScaleTester.exe است.

۳. IP و پورت سرور را در ترازو تنظیم کنید، در برنامه Open کنید؛ اگر اتصال خودکار فعال است، منتظر اتصال ورودی ترازو بمانید. در حالت دستی IP ترازو را وارد کنید و ConnectAsync بزنید. تلاش اولیه و لغو آن قابل کنترل‌اند. پس از اولین اتصال بازیابی خودکار است. برای آزمایش تداخل از دکمه خواندن دوباره هم‌زمان استفاده کنید. درخواست دوم باید Busy یا نتیجه معتبر در صورت پایان درخواست اول باشد. برای آزمون حذف کالا و تغییر شبکه فقط روی دستگاه آزمایشگاهی اقدام کنید.
