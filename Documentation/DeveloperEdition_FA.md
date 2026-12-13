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

### ترتیب خودکار فروش و مرجوعی PLUS/T-PLUS

در مرجوعی فیزیکی Factor_Number برابر FID فروش اصلی است و Factor_Barcode معمولاً خالی است. برای فروش عادی FID پایدار از Factor_Barcode استخراج می‌شود؛ شماره رسید الزاماً همان FID نیست. SDK تاریخچه دقیق FIDهای منتشرشده را برای هر DeviceId نگه می‌دارد و از بزرگ‌ترین FID به‌عنوان اثبات دریافت همه شماره‌های کوچک‌تر استفاده نمی‌کند؛ به‌ویژه در ارسال آفلاین معکوس T-PLUS و وجود فاصله بین FIDها.

مرجوعی کامل و قطعات ناقص آن در فایل‌های محلی به‌صورت اتمیک پیش از ACK ثبت می‌شوند. فایل مرجوعی کامل فقط پس از فراخوانی Event حذف می‌شود؛ در قطع ارتباط یا Close/Open دوباره بازیابی می‌شود. تاریخچه FIDها با Worker موجود به‌صورت دسته‌ای تقریباً هر یک ثانیه و هنگام Close ذخیره می‌شود؛ اطلاعات کامل فروش عادی ذخیره نمی‌شود. مسیر داخلی زیر LocalApplicationData/SadrGroup/SadrScaleSDK/ReturnQueue-v1 بر اساس هویت برنامه میزبان (مسیر و نام) و پورت جدا می‌شود؛ تغییر این محدوده یا پاک کردن فایل‌ها تاریخچه را منتقل نمی‌کند.

- InvoiceReceived تنها Event لازم برای فروش و مرجوعی است؛ ثبت دستی فروش اصلی از API حذف شد.
- Invoice.OriginalSaleConfirmed برای فروش null، برای مرجوعی با اصل شناخته‌شده true و برای مرجوعی بدون اصل تأییدشده false است. در حالت دوم پس از ۶۰ ثانیه سکوت بسته‌های فروش همان ترازوی متصل و خالی بودن صف Event فروش، مرجوعی منتشر می‌شود. سکوت صرفاً heuristic است، نه علامت قطعی پایان آفلاین؛ فروش اصلی ممکن است بعداً برسد. اگر ترازو قطع باشد، مرجوعی نامشخص در فایل می‌ماند.
- PendingReturnNotifications و GetPendingReturnReferences فقط برای مشاهده و عیب‌یابی هستند؛ مصرف‌کننده نیازی به فراخوانی آن‌ها برای آزادسازی مرجوعی ندارد.
- ظرفیت فایل‌های کامل و ناقص هرکدام ۸۱۹۲ است؛ در خطای ذخیره‌سازی یا پر بودن ظرفیت ACK بسته مربوط صادر نمی‌شود. فایل کامل خراب حفظ/ایزوله می‌شود و در لاگ خطا ثبت می‌شود. فایل‌ها بر اساس اثرانگشت محتوای مرجوعی در حالت انتظار از تکرار همسان محافظت می‌شوند؛ تکرار بعد از تحویل یا توقف ناگهانی همچنان ممکن است.
- SDK تنها ترتیب فراخوانی Event را مدیریت می‌کند، نه ثبت موفق در دیتابیس مشتری. تاریخچه FID به معنی ثبت مالی نیست؛ فروش‌های قبل از نصب SDK ناشناخته‌اند. ACK فروش عادی مانند قبل است و در خاموشی ناگهانی ممکن است Event فروش یا آخرین بخش تاریخچه ثبت نشده باشد.
- شناسه CanceledItem.ID متعلق به ردیف اصلی فروش است؛ مقادیر اقتصادی ناقص Wire نباید به‌عنوان مبلغ قطعی مرجوعی تفسیر شوند.

### نمونه کاربردی ثبت مرجوعی در برنامه مصرف‌کننده

در پروژه DirectIntegration.WinForms، متدهای `ApplyInvoiceEvent` و `ApplyReturnedLines` در TesterForm.cs نمونه کامل رفتار مصرف‌کننده هستند:

1. فروش عادی را با کلید DeviceId + FID استخراج‌شده از Factor_Barcode ذخیره کنید (نه Factor_Number که شماره رسید است).
2. برای مرجوعی، Factor_Number همان FID فروش اصلی و ID هر CanceledItem شناسه ردیف اصلی است. فروش را با همان DeviceId + FID پیدا کنید و فقط ردیف متناظر را به وضعیت مرجوع‌شده تغییر دهید.
3. تکرار همان مرجوعی، وضعیت ردیف را دوباره تغییر نمی‌دهد. فاکتور و مبلغ و مشخصات اصلی دست‌نخورده می‌مانند؛ ثبت مالی مرجوعی و محاسبه مبلغ خالص جداگانه و بر اساس فروش اصلی در دیتابیس میزبان انجام می‌شود.
4. نمونه برای نمایش ۲۰۰۰ فاکتور اخیر، شاخص حافظه‌ای حداکثر ۵۰ هزار فروش و حداکثر ۸۱۹۲ شناسه ردیف مرجوعی منتظر دارد. اگر فروش قدیمی در شاخص باشد ولی از گرید خارج شده باشد، هنگام مرجوعی به گرید بازمی‌گردد. اگر اصل فروش در حافظه نباشد، مرجع منتظر می‌ماند و تعداد آن در نوار وضعیت نمایش داده می‌شود؛ اگر شناسه ردیف تطبیق یکتا نداشته باشد، شمارنده خطا افزایش می‌یابد. هیچ ردیف خالی یا مبلغ ساختگی برای مرجوعی تولید نمی‌شود.
5. این شاخص صرفاً برای برنامه تست است و با Clear Sales یا خروج از برنامه پاک می‌شود. در برنامه عملیاتی، به جای شاخص حافظه‌ای از دیتابیس دائمی فروش خود استفاده کنید؛ SDK نگهداری فاکتور تجاری را بر عهده ندارد.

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

## پایش غیرفعال شبکه و عملیات (Telemetry — فاز اول)

`TelemetryEnabled` پیش‌فرض true در Developer SDK است؛ قبل از Open می‌توان false کرد. موتور مشترک PLUS/T-PLUS در نسخه داخلی پیش‌فرض غیرفعال است و میزبان می‌تواند آن را قبل از Open فعال کند. تنظیم UI نرم‌افزار اصلی و پایش LSG/SQL هنوز در این فاز اضافه نشده‌اند.

هیچ Ping، Broadcast، بسته Heartbeat اضافی یا تغییر Timeout/Retry به‌علت Telemetry وجود ندارد. RTT از پاسخ دقیقاً همبسته با فرمان Heartbeat موجود گرفته می‌شود؛ شامل پردازش ترازو، شبکه، دریافت و زمان‌بندی میزبان است. نمونه‌های دارای Retry در صدک‌ها وارد نمی‌شوند. مقدار Jitter به‌صورت میانگین قدرمطلق اختلاف RTT متوالی در پنجره تعریف شده است. Timeout شمارش توالی ناموفق Heartbeat است نه درصد Packet Loss شبکه. حین انتقال ممکن است Heartbeat موجود ارسال نشود؛ نبود نمونه اثبات قطعی نیست.

خروجی CSV در `LogFolder/Telemetry/Metrics_YYYYMMDD_<RunId>.csv` است. ثبت‌ها شامل زمان UTC، RunId، SessionId، DeviceId، Endpoint، مدل/فریمور، پروفایل، پورت شنونده و نوع عملیات هستند؛ هیچ Payload، نام کالا یا رمز عبور ثبت نمی‌شود. شناسه شبکه و دستگاه برای عیب‌یابی محلی هستند؛ پیش از ارسال بیرونی لاگ مطابق سیاست مشتری بررسی شوند. آپلود خودکار وجود ندارد.

| Kind | مفهوم |
|---|---|
| Heartbeat | فقط موارد ناموفق یا دارای Retry به‌صورت سطر مستقل؛ نمونه‌های موفق عادی در خلاصه آماری تجمیع می‌شوند |
| HeartbeatTimeout | پایان توالی تلاش ناموفق |
| NetworkWindow | خلاصه حدود ۵ دقیقه‌ای نمونه‌های موجود: Mean/Min/Max/P50/P95/P99، Jitter، تعداد نمونه و Timeout |
| LegacyCommand | زمان تا پاسخ همبسته یا پایان تلاش، نوع فرمان و تعداد تلاش |
| Transfer | مدت کل انتقال، تعداد فریم و تلاش |
| ApiPreparation | زمان فراخوانی آماده‌سازی و enqueue |
| ApiOperation | مدت درخواست پذیرفته‌شده تا نتیجه، با Stopwatch |
| RxWindow / TxWindow | بایت‌های خوانده/نوشته‌شده در بازه و مدت بازه |
| SocketWriteWindow | مجموع مدت stream.Write و تعداد نوشتن موفق در بازه |
| SessionOpened / Authenticated / SessionClosed | چرخه نشست و مدت عمر |
| ConnectionFailure | نوع شکست ارتباط بدون payload یا متن خطای حساس |
| HostProcess | CPU نرمال‌شده به تعداد پردازنده منطقی، WorkingSet، ManagedHeap، Threads، Handles، GC و وضعیت صف Telemetry (کل فرایند میزبان) |

خلاصه شبکه، RX/TX و منابع فرایند هر ۵ دقیقه ثبت می‌شود. فرمان‌ها، خطاها و تغییر نشست همچنان جزئیات مستقل دارند؛ هنگام پایان نشست نیز خلاصه بازه ناقص ثبت می‌شود. فایل CSV با یک Timer مشترک در پس‌زمینه تقریباً هر ۳۰ ثانیه، فقط در صورت وجود اطلاعات قابل ثبت، نوشته می‌شود. این بازه صرفاً برای تخلیه صف محلی است و هیچ درخواست شبکه‌ای ایجاد نمی‌کند؛ مسیر ارتباطی صرفاً شمارنده اتمیک و صف محدود دارد. ظرفیت صف ۱۶۳۸۴ نمونه و سقف فایل روزانه هر Run برابر ۶۴ MiB است؛ فایل‌های بیش از هفت روز در زمان کارکرد فعال پاکسازی می‌شوند. در سرریز، خرابی دیسک یا سقف حجم، فقط نمونه پایش حذف می‌شود، نه عملیات ترازو. `DroppedTelemetrySamples` و `TelemetryWriteFailures` شمارنده‌های سطح فرایندند. Close منتظر فایل پایش نمی‌ماند؛ خروج فوری فرایند می‌تواند آخرین Batch پایش را از دست بدهد. سربار صفر ادعا نمی‌شود و اندازه‌گیری A/B با سیمولاتور لازم است.

فازهای بعد: زمان تک‌فریم انتقال، زمان دقیق ACK و مونتاژ فروش، Event queue/handler و صف مرجوعی، شاخص‌های LSG/SQL/همگام‌سازی، اتصال تنظیمات به UI برنامه اصلی و داشبورد.

