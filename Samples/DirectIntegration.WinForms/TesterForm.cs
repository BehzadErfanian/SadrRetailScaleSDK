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
    internal sealed class TesterForm : Form
    {
        private SibeSadr_Server server;
        private readonly NumericUpDown port = new NumericUpDown { Minimum = 1, Maximum = 65535, Value = 5000 };
        private readonly TextBox ip = new TextBox { Width = 150, Text = "192.168.1.100", RightToLeft = RightToLeft.No };
        private readonly ListBox devices = new ListBox { Dock = DockStyle.Fill };
        private readonly TextBox log = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, RightToLeft = RightToLeft.No };
        private readonly TextBox products = new TextBox { Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Both, RightToLeft = RightToLeft.No };
        private readonly TextBox keys = new TextBox { Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Both, RightToLeft = RightToLeft.No };
        private readonly TextBox booth = new TextBox { Width = 150 };
        private readonly TextBox message = new TextBox { Width = 180 };
        private readonly TextBox username = new TextBox { Width = 110 };
        private readonly TextBox oldPassword = new TextBox { Width = 90, UseSystemPasswordChar = true };
        private readonly TextBox newPassword = new TextBox { Width = 90, UseSystemPasswordChar = true };
        private readonly ComboBox user = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110 };
        private readonly Timer refresh = new Timer { Interval = 1000 };
        private int salesNotified;
        private bool closing;

        public TesterForm()
        {
            Text = "صدر | ابزار توسعه‌دهندگان PLUS / T-PLUS — پیش‌نمایش آزمایشگاهی";
            Font = new Font("Tahoma", 9F);
            RightToLeft = RightToLeft.Yes;
            RightToLeftLayout = true;
            Width = 1120; Height = 790;
            MinimumSize = new Size(870, 620);
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(10) };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 66));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 34));
            Controls.Add(root);
            var warning = new Label { AutoSize = true, ForeColor = Color.DarkRed, Padding = new Padding(5), Text = "فقط ترازوی آزمایشگاهی: دریافت فروش هنوز تأیید نمی‌شود. هیچ داده فروش واقعی را با این نسخه آزمایش نکنید." };
            root.Controls.Add(warning, 0, 0);
            var connection = Bar();
            AddLabel(connection, "پورت سرور"); connection.Controls.Add(port);
            AddButton(connection, "شروع سرور", StartServer);
            AddButton(connection, "توقف سرور", StopServer);
            AddLabel(connection, "IP ترازو"); connection.Controls.Add(ip);
            AddButton(connection, "درخواست اتصال", RequestConnection);
            AddButton(connection, "قطع منطقی", () => RequireDevice().SoftDisconnect());
            root.Controls.Add(connection, 0, 1);
            var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, Size = new Size(950, 400), SplitterDistance = 290 };
            split.Panel1.Controls.Add(devices);
            var tabs = new TabControl { Dock = DockStyle.Fill };
            split.Panel2.Controls.Add(tabs);
            root.Controls.Add(split, 0, 2);
            root.Controls.Add(log, 0, 3);

            products.Text = "1;1001;Test apple;100000;Weight";
            var productBar = Bar();
            AddButton(productBar, "ارسال کالا (بدون پاکسازی)", () => RequireDevice().SendPluSetToDevice(ParseProducts(), false));
            AddButton(productBar, "جایگزینی کامل کالا", () => Confirm("تمام کالاهای قبلی ممکن است حذف شوند.", () => RequireDevice().SendPluSetToDevice(ParseProducts(), true)));
            AddButton(productBar, "به‌روزرسانی با بارکد", () => RequireDevice().SendPluUpdatesByBarcodeToDevice(ParseProducts()));
            AddButton(productBar, "دریافت کالا", () => RequireDevice().RequestPluSetFromDevice());
            AddEditor(tabs, "کالا", "ID;Barcode;Name;Price;Weight|Quantity — هر کالا یک خط، قیمت در واحد مورد توافق ترازو", products, productBar);

            keys.Text = string.Join(Environment.NewLine, Enumerable.Range(1, 140).Select(i => i + ";" + (i == 1 ? "1" : "0")));
            var keyBar = Bar();
            AddButton(keyBar, "دریافت کلید T-PLUS", () => RequireDevice().RequestHotkeyMappingsFromDevice());
            AddButton(keyBar, "ارسال ۱۴۰ کلید T-PLUS", () => Confirm("کلیدهای دارای PLU صفر پاک می‌شوند.", () => {
                var mappings = ParseKeys();
                HotkeyMapping.ValidateFull(mappings);
                RequireDevice().SendHotkeyMappingsToDevice(mappings);
            }));
            AddEditor(tabs, "کلید سریع T-PLUS", "KeyNumber;PluNumber — مقدار صفر یعنی بدون تخصیص. برای PLUS قدیمی از قرارداد مدل استفاده شود.", keys, keyBar);

            var config = Bar();
            AddLabel(config, "نام غرفه"); config.Controls.Add(booth);
            AddButton(config, "ارسال نام غرفه", () => RequireDevice().SendParametersToDevice(new List<Parameter> { new Parameter(ParameterType.BoothName, booth.Text) }));
            AddButton(config, "دریافت تنظیمات", () => RequireDevice().RequestParametersFromDevice());
            AddButton(config, "تنظیم تاریخ و ساعت", () => RequireDevice().SetDeviceDateTime(DateTime.Now));
            AddLabel(config, "پیام"); config.Controls.Add(message);
            AddButton(config, "نمایش پیام", () => RequireDevice().ShowManualDeviceMessage(message.Text, "SADR", 5, true, false));
            AddButton(config, "ریست شماره فاکتور", () => Confirm("ریست شماره فاکتور ممکن است باعث تعارض شناسه فروش شود. فقط روی ترازوی آزمایشگاهی.", () => RequireDevice().ResetDeviceInvoiceNumber()));
            user.DataSource = Enum.GetValues(typeof(UserType));
            AddLabel(config, "کاربر"); config.Controls.Add(user);
            AddLabel(config, "نام"); config.Controls.Add(username);
            AddButton(config, "تغییر نام کاربر", () => RequireDevice().SetDeviceUserName((UserType)user.SelectedItem, username.Text));
            AddLabel(config, "رمز قبلی"); config.Controls.Add(oldPassword);
            AddLabel(config, "رمز جدید"); config.Controls.Add(newPassword);
            AddButton(config, "تغییر رمز", () => Confirm("رمز کاربر ترازو تغییر خواهد کرد.", () => {
                try { RequireDevice().ChangeDeviceUserPassword(oldPassword.Text, newPassword.Text, (UserType)user.SelectedItem); }
                finally { oldPassword.Clear(); newPassword.Clear(); }
            }));
            var settings = new TabPage("تنظیمات و کاربران");
            config.Dock = DockStyle.Fill; settings.Controls.Add(config); tabs.TabPages.Add(settings);
            var sales = new TabPage("فروش — غیرفعال");
            sales.Controls.Add(new Label { Dock = DockStyle.Fill, Text = "تا زمان ارائه API پذیرش فاکتور کامل، این نمونه عمداً ACK فروش ارسال نمی‌کند. فقط مشاهده اولین بسته در لاگ ثبت می‌شود.", Padding = new Padding(12) });
            tabs.TabPages.Add(sales);

            refresh.Tick += (s, e) => RefreshDevices();
            refresh.Start();
            FormClosing += (s, e) => { closing = true; refresh.Stop(); try { StopServer(); } catch { /* Closing cannot acknowledge sales. */ } };
        }

        private static FlowLayoutPanel Bar() => new FlowLayoutPanel { AutoSize = true, WrapContents = true, Dock = DockStyle.Fill, Padding = new Padding(3) };
        private static void AddLabel(FlowLayoutPanel bar, string text) => bar.Controls.Add(new Label { Text = text, AutoSize = true, Margin = new Padding(4, 8, 4, 3) });
        private void AddButton(FlowLayoutPanel bar, string caption, Action action)
        {
            var button = new Button { Text = caption, AutoSize = true };
            button.Click += (s, e) => {
                try { action(); }
                catch (Exception ex) { WriteLog("ERROR: " + ex.Message); }
            };
            bar.Controls.Add(button);
        }

        private static void AddEditor(TabControl tabs, string title, string hint, TextBox editor, FlowLayoutPanel bar)
        {
            var page = new TabPage(title);
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.Controls.Add(new Label { AutoSize = true, Text = hint, Padding = new Padding(4) }, 0, 0);
            layout.Controls.Add(editor, 0, 1);
            layout.Controls.Add(bar, 0, 2);
            page.Controls.Add(layout); tabs.TabPages.Add(page);
        }

        private void Confirm(string text, Action action)
        {
            if (MessageBox.Show(this, text, "تأیید عملیات", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
                action();
        }

        private void StartServer()
        {
            if (server != null) return;
            var candidate = new SibeSadr_Server { Port = (int)port.Value };
            candidate.DeviceConnected += d => WriteLog("Connected/authenticated: " + Describe(d));
            candidate.DeviceDisconnected += d => WriteLog("Disconnected: " + Describe(d));
            candidate.CommandError += (d, e) => WriteLog("Command error [" + Describe(d) + "]: " + e.Message);
            candidate.PlusTransferCompleted += (d, r) => WriteLog("Transfer [" + Describe(d) + "] " + r.OperationName + " / " + r.OperationId + " success=" + r.IsSuccessful + " retries=" + r.RetryCount + " duration=" + r.Duration);
            candidate.TransferProgress += (d, c, value) => WriteLog("Progress [" + Describe(d) + "] " + c + ": " + value);
            candidate.PluSetReceived += (d, value) => WriteLog("PLU data received [" + Describe(d) + "]; records=" + (d.PLU_SET == null ? 0 : d.PLU_SET.Count));
            candidate.PluSetWriteConfirmed += d => WriteLog("PLU write confirmed: " + Describe(d));
            candidate.PluUpdateConfirmed += d => WriteLog("PLU update confirmed: " + Describe(d));
            candidate.HotkeyMappingsReceived += (d, mappings) => WriteLog("Hotkey read [" + Describe(d) + "]: " + mappings.Count);
            candidate.HotkeyMappingsWriteConfirmed += d => WriteLog("Hotkey write confirmed: " + Describe(d));
            candidate.ParametersReceived += (d, value) => WriteLog("Parameters received: " + Describe(d));
            candidate.ParametersWriteConfirmed += d => WriteLog("Parameters write confirmed: " + Describe(d));
            candidate.ManualDeviceMessageConfirmed += d => WriteLog("Message confirmed: " + Describe(d));
            candidate.ManualDeviceMessageRejected += d => WriteLog("Message rejected: " + Describe(d));
            candidate.UserNameWriteConfirmed += d => WriteLog("Username write confirmed: " + Describe(d));
            candidate.UserPasswordChanged += (d, value) => WriteLog("Password change response: " + Describe(d));
            candidate.SaleRecordsReceived += (d, records) => {
                // Never acknowledge unpersisted sales. This is not a production acceptance handler.
                if (System.Threading.Interlocked.Exchange(ref salesNotified, 1) == 0)
                    WriteLog("SALE NOT ACKNOWLEDGED: preview mode, records in first packet=" + (records == null ? 0 : records.Count));
                return string.Empty;
            };
            try {
                candidate.Open();
                server = candidate;
                port.Enabled = false;
                WriteLog("Server started on port " + port.Value + " / engine " + server.Version);
            }
            catch { candidate.Dispose(); throw; }
        }

        private void StopServer()
        {
            var current = server;
            server = null;
            try { if (current != null) current.Dispose(); }
            finally {
                devices.Items.Clear(); port.Enabled = true;
                System.Threading.Interlocked.Exchange(ref salesNotified, 0);
                if (!closing) WriteLog("Server stopped.");
            }
        }

        private void RequestConnection()
        {
            if (server == null) throw new InvalidOperationException("ابتدا سرور را باز کنید.");
            IPAddress address;
            if (!IPAddress.TryParse(ip.Text.Trim(), out address)) throw new ArgumentException("IP نامعتبر است.");
            // The scale must first establish its TCP transport to the listener.
            var requested = server.Connect(address, (int)port.Value);
            WriteLog(requested == null ? "No incoming transport for this IP yet." : "Connection requested; wait for authentication event.");
        }

        private void RefreshDevices()
        {
            if (server == null) return;
            var selected = devices.SelectedItem as DeviceRow;
            var snapshot = server.Connected_Devices;
            if (devices.Items.Count == snapshot.Count &&
                devices.Items.Cast<DeviceRow>().Select(x => x.Device).SequenceEqual(snapshot)) return;
            devices.BeginUpdate();
            try {
                devices.Items.Clear();
                foreach (var d in snapshot) devices.Items.Add(new DeviceRow(d));
                if (selected != null)
                    for (int i = 0; i < devices.Items.Count; i++)
                        if (ReferenceEquals(((DeviceRow)devices.Items[i]).Device, selected.Device)) devices.SelectedIndex = i;
                if (devices.SelectedIndex < 0 && devices.Items.Count > 0) devices.SelectedIndex = 0;
            }
            finally { devices.EndUpdate(); }
        }

        private SibeSadr_Device RequireDevice()
        {
            var row = devices.SelectedItem as DeviceRow;
            if (server == null || row == null || !server.Connected_Devices.Contains(row.Device) || !row.Device.isAuthenticated)
                throw new InvalidOperationException("ترازوی احراز هویت شده را انتخاب کنید.");
            return row.Device;
        }

        private List<PLU> ParseProducts()
        {
            var list = new List<PLU>();
            foreach (string line in products.Lines.Where(x => !string.IsNullOrWhiteSpace(x))) {
                var p = line.Split(';');
                PLUType kind;
                if (p.Length != 5 || !Enum.TryParse(p[4].Trim(), true, out kind) || !Enum.IsDefined(typeof(PLUType), kind))
                    throw new FormatException("فرمت کالا نامعتبر است: " + line);
                list.Add(new PLU { ID = UInt(p[0]), Barcode = p[1].Trim(), Name = p[2], Price = UInt(p[3]), Plu_Type = kind });
            }
            if (list.Count == 0 || list.Any(x => x.ID == 0 || string.IsNullOrWhiteSpace(x.Barcode) || string.IsNullOrWhiteSpace(x.Name)) ||
                list.Select(x => x.ID).Distinct().Count() != list.Count || list.Select(x => x.Barcode).Distinct().Count() != list.Count)
                throw new ArgumentException("کالا باید شناسه و بارکد یکتا و نام معتبر داشته باشد.");
            return list;
        }

        private List<HotkeyMapping> ParseKeys()
        {
            return keys.Lines.Where(x => !string.IsNullOrWhiteSpace(x)).Select(line => {
                var parts = line.Split(';');
                if (parts.Length != 2) throw new FormatException("فرمت کلید نامعتبر است.");
                return new HotkeyMapping { KeyNumber = UInt(parts[0]), PluNumber = UInt(parts[1]) };
            }).ToList();
        }

        private static uint UInt(string value) => uint.Parse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture);
        private static string Describe(SibeSadr_Device d) => d == null ? "-" : d.ID + " | " + d.Name + " | " + d.ClientIP;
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
        }

        private sealed class DeviceRow
        {
            public SibeSadr_Device Device { get; }
            public DeviceRow(SibeSadr_Device device) { Device = device; }
            public override string ToString() => Describe(Device);
        }
    }
}
