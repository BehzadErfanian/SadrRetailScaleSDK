# Sadr Scale SDK — Developer Edition

Developer: **Behzad Erfanian**  
Company: SADR Group  
SDK version: 1.0.0 — [Official release, 2026-12-16](https://github.com/BehzadErfanian/SadrRetailScaleSDK/releases/tag/v1.0.0)  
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
    AutoConnectEnabled = false, // Explicit IP registration
    ErrorLogEnabled = true,
    ErrorLogCompactMode = true,
    TelemetryEnabled = true,
    AutomaticSalesAck = true
};

manager.ConnectionStateChanged += state => { /* Update status UI */ };
manager.InvoiceReceived += (state, invoice) => { /* Persist/deduplicate */ };
manager.Open();

var address = IPAddress.Parse("192.168.1.100");
var result = await manager.ConnectAsync(address, CancellationToken.None);
```

پس از اولین موفقیت DLL مسئول بازیابی است. اگر Connect اولیه Timeout شد، مصرف‌کننده در چرخه اولیه قابل لغو خود، یک بار ReconnectAsync را برای تلاش بعدی درخواست می‌کند و نتیجه می‌گیرد. DLL فاصله ۳۰ ثانیه پس از Timeout را اعمال می‌کند؛ مهلت هر تلاش اولیه Standard برابر ۳۰ و HighDensity برابر ۶۰ ثانیه است. Heartbeat هر دو پروفایل ۵ ثانیه است. در صورت لغو، شکست احراز هویت یا Disconnect، حلقه اولیه ادامه پیدا نکند. پس از Connected دیگر Reconnect از طرف مصرف‌کننده لازم نیست. عملیات Connect تکراری وضعیت جاری را بازمی‌گرداند. Disconnect مقصد را از مدیریت خودکار حذف می‌کند؛ Close و Dispose درخواست‌های فعال را متوقف می‌کنند.

## اتصال خودکار یا ثبت صریح

AutoConnectEnabled به‌صورت پیش‌فرض false است. برای میزبان دارای فهرست IP مشخص false باقی بماند؛ تنها IPهایی که مصرف‌کننده با ConnectAsync ثبت کرده وارد چرخه مدیریت می‌شوند. برای برنامه عمومی مقدار true را قبل از Open تنظیم کنید؛ اتصال TCP ورودی ترازو به IP و پورت سرور خودکار وارد همان احراز هویت و مدیریت عملیات Managed می‌شود. این حالت هیچ اسکن شبکه یا ارسال Broadcast انجام نمی‌دهد و نیاز به وارد کردن IP دستی ندارد. در هر دو حالت پس از اولین اتصال موفق، بازیابی خودکار فعال است.

Disconnect و لغو ثبت اولیه مانع پذیرش مجدد خودکار همان IP در نشست جاری سرور می‌شوند؛ ConnectAsync/ReconnectAsync صریح این محدودیت را برمی‌دارد. شکست احراز هویت اولیه نیز برای همان نشست به ثبت مجدد صریح نیاز دارد. Timeout اولیه تابع فاصله تلاش مجدد موجود است. Close/Open جدید فهرست منع پذیرش خودکار را پاک می‌کند. شناسایی مقصد مانند حالت Managed دستی بر اساس IP است؛ برای هر ترازو IP مجزا لازم است. گزینه عمومی در برنامه تست پیش‌فرض فعال است.

در حالت عمومی با AutoConnectEnabled=true، اگر نشست قبلی پایان یافته باشد، یک ترازوی جایگزین در همان IP با DeviceId جدید پس از احراز هویت کامل پذیرفته می‌شود. رویداد Connected با Reason=DeviceIdentityReplaced، شناسه و SessionId جدید و ReconnectCount=0 منتشر می‌شود. این رفتار به معنی انتقال عملیات، تنظیمات یا هویت فروش ترازو قبلی نیست. در حالت AutoConnectEnabled=false، بازیابی همچنان به DeviceId قبلی مقید است؛ برای تعویض عمدی دستگاه ابتدا Disconnect و سپس ConnectAsync صریح انجام شود.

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
| فروش | InvoiceReceived, AutomaticSalesAck, PendingReturnNotifications, GetPendingReturnReferences |
| وضعیت | ConnectionStateChanged, DroppedConnectionNotifications |
| ایمنی رویداد | DroppedInvoiceNotifications, EventHandlerFailures |
| لاگ | ErrorLogEnabled, ErrorLogCompactMode, LogFolder |
| پایش | TelemetryEnabled, DroppedTelemetrySamples, TelemetryWriteFailures |
| مشخصات | Version, NetworkProfile, Port |

تمام عملیات دارای ScaleOperationResult هستند؛ Busy و NotReady بلافاصله برمی‌گردند و عملیات جدیدی برای بعد صف نمی‌شود. موفقیت انتقال به تأیید معتبر ترازو وابسته است. Data برای دریافت کالا/کلید/تنظیمات/کاربر به ترتیب List<PLU>، List<HotkeyMapping>، List<Parameter>، DeviceUser است. تغییر رمز فعلاً ResponseReceived می‌دهد تا معنی پاسخ سخت‌افزار تأیید شود. نتیجه PartialSuccess در ارسال ترکیبی به معنی موفقیت مرحله کالا و شکست کلید است.

## نام پارامترها برای هر مدل

برای ساخت Parameter، به‌جای شماره خام از Enum مدل مقصد استفاده کنید:

```csharp
var plus = new Parameter(PlusParameterType.BoothName, "غرفه ۱");
var tplus = new Parameter(TPlusParameterType.BoothName, "غرفه ۱");

var settings = new List<Parameter>
{
    new Parameter(TPlusParameterType.SaleReturn, "1"),
    new Parameter(TPlusParameterType.DirectSale, "0"),
    new Parameter(TPlusParameterType.PriceChange, "1")
};
```

`PlusParameterType` شامل ۷۸ کلید شناخته‌شده PLUS و `TPlusParameterType` شامل ۹۹ کلید کاتالوگ T-PLUS است. نام‌ها به همراه توضیحات در سورس تعریف شده‌اند. برای مثال BoothName در PLUS شماره 42 و در T-PLUS شماره 4 است. انتخاب مدل و Enum درست مسئولیت توسعه‌دهنده است؛ Constructor صرفاً همان شماره را به ساختار Parameter قبلی منتقل می‌کند و هیچ اعتبارسنجی یا تشخیص مدل جدیدی اضافه نشده است. `ParameterType` و Constructor قدیمی برای سازگاری حفظ شده‌اند؛ Key دریافتی همچنان همان نوع قدیمی است، پس برای نمایش نام، شماره را مطابق مدل تفسیر کنید. وجود نام پارامتر به معنی مجاز بودن ارسال همه کلیدهای رزروشده یا حساس از API عمومی نیست.

## الگوی اجرای عملیات و مهاجرت از DLL قدیمی

یک Manager برای تمام ترازوهای یک پورت در طول عمر برنامه داشته باشید. Connect و Send را برای هر درخواست با نمونه جدید انجام ندهید. برای رابط کاربری از await و برای عملیات‌های یک ترازو از ترتیب منطقی استفاده کنید. درخواست Busy یعنی عملیات قبلی هنوز تمام نشده؛ آن را خودکار تکرار نکنید. نتیجه، OperationId، Reason و Duration را برای عیب‌یابی نگه دارید. IsSuccessful فقط برای Success است؛ ResponseReceived و PartialSuccess نیازمند بررسی جداگانه‌اند.

```csharp
var result = await manager.SendProductsAndHotkeysAsync(address, products, keys,
    clearExisting: false);
if (result.Status == ScaleOperationStatus.PartialSuccess)
{
    // کالا تأیید شده است؛ کلید سریع را پس از بررسی وضعیت اصلاح کنید.
}
else if (result.Status != ScaleOperationStatus.Success)
{
    // نتیجه را نمایش دهید؛ به‌صورت کورکورانه درخواست را تکرار نکنید.
}
```

در T-PLUS، کلید سریع نگاشت مستقل KeyNumber به PluNumber است؛ ارسال نگاشت به معنی ایجاد کالا نیست. برای عملیات ترکیبی، SDK ابتدا ارسال کالا را تأیید می‌کند و سپس کلیدها را می‌فرستد. PLU ID باید یکتا و مثبت باشد؛ بارکد الزاماً یکتا نیست. ارسال ۱ تا ۱۴۰ نگاشت ممکن است؛ فقط کلیدهای تغییرکرده را بفرستید. PluNumber صفر فقط همان کلید را آزاد می‌کند و کلیدهای ارسال‌نشده بدون تغییر می‌مانند. ValidateFull برای snapshot کامل اختیاری است، نه پیش‌نیاز ارسال. در PLUS قابلیت نگاشت مستقل T-PLUS را فرض نکنید. clearExisting فقط در صورت تصمیم صریح به جایگزینی کامل کالا فعال شود. عملیات ریست مستقل شماره رسید در این API وجود ندارد. رمز، تنظیمات حساس و پاک‌کردن کالا را ابتدا روی ترازوی آزمایشگاهی آزمون کنید.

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

نسخه 1.0.0 در ۱۶ دسامبر ۲۰۲۶ منتشر شد. Build ویندوز با صفر خطا و هشدار، Smoke و آزمون‌های گزارش‌شده مالک پروژه شامل قابلیت‌های نمونه عمومی و اتصال موفق بوده‌اند. آزمون بار در مقیاس نصب واقعی، پذیرش مستقل مدل/فریمور هدف و ثبت تجاری مشتری همچنان وظیفه یکپارچه‌ساز است. [گزارش پذیرش](Acceptance_RC_FA.md) و [راهنمای شروع](GettingStarted_FA.md) را ببینید.

## ساخت برنامه تست روی Windows

۱. جفت DLL محافظت‌شده و manifest SHA-256 را از بسته رسمی صدر تهیه کنید؛ سورس موتور برای مصرف‌کننده لازم نیست.

۲. در ریشه این ریپو یا بسته استخراج‌شده، `Build\Stage-Libraries.ps1` را با ProtectedDirectory و ProtectedHashManifest خروجی مرحله اول اجرا کنید، سپس `Build\Build.ps1` را اجرا کنید. گزارش Smoke در artifacts/DeveloperSmoke.txt و فایل برنامه در Samples/DirectIntegration.WinForms/bin/Release/SadrRetailScaleTester.exe است.

۳. IP و پورت سرور را در ترازو تنظیم کنید، در برنامه Open کنید؛ اگر اتصال خودکار فعال است، منتظر اتصال ورودی ترازو بمانید. در حالت دستی IP ترازو را وارد کنید و ConnectAsync بزنید. تلاش اولیه و لغو آن قابل کنترل‌اند. پس از اولین اتصال بازیابی خودکار است. برای آزمایش تداخل از دکمه خواندن دوباره هم‌زمان استفاده کنید. درخواست دوم باید Busy یا نتیجه معتبر در صورت پایان درخواست اول باشد. برای آزمون حذف کالا و تغییر شبکه فقط روی دستگاه آزمایشگاهی اقدام کنید.

## پایش غیرفعال شبکه و عملیات (Telemetry — فاز اول)

`TelemetryEnabled` پیش‌فرض true در Developer SDK است؛ قبل از Open می‌توان false کرد. موتور مشترک PLUS/T-PLUS در نسخه داخلی پیش‌فرض غیرفعال است و میزبان می‌تواند آن را قبل از Open فعال کند. تنظیم UI نرم‌افزار اصلی و پایش LSG/SQL هنوز در این فاز اضافه نشده‌اند.

هیچ Ping، Broadcast، بسته Heartbeat اضافی یا تغییر Timeout/Retry به‌علت Telemetry وجود ندارد. RTT از پاسخ دقیقاً همبسته با فرمان Heartbeat موجود گرفته می‌شود؛ شامل پردازش ترازو، شبکه، دریافت و زمان‌بندی میزبان است. نمونه‌های دارای Retry در صدک‌ها وارد نمی‌شوند. مقدار Jitter به‌صورت میانگین قدرمطلق اختلاف RTT متوالی در پنجره تعریف شده است. Timeout شمارش توالی ناموفق Heartbeat است نه درصد Packet Loss شبکه. حین انتقال ممکن است Heartbeat موجود ارسال نشود؛ نبود نمونه اثبات قطعی نیست.

خروجی CSV در `LogFolder/Telemetry/Metrics_YYYYMMDD_<RunId>[_NNNN].csv` است. ثبت‌ها شامل زمان UTC، RunId، SessionId، DeviceId، Endpoint، مدل/فریمور، پروفایل، پورت شنونده و نوع عملیات هستند؛ هیچ Payload، نام کالا یا رمز عبور ثبت نمی‌شود. شناسه شبکه و دستگاه برای عیب‌یابی محلی هستند؛ پیش از ارسال بیرونی لاگ مطابق سیاست مشتری بررسی شوند. آپلود خودکار وجود ندارد.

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
| SessionOpened / Authenticated / SessionClosed | چرخه نشست، مدت عمر و علت خاتمه؛ Expected/Unexpected |
| ConnectionAttempt / RecoveryAttempt | انتخاب واقعی یک Transport برای Handshake اولیه یا بازیابی؛ Attempts شماره تلاش در همان چرخه |
| ConnectionCompleted / RecoveryCompleted | احراز هویت موفق؛ Count تعداد بازیابی موفق در ManagedEntry و Attempts تعداد تلاش Handshake از شروع چرخه؛ DurationMs در بازیابی مدت از تشخیص قطع تا اتصال مجدد |
| ConnectionState | وضعیت قطع/بازیابی/پایان درخواست و علت؛ Count تعداد بازیابی موفق و Attempts تعداد تلاش Handshake |
| ConnectionFailure | علت، جزئیات Probe، نوع Exception (نه متن خطا)؛ Attempts تعداد شکست متوالی و Count آستانه قطع |
| HostProcess | CPU نرمال‌شده به تعداد پردازنده منطقی، WorkingSet، ManagedHeap، Threads، Handles، GC و وضعیت صف Telemetry (کل فرایند میزبان) |

خلاصه شبکه، RX/TX و منابع فرایند تقریباً هر ۵ دقیقه از شروع پایش ثبت می‌شود؛ Timer پس‌زمینه در شروع فعال می‌شود و دیگر اولین گزارش را عمداً ۳۰ ثانیه عقب نمی‌اندازد. زمان‌بندی واقعی تابع Scheduler و زمان تخلیه صف است. فرمان‌ها، خطاها و تغییر نشست همچنان جزئیات مستقل دارند؛ هنگام پایان نشست نیز خلاصه بازه ناقص ثبت می‌شود. فایل CSV با یک Timer مشترک در پس‌زمینه تقریباً هر ۳۰ ثانیه، فقط در صورت وجود اطلاعات قابل ثبت، نوشته می‌شود. این بازه صرفاً برای تخلیه صف محلی است و هیچ درخواست شبکه‌ای ایجاد نمی‌کند؛ مسیر ارتباطی صرفاً شمارنده اتمیک و صف محدود دارد. ظرفیت صف ۱۶۳۸۴ نمونه است. هر فایل جدید حداکثر ۵ MiB دارد و به بخش شماره‌دار بعدی می‌چرخد؛ مجموع فایل‌های CSV پایش در همان پوشه حداکثر ۵۰ MiB هدف‌گذاری شده و قبل از نوشتن با حذف قدیمی‌ترین فایل‌های متعلق به Telemetry کنترل می‌شود. فایل‌های بیش از هفت روز نیز هنگام شروع و سپس تقریباً هر پنج دقیقه در اجرای فعال پاکسازی می‌شوند. در صورت قفل بودن فایل‌ها یا نبود امکان تأمین سهمیه، داده جدید پایش نوشته نمی‌شود. فایل‌های SDL، فایل مرجوعی، دیتابیس و فایل‌های متفرقه مشمول این پاکسازی نیستند. در سرریز، خرابی دیسک یا سقف حجم، فقط نمونه پایش حذف می‌شود، نه عملیات ترازو. `DroppedTelemetrySamples` و `TelemetryWriteFailures` شمارنده‌های سطح فرایندند. Close منتظر فایل پایش نمی‌ماند؛ خروج فوری فرایند می‌تواند آخرین Batch پایش را از دست بدهد. سربار صفر ادعا نمی‌شود و اندازه‌گیری A/B با سیمولاتور لازم است.

در این فاز هیچ رکورد مستقل Telemetry برای هر فاکتور، قلم، بسته فروش یا ACK فروش ثبت نمی‌شود؛ تنها حجم ترافیک در آمار تجمیعی موجود منعکس می‌شود. ثبت زمان و تعداد تلاش فرمان‌ها و رخدادهای اتصال حفظ شده است. شمارنده بازیابی ManagedEntry با ایجاد عضویت جدید یا تعویض هویت دستگاه بازنشانی می‌شود؛ مدت قطعی از تشخیص توسط موتور تا احراز هویت موفق اندازه‌گیری می‌شود، نه لحظه فیزیکی قطع شبکه. در نسخه داخلی غیر Managed چرخه نشست و شکست ارتباط ثبت می‌شوند؛ شمارنده صریح بازیابی Managed مخصوص حالت Managed است. توسعه جزئیات فروش یا سایر موتورها خارج از محدوده این فاز است.


## ساخت بسته محلی آزمایشی (برای نگهدارنده)

پس از Stage جفت DLL تأییدشده، `Build/Package-DeveloperRC.ps1` را اجرا کنید؛ این ابزار Build و Smoke را دوباره اجرا می‌کند. پیش از آن لاگ‌های موردنیاز را خارج از bin/obj نگه دارید، زیرا Build این پوشه‌ها را بازسازی می‌کند. خروجی ZIP در `artifacts/Packages` شامل جفت DLL محافظت‌شده، manifest هش، راهنما، Tester اجرایی و سورس نمونه عمومی است؛ هیچ سورس موتور، فایل PDB، لاگ، داده فروش یا بسته خصوصی مشتری در آن نیست. برای استفاده مستقل، پس از استخراج `Build/Build.ps1` را اجرا کنید. برای مصرف‌کننده، [ZIP نسخه رسمی](https://github.com/BehzadErfanian/SadrRetailScaleSDK/releases/tag/v1.0.0) مرجع دریافت DLL است؛ بسته محلی آزمایشی به‌صورت خودکار منتشر نمی‌شود.
