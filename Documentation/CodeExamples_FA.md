# نمونه کدهای کاربردی SDK 1.0.0

[شروع کار](GettingStarted_FA.md) | [مرجع API](APIReference_FA.md) | [فروش و مرجوعی](SalesReception_FA.md)

تمام نمونه‌ها برای C# 7.3 و .NET Framework 4.8 با namespace `SadrScaleSDK` هستند. فقط API عمومی استفاده شده است. عملیات نوشتن را ابتدا روی دستگاه آزمایشگاهی انجام دهید؛ داده‌های نمونه جایگزین داده تجاری نیستند.

## ۱. اولین برنامه کامل Console

یک Console App (.NET Framework 4.8) ایجاد و DLLها را طبق راهنمای نصب اضافه کنید. Program.cs را به شکل زیر قرار دهید. IP و پورت واقعی را تنظیم کنید. برنامه نمونه آزمایشگاهی است و فقط کالا را می‌خواند و فروش دریافتی را برای مشاهده گزارش می‌کند؛ ثبت مالی انجام نمی‌دهد.

```csharp
using System;
using System.Collections.Generic;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using SadrScaleSDK;

internal static class Program
{
    private static void Main()
    {
        try { RunAsync().GetAwaiter().GetResult(); }
        catch (Exception ex) { Console.Error.WriteLine(ex.Message); }
    }

    private static async Task RunAsync()
    {
        var address = IPAddress.Parse("192.168.1.100");
        using (var manager = new SadrScaleManager
        {
            Port = 5000,
            NetworkProfile = ScaleNetworkProfile.Standard,
            AutoConnectEnabled = false,
            AutomaticSalesAck = true,
            TelemetryEnabled = true
        })
        using (var cancel = new CancellationTokenSource())
        {
            manager.ConnectionStateChanged += s =>
                Console.WriteLine($"{s.Address} | {s.State} | {s.Reason}");

            manager.InvoiceReceived += (s, invoice) =>
                Console.WriteLine($"{s.DeviceId} | {invoice.InvoiceType} | {invoice.Factor_Number} | {invoice.TotalPrice}");

            manager.Open();
            Console.WriteLine("Listening. Ctrl+C cancels initial connection.");
            ConsoleCancelEventHandler handler = (sender, e) =>
            {
                e.Cancel = true;
                cancel.Cancel();
            };
            Console.CancelKeyPress += handler;
            try
            {
                var state = await manager.ConnectAsync(address, cancel.Token);
                if (!state.IsConnected)
                {
                    Console.WriteLine($"Connection: {state.State} / {state.Reason}");
                    return;
                }

                var result = await manager.ReadProductsAsync(address);
                Console.WriteLine($"{result.Status} | {result.Reason}");
                if (result.IsSuccessful && result.Data is List<PLU> products)
                    Console.WriteLine($"Products: {products.Count}");

                Console.WriteLine("Press Enter to disconnect and exit.");
                Console.ReadLine();
                manager.Disconnect(address);
            }
            finally { Console.CancelKeyPress -= handler; }
        }
    }
}
```

این نمونه فقط یک تلاش اولیه دارد. در برنامه واقعی، در صورت Timeout می‌توان چرخه اولیه قابل لغو داشت (بخش بعد). Ctrl+C در این نمونه برای لغو اتصال اولیه است؛ پس از اتصال Enter بزنید. هیچ تستی با داده فروش واقعی انجام ندهید؛ ACK خودکار می‌تواند فاکتور را در ترازو تأیید کند.

## ۲. اتصال چند ترازو و بازیابی

در طول عمر برنامه فقط یک Manager برای هر endpoint نگه دارید. برای پذیرش خودکار، قبل از Open مقدار AutoConnectEnabled=true را قرار دهید؛ ترازوهای ورودی بدون اسکن شبکه وارد چرخه احراز هویت می‌شوند. در حالت دستی هر IP را ثبت کنید. اگر اولین تلاش Timeout شد، یک چرخه محدود/قابل لغو داشته باشید؛ برای دستگاه متصل‌شده دیگر چرخه میزبان لازم نیست.

```csharp
static async Task<ScaleConnectionStatus> ConnectWithRetryAsync(
    SadrScaleManager manager, IPAddress address, CancellationToken token)
{
    var state = await manager.ConnectAsync(address, token);
    while (state.State == ScaleConnectionState.Timeout &&
           !token.IsCancellationRequested)
    {
        // SDK enforces its initial-retry cooldown.
        state = await manager.ReconnectAsync(address, token);
    }
    return state;
}
```

برای حذف دستگاه، ابتدا token مربوط به همان چرخه را لغو کنید، سپس manager.Disconnect(address) را فراخوانی کنید. شکست احراز هویت را بدون بررسی تنظیمات/هویت دوباره تکرار نکنید. وضعیت جاری از GetConnectionState خوانده می‌شود و این متد فرمان شبکه ایجاد نمی‌کند. از Loop جدید برای هر Event قطع ارتباط خودداری کنید؛ پس از اولین Connected، بازیابی خودکار SDK فعال است. Disconnect و لغو باید با کنترل عمر چرخه اولیه در میزبان هماهنگ باشند.

در WinForms، Handler را قبل از Open ثبت کنید:

```csharp
manager.ConnectionStateChanged += state =>
{
    if (!IsDisposed && IsHandleCreated)
        BeginInvoke(new Action(() => statusLabel.Text =
            state.Address + " : " + state.State));
};
```

این قطعه داخل Form است و statusLabel یک Label موجود است. فروش را به مسیر ثبت مستقل و سریع بسپارید، نه UI. در خروج، ابتدا Eventها و چرخه‌های میزبان را متوقف و سپس Manager را Dispose کنید.

## ۳. کالا: افزودن یا به‌روزرسانی

قطعات زیر داخل یک متد async با manager و address متصل اجرا می‌شوند. نتیجه هر فرمان را بررسی کنید؛ برای ادامه چندمرحله‌ای فقط Success پذیرفته شود.

```csharp
var products = new List<PLU>
{
    new PLU { ID = 101, Barcode = "1001", ItemCode = "A101",
        Name = "سیب قرمز", Price = 85000, Plu_Type = PLUType.Weight },
    new PLU { ID = 102, Barcode = "1002", ItemCode = "A102",
        Name = "آب معدنی", Price = 18000, Plu_Type = PLUType.Quantity }
};
var result = await manager.SendProductsAsync(address, products, false);
if (!result.IsSuccessful)
    Console.WriteLine(result.Status + ": " + result.Reason);
```

ID مثبت و یکتا است؛ Barcode و ItemCode مستقل هستند. قیمت در واحد پول دستگاه و بدون تبدیل ارسال می‌شود. در به‌روزرسانی، کل رکورد PLU ارسالی ممکن است جایگزین شود؛ فیلدهای اختیاری صفر را به معنای «بدون تغییر» فرض نکنید. اگر صرفاً قیمت را تغییر می‌دهید، سایر فیلدها را از داده معتبر میزبان یا readback حفظ کنید. clearExisting=false سایر کالاها را حفظ می‌کند؛ true جایگزینی کامل و بالقوه مخرب است.

```csharp
var read = await manager.ReadProductsAsync(address);
if (read.IsSuccessful && read.Data is List<PLU> items)
    foreach (var item in items)
        Console.WriteLine($"{item.ID}: {item.Name} / {item.Price}");
```

## ۴. کلید سریع مستقل T-PLUS

```csharp
var keys = new List<HotkeyMapping>
{
    new HotkeyMapping { KeyNumber = 1, PluNumber = 101 },
    new HotkeyMapping { KeyNumber = 2, PluNumber = 102 }
};
var combined = await manager.SendProductsAndHotkeysAsync(
    address, products, keys, false);
```

ارسال ترکیبی ابتدا تأیید کالا سپس کلید را انجام می‌دهد. اگر PartialSuccess باشد، مرحله کالا انجام شده است؛ قبل از تکرار، نتیجه و وضعیت کلید را بررسی کنید.

```csharp
// Update one key and clear another; all other keys remain unchanged.
var change = new List<HotkeyMapping>
{
    new HotkeyMapping { KeyNumber = 12, PluNumber = 101 },
    new HotkeyMapping { KeyNumber = 5, PluNumber = 0 }
};
var write = await manager.SendHotkeysAsync(address, change);
var snapshot = await manager.ReadHotkeysAsync(address);
if (snapshot.IsSuccessful && snapshot.Data is List<HotkeyMapping> mappings)
    Console.WriteLine(mappings.Count);
```

KeyNumber بین ۱ تا ۱۴۰، یکتا در لیست؛ PluNumber صفر حذف تخصیص است. کلید غایب حفظ می‌شود. برای کالای بدون کلید صرفاً SendProductsAsync را استفاده کنید. در PLUS قدیمی نگاشت مستقل T-PLUS وجود ندارد.

## ۵. تنظیمات، ساعت و شماره ترازو

مدل مقصد را از GetConnectionState(address).Model دریافت کنید. از Enum مدل صحیح استفاده کنید؛ شماره‌های PLUS و T-PLUS لزوماً یکسان نیستند. ابتدا ReadParametersAsync و بررسی داده، سپس فقط پارامتر لازم را ارسال کنید.

```csharp
var state = manager.GetConnectionState(address);
var settings = new List<Parameter>();
if (state.Model == "T-PLUS")
    settings.Add(new Parameter(TPlusParameterType.BoothName, "غرفه صدر"));
else if (state.Model == "PLUS")
    settings.Add(new Parameter(PlusParameterType.BoothName, "غرفه صدر"));
else
    throw new InvalidOperationException("Unsupported scale model");

var settingResult = await manager.SendParametersAsync(address, settings);
if (settingResult.IsSuccessful)
    await manager.SetDateTimeAsync(address, DateTime.Now);
```

نام غرفه در T-PLUS کلید ۴ و در PLUS کلید ۴۲ است. شماره ترازو T-PLUS کلید ۱۱ و PLUS کلید ۴ است؛ تغییر آن می‌تواند بر بارکد فاکتورهای بعدی اثر بگذارد. تغییر شبکه می‌تواند ارتباط جاری را قطع کند. هیچ پروفایل ثابت مخصوص مشتری در SDK عمومی به‌صورت خودکار اعمال نمی‌شود. ریست مستقل شماره فاکتور پشتیبانی نمی‌شود.

## ۶. پیام، قفل و کاربران

```csharp
var messageResult = await manager.ShowMessageAsync(
    address, "لطفاً منتظر بمانید", "اطلاع رسانی", 5, false, true);
// Duration is seconds, not milliseconds.
var locked = await manager.LockAsync(address);
if (locked.IsSuccessful)
    await manager.UnlockAsync(address);
```

برای نام و رمز، امضاهای SetUsernameAsync(address, user, name) و ChangePasswordAsync(address, user, oldPassword, newPassword) را استفاده کنید. user از نوع UserType است. برای دسترسی‌ها ابتدا ReadUserAsync(address, user) را اجرا کنید. نتیجه موفق Data از نوع DeviceUser است؛ همان کاربر و SessionId را قبل از WriteUserAsync دوباره بررسی کنید و فقط فیلد موردنظر را تغییر دهید. نام و رمز را در لاگ ننویسید. در T-PLUS دسترسی AccessToPluProperties رزرو است. ResponseReceived در تغییر رمز صرفاً دریافت پاسخ است؛ روی دستگاه نتیجه را تأیید کنید.

## ۷. دریافت فروش

پیش از Open:

```csharp
manager.InvoiceReceived += (state, invoice) =>
{
    // Hand off state.DeviceId and the complete invoice to your durable store.
    Console.WriteLine($"{state.DeviceId} / {invoice.InvoiceType}");
    Console.WriteLine($"Receipt: {invoice.Factor_Number}, Total: {invoice.TotalPrice}");
    if (invoice.Records != null)
        foreach (var item in invoice.Records)
            Console.WriteLine($"{item.ID} / {item.PLU_ID} / {item.TotalPrice}");
};
```

این Handler فقط نمونه مشاهده است؛ برای محیط واقعی از [راهنمای فروش، FID و مرجوعی](SalesReception_FA.md) استفاده کنید. پردازش سنگین/کند در Handler، صف اعلان را مسدود می‌کند؛ ACK معادل ذخیره مالی نیست.

## ۸. نتیجه عملیات و لاگ

```csharp
static void Report(ScaleOperationResult result)
{
    Console.WriteLine($"{result.OperationId} | {result.Operation} | {result.Status}");
    Console.WriteLine($"{result.Reason} | {result.Duration.TotalMilliseconds} ms");
}
```

فقط IsSuccessful=true موفقیت قطعی است. Busy یعنی فرمان دیگری فعال است؛ درخواست جدید صف نشده است. در NotReady وضعیت اتصال را بررسی کنید. در Timeout یا ConnectionLost بدون بررسی readback عملیات نوشتن را تکرار نکنید. برای PartialSuccess مرحله انجام‌شده را حفظ کنید. در ResponseReceived موفقیت قطعی نیست. LogFolder مسیر فایل‌های تشخیصی است؛ شمارنده‌های DroppedInvoiceNotifications و EventHandlerFailures را در سیستم عملیاتی پایش کنید.

سورس کامل و قابل ویرایش همه امکانات در [TesterForm.cs](../Samples/DirectIntegration.WinForms/TesterForm.cs) و [نمونه WinForms](../Samples/DirectIntegration.WinForms) قرار دارد.
