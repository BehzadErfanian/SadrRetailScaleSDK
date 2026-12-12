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
            if (string.IsNullOrEmpty(keys.Text))
                keys.Text = string.Join(Environment.NewLine, Enumerable.Range(1, 140).Select(i => i + ";" + (i == 1 ? "1" : "0")));
            salesMode.SelectedIndex = 0;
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
            catch (Exception ex) { WriteLog("ERROR: " + ex.Message); }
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
                WriteLog("Server started on port " + port.Value + " / engine " + server.Version);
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
                if (!closing) WriteLog("Server stopped.");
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
                    readback.Text = title + Environment.NewLine + source + Environment.NewLine +
                        string.Join(Environment.NewLine, data);
                    WriteLog("Readback [" + source + "]: " + data.Length);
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
                    bool select = pendingSales.Items.Count == 0;
                    if (pendingSales.Items.Count >= MaximumDisplayedSales) pendingSales.Items.RemoveAt(0);
                    pendingSales.Items.Add(row);
                    if (select) pendingSales.SelectedIndex = 0;
                    WriteLog("Invoice event: " + row);
                }));
            }
            catch (InvalidOperationException) { }
        }

        private void clearSalesButton_Click(object sender, EventArgs e)
        {
            pendingSales.Items.Clear();
            saleDetails.Clear();
        }

        private void pendingSales_SelectedIndexChanged(object sender, EventArgs e)
        {
            var row = pendingSales.SelectedItem as SaleRow;
            if (row == null) { saleDetails.Clear(); return; }
            var invoice = row.Invoice;
            var text = new System.Text.StringBuilder();
            text.AppendLine("Device: " + row.DeviceId + " | Barcode: " + invoice.Factor_Barcode);
            text.AppendLine("Receipt number: " + invoice.Factor_Number + " | Type: " + invoice.InvoiceType);
            text.AppendLine("Model: " + invoice.ScaleModel + " | Date: " + invoice.Date + " | Seller: " + invoice.SellerName);
            text.AppendLine("Total: " + invoice.TotalPrice + " | Items: " + invoice.Records.Count + " | Weight: " + invoice.TotalWeight + " | Manual discount: " + invoice.ManualDiscount);
            text.AppendLine("PLU | Name | Weight | Quantity | UnitPrice | Total | Tax | Discount | Barcode | ItemCode");
            foreach (var item in invoice.Records)
                text.AppendLine(item.PLU_ID + " | " + item.Name + " | " + item.Weight + " | " + item.Quantity + " | " + item.UnitPrice + " | " + item.TotalPrice + " | " + item.Tax + " | " + item.ItemDiscount + " | " + item.Barcode + " | " + item.ItemCode);
            saleDetails.Text = text.ToString();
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
                list.Add(new PLU { ID = UInt(p[0]), Barcode = p[1].Trim(), VirtualCode = p[1].Trim(), Name = p[2], Price = UInt(p[3]), Plu_Type = kind });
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
        }

        private sealed class DeviceRow
        {
            public SibeSadr_Device Device { get; }
            public DeviceRow(SibeSadr_Device device) { Device = device; }
            public override string ToString() => Describe(Device);
        }
    }
}
