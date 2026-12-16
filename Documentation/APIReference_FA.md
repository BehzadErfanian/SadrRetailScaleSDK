# مرجع اولیه API مستقیم

این جدول براساس API موتور فعلی تهیه شده است؛ هنوز نتیجه آزمون مستقل سخت‌افزاری نیست.

| مسئولیت | API |
|---|---|
| ایجاد سرور | SibeSadr_Server، Port، Open |
| شروع ارتباط | ConnectionMode (Automatic / Manual)، TransportAccepted، Connect(IPAddress, int) یا Connect(SibeSadr_Device)، DeviceConnected |
| قطع منطقی | SibeSadr_Device.SoftDisconnect |
| وضعیت | Connected_Devices، DeviceDisconnected، DeviceVerified، HeartbeatConfirmed |
| شناسه | SibeSadr_Device.ID |
| کالا | SendPluSetToDevice(List<PLU>, bool)، RequestPluSetFromDevice |
| تغییر کالا | SendPluSetToDevice(list, false) بر اساس PLU.ID |
| کلید T-PLUS | SendHotkeyMappingsToDevice، RequestHotkeyMappingsFromDevice |
| تنظیمات | SendParametersToDevice، RequestParametersFromDevice |
| ساعت | SetDeviceDateTime |
| قفل ترازو | SetScaleLock(bool)، ParametersWriteConfirmed |
| پیام دستی | ShowManualDeviceMessage، ManualDeviceMessageConfirmed، ManualDeviceMessageRejected |
| نام و رمز کاربر | SetDeviceUserName، ChangeDeviceUserPassword |
| دریافت و ارسال مشخصات کامل کاربر | RequestUserFromDevice(UserType)، SendUserToDevice(DeviceUser)، UserReceived، UserWriteConfirmed؛ در موتور و نمونه مستقیم موجود؛ پذیرش سخت‌افزاری باقی است. |
| شماره فاکتور | ریست مستقل ممنوع؛ متد قدیمی `ResetDeviceInvoiceNumber` فقط برای سازگاری باقی مانده و `NotSupportedException` می‌دهد. |
| نتیجه انتقال | PlusTransferCompleted، TransferProgress، CommandError |
| فروش | SalesMode، CompleteInvoiceReceived، InvoiceReceived، InvoiceReturnReceived (کاندید محافظت‌شده) |
| آزادسازی | Dispose |

فضای نام SibeSadr است. برای هر میزبان یک سرور و برای هر ترازو یک session استفاده شود؛ از دستکاری Socket، Thread، صف داخلی و جزئیات پروتکل اجتناب کنید. رویدادها ممکن است روی Thread شبکه اجرا شوند؛ UI باید با BeginInvoke به‌روزرسانی شود.

در ارسال PLU، فقط ID حافظه شناسه یکتا است؛ Barcode می‌تواند تکراری یا خالی باشد. متد قدیمی `SendPluUpdatesByBarcodeToDevice` غیرفعال است. واحد پول، محدودیت فیلدها و رفتار به‌روزرسانی باید با مدل و Firmware آزموده شوند. برای T-PLUS، ارسال ۱ تا ۱۴۰ کلید ممکن است؛ کلید ارسال‌نشده بدون تغییر است و PluNumber=0 یعنی حذف تخصیص همان کلید. قرارداد کلید PLUS قدیمی جداگانه باید آزموده شود. در نمونه فعلی عملیات مخرب با تأیید کاربر اجرا می‌شود.

ابزارهای تشخیص ارتباط داخلی جزء قرارداد عمومی SDK نیستند؛ توسعه‌دهنده فقط با مدل‌ها، متدها و رویدادهای مستند کار می‌کند.

## اتصال خودکار و دستی

قبل از Open، ConnectionMode را تنظیم کنید. پیش‌فرض Automatic برای سازگاری با نرم‌افزار صدر حفظ شده است. TCP از سمت ترازو به IP و پورت شنونده آغاز می‌شود؛ Connect در DLL شروع TCP خروجی نیست، بلکه احراز هویت روی اتصال ورودی موجود را آغاز می‌کند.

```csharp
var server = new SibeSadr_Server
{
    Port = 5000,
    ConnectionMode = PlusConnectionMode.Automatic,
    SalesMode = SalesReceiveMode.AutomaticAck
};
server.TransportAccepted += d => { /* d.ClientIP: endpoint, not yet authenticated */ };
server.DeviceConnected += d => { /* d.ID, d.Name, d.ClientIP, d.ProtocolProfile.Model, d.AuthenticatedAt */ };
server.DeviceDisconnected += d => { /* update connection state */ };
server.Open();
```

در Manual، پس از TransportAccepted و تصمیم مصرف‌کننده، فراخوانی server.Connect(device) برای همان نشست یا server.Connect(ip, port) برای آخرین اتصال موجود با آن IP لازم است. اگر هنوز TCP نرسیده باشد، Connect مقدار null می‌دهد. برای چند ترازو پشت یک IP، انتخاب شیء نشست دقیق‌تر است. Event اتصال پس از ACK احراز هویت صادر می‌شود؛ نام نمایشی، شماره ترازو و سایر تنظیمات واقعی با RequestParametersFromDevice و ParametersReceived خوانده می‌شوند. رویدادها روی Threadهای ارتباطی هستند؛ پردازش سنگین را خارج از Handler انجام دهید.

### اتصال مجدد

موتور وضعیت سوکت و heartbeat را بررسی می‌کند؛ خطای منفرد الزاماً قطع محسوب نمی‌شود. پس از قطع قطعی، نشست قبلی حذف و عملیات انتقال فعال لغو می‌شود. ترازو باید خودش TCP تازه ایجاد کند. در Automatic، احراز هویت خودکار روی نشست تازه انجام و DeviceConnected دوباره صادر می‌شود. در Manual، TransportAccepted دوباره صادر می‌شود و Connect تازه لازم است؛ مجوز نشست قبلی به نشست جدید منتقل نمی‌شود. پس از اتصال مجدد شیء Device تازه را با ID ترازو جایگزین کنید و عملیات ناموفق را پس از بررسی وضعیت دوباره درخواست دهید؛ ارسال خودکار عملیات نیمه‌تمام تضمین نمی‌شود. قطع و وصل شبکه و تکرار فاکتور تابع ACK و فریمور است، نه ذخیره‌سازی ماندگار SDK.

## فیلدهای کامل کالا (PLU)

نمونه Direct هر ۱۲ فیلد موجود در پروتکل PLUS/T-PLUS را برای ارسال و دریافت پوشش می‌دهد: ID، Barcode، ItemCode، Name، Price، DiscountPercent، TaxPercent، ShelfDate، Plu_Type، Stock، ThePurchasePrice و PointOfOrder. Barcode و ItemCode مستقل هستند و هیچ‌کدام جایگزین ID یکتا نمی‌شوند. ShelfDate مدت ماندگاری بر حسب روز است؛ تخفیف ۰ تا ۱۰۰ و مالیات و ماندگاری از نظر ظرفیت فیلد پروتکل ۰ تا ۲۵۵ هستند (دامنه عملی را فریمور تعیین می‌کند). فیلدهای اختیاری عددی خالی در نمونه صفر می‌شوند. مقادیر موجودی و قیمت بدون تبدیل واحد ارسال می‌شوند. ItemClassCode، OriginalRialPrice و OriginalRialCost اطلاعات داخلی مدل هستند و روی سیم PLUS/T-PLUS ارسال نمی‌شوند.

## ارسال ترتیبی کالا و کلید سریع (T-PLUS)

`Guid[] ids = device.SendPluAndHotkeysToDevice(items, mappings, false);`

هر دو payload قبل از صف آماده می‌شوند. ورودی mappings شامل فقط نگاشت‌های موردنظر (۱ تا ۱۴۰ کلید) است؛ صفر یعنی حذف تخصیص همان کلید. ابتدا فرمان ۶ کالا و فقط پس از Confirm نهایی همان عملیات، فرمان ۱۸ کلید سریع آغاز می‌شود. ترتیب شناسه‌های خروجی: کالا، کلید سریع. با PlusTransferCompleted و OperationId نتیجه هر مرحله را بررسی کنید. خطای کالا مانع ارسال کلید می‌شود؛ خطای کلید پس از موفقیت کالا، موفقیت جزئی است و rollback کالا انجام نمی‌شود. در خطای مقدماتی LCD یا قطع ارتباط، CommandError/DeviceDisconnected را نیز بررسی کنید؛ تضمین صدور نتیجه جداگانه برای مرحله‌ای که شروع نشده وجود ندارد. در حالت false کالاهای دیگر حفظ می‌شوند؛ true جایگزینی کامل کالا است و تمام کلیدهای غیرصفر باید به یکی از PLUهای ورودی اشاره کنند. برای تغییر تکی یا چند کلید با حفظ بقیه، فقط ردیف‌های تغییرکرده را ارسال کنید؛ کلیدهای غایب حفظ می‌شوند و readback قبلی الزامی نیست. لیست را با صفر تکمیل نکنید مگر عمداً قصد حذف سایر تخصیص‌ها را داشته باشید. PLUS قدیمی نگاشت مستقل ۱۴۰ کلید ندارد. نمونه Direct در تب کالا دکمه ارسال ترکیبی دارد.

### کاربران و قفل دستگاه

در نمونه آزمایشگاهی، قفل/باز کردن قفل با SetScaleLock(true/false) از مسیر فرمان ۸ و پارامتر ۳۴ انجام می‌شود؛ تأیید نهایی ParametersWriteConfirmed است. دریافت کاربر با RequestUserFromDevice و UserReceived، و ارسال کامل مشخصات با SendUserToDevice و UserWriteConfirmed انجام می‌شود. پیش از ارسال کامل، همان کاربر و همان نشست باید خوانده شوند. رمز خوانده‌شده در حافظه فرم حفظ می‌شود و در Log نمایش داده نمی‌شود؛ تغییر رمز جداگانه با ChangeDeviceUserPassword است. PLUS دارای هفت و T-PLUS دارای شش مجوز قابل‌تنظیم است؛ AccessToPluProperties برای T-PLUS رزرو شده و نمایش داده نمی‌شود. برای مهاجرت تره‌بار فقط SetDeviceUserName و ChangeDeviceUserPassword برای AdminUser لازم است؛ مدیریت کامل کاربران برای SDK عمومی باقی می‌ماند.

## انتخاب پروفایل شبکه پیش از Open

پروفایل شبکه با یک Property انتخاب می‌شود. Standard (پیش‌فرض) برای شبکه معمولی و HighDensity برای شبکه پرتراکم مانند آدریان است. تنظیمات داخلی Heartbeat، Timeout و آستانه خطا توسط DLL مدیریت می‌شوند و مصرف‌کننده نیازی به تنظیم جداگانه ندارد.

```csharp
var server = new SibeSadr_Server
{
    Port = 5000,
    NetworkProfile = ScaleNetworkProfile.HighDensity
};
server.Open();
```

تغییر NetworkProfile هنگام باز بودن سرور مجاز نیست. منطق ACK، Retry و سلامت ارتباط موجود حفظ شده است. نام پروفایل در Diagnostics ثبت می‌شود. Connect اولیه محدود و Managed Connection در سورس جدید اضافه شده‌اند؛ پذیرش عملی باقی است.

## تنظیم ثبت خودکار خطا و رخدادهای مهم

```csharp
var server = new SibeSadr_Server
{
    NetworkProfile = ScaleNetworkProfile.HighDensity,
    ErrorLogEnabled = true,
    ErrorLogCompactMode = true
};
server.Open();
// پس از پایدار شدن محیط، در صورت نیاز:
// server.ErrorLogEnabled = false;
```

ErrorLogEnabled ثبت خودکار فایل Errors SDL را روشن/خاموش می‌کند. تغییر آن در زمان اجرا هم مجاز است. ErrorLogCompactMode رخدادهای مهم اتصال، خطاها و نتیجه Retry را بدون پیوست خودکار TCP خام ثبت می‌کند؛ بسته‌های عادی و Heartbeat موفق در این فایل ذخیره نمی‌شوند. تنظیم‌ها به دلیل زیرساخت مشترک Diagnostics در سطح فرایند هستند، نه برای هر ترازو یا هر نمونه سرور. پیش‌فرض موتور برای سازگاری با نرم‌افزار صدر همچنان ثبت خودکار فعال و حالت قبلی است؛ نمونه SDK حالت Compact را فعال می‌کند. خاموش کردن فایل خودکار به معنای قطع Event، تغییر ACK/Retry، خاموش کردن Capture دستی یا Windows Event Log بحرانی نیست؛ رکوردهای قبلاً صف‌شده ممکن است Flush شوند و فایل‌های قبلی حذف نمی‌شوند.

چرخش فایل و پاک‌سازی دوره‌ای بر اساس اندازه و عمر در Diagnostics انجام می‌شود؛ سقف پوشه سقف دوره‌ای است، نه محدودیت سخت لحظه‌ای. فایل‌نویسی در مسیر ارتباط انجام نمی‌شود. مسیر فایل با CommunicationDiagnostics.LogFolder قابل مشاهده و با Initialize در آغاز برنامه قابل تعیین است؛ میزبان هنگام خروج نهایی CommunicationDiagnostics.Shutdown را فراخوانی کند. در برنامه‌های چندسروری، یک میزبان مالک تنظیم و Shutdown زیرساخت مشترک است. حالت Compact حذف raw را تضمین می‌کند ولی پالایش کامل تمام متن خطاها از اطلاعات حساس هنوز تأیید نشده؛ قبل از ارسال فایل به پشتیبانی بررسی شود. برای عیب‌یابی تخصصی Capture زمان‌دار جداگانه موجود است.

## عملیات محافظت‌شده در Managed Mode

در آدریان فقط از API سطح سرور استفاده شود، نه فراخوانی مستقیم متدهای low-level روی شیء SibeSadr_Device. این مسیر برای هر ترازو یک رزرو مستقل دارد؛ درخواست دوم، چه تکرار همان فرمان و چه فرمان متفاوت، بلافاصله Busy و شناسه عملیات فعال را برمی‌گرداند و صف یا worker جدید ایجاد نمی‌کند. اگر نشست آماده نیست NotReady همراه وضعیت ارتباط برمی‌گردد. پس از پایان عملیات، درخواست تازه مجاز است؛ Busy کوتاه در زمان پاک‌سازی پروتکل یا فرمان داخلی ترازو نیز طبیعی است. دریافت فروش مستقل و event-driven باقی می‌ماند.

```csharp
ScaleOperationResult result = await server.SendManagedProductsAndKeysAsync(address, products, keys);
if (result.Status == ScaleOperationStatus.Busy)
{
    // هیچ درخواست جدیدی به ترازو ارسال نشده است.
    // ActiveOperation و ActiveOperationId در صورت اشغال توسط درخواست میزبان مشخص‌اند.
}
```

متدهای محافظت‌شده: SendManagedProductsAsync، SendManagedHotkeysAsync، SendManagedProductsAndKeysAsync، ReadManagedProductsAsync، ReadManagedHotkeysAsync، ReadManagedParametersAsync، SendManagedParametersAsync، SetManagedScaleLockAsync، SetManagedDateTimeAsync، ShowManagedMessageAsync، SetManagedUsernameAsync، ChangeManagedPasswordAsync، ReadManagedUserAsync و SendManagedUserAsync.

نتیجه دارای OperationId، Operation، Status، Connection، ActiveOperation، ActiveOperationId، Reason، Duration و Data است. موفقیت فقط با پاسخ معتبر پروتکل گزارش می‌شود. داده دریافت در Data قرار دارد. برای تغییر رمز، فعلاً ResponseReceived و پاسخ خام فرمان در Data برمی‌گردد؛ معنی دقیق موفق/ناموفق پاسخ فرمان ۱۴ باید در پذیرش سخت‌افزار مشخص شود. قطع یا Close عملیات فعال را پایان می‌دهد و درخواست ناموفق پس از اتصال مجدد خودکار تکرار نمی‌شود. در ارسال ترکیبی، موفقیت کالا و شکست کلید PartialSuccess است. فرمان بی‌پاسخ از retry فعلی موتور استفاده می‌کند؛ watchdog نهایی فقط برای عملیات گیرکرده در نظر گرفته شده است.

توجه: حفاظت مذکور برای API Managed است. API خام موجود به دلیل سازگاری نرم‌افزار صدر حفظ شده و نباید در کد آدریان استفاده شود. نتیجه Busy به معنی ایجاد صف ارسال بعدی نیست. Open/Close تکراری چرخه موازی ایجاد نمی‌کند. Event وضعیت روی worker مشترک تحویل می‌شود؛ در صورت توقف طولانی مصرف‌کننده، صف محدود است و گزارش overflow و شماره Sequence امکان استعلام مجدد وضعیت را فراهم می‌کنند. تعداد workerهای دریافت TCP همچنان تابع معماری فعلی موتور است؛ ظرفیت عملیاتی و shutdown تحت فشار نیازمند تست است.
