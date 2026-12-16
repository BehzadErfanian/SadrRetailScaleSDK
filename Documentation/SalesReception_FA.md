# دریافت فروش و مرجوعی با API عمومی

پیش از Open روی Manager، AutomaticSalesAck را تنظیم کنید و یک Handler برای InvoiceReceived ثبت کنید.

```csharp
using (var manager = new SadrScaleManager
{
    Port = 5000,
    AutoConnectEnabled = true,
    AutomaticSalesAck = true
})
{
    manager.InvoiceReceived += (state, invoice) =>
    {
        // Submit to the host's durable, idempotent storage.
    };
    manager.Open();
    // Keep the host running.
}
```

AutomaticSalesAck=true روش عادی ارتباط است؛ false برای آزمون بدون ACK فروش است، نه API تأیید ثبت تجاری. Handler روی Worker اعلان اجرا می‌شود؛ UI از BeginInvoke استفاده کند.

فروش را با DeviceId + FID یکتا کنید. در فروش عادی FID از Factor_Barcode استخراج می‌شود و Factor_Number شماره رسید است. در مرجوعی Factor_Number شناسه فروش اصلی و CanceledItem.ID شناسه قلم اصلی است. نمونه عمومی در ApplyInvoiceEvent و ApplyReturnedLines روش تطبیق را نشان می‌دهد. بارکد و شماره رسید را با FID یکی نگیرید. مرجوعی بدون فروش اصلی باید در انتظار تطبیق بماند.

SDK دارای نگهداری محلی مرجوعی منتظر و مدیریت ترتیب اعلان است، اما بانک فروش تجاری یا تضمین ثبت دائمی فروش عادی نیست. ACK شبکه با تأیید ثبت در دیتابیس مشتری تفاوت دارد. شمارنده DroppedInvoiceNotifications و EventHandlerFailures را بررسی کنید و در صورت خطا تطبیق فروش انجام دهید. از مقادیر اقتصادی ناقص مرجوعی مبلغ ساختگی نسازید.

نمونه WinForms دارای هدر فاکتور و اقلام، شاخص محدود حافظه و فیلتر ترازو است. آن را به عنوان دیتابیس عملیاتی به کار نبرید. جزئیات کامل در [راهنمای توسعه‌دهنده](DeveloperEdition_FA.md) آمده است.
