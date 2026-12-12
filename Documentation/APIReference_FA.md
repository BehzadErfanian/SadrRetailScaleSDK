# مرجع اولیه API مستقیم

این جدول براساس API موتور فعلی تهیه شده است؛ هنوز نتیجه آزمون مستقل سخت‌افزاری نیست.

| مسئولیت | API |
|---|---|
| ایجاد سرور | SibeSadr_Server، Port، Open |
| شروع ارتباط | Connect(IPAddress, int)، DeviceConnected |
| قطع منطقی | SibeSadr_Device.SoftDisconnect |
| وضعیت | Connected_Devices، DeviceDisconnected، DeviceVerified، HeartbeatConfirmed |
| شناسه | SibeSadr_Device.ID |
| کالا | SendPluSetToDevice(List<PLU>, bool)، RequestPluSetFromDevice |
| تغییر کالا | SendPluSetToDevice(list, false) بر اساس PLU.ID |
| کلید T-PLUS | SendHotkeyMappingsToDevice، RequestHotkeyMappingsFromDevice |
| تنظیمات | SendParametersToDevice، RequestParametersFromDevice |
| ساعت | SetDeviceDateTime |
| پیام دستی | ShowManualDeviceMessage، ManualDeviceMessageConfirmed، ManualDeviceMessageRejected |
| نام و رمز کاربر | SetDeviceUserName، ChangeDeviceUserPassword |
| دریافت و ارسال مشخصات کامل کاربر | RequestUserFromDevice(UserType)، SendUserToDevice(DeviceUser)، UserReceived، UserWriteConfirmed؛ در موتور موجود، نمونه مستقیم و پذیرش سخت‌افزاری این دو مسیر هنوز تکمیل نشده است. |
| شماره فاکتور | ریست مستقل ممنوع؛ متد قدیمی `ResetDeviceInvoiceNumber` فقط برای سازگاری باقی مانده و `NotSupportedException` می‌دهد. |
| نتیجه انتقال | PlusTransferCompleted، TransferProgress، CommandError |
| فروش | SalesMode، CompleteInvoiceReceived، InvoiceReceived، InvoiceReturnReceived (کاندید محافظت‌شده) |
| آزادسازی | Dispose |

فضای نام SibeSadr است. برای هر میزبان یک سرور و برای هر ترازو یک session استفاده شود؛ از دستکاری Socket، Thread، صف داخلی و جزئیات پروتکل اجتناب کنید. رویدادها ممکن است روی Thread شبکه اجرا شوند؛ UI باید با BeginInvoke به‌روزرسانی شود.

در ارسال PLU، فقط ID حافظه شناسه یکتا است؛ Barcode می‌تواند تکراری یا خالی باشد. متد قدیمی `SendPluUpdatesByBarcodeToDevice` غیرفعال است. واحد پول، محدودیت فیلدها و رفتار به‌روزرسانی باید با مدل و Firmware آزموده شوند. برای T-PLUS، ارسال کامل کلیدها شامل ۱۴۰ ردیف است و PluNumber=0 یعنی بدون تخصیص. قرارداد کلید PLUS قدیمی جداگانه باید آزموده شود. در نمونه فعلی عملیات مخرب با تأیید کاربر اجرا می‌شود.

ابزارهای تشخیص ارتباط داخلی جزء قرارداد عمومی SDK نیستند؛ توسعه‌دهنده فقط با مدل‌ها، متدها و رویدادهای مستند کار می‌کند.
