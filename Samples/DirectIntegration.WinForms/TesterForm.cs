using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Windows.Forms;
using SibeSadr;

namespace SadrRetailScaleSDK.Direct
{
    // Direct calls into the official engine. No protocol implementation or compatibility wrapper.
    public partial class TesterForm : Form
    {
        private SibeSadr_Server server;
        private const int MaximumDisplayedSales = 2000;
        private volatile bool closing;
        private SibeSadr_Device settingsDevice;
        private SibeSadr_Device settingsReadPending;
        private bool refreshingDevices;
        private bool showSettingsAfterRead;
        private SibeSadr_Device userSnapshotDevice;
        private DeviceUser userSnapshot;
        private SibeSadr_Device userReadDevice;
        private UserType userReadType;

        public TesterForm()
        {
            InitializeComponent();
        }

        // WinForms renders disabled text using system colors, ignoring the
        // white ForeColor on a dark button. Switch the entire palette instead.
        private void Button_EnabledChanged(object sender, EventArgs e)
        {
            var button = (Button)sender;
            bool primary = ReferenceEquals(button, readDeviceInfoButton) ||
                ReferenceEquals(button, sendParametersButton) ||
                ReferenceEquals(button, startButton) ||
                ReferenceEquals(button, sendProductsButton) ||
                ReferenceEquals(button, sendProductsAndKeysButton) ||
                ReferenceEquals(button, sendKeysButton);
            bool danger = ReferenceEquals(button, replaceProductsButton);
            if (!button.Enabled)
            {
                button.BackColor = Color.FromArgb(226, 232, 240);
                button.ForeColor = Color.FromArgb(71, 85, 105);
                button.FlatAppearance.BorderColor = Color.FromArgb(208, 217, 227);
                button.FlatAppearance.MouseOverBackColor = button.BackColor;
                button.FlatAppearance.MouseDownBackColor = button.BackColor;
            }
            else
            {
                button.BackColor = primary ? Color.FromArgb(25, 47, 76) : Color.White;
                button.ForeColor = primary ? Color.White :
                    danger ? Color.FromArgb(170, 52, 39) : Color.FromArgb(25, 47, 76);
                button.FlatAppearance.BorderColor = primary ? button.BackColor : Color.FromArgb(208, 217, 227);
                button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(40, 65, 96) : Color.FromArgb(241, 245, 249);
                button.FlatAppearance.MouseDownBackColor = primary ? Color.FromArgb(18, 35, 58) : Color.FromArgb(226, 232, 240);
            }
        }

        private void TesterForm_Load(object sender, EventArgs e)
        {
            user.DataSource = Enum.GetValues(typeof(UserType));
            user.SelectedIndexChanged += (s, e2) => { ClearUserSnapshot(); UpdateConnectionState(); };
            LoadSampleProducts();
            LoadSampleKeys();
            salesMode.SelectedIndex = 0;
            connectionMode.SelectedIndex = 0;
            UpdateConnectionState();
            refresh.Start();
        }

        private void TesterForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            closing = true;
            refresh.Stop();
            try { StopServer(); } catch (Exception ex) { System.Diagnostics.Trace.WriteLine(ex.Message); }
        }

        private void Run(Action action)
        {
            try { action(); }
            catch (Exception ex) { WriteLog("خطا: " + ex.Message); }
        }

        private void sampleProductsButton_Click(object sender, EventArgs e) => LoadSampleProducts();
        private void sampleKeysButton_Click(object sender, EventArgs e) => LoadSampleKeys();
        private void devices_CurrentCellChanged(object sender, EventArgs e)
        {
            if (refreshingDevices) return;
            var selected = SelectedDeviceRow;
            if (settingsReadPending != null && (selected == null || settingsReadPending != selected.Device))
                settingsReadPending = null;
            if (settingsDevice != (selected == null ? null : selected.Device))
            {
                settingsDevice = null;
                parameterGrid.Rows.Clear();
                parameterHint.Text = "برای نمایش مقادیر واقعی، تنظیمات را از ترازوی انتخاب‌شده دریافت کنید.";
            }
            UpdateConnectionState();
        }

        private void LoadSampleProducts()
        {
            products.Rows.Clear();
            foreach (var product in SampleProducts.Create())
                products.Rows.Add(product.ID, product.Barcode, product.Name, product.Price,
                    product.Plu_Type == PLUType.Weight ? "وزنی" : "تعدادی",
                    product.ItemCode, product.DiscountPercent, product.TaxPercent,
                    product.ShelfDate, product.Stock, product.ThePurchasePrice, product.PointOfOrder);
        }

        // Exercise the exact editable grid -> public PLU mapping without sending anything.
        internal void VerifySampleGrid()
        {
            LoadSampleProducts();
            var expected = SampleProducts.Create();
            var actual = ParseProducts();
            if (actual.Count != expected.Count ||
                actual.Where((item, i) => item.ID != expected[i].ID ||
                    item.Barcode != expected[i].Barcode || item.ItemCode != expected[i].ItemCode ||
                    item.Name != expected[i].Name || item.Price != expected[i].Price ||
                    item.Plu_Type != expected[i].Plu_Type ||
                    item.DiscountPercent != expected[i].DiscountPercent ||
                    item.TaxPercent != expected[i].TaxPercent ||
                    item.ShelfDate != expected[i].ShelfDate || item.Stock != expected[i].Stock ||
                    item.ThePurchasePrice != expected[i].ThePurchasePrice ||
                    item.PointOfOrder != expected[i].PointOfOrder).Any())
                throw new InvalidOperationException("Sample product grid mapping failed.");
            products.Rows[1].Cells[1].Value = products.Rows[0].Cells[1].Value;
            var duplicateBarcodes = ParseProducts();
            if (duplicateBarcodes.Count != expected.Count ||
                duplicateBarcodes[0].Barcode != duplicateBarcodes[1].Barcode ||
                duplicateBarcodes[0].ID == duplicateBarcodes[1].ID ||
                duplicateBarcodes[0].ItemCode != expected[0].ItemCode ||
                duplicateBarcodes[1].ItemCode != expected[1].ItemCode)
                throw new InvalidOperationException("Duplicate barcodes must be accepted with distinct PLU IDs.");
            LoadSampleProducts();
            var tplus = DescribeParameters(true, new[] { new Parameter((ParameterType)4, "غرفه"), new Parameter((ParameterType)43, "1") });
            if (!tplus.Any(x => x.Number == 4 && x.Received && x.Title == "نام غرفه") ||
                tplus.Any(x => x.Number >= 50 && x.Number <= 71) ||
                !tplus.Any(x => x.Number == 43 && x.Choices.Count == 2))
                throw new InvalidOperationException("T-PLUS parameter grid metadata failed.");
            var legacy = DescribeParameters(false, new[] { new Parameter(ParameterType.BoothName, "غرفه") });
            if (!legacy.Any(x => x.Number == 42 && x.Received) || legacy.Any(x => x.Number == 43))
                throw new InvalidOperationException("PLUS parameter grid metadata failed.");
            LoadSampleKeys();
            var mappings = ParseKeys();
            HotkeyMapping.ValidateFull(mappings);
            if (mappings.Any(m => m.PluNumber != (m.KeyNumber <= 6 ? m.KeyNumber : 0u)))
                throw new InvalidOperationException("Sample hotkey mapping failed.");
        }

        private void LoadSampleKeys()
        {
            keys.Rows.Clear();
            // First six keys refer to the six sample PLUs; remaining keys are unassigned.
            for (int i = 1; i <= 140; i++)
                keys.Rows.Add(i, i <= 6 ? i : 0);
        }

        private void UpdateConnectionState()
        {
            bool running = server != null;
            var row = SelectedDeviceRow;
            bool connected = running && row != null && row.Online && row.Device.isAuthenticated && !row.Device.MaintenanceMode;
            bool tplus = connected && string.Equals(row.Device.ProtocolProfile.Model, "T-PLUS", StringComparison.OrdinalIgnoreCase);
            startButton.Enabled = !running;
            stopButton.Enabled = running;
            port.Enabled = salesMode.Enabled = connectionMode.Enabled = !running;
            connectButton.Enabled = running && server.ConnectionMode == PlusConnectionMode.Manual;
            disconnectButton.Enabled = connected;
            sendProductsButton.Enabled = replaceProductsButton.Enabled = readProductsButton.Enabled = connected;
            readKeysButton.Enabled = sendKeysButton.Enabled = sendProductsAndKeysButton.Enabled = tplus;
            readDeviceInfoButton.Enabled = readParametersButton.Enabled = connected && settingsReadPending == null;
            sendParametersButton.Enabled = connected && settingsDevice == row.Device && settingsReadPending == null && parameterGrid.Rows.Count > 0;
            timeButton.Enabled = messageButton.Enabled = usernameButton.Enabled = passwordButton.Enabled = lockButton.Enabled = unlockButton.Enabled = connected;
            if (!connected || !ReferenceEquals(userSnapshotDevice, row.Device) ||
                userSnapshot == null || !(user.SelectedItem is UserType) || userSnapshot.UserID != (UserType)user.SelectedItem)
                ClearUserSnapshot(false);
            if (!connected || !ReferenceEquals(userReadDevice, row.Device))
                userReadDevice = null;
            readUserButton.Enabled = connected && user.SelectedItem is UserType && userReadDevice == null;
            bool editableUser = connected && userSnapshot != null && userReadDevice == null;
            writeUserButton.Enabled = editableUser;
            userEnabled.Enabled = permUsers.Enabled = permSettings.Enabled = permPrinter.Enabled =
                permReports.Enabled = permMemory.Enabled = permNetwork.Enabled = editableUser;
            permPlu.Enabled = editableUser && !tplus;
            permPlu.Visible = !tplus;
            int online = devices.Rows.Cast<DataGridViewRow>().Count(r => ((DeviceRow)r.Tag)?.Online == true);
            serverStatus.Text = running ? "سرور فعال | آنلاین: " + online : "سرور متوقف";
            activeDevice.Text = row == null ? "ترازوی مقصد: انتخاب نشده" :
                "ترازوی مقصد: " + row.Device.ClientIP + " | " + row.Device.ProtocolProfile.Model +
                " | شماره: " + row.ScaleNumber + " | " + (row.Online ? "آنلاین" : "قطع");
            activeDevice.ForeColor = connected ? Color.FromArgb(21, 118, 78) : Color.FromArgb(100, 116, 139);
            ShowDeviceDetails(row);
            serverStatus.ForeColor = running ? Color.FromArgb(21, 118, 78) : Color.FromArgb(100, 116, 139);
        }

        private void startButton_Click(object sender, EventArgs e) => Run(StartServer);
        private void stopButton_Click(object sender, EventArgs e) => Run(StopServer);
        private void connectButton_Click(object sender, EventArgs e) => Run(RequestConnection);
        private void disconnectButton_Click(object sender, EventArgs e) => Run(() => RequireDevice().SoftDisconnect());
        private void sendProductsButton_Click(object sender, EventArgs e) => Run(() => RequireDevice().SendPluSetToDevice(ParseProducts(), false));
        private void sendProductsAndKeysButton_Click(object sender, EventArgs e) => Run(() => Confirm("ابتدا کالاها و پس از تأیید ترازو هر ۱۴۰ کلید سریع ارسال می‌شوند. کلیدهای صفر بدون تخصیص خواهند شد.", () =>
        {
            var ids = RequireTPlus().SendPluAndHotkeysToDevice(ParseProducts(), ParseKeys());
            WriteLog("Combined transfer requested | PLU: " + ids[0] + " | Hotkeys: " + ids[1]);
        }));
        private void replaceProductsButton_Click(object sender, EventArgs e) => Run(() => Confirm("تمام کالاهای قبلی ممکن است حذف شوند.", () => RequireDevice().SendPluSetToDevice(ParseProducts(), true)));
        private void readProductsButton_Click(object sender, EventArgs e) => Run(() => RequireDevice().RequestPluSetFromDevice());
        private SibeSadr_Device RequireTPlus()
        {
            var device = RequireDevice();
            if (!string.Equals(device.ProtocolProfile.Model, "T-PLUS", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("این عملیات فقط برای T-PLUS است.");
            return device;
        }
        private void readKeysButton_Click(object sender, EventArgs e) => Run(() => RequireTPlus().RequestHotkeyMappingsFromDevice());
        private void sendKeysButton_Click(object sender, EventArgs e) => Run(() => Confirm("کلیدهای دارای PLU صفر پاک می‌شوند.", () =>
        {
            var mappings = ParseKeys();
            HotkeyMapping.ValidateFull(mappings);
            RequireTPlus().SendHotkeyMappingsToDevice(mappings);
        }));
        private void readParametersButton_Click(object sender, EventArgs e) => Run(() => RequestParameterRead(true));
        private void readDeviceInfoButton_Click(object sender, EventArgs e) => Run(() => RequestParameterRead(false));

        private void RequestParameterRead(bool navigateToSettings)
        {
            var device = RequireDevice();
            settingsReadPending = device;
            showSettingsAfterRead = navigateToSettings;
            parameterHint.Text = "در انتظار دریافت تنظیمات از " + Describe(device);
            UpdateConnectionState();
            try { device.RequestParametersFromDevice(); }
            catch { settingsReadPending = null; UpdateConnectionState(); throw; }
        }

        private void sendParametersButton_Click(object sender, EventArgs e) => Run(() =>
        {
            var device = RequireDevice();
            if (!ReferenceEquals(settingsDevice, device))
                throw new InvalidOperationException("ابتدا تنظیمات همین ترازو را دریافت کنید.");
            parameterGrid.EndEdit();
            var changes = new List<Parameter>();
            bool network = false;
            foreach (DataGridViewRow row in parameterGrid.Rows)
            {
                var setting = row.Tag as ParameterRow;
                if (setting == null) continue;
                string value = Convert.ToString(row.Cells[3].Value, CultureInfo.InvariantCulture) ?? "";
                if (value == setting.Original) continue;
                if (value.IndexOfAny(new[] { '\t', '\r', '\n' }) >= 0)
                    throw new ArgumentException("مقدار نامعتبر: " + setting.Title);
                if (setting.Choices.Count > 0 && !setting.Choices.ContainsKey(value))
                    throw new ArgumentException("گزینه معتبر انتخاب کنید: " + setting.Title);
                if (setting.TPlus) value = TPlusParameterCatalog.Normalize(setting.Number, value);
                changes.Add(new Parameter((ParameterType)setting.Number, value));
                network |= setting.Network;
            }
            if (changes.Count == 0) { WriteLog("هیچ تنظیمی تغییر نکرده است."); return; }
            Action send = () =>
            {
                device.SendParametersToDevice(changes);
                WriteLog("درخواست ارسال " + changes.Count + " تنظیم؛ منتظر تأیید ترازو.");
            };
            if (network) Confirm("تغییر تنظیمات شبکه ممکن است ارتباط ترازو را قطع کند. ادامه می‌دهید؟", send);
            else send();
        });

        private sealed class ParameterRow
        {
            public int Number;
            public string Key, Title, Original;
            public bool Received, TPlus, Network;
            public Dictionary<string, string> Choices;
        }

        private static List<ParameterRow> DescribeParameters(bool tplus, IEnumerable<Parameter> parameters)
        {
            var values = parameters.Where(x => x != null).GroupBy(x => (int)x.Key)
                .ToDictionary(g => g.Key, g => g.Last().Value ?? "");
            var result = new List<ParameterRow>();
            if (tplus)
            {
                foreach (var d in TPlusParameterCatalog.All)
                {
                    if (d.Group == "فقط تابع" || d.Group == "عدم نمایش") continue;
                    string value;
                    bool received = values.TryGetValue(d.Number, out value);
                    result.Add(new ParameterRow { Number = d.Number, Key = d.Key, Title = d.Title,
                        Original = value ?? "", Received = received,
                        TPlus = true, Network = d.IsNetwork, Choices = d.Choices });
                }
            }
            else
            {
                foreach (ParameterType key in Enum.GetValues(typeof(ParameterType)))
                {
                    int n = (int)key;
                    // User/password, clock, legacy reset and unsupported special functions
                    // are not general settings. Displayed values can be edited by the developer.
                    if (n == 21 || n == 34 || n == 43 || (n >= 50 && n <= 71)) continue;
                    string value;
                    bool received = values.TryGetValue(n, out value);
                    result.Add(new ParameterRow { Number = n, Key = key.ToString(),
                        Title = LegacyParameterTitle(n, key.ToString()), Original = value ?? "",
                        Received = received,
                        Network = n == 10 || n == 11 || (n >= 23 && n <= 27),
                        Choices = LegacyPlusParameterCatalog.GetChoices(n) });
                }
            }
            return result.OrderBy(x => x.Number).ToList();
        }

        private static string LegacyParameterTitle(int number, string fallback)
        {
            switch (number)
            {
                case 1: return "نام فروشگاه"; case 2: return "آدرس فروشگاه"; case 3: return "تلفن";
                case 4: return "شماره ترازو"; case 5: return "متن انتهای ۱"; case 6: return "متن انتهای ۲";
                case 7: return "چاپ دو خط نام کالا"; case 8: return "چاپ بارکد سطر"; case 9: return "بارکد تجمیعی";
                case 10: return "نوع اتصال"; case 11: return "پورت محلی"; case 12: return "محافظ نمایشگر";
                case 13: return "فعال‌سازی رند کردن"; case 14: return "مقدار رند"; case 15: return "نوع رند";
                case 16: return "فیلدهای حافظه"; case 17: return "فعال‌سازی مالیات"; case 18: return "درصد مالیات";
                case 19: return "فعال‌سازی تخفیف"; case 20: return "درصد تخفیف"; case 22: return "نام دستگاه";
                case 23: return "آی‌پی ترازو"; case 24: return "آی‌پی سرور"; case 25: return "گیت‌وی";
                case 26: return "ساب‌نت"; case 27: return "پورت سرور"; case 28: return "نوع ارتباط سریال";
                case 29: return "سایز لیبل"; case 30: return "حالت لیبل"; case 31: return "تنظیمات لیبل";
                case 32: return "فونت لیبل"; case 33: return "شماره غرفه"; case 35: return "نوع تخفیف";
                case 36: return "فروش با وزن پایدار"; case 37: return "فروش با برگشت به صفر";
                case 38: return "فروش سریع"; case 39: return "کنترل حذف"; case 40: return "تغییر قیمت";
                case 41: return "حالت کاری"; case 42: return "نام غرفه"; case 44: return "نسخه برنامه";
                case 45: return "سایز فریمور"; case 46: return "آخرین آپدیت موفق"; case 47: return "صدای بازر";
                case 48: return "واحد پول"; case 49: return "سرعت سریال"; case 72: return "چاپ نام غرفه";
                case 73: return "چاپ نام کاربر"; case 74: return "فلگ بارکد وزنی"; case 75: return "فلگ بارکد تعدادی";
                case 76: return "فلگ بارکد دستی"; case 80: return "متن انتهای ۳"; case 81: return "متن ابتدایی";
                default: return fallback;
            }
        }

        private void ShowParameters(SibeSadr_Device device, List<ParameterRow> rows, string scaleNumber, string displayName, string serial)
        {
            if (closing || IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (closing || IsDisposed) return;
                    foreach (DataGridViewRow deviceGridRow in devices.Rows)
                    {
                        var info = deviceGridRow.Tag as DeviceRow;
                        if (info == null || !ReferenceEquals(info.Device, device)) continue;
                        info.ScaleNumber = scaleNumber;
                        info.DisplayName = displayName;
                        info.Serial = serial;
                        UpdateDeviceGridRow(deviceGridRow, info);
                    }
                    if (!ReferenceEquals(settingsReadPending, device)) { UpdateConnectionState(); return; }
                    settingsReadPending = null;
                    var selected = SelectedDeviceRow;
                    if (selected == null || !ReferenceEquals(selected.Device, device)) { UpdateConnectionState(); return; }
                    parameterGrid.Rows.Clear();
                    settingsDevice = device;
                    foreach (var setting in rows)
                    {
                        int index = parameterGrid.Rows.Add(setting.Number, setting.Title, setting.Key,
                            setting.Original, setting.Received ? "" : "دریافت نشده");
                        var row = parameterGrid.Rows[index];
                        row.Tag = setting;
                        if (setting.Choices.Count > 0)
                        {
                            // Cells are row data, not UI controls. Use the model-specific
                            // code/label mapping rather than guessing from the legacy enum.
                            var choices = setting.Choices.Select(x => new KeyValuePair<string,string>(
                                x.Key, x.Key + " - " + x.Value)).ToList();
                            if (!setting.Choices.ContainsKey(setting.Original))
                                choices.Add(new KeyValuePair<string,string>(setting.Original, setting.Original + " (مقدار فعلی)"));
                            var cell = new DataGridViewComboBoxCell { DataSource = choices,
                                ValueMember = "Key", DisplayMember = "Value", FlatStyle = FlatStyle.Flat };
                            row.Cells[3] = cell;
                            cell.Value = setting.Original;
                        }
                        row.Cells[3].ReadOnly = false;
                    }
                    parameterHint.Text = Describe(device) + " | " + rows.Count + " پارامتر | همه مقادیر قابل ویرایش‌اند؛ فقط تغییرات ارسال می‌شوند.";
                    if (showSettingsAfterRead) tabs.SelectedTab = parameterPage;
                    UpdateConnectionState();
                }));
            }
            catch (InvalidOperationException) { }
        }
        private void timeButton_Click(object sender, EventArgs e) => Run(() => RequireDevice().SetDeviceDateTime(DateTime.Now));
        private void messageButton_Click(object sender, EventArgs e) => Run(() => RequireDevice().ShowManualDeviceMessage(message.Text, messageTitle.Text, (int)messageDuration.Value, closeByKey.Checked, beep.Checked));
        private void lockButton_Click(object sender, EventArgs e) => Run(() =>
        {
            RequireDevice().SetScaleLock(true);
            WriteLog("درخواست قفل ترازو ارسال شد؛ منتظر تأیید تنظیمات.");
        });

        private void unlockButton_Click(object sender, EventArgs e) => Run(() =>
        {
            RequireDevice().SetScaleLock(false);
            WriteLog("درخواست باز کردن قفل ارسال شد؛ منتظر تأیید تنظیمات.");
        });

        private void ClearUserSnapshot(bool cancelRead = true)
        {
            userSnapshot = null;
            userSnapshotDevice = null;
            if (cancelRead) userReadDevice = null;
            userEnabled.Checked = permPlu.Checked = permUsers.Checked = permSettings.Checked =
                permPrinter.Checked = permReports.Checked = permMemory.Checked = permNetwork.Checked = false;
        }

        private void readUserButton_Click(object sender, EventArgs e) => Run(() =>
        {
            var device = RequireDevice();
            ClearUserSnapshot();
            userReadDevice = device;
            userReadType = (UserType)user.SelectedItem;
            UpdateConnectionState();
            try { device.RequestUserFromDevice(userReadType); }
            catch { userReadDevice = null; UpdateConnectionState(); throw; }
        });

        private void ShowUserReadback(SibeSadr_Device device, DeviceUser value)
        {
            if (closing || IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(new Action(() =>
            {
                if (closing || IsDisposed || !ReferenceEquals(userReadDevice, device) ||
                    SelectedDeviceRow == null || !SelectedDeviceRow.Online ||
                    !ReferenceEquals(SelectedDeviceRow.Device, device) ||
                    value == null || value.UserID != userReadType ||
                    !(user.SelectedItem is UserType) || (UserType)user.SelectedItem != userReadType) return;
                userReadDevice = null;
                userSnapshotDevice = device;
                userSnapshot = value;
                username.Text = value.Username ?? "";
                userEnabled.Checked = value.Enabled;
                permPlu.Checked = value.AccessToPluProperties;
                permUsers.Checked = value.AccessToUserProperties;
                permSettings.Checked = value.AccessToDeviceSettings;
                permPrinter.Checked = value.AccessToPrinterSettings;
                permReports.Checked = value.AccessToReports;
                permMemory.Checked = value.AccessToFalshMemoryFunctions;
                permNetwork.Checked = value.AccessToNetworkSettings;
                WriteLog("User received: " + Describe(device) + " | " + value.UserID);
                UpdateConnectionState();
            })); } catch (InvalidOperationException) { }
        }

        private void writeUserButton_Click(object sender, EventArgs e) => Run(() => Confirm("مشخصات و سطح دسترسی کاربر انتخاب‌شده تغییر می‌کند؛ رمز دریافت‌شده حفظ خواهد شد.", () =>
        {
            var device = RequireDevice();
            if (userSnapshot == null || !ReferenceEquals(userSnapshotDevice, device) ||
                userSnapshot.UserID != (UserType)user.SelectedItem)
                throw new InvalidOperationException("ابتدا مشخصات همین کاربر را دریافت کنید.");
            var value = new DeviceUser
            {
                UserID = userSnapshot.UserID,
                Username = username.Text,
                Password = userSnapshot.Password,
                Enabled = userEnabled.Checked,
                AccessToPluProperties = permPlu.Visible && permPlu.Checked,
                AccessToUserProperties = permUsers.Checked,
                AccessToDeviceSettings = permSettings.Checked,
                AccessToPrinterSettings = permPrinter.Checked,
                AccessToReports = permReports.Checked,
                AccessToFalshMemoryFunctions = permMemory.Checked,
                AccessToNetworkSettings = permNetwork.Checked
            };
            if (value.Password == null || value.Password.IndexOfAny(new[] { '\t', '\r', '\n' }) >= 0)
                throw new InvalidOperationException("رمز دریافتی معتبر نیست؛ ارسال کامل انجام نشد.");
            device.SendUserToDevice(value);
            ClearUserSnapshot();
            UpdateConnectionState();
        }));

        private void usernameButton_Click(object sender, EventArgs e) => Run(() =>
        {
            RequireDevice().SetDeviceUserName((UserType)user.SelectedItem, username.Text);
            ClearUserSnapshot();
            UpdateConnectionState();
        });
        private void passwordButton_Click(object sender, EventArgs e) => Run(() => Confirm("رمز کاربر ترازو تغییر خواهد کرد.", () =>
        {
            try { RequireDevice().ChangeDeviceUserPassword(oldPassword.Text, newPassword.Text, (UserType)user.SelectedItem); }
            finally { oldPassword.Clear(); newPassword.Clear(); ClearUserSnapshot(); UpdateConnectionState(); }
        }));
        private void refresh_Tick(object sender, EventArgs e) => Run(RefreshDevices);

        private void clearLogButton_Click(object sender, EventArgs e) => log.Clear();
        private void exportLogButton_Click(object sender, EventArgs e) => Run(() =>
        {
            if (saveLogDialog.ShowDialog(this) == DialogResult.OK)
                System.IO.File.WriteAllText(saveLogDialog.FileName, log.Text, new System.Text.UTF8Encoding(true));
        });

        private void Confirm(string text, Action action)
        {
            if (MessageBox.Show(this, text, "تأیید عملیات", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
                action();
        }

        private void StartServer()
        {
            if (server != null) return;
            var candidate = new SibeSadr_Server
            {
                Port = (int)port.Value,
                ErrorLogEnabled = true,
                ErrorLogCompactMode = true,
                ConnectionMode = connectionMode.SelectedIndex == 1 ? PlusConnectionMode.Manual : PlusConnectionMode.Automatic
            };
            candidate.TransportAccepted += d => WriteLog("TCP accepted: " + d.ClientIP +
                (candidate.ConnectionMode == PlusConnectionMode.Manual ? " | منتظر درخواست اتصال دستی" : " | اتصال خودکار"));
            candidate.DeviceConnected += d => WriteLog("Connected/authenticated: " + Describe(d) +
                " | " + DisplayTime(d.AuthenticatedAt));
            candidate.DeviceDisconnected += d =>
            {
                WriteLog("Disconnected: " + Describe(d));
                ClearPendingParameterRead(d);
            };
            candidate.CommandError += (d, e) =>
            {
                WriteLog("خطای عملیات [" + Describe(d) + "]: " + (e == null ? "Unknown" : e.GetType().Name));
                ClearPendingParameterRead(d);
            };
            candidate.PlusTransferCompleted += (d, r) => WriteLog("Transfer [" + Describe(d) + "] " + r.OperationName + " / " + r.OperationId + " success=" + r.IsSuccessful + " retries=" + r.RetryCount + " duration=" + r.Duration);
            candidate.TransferProgress += (d, c, value) => WriteLog("پیشرفت عملیات [" + Describe(d) + "]: " + value);
            candidate.PluSetReceived += (d, value) =>
            {
                var data = d.PLU_SET == null ? new string[0] : d.PLU_SET.Select(x => string.Join(";", new[] {
                    x.ID.ToString(CultureInfo.InvariantCulture), x.Barcode, x.ItemCode, x.Name,
                    x.Price.ToString(CultureInfo.InvariantCulture), x.DiscountPercent.ToString(CultureInfo.InvariantCulture),
                    x.TaxPercent.ToString(CultureInfo.InvariantCulture), x.ShelfDate.ToString(CultureInfo.InvariantCulture),
                    x.Plu_Type.ToString(), x.Stock.ToString(CultureInfo.InvariantCulture),
                    x.ThePurchasePrice.ToString(CultureInfo.InvariantCulture), x.PointOfOrder.ToString(CultureInfo.InvariantCulture)
                })).ToArray();
                ShowReadback(d, "PLU — ID;Barcode;ItemCode;Name;Price;Discount;Tax;ShelfDate;Type;Stock;PurchasePrice;PointOfOrder", data);
            };
            candidate.PluSetWriteConfirmed += d => WriteLog("PLU write confirmed: " + Describe(d));
            candidate.HotkeyMappingsReceived += (d, mappings) => ShowReadback(d, "Hotkeys — KeyNumber;PluNumber",
                mappings.Select(x => x.KeyNumber + ";" + x.PluNumber).ToArray());
            candidate.HotkeyMappingsWriteConfirmed += d => WriteLog("Hotkey write confirmed: " + Describe(d));
            candidate.ParametersReceived += (d, value) =>
            {
                bool tplus = string.Equals(d.ProtocolProfile.Model, "T-PLUS", StringComparison.OrdinalIgnoreCase);
                var values = (d.Parameteres ?? new List<Parameter>()).Where(x => x != null).ToList();
                var rows = DescribeParameters(tplus, values);
                ShowParameters(d, rows, ParameterValue(values, tplus ? 11 : 4),
                    ParameterValue(values, tplus ? 3 : 22), tplus ? ParameterValue(values, 82) : "—");
            };
            candidate.ParametersWriteConfirmed += d => WriteLog("Parameters write confirmed: " + Describe(d));
            candidate.ManualDeviceMessageConfirmed += d => WriteLog("Message confirmed: " + Describe(d));
            candidate.ManualDeviceMessageRejected += d => WriteLog("Message rejected: " + Describe(d));
            candidate.UserReceived += ShowUserReadback;
            candidate.UserWriteConfirmed += d => WriteLog("User write confirmed: " + Describe(d));
            candidate.UserNameWriteConfirmed += d => WriteLog("Username write confirmed: " + Describe(d));
            candidate.UserPasswordChanged += (d, value) => WriteLog("Password change response: " + Describe(d));
            candidate.SalesMode = salesMode.SelectedIndex == 1 ? SalesReceiveMode.NoAck : SalesReceiveMode.AutomaticAck;
            candidate.CompleteInvoiceReceived += OnCompleteInvoiceReceived;
            try {
                candidate.Open();
                server = candidate;
                port.Enabled = false;
                salesMode.Enabled = connectionMode.Enabled = false;
                UpdateConnectionState();
                WriteLog("سرور فعال شد | پورت " + port.Value + " | DLL " + server.Version);
            }
            catch { candidate.Dispose(); server = null; port.Enabled = salesMode.Enabled = connectionMode.Enabled = true; throw; }
        }

        private void ClearPendingParameterRead(SibeSadr_Device device)
        {
            if (closing || IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(new Action(() =>
            {
                if (ReferenceEquals(userReadDevice, device) || ReferenceEquals(userSnapshotDevice, device))
                {
                    ClearUserSnapshot();
                    UpdateConnectionState();
                }
                if (ReferenceEquals(settingsReadPending, device))
                {
                    settingsReadPending = null;
                    UpdateConnectionState();
                }
            })); }
            catch (InvalidOperationException) { }
        }

        private void StopServer()
        {
            var current = server;
            server = null;
            settingsReadPending = null;
            settingsDevice = null;
            ClearUserSnapshot();
            parameterGrid.Rows.Clear();
            try { if (current != null) current.Dispose(); }
            finally {
                refreshingDevices = true;
                try { devices.Rows.Clear(); } finally { refreshingDevices = false; }
                port.Enabled = true;
                salesMode.Enabled = connectionMode.Enabled = true;
                UpdateConnectionState();
                if (!closing) WriteLog("سرور متوقف شد.");
            }
        }

        private void ShowReadback(SibeSadr_Device device, string title, string[] data)
        {
            string source = Describe(device);
            if (closing || IsDisposed || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (closing || IsDisposed) return;
                    readbackTitle.Text = title + " | " + source + " | تعداد: " + data.Length;
                    readback.Text = string.Join(Environment.NewLine, data);
                    WriteLog("اطلاعات دریافتی [" + source + "]: " + data.Length);
                    tabs.SelectedTab = readbackPage;
                }));
            }
            catch (InvalidOperationException) { }
        }

        private void OnCompleteInvoiceReceived(SibeSadr_Device device, Invoice invoice)
        {
            // The DLL has already processed protocol ACK policy. This sample only
            // displays the event; no database, queue or file is required.
            if (closing || IsDisposed || !IsHandleCreated) return;
            var row = new SaleRow(device.ID, invoice.Copy());
            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (closing || IsDisposed) return;
                    bool select = pendingSales.Rows.Count == 0 || (pendingSales.CurrentRow != null && pendingSales.CurrentRow.Index == 0);
                    if (pendingSales.Rows.Count >= MaximumDisplayedSales)
                        pendingSales.Rows.RemoveAt(pendingSales.Rows.Count - 1);
                    pendingSales.Rows.Insert(0, row.DeviceId, row.Invoice.Factor_Barcode,
                        row.Invoice.InvoiceType == InvoiceType.CancelInvoice ? "مرجوعی" : "فروش",
                        row.Invoice.Date.ToString("HH:mm:ss"), row.Invoice.Records.Count, row.Invoice.TotalPrice);
                    pendingSales.Rows[0].Tag = row;
                    if (select) pendingSales.CurrentCell = pendingSales.Rows[0].Cells[0];
                    ShowSelectedSale();
                    salesCount.Text = "فاکتورهای نمایشی: " + pendingSales.Rows.Count;
                    WriteLog("CompleteInvoiceReceived: " + row);
                }));
            }
            catch (InvalidOperationException) { }
        }

        private void clearSalesButton_Click(object sender, EventArgs e)
        {
            pendingSales.Rows.Clear();
            saleDetails.Rows.Clear();
            saleSummary.Text = "یک فاکتور را انتخاب کنید.";
            salesCount.Text = "فاکتورهای نمایشی: 0";
        }

        private void pendingSales_CurrentCellChanged(object sender, EventArgs e) => ShowSelectedSale();

        private void ShowSelectedSale()
        {
            saleDetails.Rows.Clear();
            var row = pendingSales.CurrentRow == null ? null : pendingSales.CurrentRow.Tag as SaleRow;
            if (row == null) { saleSummary.Text = "یک فاکتور را انتخاب کنید."; return; }
            var invoice = row.Invoice;
            saleSummary.Text = "شماره: " + invoice.Factor_Number + " | مدل: " + invoice.ScaleModel +
                " | تاریخ: " + invoice.Date + " | فروشنده: " + invoice.SellerName +
                " | وزن کل: " + invoice.TotalWeight + " | تخفیف کل: " + invoice.ManualDiscount;
            foreach (var item in invoice.Records)
                saleDetails.Rows.Add(item.PLU_ID, item.Name, item.Weight, item.Quantity, item.UnitPrice,
                    item.TotalPrice, item.Tax, item.ItemDiscount, item.Barcode, item.ItemCode);
        }

        private sealed class SaleRow
        {
            public string DeviceId { get; }
            public Invoice Invoice { get; }
            public SaleRow(string deviceId, Invoice invoice) { DeviceId = deviceId; Invoice = invoice; }
            public override string ToString() => DeviceId + " | " + Invoice.Factor_Barcode + " | " + Invoice.InvoiceType + " | " + Invoice.TotalPrice;
        }

        private void RequestConnection()
        {
            if (server == null) throw new InvalidOperationException("ابتدا سرور را باز کنید.");
            if (server.ConnectionMode != PlusConnectionMode.Manual) return;
            IPAddress address;
            if (!IPAddress.TryParse(ip.Text.Trim(), out address)) throw new ArgumentException("IP نامعتبر است.");
            // The scale must first establish its TCP transport to the listener.
            var requested = server.Connect(address, (int)port.Value);
            WriteLog(requested == null ? "No incoming transport for this IP yet." : "Connection requested; wait for authentication event.");
        }

        private DeviceRow SelectedDeviceRow =>
            devices.CurrentRow == null ? null : devices.CurrentRow.Tag as DeviceRow;

        private static string ParameterValue(IEnumerable<Parameter> values, int number)
        {
            var p = values.LastOrDefault(x => (int)x.Key == number);
            return p == null || string.IsNullOrWhiteSpace(p.Value) ? "—" : p.Value;
        }

        private void RefreshDevices()
        {
            if (server == null) return;
            var snapshot = server.Connected_Devices;
            bool wasEmpty = devices.Rows.Count == 0;
            var selectedBefore = SelectedDeviceRow;
            refreshingDevices = true;
            try
            {
                // Keep disconnected rows for the current listener session. Do not
                // silently switch the destination if the selected scale disconnects.
                foreach (DataGridViewRow gridRow in devices.Rows)
                {
                    var info = (DeviceRow)gridRow.Tag;
                    info.Online = snapshot.Contains(info.Device) && info.Device.isAuthenticated;
                }
                foreach (var d in snapshot)
                {
                    var existing = devices.Rows.Cast<DataGridViewRow>()
                        .FirstOrDefault(r => ReferenceEquals(((DeviceRow)r.Tag).Device, d));
                    if (existing != null) { ((DeviceRow)existing.Tag).Online = true; continue; }

                    // A re-authenticated stable ID replaces its offline session.
                    // Do not reuse stale configuration values from that session.
                    var previous = devices.Rows.Cast<DataGridViewRow>()
                        .FirstOrDefault(r => !((DeviceRow)r.Tag).Online &&
                            !string.IsNullOrEmpty(d.ID) && string.Equals(((DeviceRow)r.Tag).Device.ID, d.ID, StringComparison.Ordinal));
                    var info = new DeviceRow(d) { Online = true };
                    if (previous == null)
                    {
                        int index = devices.Rows.Add();
                        previous = devices.Rows[index];
                    }
                    previous.Tag = info;
                }
                foreach (DataGridViewRow gridRow in devices.Rows)
                    UpdateDeviceGridRow(gridRow, (DeviceRow)gridRow.Tag);

                if (wasEmpty && devices.Rows.Count > 0)
                    devices.CurrentCell = devices.Rows[0].Cells[0];
            }
            finally { refreshingDevices = false; }
            if (!ReferenceEquals(selectedBefore, SelectedDeviceRow))
                devices_CurrentCellChanged(devices, EventArgs.Empty);
            else
            {
                // A disconnected session must not retain an active pending read.
                if (settingsReadPending != null && !snapshot.Contains(settingsReadPending))
                    settingsReadPending = null;
                UpdateConnectionState();
            }
        }

        private static string DisplayTime(DateTime time) =>
            time == DateTime.MinValue ? "—" : time.ToString("yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture);

        private void UpdateDeviceGridRow(DataGridViewRow row, DeviceRow info)
        {
            var d = info.Device;
            string board, software, full;
            bool parsed = PlusProtocolProfile.TryParseTPlusFirmware(d.Name, out board, out software, out full);
            string status = !info.Online ? "قطع ارتباط" : d.MaintenanceMode ? "حالت ارتقا" :
                d.HasActivePlusTransfer ? "در حال انتقال" : "آنلاین";
            object[] values = { status, info.ScaleNumber, d.ClientIP, d.ProtocolProfile.Model,
                parsed ? software : (d.Name ?? "—"), parsed ? board : "—",
                info.DisplayName, d.ID, DisplayTime(d.AuthenticatedAt) };
            for (int index = 0; index < values.Length; index++)
                if (!Equals(row.Cells[index].Value, values[index])) row.Cells[index].Value = values[index];
            row.Cells[0].Style.ForeColor = !info.Online ? Color.FromArgb(170, 52, 39) :
                d.MaintenanceMode ? Color.DarkOrange : Color.FromArgb(21, 118, 78);
        }

        private void ShowDeviceDetails(DeviceRow info)
        {
            if (info == null) { deviceDetails.Text = "برای مشاهده مشخصات و تعیین مقصد عملیات، یک ردیف انتخاب کنید."; return; }
            var d = info.Device;
            deviceDetails.Text = "Authentication name: " + (d.Name ?? "—") + " | ID: " + d.ID +
                Environment.NewLine + "نام ترازو: " + info.DisplayName + " | شماره ترازو: " + info.ScaleNumber +
                " | سریال: " + info.Serial + " | زمان احراز هویت: " + DisplayTime(d.AuthenticatedAt) +
                Environment.NewLine + "Heartbeat: " + (d.Hearbeat ? "فعال" : "غیرفعال") +
                " | آخرین بررسی: " + DisplayTime(d.LastVerifyTime) +
                " | ID regenerated: " + (d.WasIdRegenerated ? "Yes" : "No") +
                " | Upgrade mode: " + (d.MaintenanceMode ? "Yes" : "No") +
                " | Codec: " + (d.UsesServerTextCodec ? "T-PLUS V14+" : "CP1256");
        }

        private SibeSadr_Device RequireDevice()
        {
            var row = SelectedDeviceRow;
            if (server == null || row == null || !row.Online ||
                !server.Connected_Devices.Contains(row.Device) || !row.Device.isAuthenticated || row.Device.MaintenanceMode)
                throw new InvalidOperationException("از تب ترازوها یک ترازوی آنلاین و آماده انتخاب کنید.");
            return row.Device;
        }

        private List<PLU> ParseProducts()
        {
            products.EndEdit();
            var list = new List<PLU>();
            foreach (DataGridViewRow row in products.Rows)
            {
                if (row.IsNewRow) continue;
                var barcode = CellText(row, 1);
                var name = CellText(row, 2);
                var type = CellText(row, 4);
                if (type != "وزنی" && type != "تعدادی")
                    throw new ArgumentException("نوع کالای ردیف " + (row.Index + 1) + " را انتخاب کنید.");
                uint discount = OptionalUInt(row, 6);
                uint tax = OptionalUInt(row, 7);
                uint shelf = OptionalUInt(row, 8);
                if (discount > 100 || tax > byte.MaxValue || shelf > byte.MaxValue)
                    throw new ArgumentException("تخفیف باید بین ۰ و ۱۰۰ و مالیات و ماندگاری بین ۰ و ۲۵۵ باشند. ردیف " + (row.Index + 1));
                var itemCode = CellText(row, 5);
                if (new[] { barcode, itemCode, name }.Any(v => v.IndexOfAny(new[] { '\t', '\r', '\n' }) >= 0))
                    throw new ArgumentException("فیلد متنی دارای جداکننده نامعتبر است. ردیف " + (row.Index + 1));
                list.Add(new PLU {
                    ID = UInt(CellText(row, 0)), Barcode = barcode, ItemCode = itemCode,
                    Name = name, Price = UInt(CellText(row, 3)),
                    Plu_Type = type == "وزنی" ? PLUType.Weight : PLUType.Quantity,
                    DiscountPercent = (byte)discount, TaxPercent = tax, ShelfDate = shelf,
                    Stock = OptionalUInt(row, 9), ThePurchasePrice = OptionalUInt(row, 10),
                    PointOfOrder = OptionalUInt(row, 11)
                });
            }
            if (list.Count == 0 || list.Any(x => x.ID == 0 || string.IsNullOrWhiteSpace(x.Name)) ||
                list.Select(x => x.ID).Distinct().Count() != list.Count)
                throw new ArgumentException("کالا باید PLU ID یکتا و غیرصفر و نام معتبر داشته باشد.");
            return list;
        }

        private List<HotkeyMapping> ParseKeys()
        {
            keys.EndEdit();
            return keys.Rows.Cast<DataGridViewRow>().Select(row => new HotkeyMapping {
                KeyNumber = UInt(CellText(row, 0)), PluNumber = UInt(CellText(row, 1))
            }).ToList();
        }

        private static string CellText(DataGridViewRow row, int index) =>
            Convert.ToString(row.Cells[index].Value, CultureInfo.InvariantCulture).Trim();

        private static uint OptionalUInt(DataGridViewRow row, int index)
        {
            string value = CellText(row, index);
            return string.IsNullOrWhiteSpace(value) ? 0u : UInt(value);
        }

        private static uint UInt(string value)
        {
            // The Persian UI accepts Persian, Arabic and ASCII digits.
            string normalized = new string(value.Trim().Select(c =>
                c >= '۰' && c <= '۹' ? (char)('0' + c - '۰') :
                c >= '٠' && c <= '٩' ? (char)('0' + c - '٠') : c).ToArray());
            uint number;
            if (!uint.TryParse(normalized, NumberStyles.None, CultureInfo.InvariantCulture, out number))
                throw new FormatException("عدد نامعتبر: " + value);
            return number;
        }

        private static string Describe(SibeSadr_Device d) => d == null ? "-" : d.ID + " | " + d.Name + " | " + d.ProtocolProfile.Model + " | " + d.ClientIP;
        private void WriteLog(string text)
        {
            if (closing || IsDisposed || !IsHandleCreated) return;
            if (InvokeRequired) {
                try { BeginInvoke(new Action<string>(WriteLog), text); }
                catch (InvalidOperationException) { }
                return;
            }
            if (log.TextLength > 100000) log.Clear();
            log.AppendText(DateTime.Now.ToString("HH:mm:ss.fff") + "  " + text + Environment.NewLine);
            lastStatus.Text = text;
        }

        private sealed class DeviceRow
        {
            public SibeSadr_Device Device { get; }
            public bool Online { get; set; }
            public string ScaleNumber { get; set; } = "—";
            public string DisplayName { get; set; } = "—";
            public string Serial { get; set; } = "—";
            public DeviceRow(SibeSadr_Device device) { Device = device; }
            public override string ToString() => Describe(Device);
        }
    }
}
