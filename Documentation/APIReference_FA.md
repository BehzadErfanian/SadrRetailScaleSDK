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

در ارسال PLU، فقط ID حافظه شناسه یکتا است؛ Barcode می‌تواند تکراری یا خالی باشد. متد قدیمی `SendPluUpdatesByBarcodeToDevice` غیرفعال است. واحد پول، محدودیت فیلدها و رفتار به‌روزرسانی باید با مدل و Firmware آزموده شوند. برای T-PLUS، ارسال کامل کلیدها شامل ۱۴۰ ردیف است و PluNumber=0 یعنی بدون تخصیص. قرارداد کلید PLUS قدیمی جداگانه باید آزموده شود. در نمونه فعلی عملیات مخرب با تأیید کاربر اجرا می‌شود.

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

هر دو payload قبل از صف آماده می‌شوند. ورودی mappings شامل تمام ۱۴۰ نگاشت است؛ صفر یعنی حذف تخصیص. ابتدا فرمان ۶ کالا و فقط پس از Confirm نهایی همان عملیات، فرمان ۱۸ کلید سریع آغاز می‌شود. ترتیب شناسه‌های خروجی: کالا، کلید سریع. با PlusTransferCompleted و OperationId نتیجه هر مرحله را بررسی کنید. خطای کالا مانع ارسال کلید می‌شود؛ خطای کلید پس از موفقیت کالا، موفقیت جزئی است و rollback کالا انجام نمی‌شود. در خطای مقدماتی LCD یا قطع ارتباط، CommandError/DeviceDisconnected را نیز بررسی کنید؛ تضمین صدور نتیجه جداگانه برای مرحله‌ای که شروع نشده وجود ندارد. در حالت false کالاهای دیگر حفظ می‌شوند؛ true جایگزینی کامل کالا است و تمام کلیدهای غیرصفر باید به یکی از PLUهای ورودی اشاره کنند. ارسال تکی کالا با حفظ بقیه کلیدها نیازمند snapshot کامل نگاشت‌های قبلی یا بانک کلید معتبر مصرف‌کننده است؛ لیست ناقص را با صفر تکمیل نکنید مگر عمداً قصد حذف سایر تخصیص‌ها را داشته باشید. PLUS قدیمی نگاشت مستقل ۱۴۰ کلید ندارد. نمونه Direct در تب کالا دکمه ارسال ترکیبی دارد.

### کاربران و قفل دستگاه

در نمونه آزمایشگاهی، قفل/باز کردن قفل با SetScaleLock(true/false) از مسیر فرمان ۸ و پارامتر ۳۴ انجام می‌شود؛ تأیید نهایی ParametersWriteConfirmed است. دریافت کاربر با RequestUserFromDevice و UserReceived، و ارسال کامل مشخصات با SendUserToDevice و UserWriteConfirmed انجام می‌شود. پیش از ارسال کامل، همان کاربر و همان نشست باید خوانده شوند. رمز خوانده‌شده در حافظه فرم حفظ می‌شود و در Log نمایش داده نمی‌شود؛ تغییر رمز جداگانه با ChangeDeviceUserPassword است. PLUS دارای هفت و T-PLUS دارای شش مجوز قابل‌تنظیم است؛ AccessToPluProperties برای T-PLUS رزرو شده و نمایش داده نمی‌شود. برای مهاجرت تره‌بار فقط SetDeviceUserName و ChangeDeviceUserPassword برای AdminUser لازم است؛ مدیریت کامل کاربران برای SDK عمومی باقی می‌ماند.

## تنظیم زمان‌بندی ارتباط پیش از Open

Propertyهای زیر در SibeSadr_Server قابل تنظیم هستند. مقدارهای پیش‌فرض همان رفتار قبلی موتور را حفظ می‌کنند؛ تغییر در زمان Open مجاز نیست. همه زمان‌ها بر حسب ثانیه و برای هر تلاش/قاب هستند، نه مهلت کل عملیات. CommandTimout تاریخی جایگزین این تنظیمات نیست.

```csharp
var server = new SibeSadr_Server
{
    HeartbeatIntervalSeconds = 15,
    HeartbeatTimeoutSeconds = 30,
    CommandResponseTimeoutSeconds = 30,
    TransferResponseTimeoutSeconds = 30,
    TransferInitialResponseTimeoutSeconds = 60,
    ConnectionFailureThreshold = 3
};
server.Open();
````

مقادیر نمونه پیشنهادی برای شبکه آدریان هستند؛ پیش‌فرض‌ها به ترتیب 5، 15، 15، 15، 30 و 2 هستند. تعداد retry و jitter فعلی، استثناهای پروتکل و بررسی سلامت Socket تغییر نکرده‌اند. مهلت کل Connect اولیه و سیاست Reconnect اولیه در مسیر Managed آتی تعریف می‌شوند و در API فعلی وجود ندارند. Startup timing و احراز هویت با Diagnostics ثبت می‌شوند؛ برای جزئیات سیاست عیب‌یابی، محدودیت نگهداری و اطلاعات حساس به AdrianConnectionContract_FA.md مراجعه کنید.
