# مرجع API عمومی — SadrScaleSDK 1.0.0

فقط API عمومی namespace `SadrScaleSDK` و کلاس `SadrScaleManager` پشتیبانی می‌شود. برای مثال اجرایی و قرارداد کامل، [راهنمای توسعه‌دهنده](DeveloperEdition_FA.md) را بخوانید. کلاس‌های موتور داخلی جزء قرارداد عمومی نیستند.

| مسئولیت | API |
|---|---|
| چرخه عمر | Open، Close، Dispose، IsOpen |
| اتصال | ConnectAsync، ReconnectAsync، Disconnect، GetConnectionState، AutoConnectEnabled |
| کالا | SendProductsAsync، ReadProductsAsync |
| کلید سریع T-PLUS | SendHotkeysAsync، ReadHotkeysAsync، SendProductsAndHotkeysAsync |
| تنظیمات و ساعت | SendParametersAsync، ReadParametersAsync، SetDateTimeAsync |
| کاربران | ReadUserAsync، WriteUserAsync، SetUsernameAsync، ChangePasswordAsync |
| پیام و قفل | ShowMessageAsync، LockAsync، UnlockAsync |
| رویداد | ConnectionStateChanged، InvoiceReceived |
| پایش | TelemetryEnabled، LogFolder، ErrorLogEnabled، ErrorLogCompactMode |
| شمارنده‌ها | DroppedInvoiceNotifications، DroppedConnectionNotifications، EventHandlerFailures، PendingReturnNotifications، DroppedTelemetrySamples، TelemetryWriteFailures |

## امضاهای C# و نوع خروجی

در امضاهای زیر `address` از نوع IPAddress و `token` از نوع CancellationToken است. همه متدهای عملیات دستگاه به جز اتصال و lifecycle، Task<ScaleOperationResult> برمی‌گردانند.

| متد | ورودی / خروجی |
|---|---|
| Open() / Close() / Dispose() | void؛ چرخه عمر شنونده |
| ConnectAsync(address, token=default) | Task<ScaleConnectionStatus> |
| ReconnectAsync(address, token=default) | Task<ScaleConnectionStatus> |
| Disconnect(address) / GetConnectionState(address) | ScaleConnectionStatus |
| SendProductsAsync(address, List<PLU>, bool clearExisting=false) | ارسال کالا |
| ReadProductsAsync(address) | Data: List<PLU> |
| SendHotkeysAsync(address, List<HotkeyMapping>) | T-PLUS |
| ReadHotkeysAsync(address) | Data: List<HotkeyMapping> |
| SendProductsAndHotkeysAsync(address, List<PLU>, List<HotkeyMapping>, bool clearExisting=false) | T-PLUS |
| SendParametersAsync(address, List<Parameter>) | ارسال پارامتر |
| ReadParametersAsync(address) | Data: List<Parameter> |
| SetDateTimeAsync(address, DateTime date) | تنظیم ساعت |
| LockAsync(address) / UnlockAsync(address) | کنترل فروش |
| ShowMessageAsync(address, string message, string title, int duration, bool closeByKey=false, bool beep=true) | مدت بر حسب ثانیه |
| ReadUserAsync(address, UserType user) | Data: DeviceUser |
| WriteUserAsync(address, DeviceUser user) | ارسال مشخصات و دسترسی |
| SetUsernameAsync(address, UserType user, string name) | تغییر مستقل نام |
| ChangePasswordAsync(address, UserType user, string oldPassword, string newPassword) | تغییر مستقل رمز |
| GetPendingReturnReferences() | Dictionary<string,List<uint>>؛ فقط پایش |

ConnectionStateChanged از نوع Action<ScaleConnectionStatus> و InvoiceReceived از نوع Action<ScaleConnectionStatus,Invoice> است. قبل از Open مشترک شوید؛ Handler روی Worker اعلان اجرا می‌شود.

### وضعیت اتصال

ScaleConnectionStatus شامل Address، DeviceId، SessionId، Model، FirmwareVersion، State، PreviousState، Reason، TimestampUtc، ReconnectCount، Sequence و IsConnected است. وضعیت‌های Enum عبارت‌اند از NotConnected، Connecting، Authenticating، Connected، ConnectionUnstable، Disconnected، Reconnecting، Disconnecting، Timeout، AuthenticationFailed و Cancelled. SessionId با TCP جدید تغییر می‌کند؛ DeviceId هویت ترازو است، نه IP.

### نتیجه عملیات

ScaleOperationResult شامل OperationId، Operation، Status، Connection، ActiveOperationId، ActiveOperation، Reason، Duration، Data و IsSuccessful است. نوع Data به فرمان وابسته است؛ فقط پس از موفقیت آن را به نوع درست تبدیل کنید.

| Status | رفتار مصرف‌کننده |
|---|---|
| Success | نتیجه تأییدشده |
| NotReady | بررسی اتصال و نشست |
| Busy | فرمان قبلی را تکمیل کنید؛ درخواست دوم صف نشده است |
| Timeout | نتیجه نامشخص؛ readback قبل از تکرار نوشتن |
| ConnectionLost | منتظر بازیابی SDK و بررسی وضعیت بمانید |
| DeviceError | Reason و readback را بررسی کنید |
| InvalidData | ورودی را اصلاح کنید |
| PartialSuccess | مرحله تأییدشده را حفظ کنید؛ rollback خودکار نیست |
| Cancelled | چرخه درخواست متوقف شده؛ علت را بررسی کنید |
| ResponseReceived | پاسخ دریافت شده؛ تأیید قطعی موفقیت نیست |

## نمونه ارسال جزئی T-PLUS

```csharp
var keys = new List<HotkeyMapping>
{
    new HotkeyMapping { KeyNumber = 12, PluNumber = 350 },
    new HotkeyMapping { KeyNumber = 8, PluNumber = 0 }
};
var result = await manager.SendHotkeysAsync(address, keys);
```

فقط دو کلید تغییر می‌کنند. صفر حذف تخصیص است و کلید غایب حفظ می‌شود. خواندن کلیدها snapshot کامل ۱۴۰ نگاشت را برمی‌گرداند. ارسال ترکیبی ابتدا کالاها را تأیید می‌کند، سپس کلیدها را ارسال می‌کند. `clearExisting=false` کالاهای دیگر را حفظ می‌کند. PLUS قدیمی نگاشت مستقل T-PLUS ندارد.

برای پارامترها از PlusParameterType یا TPlusParameterType مطابق مدل مقصد استفاده کنید. زمان پیام بر حسب ثانیه است. ریست مستقل شماره فاکتور پشتیبانی نمی‌شود. نتیجه هر فرمان ScaleOperationResult است؛ Success تنها موفقیت قطعی است. Busy و NotReady عملیات موازی ایجاد نمی‌کنند. PartialSuccess و ResponseReceived را موفقیت کامل تلقی نکنید.

برای اتصال، وضعیت و مدیریت فروش به [راهنمای توسعه‌دهنده](DeveloperEdition_FA.md) و [دریافت فروش](SalesReception_FA.md) رجوع کنید.
