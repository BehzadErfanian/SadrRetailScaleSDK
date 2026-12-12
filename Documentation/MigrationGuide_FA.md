# مهاجرت از واسط قدیمی

روش اول و پیشنهادی: استفاده مستقیم از DLL صدر. روش دوم: واسط سازگاری برای برنامه‌هایی که قرارداد قبلی را تغییر نمی‌دهند. واسط جدید نباید پروتکل را بازنویسی کند.

| قرارداد قدیمی | API مستقیم یا وظیفه مهاجرت |
|---|---|
| ConnectToScale | Open + Connect + DeviceConnected |
| DisconnectFromScale | SoftDisconnect |
| CheckStatus / Connected / Unique_ID | Connected_Devices + رویدادها + ID |
| SendKeys | ارسال کالا و تخصیص کلید بر اساس مدل |
| UpdateKeys | SendPluSetToDevice(list, false) بر اساس PLU.ID؛ نگاشت شناسه‌های قدیمی را بررسی کنید |
| SendMessage | ShowManualDeviceMessage |
| SendSetting | SendParametersToDevice |
| SetDateTime | SetDeviceDateTime |
| ResetReceiptNumber | پشتیبانی نمی‌شود؛ ریست مستقل ممنوع است. شماره فاکتور فقط در چارچوب حذف گزارشات در خود ترازو مدیریت می‌شود. |
| SetPassword / SetUsername | ChangeDeviceUserPassword / SetDeviceUserName |
| StartGetReciepts / StopGetReceipts | سیاست دریافت و پذیرش فروش؛ نیازمند تعیین قرارداد |
| ScaleInvoiceReceived | API فاکتور کامل پس از تکمیل موتور |
| DeviceDisconected | DeviceDisconnected |
| Dispose / ProgramClose | آزادسازی session / Dispose سرور مشترک |

این جدول سازگاری باینری را تضمین نمی‌کند. نسخه Framework مصرف‌کننده، امضاها، انواع، کدهای نتیجه، نسخه اسمبلی و Strong Name باید جداگانه بررسی شوند. کلید امضای قدیمی منتشر نمی‌شود.

## تغییر نام کد کالا در API مستقیم

در کاندید توسعه جدید، نام Property مدل PLU از `VirtualCode` به `ItemCode` تغییر کرده است؛ نام قبلی در API مستقیم باقی نمانده است. مصرف‌کنندگان کد قبلی باید ارجاع‌ها را اصلاح و با DLL جدید مجدداً Build کنند. این تغییر صرفاً نام API است؛ نوع string، جایگاه فیلد در پروتکل، مقدار و استقلال آن از Barcode و ID بدون تغییر هستند. نمونه و DLL باید از یک کاندید سازگار استفاده کنند.
