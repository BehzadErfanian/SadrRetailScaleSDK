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

        public TesterForm()
        {
            InitializeComponent();
        }

        private void TesterForm_Load(object sender, EventArgs e)
        {
            user.DataSource = Enum.GetValues(typeof(UserType));
            LoadSampleProducts();
            LoadSampleKeys();
            salesMode.SelectedIndex = 0;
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
        private void devices_SelectedIndexChanged(object sender, EventArgs e) => UpdateConnectionState();

        private void LoadSampleProducts()
        {
            products.Rows.Clear();
            foreach (var product in SampleProducts.Create())
                products.Rows.Add(product.ID, product.Barcode, product.Name, product.Price,
                    product.Plu_Type == PLUType.Weight ? "وزنی" : "تعدادی");
        }

        // Exercise the exact editable grid -> public PLU mapping without sending anything.
        internal void VerifySampleGrid()
        {
            LoadSampleProducts();
            var expected = SampleProducts.Create();
            var actual = ParseProducts();
            if (actual.Count != expected.Count ||
                actual.Where((item, i) => item.ID != expected[i].ID ||
                    item.Barcode != expected[i].Barcode || item.VirtualCode != expected[i].VirtualCode ||
                    item.Name != expected[i].Name || item.Price != expected[i].Price ||
                    item.Plu_Type != expected[i].Plu_Type).Any())
                throw new InvalidOperationException("Sample product grid mapping failed.");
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
            var row = devices.SelectedItem as DeviceRow;
            bool connected = running && row != null && row.Device.isAuthenticated;
            bool tplus = connected && string.Equals(row.Device.ProtocolProfile.Model, "T-PLUS", StringComparison.OrdinalIgnoreCase);
            startButton.Enabled = !running;
            stopButton.Enabled = running;
            port.Enabled = salesMode.Enabled = !running;
            connectButton.Enabled = running;
            disconnectButton.Enabled = connected;
            sendProductsButton.Enabled = replaceProductsButton.Enabled = updateProductsButton.Enabled = readProductsButton.Enabled = connected;
            readKeysButton.Enabled = sendKeysButton.Enabled = tplus;
            boothButton.Enabled = readParametersButton.Enabled = timeButton.Enabled = messageButton.Enabled = resetButton.Enabled = usernameButton.Enabled = passwordButton.Enabled = connected;
            serverStatus.Text = running ? "سرور فعال | ترازو: " + devices.Items.Count : "سرور متوقف";
            serverStatus.ForeColor = running ? Color.FromArgb(21, 118, 78) : Color.FromArgb(100, 116, 139);
        }

        private void startButton_Click(object sender, EventArgs e) => Run(StartServer);
        private void stopButton_Click(object sender, EventArgs e) => Run(StopServer);
        private void connectButton_Click(object sender, EventArgs e) => Run(RequestConnection);
        private void disconnectButton_Click(object sender, EventArgs e) => Run(() => RequireDevice().SoftDisconnect());
        private void sendProductsButton_Click(object sender, EventArgs e) => Run(() => RequireDevice().SendPluSetToDevice(ParseProducts(), false));
        private void replaceProductsButton_Click(object sender, EventArgs e) => Run(() => Confirm("تمام کالاهای قبلی ممکن است حذف شوند.", () => RequireDevice().SendPluSetToDevice(ParseProducts(), true)));
        private void updateProductsButton_Click(object sender, EventArgs e) => Run(() => RequireDevice().SendPluUpdatesByBarcodeToDevice(ParseProducts()));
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
        private void boothButton_Click(object sender, EventArgs e) => Run(() => RequireDevice().SendParametersToDevice(new List<Parameter> { new Parameter(ParameterType.BoothName, booth.Text) }));
        private void readParametersButton_Click(object sender, EventArgs e) => Run(() => RequireDevice().RequestParametersFromDevice());
        private void timeButton_Click(object sender, EventArgs e) => Run(() => RequireDevice().SetDeviceDateTime(DateTime.Now));
        private void messageButton_Click(object sender, EventArgs e) => Run(() => RequireDevice().ShowManualDeviceMessage(message.Text, "SADR", 5, true, beep.Checked));
        private void resetButton_Click(object sender, EventArgs e) => Run(() => Confirm("ریست شماره فاکتور ممکن است باعث تعارض شناسه فروش شود. فقط روی ترازوی آزمایشگاهی.", () => RequireDevice().ResetDeviceInvoiceNumber()));
        private void usernameButton_Click(object sender, EventArgs e) => Run(() => RequireDevice().SetDeviceUserName((UserType)user.SelectedItem, username.Text));
        private void passwordButton_Click(object sender, EventArgs e) => Run(() => Confirm("رمز کاربر ترازو تغییر خواهد کرد.", () =>
        {
            try { RequireDevice().ChangeDeviceUserPassword(oldPassword.Text, newPassword.Text, (UserType)user.SelectedItem); }
            finally { oldPassword.Clear(); newPassword.Clear(); }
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
            var candidate = new SibeSadr_Server { Port = (int)port.Value };
            candidate.DeviceConnected += d => WriteLog("Connected/authenticated: " + Describe(d));
            candidate.DeviceDisconnected += d => WriteLog("Disconnected: " + Describe(d));
            candidate.CommandError += (d, e) => WriteLog("Command error [" + Describe(d) + "]: " + e.Message);
            candidate.PlusTransferCompleted += (d, r) => WriteLog("Transfer [" + Describe(d) + "] " + r.OperationName + " / " + r.OperationId + " success=" + r.IsSuccessful + " retries=" + r.RetryCount + " duration=" + r.Duration);
            candidate.TransferProgress += (d, c, value) => WriteLog("Progress [" + Describe(d) + "] " + c + ": " + value);
            candidate.PluSetReceived += (d, value) =>
            {
                var data = d.PLU_SET == null ? new string[0] : d.PLU_SET.Select(x => string.Join(";", new[] {
                    x.ID.ToString(CultureInfo.InvariantCulture), x.Barcode, x.Name, x.Price.ToString(CultureInfo.InvariantCulture), x.Plu_Type.ToString(),
                    x.VirtualCode, x.DiscountPercent.ToString(CultureInfo.InvariantCulture), x.TaxPercent.ToString(CultureInfo.InvariantCulture)
                })).ToArray();
                ShowReadback(d, "PLU — ID;Barcode;Name;Price;Type;VirtualCode;Discount;Tax", data);
            };
            candidate.PluSetWriteConfirmed += d => WriteLog("PLU write confirmed: " + Describe(d));
            candidate.PluUpdateConfirmed += d => WriteLog("PLU update confirmed: " + Describe(d));
            candidate.HotkeyMappingsReceived += (d, mappings) => ShowReadback(d, "Hotkeys — KeyNumber;PluNumber",
                mappings.Select(x => x.KeyNumber + ";" + x.PluNumber).ToArray());
            candidate.HotkeyMappingsWriteConfirmed += d => WriteLog("Hotkey write confirmed: " + Describe(d));
            candidate.ParametersReceived += (d, value) =>
            {
                // Do not display or export authentication values. Show parameter identifiers;
                // the sample demonstrates accessing readback on the device instance.
                var data = d.Parameteres == null ? new string[0] : d.Parameteres.Select(x =>
                    ((int)x.Key).ToString(CultureInfo.InvariantCulture) + " | " + x.Key).ToArray();
                ShowReadback(d, "Parameters — number and key (values hidden)", data);
            };
            candidate.ParametersWriteConfirmed += d => WriteLog("Parameters write confirmed: " + Describe(d));
            candidate.ManualDeviceMessageConfirmed += d => WriteLog("Message confirmed: " + Describe(d));
            candidate.ManualDeviceMessageRejected += d => WriteLog("Message rejected: " + Describe(d));
            candidate.UserNameWriteConfirmed += d => WriteLog("Username write confirmed: " + Describe(d));
            candidate.UserPasswordChanged += (d, value) => WriteLog("Password change response: " + Describe(d));
            candidate.SalesMode = salesMode.SelectedIndex == 1 ? SalesReceiveMode.NoAck : SalesReceiveMode.AutomaticAck;
            candidate.CompleteInvoiceReceived += OnCompleteInvoiceReceived;
            try {
                candidate.Open();
                server = candidate;
                port.Enabled = false;
                salesMode.Enabled = false;
                UpdateConnectionState();
                WriteLog("سرور فعال شد | پورت " + port.Value + " | DLL " + server.Version);
            }
            catch { candidate.Dispose(); server = null; port.Enabled = salesMode.Enabled = true; throw; }
        }

        private void StopServer()
        {
            var current = server;
            server = null;
            try { if (current != null) current.Dispose(); }
            finally {
                devices.Items.Clear(); port.Enabled = true;
                salesMode.Enabled = true;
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
                devices.Items.Cast<DeviceRow>().Select(x => x.Device).SequenceEqual(snapshot)) { UpdateConnectionState(); return; }
            devices.BeginUpdate();
            try {
                devices.Items.Clear();
                foreach (var d in snapshot) devices.Items.Add(new DeviceRow(d));
                if (selected != null)
                    for (int i = 0; i < devices.Items.Count; i++)
                        if (ReferenceEquals(((DeviceRow)devices.Items[i]).Device, selected.Device)) devices.SelectedIndex = i;
                if (devices.SelectedIndex < 0 && devices.Items.Count > 0) devices.SelectedIndex = 0;
            }
            finally { devices.EndUpdate(); UpdateConnectionState(); }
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
                list.Add(new PLU {
                    ID = UInt(CellText(row, 0)), Barcode = barcode, VirtualCode = barcode,
                    Name = name, Price = UInt(CellText(row, 3)),
                    Plu_Type = type == "وزنی" ? PLUType.Weight : PLUType.Quantity
                });
            }
            if (list.Count == 0 || list.Any(x => x.ID == 0 || string.IsNullOrWhiteSpace(x.Barcode) || string.IsNullOrWhiteSpace(x.Name)) ||
                list.Select(x => x.ID).Distinct().Count() != list.Count || list.Select(x => x.Barcode).Distinct().Count() != list.Count)
                throw new ArgumentException("کالا باید شناسه و بارکد یکتا و نام معتبر داشته باشد.");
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
            public DeviceRow(SibeSadr_Device device) { Device = device; }
            public override string ToString() => Describe(Device);
        }
    }
}
