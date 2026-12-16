# مرجع API عمومی — SadrScaleSDK 1.0.0 RC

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
