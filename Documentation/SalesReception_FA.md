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

## استخراج FID طبق نمونه رسمی

کد زیر مطابق متد OriginalFid در TesterForm.cs نسخه عمومی است؛ از شماره رسید برای یکتایی استفاده نکنید. FID نامعتبر صفر است. رکورد نامعتبر را برای بررسی نگه دارید و با FID صفر به دیتابیس فروش درج نکنید.

```csharp
using System.Globalization;
using SadrScaleSDK;

// Inside your class:
static uint OriginalFid(Invoice invoice)
{
    if (invoice.InvoiceType == InvoiceType.CancelInvoice)
        return invoice.Factor_Number;
    string barcode = invoice.Factor_Barcode ?? "";
    int prefix, scale, fid;
    if (barcode.Length < 2 || !int.TryParse(barcode.Substring(0, 2),
        NumberStyles.None, CultureInfo.InvariantCulture, out prefix))
        return 0;
    int scaleOffset = prefix == 25 ? 3 : 0;
    int fidOffset = prefix == 25 ? 5 : 2;
    int fidLength = prefix == 25 ? 9 : 11;
    return barcode.Length >= fidOffset + fidLength &&
        int.TryParse(barcode.Substring(scaleOffset, 2), NumberStyles.None,
            CultureInfo.InvariantCulture, out scale) &&
        int.TryParse(barcode.Substring(fidOffset, fidLength), NumberStyles.None,
            CultureInfo.InvariantCulture, out fid) && fid > 0 ? (uint)fid : 0;
}
```

نمونه: شماره رسید ۷، بارکد آزمایشی 25001000000018 و FID برابر ۱۸. مرجوعی با Factor_Number=18 به همین فروش اشاره می‌کند. DeviceId ترازو را جدا نگه دارید. بارکد ممکن است صفر ابتدایی داشته باشد؛ نوع string را حفظ کنید.

## مدل داده پیشنهادی میزبان

| موجودیت | کلید و فیلدهای اصلی |
|---|---|
| Sale header | Unique(DeviceId,FID)، شماره رسید، بارکد رشته‌ای، تاریخ، SellerId/SellerName، TotalWeight، TotalQuantity، TotalPrice، ManualDiscount |
| Sale line | Unique(DeviceId,FID,ID)، PLU_ID، Name، Weight، Quantity، UnitPrice، TotalPrice، Tax، ItemDiscount |
| Return | مرجع DeviceId+FID و ID قلم اصلی؛ داده دریافتی، وضعیت انتظار/تطبیق و ثبت مالی مستقل |

شناسه ID قلم با PLU_ID متفاوت است؛ یک کالا می‌تواند در چند ردیف همان فاکتور تکرار شود. مقیاس وزن و واحد پول را با مدل واقعی و تنظیمات دستگاه تأیید کنید. پردازش تکرار باید اتمیک و idempotent باشد. برای هر فروش Header و خطوط را در یک تراکنش میزبان ثبت کنید؛ در صورت تکرار همان کلید، محتوای متفاوت را به‌عنوان تعارض برای بررسی نگه دارید، نه بازنویسی کورکورانه. برای مرجوعی دیرهنگام، آن را در مسیر انتظار پایدار ثبت کنید و هنگام ورود فروش اصلی تطبیق دهید. OriginalSaleConfirmed فقط شناخت فروش توسط SDK را نشان می‌دهد، نه تأیید تراکنش دیتابیس شما.

این جدول پیشنهاد طراحی میزبان است، نه طرح SQL اجباری یا تضمین ثبت مالی. نمونه عمومی منطق تطبیق را در حافظه نشان می‌دهد؛ برای استفاده واقعی، نگهداری و بازیابی داده و رسیدگی به خطاهای Drop به عهده میزبان است.
