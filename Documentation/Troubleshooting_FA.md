# عیب‌یابی SDK صدر

[شروع کار](GettingStarted_FA.md) | [API](APIReference_FA.md) | [نمونه کد](CodeExamples_FA.md)

| نشانه | بررسی و اقدام |
|---|---|
| برنامه اجرا نمی‌شود یا FileNotFoundException | .NET Framework 4.8 را بررسی کنید؛ هر دو DLL همان نسخه را کنار exe بگذارید؛ فایل‌ها را از ZIP کامل استخراج کنید. |
| BadImageFormatException / TypeLoadException / MissingMethodException | DLL قدیمی، ناسازگار یا معماری نامناسب را بررسی کنید. Reference و bin/obj را با جفت DLL رسمی بازسازی کنید. |
| هش نامعتبر | از بسته رسمی دوباره استخراج و manifest را بررسی کنید؛ از ساخت manifest برای DLL ناشناخته خودداری کنید. |
| Open با خطای bind | پورت در اختیار نرم‌افزار دیگر است یا تنظیم endpoint مشکل دارد؛ مالک پورت را پیدا کنید. |
| Timeout اتصال اولیه | IP سرور در ترازو، پورت، Firewall، IP یکتای ترازو و شبکه را کنترل کنید. Connect اتصال TCP خروجی نیست. |
| AuthenticationFailed | مدل/فریمور و هویت دستگاه را بررسی کنید؛ تکرار بی‌وقفه نکنید. |
| Connected ولی فرمان NotReady | وضعیت لحظه‌ای و SessionId را بخوانید؛ منتظر بازیابی SDK باشید. |
| Busy | فرمان قبلی فعال است؛ نتیجه آن را await کنید. درخواست دوم صف نشده است. |
| Timeout فرمان / ConnectionLost | نتیجه فرمان قطعی نیست؛ قبل از تکرار عملیات نوشتن readback بگیرید. |
| PartialSuccess | در ارسال ترکیبی کالا تأیید شده ولی کلید ممکن است ناموفق باشد؛ وضعیت کلید را بررسی کنید. |
| ResponseReceived | پاسخ آمده ولی موفقیت قطعی نیست؛ خصوصاً رمز را روی ترازو تأیید کنید. |
| خطا در ارسال کلید | فقط T-PLUS، شماره ۱ تا ۱۴۰ یکتا؛ PLU مثبت یا صفر برای حذف. ردیف غایب بدون تغییر. |
| نام/عدد فارسی یا قیمت متفاوت | مدل و Firmware را ثبت کنید؛ نام و قیمت ارسالی را با readback و خود ترازو مقایسه کنید؛ واحد پول و ظرفیت فیلد را بررسی کنید. |
| فروش تکراری | DeviceId + FID، نه شماره رسید یا IP، کلید یکتایی میزبان است. |
| فروش نمایش داده نمی‌شود | ACK mode، ثبت Event قبل از Open، وضعیت اتصال، شمارنده Drop و EventHandlerFailures را بررسی کنید؛ Handler را سریع نگه دارید. |
| مرجوعی بدون اصل فروش | رکورد را در انتظار تطبیق پایدار نگه دارید؛ با FID و ID قلم تطبیق دهید و مبلغ حدسی نسازید. |

## تشخیص پورت و شبکه

روی سرور Windows:

```powershell
ipconfig
Get-NetTCPConnection -LocalPort 5000 -State Listen -ErrorAction SilentlyContinue
Get-NetTCPConnection -LocalPort 5000 -State Established -ErrorAction SilentlyContinue
```

اگر پورت متفاوت است آن را جایگزین کنید. Listen پس از Open انتظار می‌رود؛ Established صرفاً TCP است، نه احراز هویت. OwningProcess را با Get-Process -Id بررسی کنید. فقط برنامه شناخته‌شده دیگر را متوقف کنید. از غیرفعال کردن Firewall و باز کردن پورت به اینترنت خودداری کنید.

## گزارش قابل بازتولید به پشتیبانی

برای Issue یا گزارش به صدر: نسخه SDK و هش DLL، Windows و Framework، مدل و Firmware، تعداد دستگاه، حالت اتصال، ACK و پروفایل، سناریوی کوتاه بازتولید، Status/Reason/OperationId و شمارنده‌های Drop. زمان رخداد و LogFolder را ثبت کنید. اگر لاگ می‌فرستید ابتدا رمزها، داده فروش، شناسه واقعی و اطلاعات شبکه حساس را حذف یا ناشناس کنید؛ فایل خام یا اطلاعات مشتری را در Issue عمومی قرار ندهید. هیچ تضمینی وجود ندارد که همه لاگ‌ها عاری از داده حساس باشند.
