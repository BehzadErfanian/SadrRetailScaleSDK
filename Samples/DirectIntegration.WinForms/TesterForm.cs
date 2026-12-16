using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SadrScaleSDK;

namespace SadrRetailScaleSDK.Direct
{
    // Consumer application: only the public Developer Edition API is referenced.
    public partial class TesterForm : Form
    {
        private SadrScaleManager server;
        private volatile bool closing;
        private bool stopping, refreshingDevices, renderingSales, selectingTargets, batchRunning;
        private string settingsSession, userSession;
        private IPAddress settingsAddress, userAddress;
        private DeviceUser userSnapshot;
        private const int MaximumDisplayedSales = 2000, MaximumPendingSales = 4096;
        private readonly object inbox = new object();
        private readonly Queue<SaleRow> saleInbox = new Queue<SaleRow>();
        private readonly Queue<ScaleConnectionStatus> stateInbox = new Queue<ScaleConnectionStatus>();
        private readonly Dictionary<IPAddress, CancellationTokenSource> connecting = new Dictionary<IPAddress, CancellationTokenSource>();
        private long displayDrops, stateDisplayDrops, lastSdkDrops, lastSdkStateDrops, lastFailures, lastDisplayDrops, lastStateDisplayDrops;
        private int generation;
        private Button retryButton, cancelButton, duplicateButton;
        private CheckBox autoConnect, pauseSalesView, telemetryEnabled;
        private ComboBox salesScaleFilter;
        private readonly List<SaleRow> recentSales = new List<SaleRow>();
        private readonly List<SaleRow> visibleSales = new List<SaleRow>();
        // Sample consumer storage, deliberately independent of the SDK and
        // the 2,000 visible rows. Real applications use their own database.
        private const int MaximumRememberedSales = 50000, MaximumUnmatchedReturns = 8192;
        private readonly Dictionary<string, SaleRow> salesByFid = new Dictionary<string, SaleRow>(StringComparer.OrdinalIgnoreCase);
        private readonly Queue<string> rememberedSaleOrder = new Queue<string>();
        private readonly Dictionary<string, HashSet<uint>> unmatchedReturns = new Dictionary<string, HashSet<uint>>(StringComparer.OrdinalIgnoreCase);
        private int unmatchedLineCount;
        private long unresolvedReturnErrors;
        private int shownSaleRevision = -1;
        private readonly HashSet<string> seenSaleAddresses = new HashSet<string>(StringComparer.Ordinal);
        private const string AllSalesAddresses = "همه ترازوها";
        private SaleRow shownSale;
        private long receivedSales, rateBaselineCount;
        private long rateBaselineTicks = System.Diagnostics.Stopwatch.GetTimestamp();
        private double salesPerSecond;
        private bool salesViewDirty;
        private bool syncingConnectionAddress, connectionAddressEdited;

        public TesterForm()
        {
            InitializeComponent();
            ConfigureSalesView();
            autoConnect = new CheckBox { Text = "اتصال خودکار ترازو", Checked = true, AutoSize = true, Margin = new Padding(4, 12, 4, 3) };
            connection.Controls.Add(autoConnect);
            connection.Controls.SetChildIndex(autoConnect, connection.Controls.IndexOf(startButton));
            apiTips.SetToolTip(autoConnect, "AutoConnectEnabled — پذیرش خودکار اتصال ورودی؛ قبل از Open تنظیم شود.");
            telemetryEnabled = new CheckBox { Text = "پایش عملکرد", Checked = true, AutoSize = true, Margin = new Padding(4, 12, 4, 3) };
            connection.Controls.Add(telemetryEnabled);
            connection.Controls.SetChildIndex(telemetryEnabled, connection.Controls.IndexOf(startButton));
            apiTips.SetToolTip(telemetryEnabled, "TelemetryEnabled — ثبت غیرفعال کیفیت ارتباط و زمان عملیات، بدون ارسال فرمان اضافی؛ خروجی CSV در Logs/Telemetry.");
            retryButton = AddAction("تلاش مجدد", async () => await RequestConnection(true));
            cancelButton = AddAction("لغو اتصال اولیه", () => { CancelInitial(); return Task.CompletedTask; });
            duplicateButton = AddAction("تست دو درخواست هم‌زمان (خواندن کالا)", TestDuplicate);
            ip.TextChanged += (s, e) =>
            {
                if (syncingConnectionAddress) return;
                connectionAddressEdited = true;
                UpdateConnectionState();
            };
            // Clicking even the already-current cell restores the selected IP.
            devices.CellClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && !refreshingDevices) SyncConnectionAddressFromRow();
            };
            apiTips.SetToolTip(ip, "با انتخاب ردیف، IP مقصد اتصال تغییر می‌کند؛ برای اتصال، تلاش مجدد، لغو یا قطع ارتباط می‌توانید IP را دستی عوض کنید.");
            apiTips.SetToolTip(disconnectButton, "Disconnect(IPAddress) — مقصد همان IP نمایش‌داده‌شده در کادر اتصال است.");
            apiTips.SetToolTip(retryButton, "ReconnectAsync — مقصد همان IP کادر اتصال است.");
            apiTips.SetToolTip(cancelButton, "لغو فقط درخواست اولیه دستی در حال انتظار برای IP کادر اتصال.");
        }

        private Button AddAction(string title, Func<Task> action)
        {
            var b = new Button { Text = title, AutoSize = true, MinimumSize = new Size(94, 34), Margin = new Padding(4) };
            b.Click += async (s, e) => await RunAsync(action);
            deviceActions.Controls.Add(b);
            return b;
        }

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
            LoadSampleProducts(); LoadSampleKeys();
            salesMode.SelectedIndex = 0;
            connectionMode.SelectedIndex = 1;
            refresh.Interval = 250;
            UpdateConnectionState();
            refresh.Start();
        }

        private void TesterForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            closing = true; refresh.Stop();
            try { StopServer(); } catch (Exception ex) { System.Diagnostics.Trace.WriteLine(ex); }
        }

        private void Run(Action action)
        {
            try { action(); } catch (Exception ex) { WriteLog("خطا: " + ex.Message); }
        }
        private async Task RunAsync(Func<Task> action)
        {
            try { await action(); } catch (Exception ex) { WriteLog("خطا: " + ex.Message); }
            finally { if (!closing) UpdateConnectionState(); }
        }

        private void sampleProductsButton_Click(object sender, EventArgs e) => LoadSampleProducts();
        private void sampleKeysButton_Click(object sender, EventArgs e) => LoadSampleKeys();
        private void devices_CurrentCellChanged(object sender, EventArgs e)
        {
            if (refreshingDevices || retryButton == null) return;
            SyncConnectionAddressFromRow();
            InvalidateSnapshots(); UpdateConnectionState();
        }

        private void SyncConnectionAddressFromRow()
        {
            var row = SelectedDeviceRow;
            if (row == null || row.Address == null) return;
            syncingConnectionAddress = true;
            try
            {
                ip.Text = row.Address.ToString();
                connectionAddressEdited = false;
            }
            finally { syncingConnectionAddress = false; }
            UpdateConnectionState();
        }

        private void SelectConnectionRow(IPAddress address)
        {
            foreach (DataGridViewRow grid in devices.Rows)
            {
                var item = grid.Tag as DeviceRow;
                if (item == null || !Equals(item.Address, address)) continue;
                if (devices.CurrentRow != grid) devices.CurrentCell = grid.Cells[0];
                SyncConnectionAddressFromRow();
                break;
            }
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
        internal void VerifyConnectionTargetSelection()
        {
            if (BoardVersion("T-PLUS", "TPLUS510V16") != "510" ||
                BoardVersion("T-PLUS", "TPLUS520V12") != "520" ||
                BoardVersion("PLUS", "TPLUS510V16") != "—" ||
                BoardVersion("T-PLUS", "unknown") != "—" ||
                BoardVersion("T-PLUS", null) != "—")
                throw new InvalidOperationException("Authenticated firmware board display mismatch.");
            var original = ip.Text;
            var first = IPAddress.Parse("192.0.2.10");
            var second = IPAddress.Parse("192.0.2.11");
            var manual = IPAddress.Parse("192.0.2.12");
            refreshingDevices = true;
            try
            {
                int a = devices.Rows.Add();
                devices.Rows[a].Tag = new DeviceRow { Address = first };
                int b = devices.Rows.Add();
                devices.Rows[b].Tag = new DeviceRow { Address = second };
            }
            finally { refreshingDevices = false; }
            SelectConnectionRow(first);
            if (!Equals(EnteredAddress(), first)) throw new InvalidOperationException("First row did not set connection target.");
            devices.CurrentCell = devices.Rows[1].Cells[0];
            if (!Equals(EnteredAddress(), second)) throw new InvalidOperationException("Selected row did not set connection target.");
            ip.Text = manual.ToString();
            UpdateConnectionState();
            if (!Equals(EnteredAddress(), manual)) throw new InvalidOperationException("Manual address was overwritten by refresh.");
            SyncConnectionAddressFromRow();
            if (!Equals(EnteredAddress(), second)) throw new InvalidOperationException("Reselecting the row did not restore its address.");
            refreshingDevices = true;
            try { devices.Rows.Clear(); }
            finally { refreshingDevices = false; }
            ip.Text = original;
            connectionAddressEdited = false;
        }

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
            if (mappings.Count != 6 || mappings.Any(m => m.KeyNumber > 6 || m.PluNumber != m.KeyNumber))
                throw new InvalidOperationException("Incremental sample hotkey mapping failed.");
            keys.Rows[6].Cells[1].Value = "0";
            mappings = ParseKeys();
            if (mappings.Count != 7 || !mappings.Any(m => m.KeyNumber == 7 && m.PluNumber == 0))
                throw new InvalidOperationException("Explicit hotkey removal was not preserved.");
            for (int i = 0; i < 140; i++) keys.Rows[i].Cells[1].Value = "0";
            HotkeyMapping.ValidateFull(ParseKeys());
            LoadSampleKeys();
        }

        private void LoadSampleKeys()
        {
            keys.Rows.Clear();
            // Blank means omit from this write, not clear an existing assignment.
            for (int i = 1; i <= 140; i++)
                keys.Rows.Add(i, i <= 6 ? i.ToString(CultureInfo.InvariantCulture) : string.Empty);
        }


        private DeviceRow SelectedDeviceRow => devices.CurrentRow == null ? null : devices.CurrentRow.Tag as DeviceRow;
        private bool IsCurrent(IPAddress address, string session)
        {
            var row = SelectedDeviceRow;
            if (server == null || address == null || row == null || !Equals(row.Address, address)) return false;
            var current = server.GetConnectionState(address);
            return current.IsConnected && current.SessionId == session;
        }

        private void InvalidateSnapshots()
        {
            if (settingsAddress != null && !IsCurrent(settingsAddress, settingsSession))
            {
                settingsAddress = null; settingsSession = null; parameterGrid.Rows.Clear();
                parameterHint.Text = "ابتدا تنظیمات نشست جاری را دریافت کنید.";
            }
            if (userAddress != null && !IsCurrent(userAddress, userSession)) ClearUserSnapshot();
        }

        private void UpdateConnectionState()
        {
            if (closing) return;
            bool running = server != null && !stopping;
            var row = SelectedDeviceRow;
            bool connected = running && row != null && row.Status != null && row.Status.IsConnected;
            bool tplus = connected && string.Equals(row.Status.Model, "T-PLUS", StringComparison.OrdinalIgnoreCase);
            startButton.Enabled = !running && !stopping; stopButton.Enabled = running;
            port.Enabled = salesMode.Enabled = connectionMode.Enabled = autoConnect.Enabled = telemetryEnabled.Enabled = !running && !stopping;
            IPAddress targetAddress;
            bool validTarget = TryEnteredAddress(out targetAddress);
            var targetState = running && validTarget ? server.GetConnectionState(targetAddress) : null;
            bool pendingInitial = running && validTarget && connecting.ContainsKey(targetAddress);
            // Keep Connect callable for repeated-request testing. Retry is only
            // meaningful while not connected; cancellation is for owned initial attempts.
            connectButton.Enabled = running && validTarget;
            retryButton.Enabled = running && validTarget && targetState?.IsConnected != true;
            cancelButton.Enabled = pendingInitial && targetState?.IsConnected != true;
            disconnectButton.Enabled = running && validTarget && (pendingInitial ||
                (targetState != null && targetState.State != ScaleConnectionState.NotConnected));
            duplicateButton.Enabled = running && row != null && !batchRunning && !selectingTargets;
            bool hasOnline = running && devices.Rows.Cast<DataGridViewRow>().Any(x => ((DeviceRow)x.Tag)?.Status?.IsConnected == true);
            bool hasTplus = running && devices.Rows.Cast<DataGridViewRow>().Any(x =>
                ((DeviceRow)x.Tag)?.Status?.IsConnected == true &&
                string.Equals(((DeviceRow)x.Tag).Status.Model, "T-PLUS", StringComparison.OrdinalIgnoreCase));
            bool canSend = !batchRunning && !selectingTargets;
            sendProductsButton.Enabled = replaceProductsButton.Enabled = hasOnline && canSend;
            sendKeysButton.Enabled = sendProductsAndKeysButton.Enabled = hasTplus && canSend;
            readProductsButton.Enabled = connected && canSend;
            readKeysButton.Enabled = tplus && canSend;
            readDeviceInfoButton.Enabled = readParametersButton.Enabled = connected && canSend;
            sendParametersButton.Enabled = connected && canSend && settingsAddress != null && IsCurrent(settingsAddress, settingsSession);
            timeButton.Enabled = messageButton.Enabled = lockButton.Enabled = unlockButton.Enabled = hasOnline && canSend;
            usernameButton.Enabled = passwordButton.Enabled = connected && canSend;
            readUserButton.Enabled = connected && canSend && user.SelectedItem is UserType;
            bool editable = connected && canSend && userSnapshot != null && IsCurrent(userAddress, userSession) &&
                user.SelectedItem is UserType && userSnapshot.UserID == (UserType)user.SelectedItem;
            writeUserButton.Enabled = userEnabled.Enabled = permUsers.Enabled = permSettings.Enabled =
                permPrinter.Enabled = permReports.Enabled = permMemory.Enabled = permNetwork.Enabled = editable;
            permPlu.Enabled = editable && !tplus; permPlu.Visible = !tplus;
            int online = devices.Rows.Cast<DataGridViewRow>().Count(x => ((DeviceRow)x.Tag)?.Status?.IsConnected == true);
            serverStatus.Text = stopping ? "در حال توقف" : running ? "SDK فعال | آنلاین: " + online : "SDK متوقف";
            activeDevice.Text = row == null ? "ترازوی جاری: انتخاب نشده" : "ترازوی جاری: " + row.Address + " | " + row.Status?.Model + " | " + row.Status?.State;
            activeDevice.ForeColor = connected ? Color.SeaGreen : Color.SlateGray;
            serverStatus.ForeColor = running ? Color.SeaGreen : Color.SlateGray;
            deviceDetails.Text = row == null ? "ترازوی مقصد را انتخاب کنید." :
                "IP: " + row.Address + " | ID: " + row.Status?.DeviceId + " | Session: " + row.Status?.SessionId +
                Environment.NewLine + "Model: " + row.Status?.Model + " | FW: " + row.Status?.FirmwareVersion +
                Environment.NewLine + "State: " + row.Status?.State + " | Reason: " + row.Status?.Reason +
                " | Reconnects: " + row.Status?.ReconnectCount + " | Serial: " + row.Serial;
        }

        private void StartServer()
        {
            if (server != null || stopping) return;
            var candidate = new SadrScaleManager {
                Port = (int)port.Value, NetworkProfile = connectionMode.SelectedIndex == 0 ? ScaleNetworkProfile.Standard : ScaleNetworkProfile.HighDensity,
                AutoConnectEnabled = autoConnect.Checked, TelemetryEnabled = telemetryEnabled.Checked, AutomaticSalesAck = salesMode.SelectedIndex == 0, ErrorLogEnabled = true, ErrorLogCompactMode = true
            };
            int epoch = Interlocked.Increment(ref generation);
            candidate.ConnectionStateChanged += state =>
            {
                lock (inbox)
                {
                    if (epoch != generation || closing) return;
                    if (stateInbox.Count >= 4096) { stateInbox.Dequeue(); stateDisplayDrops++; }
                    stateInbox.Enqueue(state);
                }
            };
            candidate.InvoiceReceived += (state, invoice) =>
            {
                lock (inbox)
                {
                    if (epoch != generation || closing) return;
                    receivedSales++;
                    if (saleInbox.Count >= MaximumPendingSales) { displayDrops++; return; }
                    saleInbox.Enqueue(new SaleRow(state?.DeviceId ?? "?", state?.Address?.ToString() ?? invoice.SourceIp ?? "?", invoice, state?.SessionId));
                }
            };
            try
            {
                candidate.Open(); server = candidate;
                lock (inbox) rateBaselineCount = receivedSales;
                rateBaselineTicks = System.Diagnostics.Stopwatch.GetTimestamp();
                salesPerSecond = 0;
                lastSdkDrops = lastSdkStateDrops = lastFailures = lastDisplayDrops = lastStateDisplayDrops = 0;
                WriteLog("SDK Open | " + candidate.Version + " | Port=" + candidate.Port + " | " + candidate.NetworkProfile + " | AutoConnect=" + candidate.AutoConnectEnabled + " | Telemetry=" + candidate.TelemetryEnabled + " | " + candidate.LogFolder);
                UpdateConnectionState();
            }
            catch { candidate.Dispose(); throw; }
        }

        private SadrScaleManager DetachServer()
        {
            Interlocked.Increment(ref generation);
            var current = server; server = null;
            foreach (var source in connecting.Values.ToArray()) source.Cancel();
            connecting.Clear();
            lock (inbox) { saleInbox.Clear(); stateInbox.Clear(); displayDrops = stateDisplayDrops = 0; }
            settingsAddress = null; settingsSession = null; ClearUserSnapshot(); parameterGrid.Rows.Clear();
            refreshingDevices = true;
            try { devices.Rows.Clear(); } finally { refreshingDevices = false; }
            return current;
        }
        private void StopServer() { var current = DetachServer(); if (current != null) current.Dispose(); }
        private void startButton_Click(object sender, EventArgs e) => Run(StartServer);
        private async void stopButton_Click(object sender, EventArgs e)
        {
            if (stopping) return;
            stopping = true;
            try
            {
                var current = DetachServer(); UpdateConnectionState();
                if (current != null) await Task.Run(() => { try { current.Close(); } finally { current.Dispose(); } });
                WriteLog("SDK Close / Dispose");
            }
            catch (Exception ex) { WriteLog("خطا: " + ex.Message); }
            finally { stopping = false; UpdateConnectionState(); }
        }
        private async void connectButton_Click(object sender, EventArgs e) => await RunAsync(() => RequestConnection(false));
        private bool TryEnteredAddress(out IPAddress address)
        {
            return IPAddress.TryParse(ip.Text.Trim(), out address) &&
                address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork;
        }

        private IPAddress EnteredAddress()
        {
            IPAddress address;
            if (!TryEnteredAddress(out address)) throw new ArgumentException("IPv4 معتبر وارد کنید.");
            return address;
        }
        private async Task RequestConnection(bool retry)
        {
            var current = server ?? throw new InvalidOperationException("ابتدا SDK را باز کنید.");
            var address = EnteredAddress();
            EnsureRow(address);
            SelectConnectionRow(address);
            CancellationTokenSource source;
            bool owner = !connecting.TryGetValue(address, out source);
            if (owner) { source = new CancellationTokenSource(); connecting[address] = source; }
            try
            {
                var task = retry ? current.ReconnectAsync(address, source.Token) : current.ConnectAsync(address, source.Token);
                WriteLog((retry ? "ReconnectAsync" : "ConnectAsync") + " | " + address + " | Immediate=" + task.IsCompleted);
                UpdateConnectionState();
                var result = await task;
                if (!ReferenceEquals(server, current) || closing) return;
                ApplyStatus(result);
                WriteLog("Connection result: " + result.State + " | " + result.Reason + " | " + address);
            }
            finally
            {
                if (owner)
                {
                    CancellationTokenSource found;
                    if (connecting.TryGetValue(address, out found) && ReferenceEquals(found, source)) connecting.Remove(address);
                    source.Dispose();
                }
            }
        }
        private void CancelInitial()
        {
            CancellationTokenSource source;
            var address = EnteredAddress();
            if (connecting.TryGetValue(address, out source))
            {
                SelectConnectionRow(address);
                source.Cancel();
                WriteLog("Cancel initial connection: " + address);
            }
            else WriteLog("No initial connection pending for this IP: " + address);
        }
        private void disconnectButton_Click(object sender, EventArgs e) => Run(() =>
        {
            if (server == null) return;
            var address = EnteredAddress();
            SelectConnectionRow(address);
            var state = server.Disconnect(address); ApplyStatus(state);
            WriteLog("Disconnect: " + address + " | " + state.State + " | " + state.Reason);
            UpdateConnectionState();
        });

        private DeviceRow EnsureRow(IPAddress address)
        {
            foreach (DataGridViewRow row in devices.Rows)
                if (row.Tag is DeviceRow info && Equals(info.Address, address)) return info;
            var item = new DeviceRow { Address = address, Status = server.GetConnectionState(address) };
            refreshingDevices = true;
            try { int n = devices.Rows.Add(); devices.Rows[n].Tag = item; RenderRow(devices.Rows[n], item); if (devices.Rows.Count == 1) devices.CurrentCell = devices.Rows[n].Cells[0]; }
            finally { refreshingDevices = false; }
            // The initial automatic selection is useful, but must never
            // overwrite an IP the operator is currently typing.
            if (devices.Rows.Count == 1 && !connectionAddressEdited && SelectedDeviceRow == item)
                SyncConnectionAddressFromRow();
            return item;
        }
        private void ApplyStatus(ScaleConnectionStatus status)
        {
            if (server == null || status?.Address == null) return;
            var item = EnsureRow(status.Address);
            if (item.Status != null && status.Sequence != 0 && status.Sequence < item.Status.Sequence) return;
            if (item.Status?.SessionId != status.SessionId) { item.ScaleNumber = item.DisplayName = item.Serial = "—"; }
            item.Status = status;
        }
        // The public SDK exposes the full authenticated firmware identifier.
        // TPLUS510V16 means board 510, software revision 16.
        // Unknown signatures and legacy PLUS do not establish a board number.
        private static string BoardVersion(string model, string firmware)
        {
            if (!string.Equals(model, "T-PLUS", StringComparison.OrdinalIgnoreCase)) return "—";
            var match = System.Text.RegularExpressions.Regex.Match((firmware ?? "").Trim(),
                @"\ATPLUS(?<board>[0-9]{3})V[A-Za-z0-9][A-Za-z0-9._-]{0,15}\z",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase |
                System.Text.RegularExpressions.RegexOptions.CultureInvariant);
            return match.Success ? match.Groups["board"].Value : "—";
        }

        private void RenderRow(DataGridViewRow grid, DeviceRow row)
        {
            var s = row.Status;
            object[] values = { s?.State.ToString(), row.ScaleNumber, row.Address.ToString(), s?.Model,
                s?.FirmwareVersion, BoardVersion(s?.Model, s?.FirmwareVersion), row.DisplayName, s?.DeviceId, s?.TimestampUtc.ToLocalTime().ToString("HH:mm:ss") };
            for (int i = 0; i < values.Length; i++) if (!Equals(grid.Cells[i].Value, values[i])) grid.Cells[i].Value = values[i];
            grid.Cells[0].Style.ForeColor = s?.IsConnected == true ? Color.SeaGreen : Color.DarkOrange;
        }

        private void refresh_Tick(object sender, EventArgs e) => Run(RefreshDevices);
        private void RefreshDevices()
        {
            var current = server; if (current == null) return;
            var states = new List<ScaleConnectionStatus>(); var sales = new List<SaleRow>();
            long uiDrops, uiStateDrops, totalReceived;
            int pendingCount;
            lock (inbox)
            {
                while (states.Count < 128 && stateInbox.Count > 0) states.Add(stateInbox.Dequeue());
                while (sales.Count < 512 && saleInbox.Count > 0) sales.Add(saleInbox.Dequeue());
                uiDrops = displayDrops; uiStateDrops = stateDisplayDrops;
                totalReceived = receivedSales; pendingCount = saleInbox.Count;
            }
            foreach (var status in states) { ApplyStatus(status); WriteLog(status.Address + " | " + status.State + " | " + status.Reason); }
            foreach (DataGridViewRow grid in devices.Rows)
            {
                var row = grid.Tag as DeviceRow; if (row == null) continue;
                var latest = current.GetConnectionState(row.Address);
                // Terminal outcomes are retained in the grid when the registry no longer contains the IP.
                if (latest.Sequence != 0 || row.Status == null || row.Status.IsConnected ||
                    row.Status.State == ScaleConnectionState.Reconnecting || row.Status.State == ScaleConnectionState.ConnectionUnstable)
                    ApplyStatus(latest);
                RenderRow(grid, row);
            }
            if (sales.Count > 0)
            {
                foreach (var row in sales)
                    ApplyInvoiceEvent(row);
                if (recentSales.Count > MaximumDisplayedSales)
                    recentSales.RemoveRange(0, recentSales.Count - MaximumDisplayedSales);
                foreach (var row in sales)
                    if (seenSaleAddresses.Add(row.Address))
                        salesScaleFilter.Items.Add(row.Address);
                salesViewDirty = true;
            }
            if (salesViewDirty && !pauseSalesView.Checked && tabs.SelectedTab == salesPage)
                RenderSalesView();
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            double elapsed = (now - rateBaselineTicks) / (double)System.Diagnostics.Stopwatch.Frequency;
            if (elapsed >= 1)
            {
                salesPerSecond = (totalReceived - rateBaselineCount) / elapsed;
                rateBaselineCount = totalReceived;
                rateBaselineTicks = now;
            }
            UpdateSalesCount(totalReceived, pendingCount, uiDrops, current.DroppedInvoiceNotifications);
            long drops = current.DroppedInvoiceNotifications;
            long stateDrops = current.DroppedConnectionNotifications;
            long failures = current.EventHandlerFailures;
            if (drops != lastSdkDrops || stateDrops != lastSdkStateDrops || failures != lastFailures || uiDrops != lastDisplayDrops || uiStateDrops != lastStateDisplayDrops)
            {
                WriteLog("WARNING | SDK invoice drops=" + drops + " | SDK state drops=" + current.DroppedConnectionNotifications +
                    " | callback errors=" + failures + " | UI invoice/state drops=" + uiDrops + "/" + uiStateDrops);
                lastSdkDrops = drops; lastSdkStateDrops = stateDrops; lastFailures = failures; lastDisplayDrops = uiDrops; lastStateDisplayDrops = uiStateDrops;
            }
            InvalidateSnapshots(); UpdateConnectionState();
        }

        private DeviceRow RequireDevice(bool tplus = false)
        {
            var row = SelectedDeviceRow;
            if (server == null || row == null) throw new InvalidOperationException("ترازوی مقصد را انتخاب کنید.");
            var state = server.GetConnectionState(row.Address);
            if (!state.IsConnected) throw new InvalidOperationException("ترازو آماده نیست: " + state.State);
            if (tplus && !string.Equals(state.Model, "T-PLUS", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("فقط T-PLUS");
            return row;
        }
        private void LogResult(ScaleOperationResult result)
        {
            WriteLog(result.Operation + " | " + result.Status + " | " + result.Reason +
                " | " + result.Duration.TotalMilliseconds.ToString("0") + " ms | ID=" + result.OperationId +
                (result.Status == ScaleOperationStatus.Busy ? " | Active=" + result.ActiveOperation + "/" + result.ActiveOperationId : ""));
        }
        private async Task<ScaleOperationResult> Execute(Func<SadrScaleManager, IPAddress, Task<ScaleOperationResult>> operation, bool tplus = false)
        {
            var row = RequireDevice(tplus); var current = server;
            var result = await operation(current, row.Address);
            if (closing || !ReferenceEquals(current, server)) return null;
            LogResult(result); return result;
        }
        private bool Confirm(string messageText) => MessageBox.Show(this, messageText, "تأیید عملیات",
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        private async Task TestDuplicate()
        {
            var row = SelectedDeviceRow; var current = server;
            if (row == null || current == null) throw new InvalidOperationException("ترازوی مقصد را انتخاب کنید.");
            var first = current.ReadProductsAsync(row.Address);
            var second = current.ReadProductsAsync(row.Address);
            WriteLog("Duplicate probe | Immediate=" + second.IsCompleted);
            var duplicate = await second; if (ReferenceEquals(current, server)) LogResult(duplicate);
            var original = await first; if (ReferenceEquals(current, server)) LogResult(original);
        }

        // Multi-device commands deliberately fan out through the existing address-specific API.
        // Capture session identities once, and never silently add devices or retry writes.
        private sealed class BatchTarget
        {
            public IPAddress Address;
            public string Session, Model, Name;
            public override string ToString() => Address + " | " + Model + " | " + Name;
        }

        private List<BatchTarget> CaptureTargets(SadrScaleManager current, bool tplus)
        {
            var result = new List<BatchTarget>();
            foreach (DataGridViewRow grid in devices.Rows)
            {
                var row = grid.Tag as DeviceRow;
                if (row == null || row.Status?.IsConnected != true) continue;
                var state = current.GetConnectionState(row.Address);
                if (!state.IsConnected || string.IsNullOrEmpty(state.SessionId) ||
                    (tplus && !string.Equals(state.Model, "T-PLUS", StringComparison.OrdinalIgnoreCase))) continue;
                if (result.Any(x => Equals(x.Address, row.Address))) continue;
                result.Add(new BatchTarget { Address = row.Address, Session = state.SessionId, Model = state.Model,
                    Name = state.SessionId == row.Status.SessionId ? row.DisplayName : "—" });
            }
            return result;
        }

        private List<BatchTarget> SelectTargets(string operation, List<BatchTarget> candidates, string warning)
        {
            using (var dialog = new Form { Text = operation + " — انتخاب ترازوها", Width = 620, Height = 440,
                MinimumSize = new Size(460, 340), StartPosition = FormStartPosition.CenterParent,
                RightToLeft = RightToLeft.Yes, RightToLeftLayout = true, ShowInTaskbar = false,
                MinimizeBox = false, MaximizeBox = false, Font = Font })
            using (var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(12) })
            using (var list = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false })
            using (var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true })
            {
                var hint = new Label { Text = "ترازوهای آنلاین و سازگار را انتخاب کنید. مقصدها با IP و مدل مشخص شده‌اند.", AutoSize = true, Dock = DockStyle.Fill };
                var count = new Label { AutoSize = true, Dock = DockStyle.Fill };
                var all = new Button { Text = "انتخاب همه", AutoSize = true };
                var none = new Button { Text = "لغو انتخاب همه", AutoSize = true };
                var ok = new Button { Text = "ادامه", AutoSize = true, DialogResult = DialogResult.OK };
                var cancel = new Button { Text = "انصراف", AutoSize = true, DialogResult = DialogResult.Cancel };
                actions.Controls.AddRange(new Control[] { all, none, ok, cancel });
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.Controls.Add(hint, 0, 0); layout.Controls.Add(list, 0, 1);
                layout.Controls.Add(count, 0, 2); layout.Controls.Add(actions, 0, 3);
                dialog.Controls.Add(layout);
                dialog.AcceptButton = ok; dialog.CancelButton = cancel;
                var selected = SelectedDeviceRow;
                foreach (var target in candidates)
                    list.Items.Add(target, selected != null && Equals(selected.Address, target.Address));
                if (candidates.Count == 1) list.SetItemChecked(0, true);
                Action update = () => {
                    count.Text = "تعداد مقصد: " + list.CheckedItems.Count + " از " + candidates.Count;
                    ok.Enabled = list.CheckedItems.Count > 0;
                };
                list.ItemCheck += (sender, args) => {
                    int n = list.CheckedItems.Count + (args.NewValue == CheckState.Checked ? 1 : 0)
                        - (args.CurrentValue == CheckState.Checked ? 1 : 0);
                    count.Text = "تعداد مقصد: " + n + " از " + candidates.Count;
                    ok.Enabled = n > 0;
                };
                all.Click += (sender, args) => { for (int i = 0; i < list.Items.Count; i++) list.SetItemChecked(i, true); update(); };
                none.Click += (sender, args) => { for (int i = 0; i < list.Items.Count; i++) list.SetItemChecked(i, false); update(); };
                update();
                if (dialog.ShowDialog(this) != DialogResult.OK) return null;
                var targets = list.CheckedItems.Cast<BatchTarget>().ToList();
                if (targets.Count == 0) return null;
                string summary = operation + " | تعداد ترازو: " + targets.Count + Environment.NewLine +
                    string.Join(Environment.NewLine, targets.Take(12).Select(x => x.ToString()));
                if (targets.Count > 12) summary += Environment.NewLine + "... +" + (targets.Count - 12);
                if (!string.IsNullOrEmpty(warning)) summary += Environment.NewLine + warning;
                return Confirm(summary) ? targets : null;
            }
        }

        private async Task ExecuteBatch(string title, Func<SadrScaleManager, IPAddress, Task<ScaleOperationResult>> operation,
            bool tplus = false, string warning = null)
        {
            if (batchRunning || selectingTargets) return;
            var current = server;
            if (current == null || stopping) throw new InvalidOperationException("SDK فعال نیست.");
            List<BatchTarget> targets;
            selectingTargets = true;
            try
            {
                UpdateConnectionState();
                var candidates = CaptureTargets(current, tplus);
                if (candidates.Count == 0) throw new InvalidOperationException("ترازوی آنلاین و سازگار وجود ندارد.");
                targets = SelectTargets(title, candidates, warning);
            }
            finally { selectingTargets = false; }
            if (targets == null || closing || stopping || !ReferenceEquals(current, server)) return;
            batchRunning = true;
            int successful = 0, failed = 0, skipped = 0;
            WriteLog(title + " | تعداد مقصد: " + targets.Count);
            try
            {
                UpdateConnectionState();
                // Sequential, bounded fan-out: no parallel burst or automatic retries.
                foreach (var target in targets)
                {
                    if (closing || stopping || !ReferenceEquals(current, server)) break;
                    try
                    {
                        var state = current.GetConnectionState(target.Address);
                        if (!state.IsConnected || state.SessionId != target.Session ||
                            !string.Equals(state.Model, target.Model, StringComparison.OrdinalIgnoreCase))
                        {
                            skipped++;
                            WriteLog(target.Address + " | SKIPPED | اتصال یا نشست تغییر کرده است.");
                            continue;
                        }
                        var result = await operation(current, target.Address);
                        if (closing || stopping || !ReferenceEquals(current, server)) break;
                        if (result != null && result.IsSuccessful) successful++;
                        else failed++;
                        WriteLog(target.Address + " | " + (result == null ? "NO RESULT" :
                            result.Operation + " | " + result.Status + " | " + result.Reason + " | ID=" + result.OperationId));
                    }
                    catch (Exception ex)
                    {
                        if (closing || stopping || !ReferenceEquals(current, server)) break;
                        failed++;
                        WriteLog(target.Address + " | ERROR | " + ex.Message);
                    }
                }
            }
            finally
            {
                batchRunning = false;
                if (!closing)
                {
                    int unprocessed = targets.Count - successful - failed - skipped;
                    WriteLog(title + " | موفق: " + successful + " | ناموفق: " + failed +
                        " | ردشده: " + skipped + " | پردازش نشده: " + unprocessed);
                    UpdateConnectionState();
                }
            }
        }

        private async void sendProductsButton_Click(object sender, EventArgs e) => await RunAsync(async () =>
        { var data = ParseProducts(); await ExecuteBatch("ارسال / به‌روزرسانی کالا", (m,a) => m.SendProductsAsync(a,data)); });
        private async void replaceProductsButton_Click(object sender, EventArgs e) => await RunAsync(async () =>
        { var data = ParseProducts(); await ExecuteBatch("جایگزینی کالا", (m,a) => m.SendProductsAsync(a,data,true),
            warning: "هشدار: تمام کالاهای قبلی ترازوهای انتخاب‌شده ممکن است حذف شوند."); });
        private async void readProductsButton_Click(object sender, EventArgs e) => await RunAsync(async () =>
        {
            var r = await Execute((m,a) => m.ReadProductsAsync(a));
            if (r?.IsSuccessful == true && r.Data is List<PLU> list)
                ShowReadback(r.Connection, "PLU — ID;Barcode;ItemCode;Name;Price;Discount;Tax;ShelfDate;Type;Stock;PurchasePrice;PointOfOrder",
                    list.Select(x => string.Join(";", new object[] { x.ID,x.Barcode,x.ItemCode,x.Name,x.Price,x.DiscountPercent,x.TaxPercent,x.ShelfDate,x.Plu_Type,x.Stock,x.ThePurchasePrice,x.PointOfOrder })).ToArray());
        });
        private async void sendProductsAndKeysButton_Click(object sender, EventArgs e) => await RunAsync(async () =>
        { var data = ParseProducts(); var mappings = ParseKeys();
          await ExecuteBatch("ارسال کالا و کلید سریع", (m,a) => m.SendProductsAndHotkeysAsync(a,data,mappings),true,
              "کالاها و نگاشت‌های موجود در جدول ارسال می‌شوند؛ کلیدهای غایب تغییر نمی‌کنند."); });
        private async void sendKeysButton_Click(object sender, EventArgs e) => await RunAsync(async () =>
        { var mappings = ParseKeys();
          await ExecuteBatch("ارسال کلید سریع", (m,a) => m.SendHotkeysAsync(a,mappings),true,
              "کلیدهای دارای PLU صفر در مقصدهای انتخاب‌شده پاک می‌شوند."); });
        private async void readKeysButton_Click(object sender, EventArgs e) => await RunAsync(async () =>
        {
            var r = await Execute((m,a) => m.ReadHotkeysAsync(a),true);
            if (r?.IsSuccessful == true && r.Data is List<HotkeyMapping> mappings)
                ShowReadback(r.Connection, "Hotkeys — KeyNumber;PluNumber", mappings.Select(x => x.KeyNumber + ";" + x.PluNumber).ToArray());
        });
        private void ShowReadback(ScaleConnectionStatus status, string title, string[] data)
        {
            readbackTitle.Text = title + " | " + status?.Address + " | تعداد: " + data.Length;
            readback.Text = string.Join(Environment.NewLine,data); tabs.SelectedTab = readbackPage;
        }

        private sealed class ParameterRow
        {
            public int Number;
            public string Key, Title, Original;
            public bool Received, Network;
            public Dictionary<string,string> Choices;
        }
        // Presentation metadata only; all wire encoding and validation stay in the SDK.
        private static readonly string[] TPlusDisplayMetadata = {
            "1|T|StoreName|تیتر بالای فاکتور ۱|text|",
            "2|T|StoreAddress|تیتر بالای فاکتور ۲|text|",
            "3|T|DeviceName|نام ترازو|text|",
            "4|T|BoothName|نام غرفه|text|",
            "5|T|End_Message1|تیتر پایین فاکتور ۱|text|",
            "6|T|End_Message2|تیتر پایین فاکتور ۲|text|",
            "7|T|End_Message3|تیتر پایین فاکتور ۳|text|",
            "8|T|Beginning_Message|تیتر بالای فاکتور ۳|text|",
            "9|T|StoreTel|تلفن|text|",
            "10|T|BoothNo|شماره غرفه|number|",
            "11|T|ScaleNo|شماره ترازو|number|",
            "12|D|ScreenSaver|تنظیم محافظ نمایشگر|bool|",
            "13|F|RoundingActivation|فعال‌سازی رند کردن|bool|",
            "14|F|RoundingAmount|مقدار رند کردن|choice|0=۵۰;1=۱۰۰",
            "15|F|RoundingType|حالت رند کردن|choice|0=مبلغ کمتر;1=مبلغ نزدیک‌تر",
            "17|F|TaxActivation|فعال‌سازی مالیات|bool|",
            "18|F|TaxPercent|درصد مالیات فروش دستی|number|",
            "19|F|DiscountActivation|فعال‌سازی تخفیف|bool|",
            "20|F|DiscountPercent|درصد تخفیف فاکتور|number|",
            "22|F|Total_Barcode|چاپ بارکد تجمیعی|bool|",
            "23|N|IP|آی‌پی ترازو|text|",
            "24|N|ServerIP|آی‌پی سرور|text|",
            "25|N|Gateway|آی‌پی گیت‌وی|text|",
            "26|N|Subnet|ساب‌نت شبکه|text|",
            "27|N|ServerPort|پورت سرور|number|",
            "28|D|SerialDeviceType|حالت اتصال سریال|choice|1=کارتخوان;2=ارسال وزن;3=چاپگر لیبل",
            "29|F|TaxType|نوع مالیات|choice|0=کالا;1=کلی",
            "30|F|ProfitAct|فعال‌سازی محاسبه سود و موجودی|bool|",
            "31|S|SaleReturn|فعال‌سازی مرجوعی|bool|",
            "32|F|TBrCodeType|فرمت بارکد تجمیعی|choice|1=صدر;2=هلو",
            "33|N|Network_Type|مد اتصال به شبکه|choice|0=کلاینت;1=سرور",
            "35|F|DiscountType|حالت تخفیف|choice|0=کالا;1=کلی",
            "36|S|StableSale|فروش با وزن پایدار|bool|",
            "37|S|ZeroReturnSale|فروش با برگشت به صفر|bool|",
            "38|S|DirectSale|فروش دستی|bool|",
            "39|S|CtrlCancel|اصلاح فاکتور|bool|",
            "40|S|PriceChange|حالت تغییر قیمت|choice|0=غیرفعال;1=موقت;2=دائم",
            "41|F|PrNumberFormat|فرمت چاپ اعداد|choice|1=فارسی;2=انگلیسی",
            "42|N|Local_Port|پورت شبکه|number|",
            "43|F|RecitNoResetType|حالت صفرشدن شماره فاکتور|choice|0=دستی;1=خودکار",
            "44|S|CustomerTareActivation|فعال‌سازی پارسنگ مشتری|bool|",
            "45|F|FactorTaxPercent|درصد مالیات فاکتور|number|",
            "46|F|PrNationalCode|چاپ کد ملی|bool|",
            "47|D|BuzzerActivation|فعال‌سازی بازر|bool|",
            "48|F|Currency|واحد پول|choice|0=غیرفعال;1=ریال;2=تومان",
            "49|D|SerialBaudrate|سرعت ارسال سریال|choice|1=۲۴۰۰;2=۹۶۰۰;3=۱۹۲۰۰;4=۳۸۴۰۰",
            "72|F|PrintBoothName|چاپ نام غرفه|bool|",
            "73|F|PrintUsername|چاپ نام کاربر|bool|",
            "74|F|FlagWeightSale|فلگ بارکد وزنی|number|",
            "75|F|FlagQuantitativeSale|فلگ بارکد تعدادی|number|",
            "76|F|FlagManualSale|فلگ بارکد فروش دستی|number|",
            "77|S|ManualTareActivation|فعال‌سازی پارسنگ دستی|bool|",
            "80|F|Line_Setting|حالت چاپ سطر فاکتور|choice|1=یک خط;2=دو خط",
            "81|F|Line_Barcode|چاپ بارکد سطری|bool|",
            "83|S|TareAfterSal|پارسنگ بعد از چاپ|bool|",
            "85|F|PrTelNumber|چاپ تلفن|bool|",
            "86|F|Qrcode|چاپ بارکد دوبعدی|bool|",
            "87|F|Total_WQ|چاپ جمع تعداد و وزن|bool|",
            "88|F|Feed_Setting|خروج کاغذ پایان فاکتور|choice|0=بدون خروج;1=یک خط;2=دو خط;3=سه خط",
            "89|F|Print_Type|نوع پرینتر|choice|0=رسید;1=لیبل;2=رسید و لیبل",
            "90|F|Label_Size|سایز لیبل پرینتر جانبی|choice|1=۴۰×۵۰;2=۴۰×۶۰",
            "91|F|Label_Format|حالت محتوای لیبل|choice|1=نام و قیمت کالا;2=تاریخ تولید و انقضا و قیمت",
            "92|S|BoxTareActivation|فعال‌سازی پارسنگ جعبه|bool|",
            "93|S|AddCustomizedState|فروش با کلید مشتری|bool|",
            "94|S|SendToPOSWithPrint|ارسال مبلغ کارتخوان با چاپ|bool|",
            "95|S|TareAfterAdd|پارسنگ بعد از جمع|bool|",
            "96|D|HOTKActivation|فعال‌سازی کلید فوری|bool|",
            "97|T|NationalCode|کد ملی|text|",
        };
        private static List<ParameterRow> DescribeParameters(bool tplus, IEnumerable<Parameter> parameters)
        {
            var values = parameters.Where(x => x != null).GroupBy(x => (int)x.Key).ToDictionary(g => g.Key,g => g.Last().Value ?? "");
            var result = new List<ParameterRow>();
            if (tplus)
            {
                foreach (var line in TPlusDisplayMetadata)
                {
                    var f = line.Split('|'); int n = int.Parse(f[0], CultureInfo.InvariantCulture);
                    string value; bool received = values.TryGetValue(n,out value);
                    var choices = new Dictionary<string,string>();
                    if (f[4] == "bool") { choices["0"]="غیرفعال"; choices["1"]="فعال"; }
                    else if (f[4] == "choice") foreach (var option in f[5].Split(';')) { var pair = option.Split('='); if (pair.Length == 2) choices[pair[0]]=pair[1]; }
                    result.Add(new ParameterRow { Number=n,Key=f[2],Title=f[3],Original=value??"",Received=received,Network=f[1]=="N",Choices=choices });
                }
            }
            else
            {
                foreach (ParameterType key in Enum.GetValues(typeof(ParameterType)))
                {
                    int n=(int)key;
                    if (n==21 || n==34 || n==43 || (n>=44 && n<=46) || (n>=50 && n<=71)) continue;
                    string value; bool received=values.TryGetValue(n,out value);
                    result.Add(new ParameterRow { Number=n,Key=key.ToString(),Title=LegacyParameterTitle(n,key.ToString()),Original=value??"",Received=received,Network=n==10||n==11||(n>=23&&n<=27),Choices=new Dictionary<string,string>() });
                }
            }
            return result.OrderBy(x=>x.Number).ToList();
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


        private async void readParametersButton_Click(object sender, EventArgs e) => await RunAsync(() => ReadParameters(true));
        private async void readDeviceInfoButton_Click(object sender, EventArgs e) => await RunAsync(() => ReadParameters(false));
        private async Task ReadParameters(bool navigate)
        {
            var row = RequireDevice();
            var session = server.GetConnectionState(row.Address).SessionId;
            var r = await Execute((m,a) => m.ReadParametersAsync(a));
            if (r?.IsSuccessful != true || !(r.Data is List<Parameter> list) || !IsCurrent(row.Address,session)) return;
            bool tplus = string.Equals(row.Status.Model,"T-PLUS",StringComparison.OrdinalIgnoreCase);
            row.ScaleNumber = ParameterValue(list,tplus?11:4); row.DisplayName=ParameterValue(list,tplus?3:22);
            row.Serial=tplus?ParameterValue(list,82):"—";
            settingsAddress=row.Address; settingsSession=session;
            parameterGrid.Rows.Clear();
            foreach(var setting in DescribeParameters(tplus,list))
            {
                int i=parameterGrid.Rows.Add(setting.Number,setting.Title,setting.Key,setting.Original,setting.Received?"":"دریافت نشده");
                var grid=parameterGrid.Rows[i]; grid.Tag=setting;
                if(setting.Choices.Count>0)
                {
                    var choices=setting.Choices.Select(x=>new KeyValuePair<string,string>(x.Key,x.Key+" - "+x.Value)).ToList();
                    if(!setting.Choices.ContainsKey(setting.Original)) choices.Add(new KeyValuePair<string,string>(setting.Original,setting.Original+" (مقدار فعلی)"));
                    var cell=new DataGridViewComboBoxCell { DataSource=choices,ValueMember="Key",DisplayMember="Value",FlatStyle=FlatStyle.Flat };
                    grid.Cells[3]=cell; cell.Value=setting.Original;
                }
                grid.Cells[3].ReadOnly=!setting.Received;
            }
            parameterHint.Text=row.Address+" | فقط مقادیر دریافتی و تغییرکرده ارسال می‌شوند.";
            if(navigate) tabs.SelectedTab=parameterPage;
        }
        private static string ParameterValue(IEnumerable<Parameter> values, int number)
        {
            var p = values.LastOrDefault(x => (int)x.Key == number);
            return p == null || string.IsNullOrWhiteSpace(p.Value) ? "—" : p.Value;
        }


        private async void sendParametersButton_Click(object sender, EventArgs e) => await RunAsync(async () =>
        {
            if(settingsAddress==null || !IsCurrent(settingsAddress,settingsSession)) throw new InvalidOperationException("ابتدا تنظیمات همین نشست را دریافت کنید.");
            parameterGrid.EndEdit(); var changes=new List<Parameter>(); bool network=false;
            foreach(DataGridViewRow row in parameterGrid.Rows)
            {
                var setting=row.Tag as ParameterRow; if(setting==null||!setting.Received)continue;
                string value=Convert.ToString(row.Cells[3].Value,CultureInfo.InvariantCulture)??"";
                if(value==setting.Original)continue;
                if(value.IndexOfAny(new[]{'\t','\r','\n'})>=0 || (setting.Choices.Count>0&&!setting.Choices.ContainsKey(value))) throw new ArgumentException("مقدار نامعتبر: "+setting.Title);
                changes.Add(new Parameter((ParameterType)setting.Number,value)); network|=setting.Network;
            }
            if(changes.Count==0){WriteLog("هیچ تنظیمی تغییر نکرده است.");return;}
            var address = settingsAddress; var session = settingsSession;
            if(network&&!Confirm("تغییر تنظیمات شبکه ممکن است ارتباط ترازو را قطع کند."))return;
            if(!IsCurrent(address,session)) throw new InvalidOperationException("نشست یا مقصد تغییر کرده است؛ دوباره دریافت کنید.");
            var r=await Execute((m,a)=>m.SendParametersAsync(a,changes));
            if(r?.IsSuccessful==true && Equals(settingsAddress,address) && settingsSession==session)
            {settingsAddress=null;settingsSession=null;parameterGrid.Rows.Clear();parameterHint.Text="برای تأیید، دوباره دریافت کنید.";}
        });
        private async void timeButton_Click(object sender, EventArgs e) => await RunAsync(async()=>{await ExecuteBatch("تنظیم ساعت", (m,a)=>m.SetDateTimeAsync(a,DateTime.Now));});
        private async void messageButton_Click(object sender, EventArgs e) => await RunAsync(async()=>
        {
            var text = message.Text; var title = messageTitle.Text; var duration = (int)messageDuration.Value;
            var close = closeByKey.Checked; var sound = beep.Checked;
            await ExecuteBatch("ارسال پیام", (m,a)=>m.ShowMessageAsync(a,text,title,duration,close,sound));
        });
        private async void lockButton_Click(object sender, EventArgs e) => await RunAsync(async()=>{await ExecuteBatch("قفل ترازو", (m,a)=>m.LockAsync(a),
            warning: "ترازوهای انتخاب‌شده قفل خواهند شد.");});
        private async void unlockButton_Click(object sender, EventArgs e) => await RunAsync(async()=>{await ExecuteBatch("باز کردن قفل ترازو", (m,a)=>m.UnlockAsync(a));});

        private void ClearUserSnapshot()
        {
            userSnapshot=null;userAddress=null;userSession=null;
            userEnabled.Checked=permPlu.Checked=permUsers.Checked=permSettings.Checked=permPrinter.Checked=permReports.Checked=permMemory.Checked=permNetwork.Checked=false;
        }
        private async void readUserButton_Click(object sender, EventArgs e) => await RunAsync(async()=>
        {
            var row=RequireDevice(); var session=server.GetConnectionState(row.Address).SessionId; var type=(UserType)user.SelectedItem;
            ClearUserSnapshot();
            var r=await Execute((m,a)=>m.ReadUserAsync(a,type));
            if(r?.IsSuccessful!=true||!(r.Data is DeviceUser value)||!IsCurrent(row.Address,session)||!(user.SelectedItem is UserType)||type!=(UserType)user.SelectedItem||value.UserID!=type)return;
            userSnapshot=value;userAddress=row.Address;userSession=session;
            username.Text=value.Username??"";userEnabled.Checked=value.Enabled;permPlu.Checked=value.AccessToPluProperties;
            permUsers.Checked=value.AccessToUserProperties;permSettings.Checked=value.AccessToDeviceSettings;permPrinter.Checked=value.AccessToPrinterSettings;
            permReports.Checked=value.AccessToReports;permMemory.Checked=value.AccessToFalshMemoryFunctions;permNetwork.Checked=value.AccessToNetworkSettings;
        });
        private async void writeUserButton_Click(object sender, EventArgs e) => await RunAsync(async()=>
        {
            if(userSnapshot==null||!IsCurrent(userAddress,userSession)||userSnapshot.UserID!=(UserType)user.SelectedItem)throw new InvalidOperationException("ابتدا مشخصات کاربر را دریافت کنید.");
            var snapshot = userSnapshot; var address = userAddress; var session = userSession;
            if(!Confirm("مشخصات و سطح دسترسی تغییر می‌کند؛ رمز قبلی حفظ می‌شود."))return;
            if(!ReferenceEquals(snapshot,userSnapshot)||!IsCurrent(address,session)||!(user.SelectedItem is UserType)||snapshot.UserID!=(UserType)user.SelectedItem)
                throw new InvalidOperationException("کاربر یا نشست تغییر کرده است؛ دوباره دریافت کنید.");
            var value=new DeviceUser { UserID=userSnapshot.UserID,Username=username.Text,Password=userSnapshot.Password,Enabled=userEnabled.Checked,
                AccessToPluProperties=permPlu.Visible&&permPlu.Checked,AccessToUserProperties=permUsers.Checked,AccessToDeviceSettings=permSettings.Checked,
                AccessToPrinterSettings=permPrinter.Checked,AccessToReports=permReports.Checked,AccessToFalshMemoryFunctions=permMemory.Checked,AccessToNetworkSettings=permNetwork.Checked };
            if(value.Password==null||value.Password.IndexOfAny(new[]{'\t','\r','\n'})>=0)throw new InvalidOperationException("رمز دریافتی معتبر نیست.");
            var r=await Execute((m,a)=>m.WriteUserAsync(a,value));if(r?.IsSuccessful==true&&ReferenceEquals(snapshot,userSnapshot))ClearUserSnapshot();
        });
        private async void usernameButton_Click(object sender, EventArgs e) => await RunAsync(async()=>{var r=await Execute((m,a)=>m.SetUsernameAsync(a,(UserType)user.SelectedItem,username.Text));if(r?.IsSuccessful==true)ClearUserSnapshot();});
        private async void passwordButton_Click(object sender, EventArgs e) => await RunAsync(async()=>
        {
            if(!Confirm("رمز کاربر تغییر می‌کند."))return;
            try {await Execute((m,a)=>m.ChangePasswordAsync(a,(UserType)user.SelectedItem,oldPassword.Text,newPassword.Text));}
            finally {oldPassword.Clear();newPassword.Clear();ClearUserSnapshot();}
        });

        private void ConfigureSalesView()
        {
            salesScaleFilter = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160, Margin = new Padding(4, 7, 4, 3) };
            salesScaleFilter.Items.Add(AllSalesAddresses);
            salesScaleFilter.SelectedIndex = 0;
            salesScaleFilter.SelectedIndexChanged += (s, e) => { salesViewDirty = true; if (pauseSalesView != null && !pauseSalesView.Checked) RenderSalesView(); };
            pauseSalesView = new CheckBox { Text = "توقف نمایش زنده", AutoSize = true, Margin = new Padding(4, 10, 4, 3) };
            pauseSalesView.CheckedChanged += (s, e) => { if (!pauseSalesView.Checked && salesViewDirty) RenderSalesView(); };
            salesBar.Controls.Add(salesScaleFilter);
            salesBar.Controls.Add(pauseSalesView);
            apiTips.SetToolTip(salesScaleFilter, "فیلتر صرفاً نمایشی بر اساس IP مبدأ فروش؛ دریافت فروش همه ترازوها ادامه دارد.");
            apiTips.SetToolTip(pauseSalesView, "فقط نوسازی جدول متوقف می‌شود؛ دریافت و شمارش فروش ادامه دارد.");
            salesHint.Text = "فروش همه ترازوها | نمایش آخرین ۲۰۰۰ فاکتور در حافظه؛ بدون دیتابیس. توقف نمایش، ارتباط یا ACK را متوقف نمی‌کند.";
            pendingSales.CellValueNeeded += PendingSales_CellValueNeeded;
            tabs.SelectedIndexChanged += (s, e) =>
            {
                if (tabs.SelectedTab == salesPage && salesViewDirty && !pauseSalesView.Checked) RenderSalesView();
            };
        }

        // No network or hardware dependency: exercise the same virtual view and filter.
        internal void VerifySalesView()
        {
            tabs.SelectedTab = salesPage;
            var first = new SaleRow("scale-A", "192.0.2.10",
                new Invoice { Factor_Number = 7, ScaleModel = "PLUS", Records = new List<SaleRecord>() }, "session-A");
            var second = new SaleRow("scale-B", "192.0.2.11",
                new Invoice { Factor_Number = 7, ScaleModel = "T-PLUS", Records = new List<SaleRecord>() }, "session-B");
            recentSales.Add(first); recentSales.Add(second);
            salesScaleFilter.Items.Add(first.Address); salesScaleFilter.Items.Add(second.Address);
            RenderSalesView();
            if (!pendingSales.VirtualMode || pendingSales.RowCount != 2 || !ReferenceEquals(visibleSales[0], second))
                throw new InvalidOperationException("Virtual sale view ordering failed.");
            salesScaleFilter.SelectedItem = first.Address;
            if (pendingSales.RowCount != 1 || !ReferenceEquals(visibleSales[0], first))
                throw new InvalidOperationException("Sale origin filter failed for identical invoice numbers.");
            pauseSalesView.Checked = true;
            salesScaleFilter.SelectedItem = second.Address;
            if (!ReferenceEquals(visibleSales[0], first))
                throw new InvalidOperationException("Paused sale view unexpectedly changed.");
            pauseSalesView.Checked = false;
            if (pendingSales.RowCount != 1 || !ReferenceEquals(visibleSales[0], second))
                throw new InvalidOperationException("Sale view did not resume.");
            salesScaleFilter.SelectedIndex = 0;
            clearSalesButton_Click(this, EventArgs.Empty);
            if (pendingSales.RowCount != 0 || recentSales.Count != 0)
                throw new InvalidOperationException("Sale view clear failed.");
            // Test exact DeviceId + barcode FID and original line ID matching,
            // including a receipt that differs from FID and a late original.
            var original = new SaleRow("scale-A", first.Address, new Invoice
            {
                InvoiceType = InvoiceType.SaleInvoice, Factor_Number = 901, Factor_Barcode = "25001000000007",
                TotalPrice = 300, Records = new List<SaleRecord> {
                    new SaleRecord { ID = 1, PLU_ID = 5, Name = "کالا اول", TotalPrice = 100 },
                    new SaleRecord { ID = 2, PLU_ID = 5, Name = "کالا دوم", TotalPrice = 200 } }
            }, "session-A");
            var other = new SaleRow("scale-B", second.Address, new Invoice
            {
                InvoiceType = InvoiceType.SaleInvoice, Factor_Number = 902, Factor_Barcode = "25001000000007",
                Records = new List<SaleRecord> { new SaleRecord { ID = 2, PLU_ID = 5 } }
            }, "session-B");
            var returned = new SaleRow("scale-A", first.Address, new Invoice
            {
                InvoiceType = InvoiceType.CancelInvoice, Factor_Number = 7,
                Records = new List<SaleRecord> { new SaleRecord { ID = 2, RecordType = RecordType.CanceledItem } }
            }, "session-A");
            ApplyInvoiceEvent(other);
            ApplyInvoiceEvent(returned);
            if (recentSales.Count != 1 || unmatchedLineCount != 1 || other.ReturnedLineIds.Count != 0)
                throw new InvalidOperationException("Unknown original return was incorrectly displayed or matched.");
            ApplyInvoiceEvent(original);
            ApplyInvoiceEvent(returned);
            RenderSalesView();
            if (pendingSales.RowCount != 2 || original.ReturnStatus != "مرجوعی جزئی" ||
                unmatchedLineCount != 0 || original.ReturnedLineIds.Count != 1 ||
                Convert.ToString(saleDetails.Rows[1].Cells["lineReturnStatus"].Value) != "مرجوع شد" ||
                Convert.ToString(saleDetails.Rows[0].Cells["lineReturnStatus"].Value) != "مرجوع نشده" ||
                Convert.ToString(saleDetails.Rows[1].Cells["lineName"].Value) != "کالا دوم" ||
                original.Invoice.TotalPrice != 300)
                throw new InvalidOperationException("Original sale partial return projection failed.");
            returned.Invoice.Records[0].ID = 1;
            ApplyInvoiceEvent(returned);
            RenderSalesView();
            if (pendingSales.RowCount != 2 || original.ReturnStatus != "مرجوع شد" ||
                Convert.ToString(saleDetails.Rows[0].Cells["lineReturnStatus"].Value) != "مرجوع شد")
                throw new InvalidOperationException("Full return or selected-grid refresh failed.");
            // A return for an invoice outside the display window must still
            // resolve via the independent index. A duplicate sale must not reset it.
            recentSales.Remove(original);
            ApplyInvoiceEvent(original);
            if (recentSales.Contains(original) || original.ReturnedLineIds.Count != 2)
                throw new InvalidOperationException("Duplicate sale replaced the original return state.");
            var oldSale = new SaleRow("scale-A", first.Address, new Invoice
            {
                InvoiceType = InvoiceType.SaleInvoice, Factor_Number = 903, Factor_Barcode = "25001000000008",
                Records = new List<SaleRecord> { new SaleRecord { ID = 1 } }
            }, "session-A");
            ApplyInvoiceEvent(oldSale);
            recentSales.Remove(oldSale);
            ApplyInvoiceEvent(new SaleRow("scale-A", first.Address, new Invoice
            {
                InvoiceType = InvoiceType.CancelInvoice, Factor_Number = 8,
                Records = new List<SaleRecord> { new SaleRecord { ID = 1, RecordType = RecordType.CanceledItem } }
            }, "session-A"));
            if (!recentSales.Contains(oldSale) || oldSale.ReturnStatus != "مرجوع شد")
                throw new InvalidOperationException("Return for a sale outside the display window failed.");
            clearSalesButton_Click(this, EventArgs.Empty);
            // Also exercise disposal after switching away from a populated grid.
            recentSales.Add(first); recentSales.Add(second);
            RenderSalesView();
            tabs.SelectedTab = devicePage;
        }

        // The original sale FID is encoded in the sale barcode, NOT the receipt
        // number. For a return, Factor_Number refers directly to that FID.
        private static uint OriginalFid(Invoice invoice)
        {
            if (invoice.InvoiceType == InvoiceType.CancelInvoice) return invoice.Factor_Number;
            string barcode = invoice.Factor_Barcode ?? "";
            int prefix, scale, fid;
            if (barcode.Length < 2 || !int.TryParse(barcode.Substring(0, 2), NumberStyles.None, CultureInfo.InvariantCulture, out prefix))
                return 0;
            int scaleOffset = prefix == 25 ? 3 : 0;
            int fidOffset = prefix == 25 ? 5 : 2;
            int fidLength = prefix == 25 ? 9 : 11;
            return barcode.Length >= fidOffset + fidLength &&
                int.TryParse(barcode.Substring(scaleOffset, 2), NumberStyles.None, CultureInfo.InvariantCulture, out scale) &&
                int.TryParse(barcode.Substring(fidOffset, fidLength), NumberStyles.None, CultureInfo.InvariantCulture, out fid) && fid > 0
                ? (uint)fid : 0;
        }

        private static string SaleKey(SaleRow row)
        {
            uint fid = row.StableFid;
            if (fid == 0 || string.IsNullOrWhiteSpace(row.DeviceId) || row.DeviceId == "?") return null;
            return row.DeviceId.Trim() + ":" + fid.ToString(CultureInfo.InvariantCulture);
        }

        // Example for SDK consumers: insert the original invoice once using
        // DeviceId + stable FID. A return is an UPDATE of the referenced line,
        // not a new empty sale. This runs on the UI thread, not the SDK callback.
        private void ApplyInvoiceEvent(SaleRow incoming)
        {
            string key = SaleKey(incoming);
            if (incoming.Invoice.InvoiceType == InvoiceType.CancelInvoice)
            {
                var ids = incoming.Invoice.Records.Where(x => x.RecordType == RecordType.CanceledItem)
                    .Select(x => x.ID).Distinct().ToArray();
                SaleRow original;
                if (key != null && salesByFid.TryGetValue(key, out original))
                {
                    ApplyReturnedLines(original, ids);
                    return;
                }
                // Original can predate this tester session or arrive later.
                // Keep unresolved references observable rather than fabricate
                // rows, prices or a match based on PLU/IP/receipt number.
                if (key == null || ids.Length == 0)
                {
                    unresolvedReturnErrors++;
                    return;
                }
                HashSet<uint> waiting;
                if (!unmatchedReturns.TryGetValue(key, out waiting))
                    waiting = new HashSet<uint>();
                foreach (uint id in ids)
                {
                    if (waiting.Contains(id)) continue;
                    if (unmatchedLineCount >= MaximumUnmatchedReturns) { unresolvedReturnErrors++; continue; }
                    waiting.Add(id);
                    unmatchedLineCount++;
                }
                if (waiting.Count > 0) unmatchedReturns[key] = waiting;
                return;
            }

            SaleRow existing;
            if (key != null && salesByFid.TryGetValue(key, out existing)) return; // preserve existing return state
            if (key != null)
            {
                if (salesByFid.Count >= MaximumRememberedSales)
                    salesByFid.Remove(rememberedSaleOrder.Dequeue());
                salesByFid.Add(key, incoming);
                rememberedSaleOrder.Enqueue(key);
            }
            recentSales.Add(incoming);
            HashSet<uint> pendingIds;
            if (key != null && unmatchedReturns.TryGetValue(key, out pendingIds))
            {
                unmatchedReturns.Remove(key);
                unmatchedLineCount -= pendingIds.Count;
                ApplyReturnedLines(incoming, pendingIds);
            }
        }

        private void ApplyReturnedLines(SaleRow original, IEnumerable<uint> lineIds)
        {
            bool changed = false;
            foreach (uint id in lineIds)
            {
                // CanceledItem.ID identifies the original sale line. Do not
                // guess if a malformed/legacy sale has ambiguous wire IDs.
                int matches = original.Invoice.Records.Count(item => item.ID == id);
                if (matches != 1) { unresolvedReturnErrors++; continue; }
                if (original.ReturnedLineIds.Add(id)) changed = true;
            }
            if (!changed) return; // Repeat return events are idempotent.
            original.Revision++;
            // An older invoice may have left the visible window. Bring it back
            // with its original values rather than create a separate return row.
            if (!recentSales.Contains(original)) recentSales.Add(original);
        }

        private void ClearSaleHistory()
        {
            salesByFid.Clear();
            rememberedSaleOrder.Clear();
            unmatchedReturns.Clear();
            unmatchedLineCount = 0;
            unresolvedReturnErrors = 0;
        }

        private bool salesViewReleased;

        private void ReleaseSalesView()
        {
            if (salesViewReleased) return;
            salesViewReleased = true;
            renderingSales = true;
            if (refresh != null) refresh.Stop();
            if (pendingSales != null && !pendingSales.IsDisposed)
            {
                pendingSales.CurrentCellChanged -= pendingSales_CurrentCellChanged;
                pendingSales.CellValueNeeded -= PendingSales_CellValueNeeded;
                // Clear the displayed row/selection state while the columns still
                // exist, before WinForms clears its column collection in Dispose.
                pendingSales.CurrentCell = null;
                pendingSales.ClearSelection();
                pendingSales.RowCount = 0;
            }
            shownSale = null;
            visibleSales.Clear();
            recentSales.Clear();
            ClearSaleHistory();
        }

        private void PendingSales_CellValueNeeded(object sender, DataGridViewCellValueEventArgs e)
        {
            if (salesViewReleased || e.RowIndex < 0 || e.RowIndex >= visibleSales.Count || e.ColumnIndex < 0 || e.ColumnIndex >= pendingSales.Columns.Count) return;
            var row = visibleSales[e.RowIndex];
            var invoice = row.Invoice;
            switch (pendingSales.Columns[e.ColumnIndex].Name)
            {
                case "saleSourceAddress": e.Value = row.Address; break;
                case "saleDevice": e.Value = row.DeviceId; break;
                case "saleSourceModel": e.Value = invoice.ScaleModel; break;
                case "saleFactorNumber": e.Value = row.StableFid == 0 ? (object)"—" : row.StableFid; break;
                case "saleBarcode": e.Value = invoice.Factor_Barcode; break;
                case "saleType": e.Value = row.ReturnStatus; break;
                case "saleTime": e.Value = invoice.Date.ToString("HH:mm:ss"); break;
                case "saleItems": e.Value = invoice.Records.Count; break;
                case "saleTotal": e.Value = invoice.TotalPrice; break;
            }
        }

        private void RenderSalesView()
        {
            if (salesViewReleased) return;
            string address = salesScaleFilter.SelectedItem as string;
            int previousIndex = pendingSales.CurrentCell == null ? -1 : pendingSales.CurrentCell.RowIndex;
            SaleRow previous = previousIndex >= 0 && previousIndex < visibleSales.Count ? visibleSales[previousIndex] : null;
            renderingSales = true;
            try
            {
                visibleSales.Clear();
                for (int i = recentSales.Count - 1; i >= 0; i--)
                {
                    var row = recentSales[i];
                    if (address == null || address == AllSalesAddresses || address == row.Address) visibleSales.Add(row);
                }
                if (visibleSales.Count == 0 && pendingSales.CurrentCell != null) pendingSales.CurrentCell = null;
                if (pendingSales.RowCount != visibleSales.Count) pendingSales.RowCount = visibleSales.Count;
                if (visibleSales.Count > 0)
                {
                    int target = previousIndex <= 0 ? 0 : visibleSales.IndexOf(previous);
                    if (target < 0) target = 0;
                    if (pendingSales.CurrentCell == null || pendingSales.CurrentCell.RowIndex != target)
                        pendingSales.CurrentCell = pendingSales.Rows[target].Cells[0];
                }
                pendingSales.Invalidate();
                salesViewDirty = false;
            }
            finally { renderingSales = false; }
            ShowSelectedSale();
        }

        private void UpdateSalesCount(long total, int queued, long uiDropped, long sdkDropped)
        {
            var caption = "دریافتی: " + total.ToString("N0") + " | نمایش: " + visibleSales.Count.ToString("N0") +
                " از " + recentSales.Count.ToString("N0") + " | نرخ: " + salesPerSecond.ToString("0.0") +
                " فاکتور/ثانیه | صف: " + queued + " | مرجوعی منتظر اصل فروش: " + (server?.PendingReturnNotifications ?? 0) +
                " | مرجع/ردیف نامشخص: " + unmatchedLineCount + "/" + unresolvedReturnErrors +
                " | حذف اعلان SDK/UI: " + sdkDropped + "/" + uiDropped;
            if (salesCount.Text != caption) salesCount.Text = caption;
        }

        private void clearSalesButton_Click(object sender, EventArgs e)
        {
            lock (inbox)
            {
                saleInbox.Clear();
                receivedSales = 0;
            }
            rateBaselineCount = 0; rateBaselineTicks = System.Diagnostics.Stopwatch.GetTimestamp(); salesPerSecond = 0;
            recentSales.Clear();
            ClearSaleHistory();
            RenderSalesView();
            UpdateSalesCount(0, 0, Interlocked.Read(ref displayDrops), server?.DroppedInvoiceNotifications ?? 0);
        }

        private void pendingSales_CurrentCellChanged(object sender, EventArgs e) { if (!renderingSales) ShowSelectedSale(); }

        private void ShowSelectedSale()
        {
            int index = pendingSales.CurrentCell == null ? -1 : pendingSales.CurrentCell.RowIndex;
            var row = index >= 0 && index < visibleSales.Count ? visibleSales[index] : null;
            if (ReferenceEquals(row, shownSale) && (row == null || row.Revision == shownSaleRevision)) return;
            shownSale = row;
            shownSaleRevision = row == null ? -1 : row.Revision;
            saleDetails.Rows.Clear();
            if (row == null) { saleSummary.Text = "یک فاکتور را انتخاب کنید."; return; }
            var invoice = row.Invoice;
            saleSummary.Text = "FID: " + row.StableFid + " | شماره رسید: " + invoice.Factor_Number +
                " | IP: " + row.Address + " | وضعیت: " + row.ReturnStatus + " | مدل: " + invoice.ScaleModel +
                " | تاریخ: " + invoice.Date + " | فروشنده: " + invoice.SellerName +
                " | وزن کل: " + invoice.TotalWeight + " | تخفیف کل: " + invoice.ManualDiscount +
                " | اقلام مرجوع: " + row.ReturnedLineIds.Count + "/" + invoice.Records.Count;
            foreach (var item in invoice.Records)
            {
                bool returned = row.ReturnedLineIds.Contains(item.ID);
                int i = saleDetails.Rows.Add(item.ID, item.PLU_ID, item.Name, item.Weight, item.Quantity, item.UnitPrice,
                    item.TotalPrice, item.Tax, item.ItemDiscount, item.Barcode, item.ItemCode, returned ? "مرجوع شد" : "مرجوع نشده");
                if (returned)
                {
                    saleDetails.Rows[i].DefaultCellStyle.BackColor = Color.MistyRose;
                    saleDetails.Rows[i].Cells["lineReturnStatus"].Style.ForeColor = Color.Firebrick;
                }
            }
        }

        private sealed class SaleRow
        {
            public string DeviceId { get; }
            public string Address { get; }
            public Invoice Invoice { get; }
            public string SessionId { get; }
            public uint StableFid { get; }
            public readonly HashSet<uint> ReturnedLineIds = new HashSet<uint>();
            public int Revision;
            public string ReturnStatus
            {
                get
                {
                    if (ReturnedLineIds.Count == 0) return "فروش";
                    return Invoice.Records.Count > 0 && Invoice.Records.All(x => ReturnedLineIds.Contains(x.ID))
                        ? "مرجوع شد" : "مرجوعی جزئی";
                }
            }
            public SaleRow(string deviceId, string address, Invoice invoice, string sessionId)
            { DeviceId = deviceId; Address = address; Invoice = invoice; SessionId = sessionId; StableFid = OriginalFid(invoice); }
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
            return keys.Rows.Cast<DataGridViewRow>().Where(row => !row.IsNewRow && !string.IsNullOrWhiteSpace(CellText(row, 1))).Select(row => new HotkeyMapping {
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


        private void clearLogButton_Click(object sender, EventArgs e) => log.Clear();
        private void exportLogButton_Click(object sender, EventArgs e) => Run(() =>
        {
            if(saveLogDialog.ShowDialog(this)==DialogResult.OK)System.IO.File.WriteAllText(saveLogDialog.FileName,log.Text,new System.Text.UTF8Encoding(true));
        });
        private sealed class DeviceRow
        {
            public IPAddress Address;
            public ScaleConnectionStatus Status;
            public string ScaleNumber="—", DisplayName="—", Serial="—";
        }
    }
}
