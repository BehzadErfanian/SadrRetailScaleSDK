# مهاجرت به SDK عمومی صدر

از DLL محافظت‌شده SadrScaleSDK.dll و وابستگی اجرایی SadrCommunicationDiagnostics.dll استفاده کنید. Namespace جدید SadrScaleSDK و نقطه ورود SadrScaleManager است؛ این تغییر جایگزینی باینری بدون بازکامپایل نیست.

| وظیفه قبلی | API جدید |
|---|---|
| اتصال اولیه | Open و ConnectAsync |
| قطع دائمی | Disconnect |
| وضعیت و بازیابی | GetConnectionState و ConnectionStateChanged؛ بازیابی پس از اتصال موفق داخل SDK |
| کالا | SendProductsAsync با clearExisting=false برای حفظ کالاهای قبلی |
| کالا و کلید T-PLUS | SendProductsAndHotkeysAsync |
| کلید سریع | SendHotkeysAsync؛ صفر حذف تخصیص، ردیف غایب بدون تغییر |
| تنظیمات و ساعت | SendParametersAsync، SetDateTimeAsync |
| نام و رمز | SetUsernameAsync، ChangePasswordAsync |
| پیام | ShowMessageAsync؛ مدت بر حسب ثانیه |
| فروش | InvoiceReceived |
| خروج | Dispose روی Manager مشترک |

VirtualCode در مدل PLU به ItemCode تغییر نام داده است. PLU.ID کلید یکتای کالا است؛ Barcode می‌تواند تکراری باشد. ریست مستقل شماره فاکتور و تغییر کالا براساس بارکد در API عمومی وجود ندارند.

متدهای async و ScaleOperationResult را جایگزین انتظارهای blocking و حلقه‌های reconnect قدیمی کنید. تطبیق DTOها، کدهای عددی قدیمی و ثبت تجاری فروش مسئولیت مصرف‌کننده است. نمونه مستقل را قبل از ادغام آزمون کنید. [راهنمای کامل](DeveloperEdition_FA.md).
