using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using SadrScaleSDK;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Collections.Generic;
using System.Text;
using System.Diagnostics;

namespace SadrRetailScaleSDK.Direct
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--smoke")
            {
                try
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    using (var form = new TesterForm())
                    {
                        if (form.Controls.Count == 0) throw new InvalidOperationException("Form initialization failed.");
                        form.VerifySampleGrid();
                        form.VerifyConnectionTargetSelection();
                        form.VerifySalesView();
                    }
                    if (typeof(PLU).GetProperty("ItemCode") == null ||
                        typeof(PLU).GetProperty("VirtualCode") != null)
                        throw new InvalidOperationException("PLU item-code API contract is incorrect.");
                    var samples = SampleProducts.Create();
                    if (samples.Count(p => p.Plu_Type == PLUType.Weight) != 3 ||
                        samples.Count(p => p.Plu_Type == PLUType.Quantity) != 3 ||
                        samples.Select(p => p.ID).Distinct().Count() != 6 ||
                        samples.Any(p => !p.Name.Any(c => c >= '\u0600' && c <= '\u06ff') || p.Price == 0))
                        throw new InvalidOperationException("Persian test product fixtures are invalid.");
                    VerifyNamedParameters();
                    VerifyPublicLifecycle();
                    VerifyAutomaticEnrollment();
                    VerifyDurableReturnOrdering();
                    var assembly = typeof(SadrScaleManager).Assembly;
                    if (assembly.GetReferencedAssemblies().Any(r => r.Name == "SadrScales.Runtime" || r.Name == "SadrSQLConnection" || r.Name == "SadrLabelScale"))
                        throw new InvalidOperationException("Unexpected application or scale driver dependency.");
                    File.WriteAllText(args[1], "PASS: Designer initialization, Persian product grid, partial hotkey mappings, explicit removal, full 140-key snapshot, virtual sales filter, connection target selection, protected public API, named model-specific parameter enums, listener lifecycle, offline rejection, duplicate connect, cancellation, isolated callbacks, opt-in automatic enrollment and durable return ordering. " + assembly.FullName);
                    return 0;
                }
                catch (Exception ex)
                {
                    File.WriteAllText(args[1], ex.ToString());
                    return 1;
                }
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new TesterForm());
            return 0;
        }
        private static void VerifyNamedParameters()
        {
            if (Enum.GetValues(typeof(PlusParameterType)).Length != 78 ||
                Enum.GetValues(typeof(TPlusParameterType)).Length != 99 ||
                !Enumerable.Range(1, 99).SequenceEqual(Enum.GetValues(typeof(TPlusParameterType)).Cast<TPlusParameterType>().Select(x => (int)x)))
                throw new InvalidOperationException("Named parameter catalog coverage mismatch.");
            foreach (PlusParameterType key in Enum.GetValues(typeof(PlusParameterType)))
                if ((int)new Parameter(key, "test").Key != (int)key)
                    throw new InvalidOperationException("PLUS named parameter constructor changed a wire key.");
            foreach (TPlusParameterType key in Enum.GetValues(typeof(TPlusParameterType)))
            {
                var parameter = new Parameter(key, "test");
                if ((int)parameter.Key != (int)key || parameter.Value != "test")
                    throw new InvalidOperationException("T-PLUS named parameter constructor changed a wire key/value.");
            }
            if ((int)PlusParameterType.BoothName != 42 || (int)TPlusParameterType.BoothName != 4 ||
                (int)PlusParameterType.Total_Barcode != 9 || (int)TPlusParameterType.Total_Barcode != 22 ||
                (int)TPlusParameterType.SaleReturn != 31 || (int)TPlusParameterType.HOTKActivation != 96 ||
                (int)new Parameter(ParameterType.BoothName, "old").Key != 42)
                throw new InvalidOperationException("Model-specific key or legacy API regression.");
        }

        private static void VerifyPublicLifecycle()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            int port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            using (var entered = new ManualResetEventSlim())
            using (var release = new ManualResetEventSlim())
            using (var completed = new ManualResetEventSlim())
            using (var cancel = new CancellationTokenSource())
            using (var manager = new SadrScaleManager { Port = port, NetworkProfile = ScaleNetworkProfile.HighDensity, ErrorLogEnabled = false })
            {
                if (!manager.AutomaticSalesAck) throw new InvalidOperationException("Unexpected default sales ACK.");
                manager.AutomaticSalesAck = false;
                manager.AutomaticSalesAck = true;
                manager.ConnectionStateChanged += status => { if (status.State == ScaleConnectionState.Connecting) { entered.Set(); release.Wait(5000); } };
                manager.ConnectionStateChanged += status => { if (status.State == ScaleConnectionState.Connecting) throw new InvalidOperationException("Intentional smoke callback exception."); };
                manager.ConnectionStateChanged += status => { if (status.State == ScaleConnectionState.Connecting) completed.Set(); };
                try
                {
                    manager.Open();
                    if (!manager.IsOpen) throw new InvalidOperationException("Listener did not start.");
                    var first = manager.ConnectAsync(IPAddress.Loopback, cancel.Token);
                    if (!entered.Wait(3000)) throw new InvalidOperationException("State callback did not start.");
                    var duplicate = manager.ConnectAsync(IPAddress.Loopback);
                    if (!duplicate.IsCompleted || duplicate.Result.State != ScaleConnectionState.Connecting)
                        throw new InvalidOperationException("Duplicate connection not rejected immediately.");
                    var offline = manager.ReadProductsAsync(IPAddress.Loopback);
                    if (!offline.IsCompleted || offline.Result.Status != ScaleOperationStatus.NotReady)
                        throw new InvalidOperationException("Offline operation not rejected immediately.");
                    cancel.Cancel();
                    if (!first.Wait(3000) || first.Result.State != ScaleConnectionState.Cancelled)
                        throw new InvalidOperationException("Blocked event subscriber interfered with initial connection cancellation.");
                    release.Set();
                    if (!completed.Wait(3000) || manager.EventHandlerFailures == 0)
                        throw new InvalidOperationException("Callback exception escaped or stopped subsequent subscribers.");
                    manager.Close();
                    if (manager.IsOpen) throw new InvalidOperationException("Listener did not stop.");
                    manager.Open();
                    if (!manager.IsOpen) throw new InvalidOperationException("Listener did not reopen.");
                    manager.Close();
                }
                finally { release.Set(); }
            }
        }
        private static void VerifyAutomaticEnrollment()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            int port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            using (var manager = new SadrScaleManager { Port = port, ErrorLogEnabled = false })
            {
                if (manager.AutoConnectEnabled) throw new InvalidOperationException("Automatic admission must be opt-in.");
                manager.Open();
                try
                {
                    using (var transport = new TcpClient())
                    {
                        transport.Connect(IPAddress.Loopback, port);
                        Thread.Sleep(1000);
                        if (manager.GetConnectionState(IPAddress.Loopback).State != ScaleConnectionState.NotConnected)
                            throw new InvalidOperationException("Manual admission registered an unsolicited TCP connection.");
                    }
                }
                finally { manager.Close(); }

                manager.AutoConnectEnabled = true;
                manager.Open();
                try
                {
                    using (var transport = new TcpClient())
                    {
                        transport.Connect(IPAddress.Loopback, port);
                        if (!SpinWait.SpinUntil(() => manager.GetConnectionState(IPAddress.Loopback).State ==
                            ScaleConnectionState.Authenticating, 5000))
                            throw new InvalidOperationException("Automatic admission did not begin the managed handshake.");
                        if (manager.Disconnect(IPAddress.Loopback).State != ScaleConnectionState.NotConnected)
                            throw new InvalidOperationException("Explicit disconnect did not revoke automatic registration.");
                    }
                    using (var transport = new TcpClient())
                    {
                        transport.Connect(IPAddress.Loopback, port);
                        Thread.Sleep(1000);
                        if (manager.GetConnectionState(IPAddress.Loopback).State != ScaleConnectionState.NotConnected)
                            throw new InvalidOperationException("Automatic admission ignored explicit disconnect.");
                        using (var cancel = new CancellationTokenSource())
                        {
                            var attempt = manager.ConnectAsync(IPAddress.Loopback, cancel.Token);
                            if (!SpinWait.SpinUntil(() => manager.GetConnectionState(IPAddress.Loopback).State ==
                                ScaleConnectionState.Authenticating, 5000))
                                throw new InvalidOperationException("Explicit Connect did not override the automatic exclusion.");
                            cancel.Cancel();
                            if (!attempt.Wait(3000) || attempt.Result.State != ScaleConnectionState.Cancelled)
                                throw new InvalidOperationException("Explicit cancellation failed in automatic mode.");
                        }
                    }
                }
                finally { manager.Close(); }
            }
        }
        private static void VerifyDurableReturnOrdering()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            int port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            string id = Guid.NewGuid().ToString("N");
            var published = new List<string>();
            using (var manager = new SadrScaleManager { Port = port, AutoConnectEnabled = true, ErrorLogEnabled = true, ErrorLogCompactMode = true })
            {
                try
                {
                manager.InvoiceReceived += (scale, invoice) =>
                {
                    if (scale.DeviceId != id) return;
                    lock (published) published.Add(invoice.InvoiceType == InvoiceType.CancelInvoice
                        ? "R" + invoice.Factor_Number + ":" + invoice.OriginalSaleConfirmed
                        : "S" + invoice.Factor_Number);
                };
                manager.Open();
                using (var peer = new SmokeScalePeer(port, id))
                {
                    peer.Authenticate(manager);
                    peer.SendSale(ReturnRecord(3, 0, 105, 1) + ReturnRecord(4, 1, 105, 0) +
                        ReturnRecord(5, 0, 105, 0), "105,105,105,");
                    // Partial return 106 is acknowledged before process-lifecycle restart.
                    peer.SendSale(ReturnRecord(3, 0, 106, 1), "106,");
                    peer.SendSale(SalePacket(901, "25001000000106"), "901,901,901,");
                    if (!SpinWait.SpinUntil(() => { lock (published) return published.Count >= 1; }, 4000))
                        throw new InvalidOperationException("Original sale callback did not arrive.");
                    lock (published)
                        if (published.Count != 1 || published[0] != "S901")
                            throw new InvalidOperationException("A larger FID incorrectly released an unknown original.");
                    if (!SpinWait.SpinUntil(() =>
                    {
                        List<uint> fids;
                        return manager.GetPendingReturnReferences().TryGetValue(id, out fids) && fids.Contains(105);
                    }, 2000)) throw new InvalidOperationException("Complete return not deferred.");
                    manager.Close();
                }
                manager.Open();
                using (var peer = new SmokeScalePeer(port, id))
                {
                    peer.Authenticate(manager);
                    // Reconstruct the ACKed partial after reopen; original FID 106
                    // must be recognized from the persisted history (receipt was 901).
                    peer.SendSale(ReturnRecord(4, 1, 106, 0) + ReturnRecord(5, 0, 106, 0), "106,106,");
                    if (!SpinWait.SpinUntil(() => { lock (published) return published.Count >= 2; }, 4000))
                        throw new InvalidOperationException("Recovered partial or delivered FID history not released.");
                    peer.SendSale(SalePacket(900, "25001000000105"), "900,900,900,");
                    if (!SpinWait.SpinUntil(() => { lock (published) return published.Count >= 4; }, 4000))
                        throw new InvalidOperationException("Recovered deferred return was not released.");
                    lock (published)
                        if (!published.SequenceEqual(new[] { "S901", "R106:True", "S900", "R105:True" }))
                            throw new InvalidOperationException("Sale/return ordering mismatch: " + string.Join(",", published));
                }
                manager.Close();
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException("Durable return smoke failed; log folder: " +
                        manager.LogFolder + "; test device: " + id + "; port: " + port, ex);
                }
            }
        }

        private static string WireRecord(int type, int line, int plu, int quantity, int price, int total,
            string name, int receipt, string barcode)
        {
            return string.Join("\t", new[] { type.ToString(), line.ToString(), plu.ToString(), "0",
                quantity.ToString(), price.ToString(), total.ToString(), name, "", receipt.ToString(),
                barcode, "0", "0", "0", "1405:9:22:12:0:0" }) + "\n";
        }
        private static string ReturnRecord(int type, int line, int fid, int count)
        { return WireRecord(type, line, 0, count, 0, 0, "", fid, ""); }
        private static string SalePacket(int receipt, string barcode)
        {
            return WireRecord(1, 0, 0, 1, 0, 100, "Operator", receipt, barcode) +
                WireRecord(0, 1, 1, 1, 100, 100, "Product", receipt, "1") +
                WireRecord(2, 0, 0, 0, 0, 0, "", receipt, barcode);
        }

        private sealed class SmokeScalePeer : IDisposable
        {
            private readonly TcpClient client;
            private readonly NetworkStream stream;
            private readonly string id;
            private string buffer = "";
            private readonly Queue<string> recentFrames = new Queue<string>();
            internal SmokeScalePeer(int port, string id)
            {
                this.id = id;
                client = new TcpClient();
                client.NoDelay = true;
                client.Connect(IPAddress.Loopback, port);
                stream = client.GetStream();
                stream.WriteTimeout = 2000;
            }
            private void Send(int key, string value)
            {
                byte[] bytes = Encoding.ASCII.GetBytes("*~~key=" + key + "~value=" + value + "~~*");
                stream.Write(bytes, 0, bytes.Length);
            }
            internal void Authenticate(SadrScaleManager manager)
            {
                WaitFrame(1, "Connect");
                Send(20, "u=root,p=12345678,id=" + id + ",name=PLUS,upgrademode=0");
                WaitFrame(2, "");
                Send(2, "");
                if (!SpinWait.SpinUntil(() => manager.GetConnectionState(IPAddress.Loopback).IsConnected, 4000))
                    throw new InvalidOperationException("Return smoke scale did not authenticate.");
            }
            internal void SendSale(string value, string ack)
            {
                Send(11, value);
                WaitFrame(4, ack);
            }
            private void WaitFrame(int expectedKey, string expectedValue)
            {
                var timer = Stopwatch.StartNew();
                byte[] bytes = new byte[4096];
                while (timer.ElapsedMilliseconds < 5000)
                {
                    if (stream.DataAvailable)
                    {
                        int count = stream.Read(bytes, 0, bytes.Length);
                        if (count == 0) throw new IOException("Return smoke socket closed.");
                        buffer += Encoding.ASCII.GetString(bytes, 0, count);
                    }
                    int start = buffer.IndexOf("*~~key=", StringComparison.Ordinal);
                    int end = start < 0 ? -1 : buffer.IndexOf("~~*", start + 7, StringComparison.Ordinal);
                    if (end < 0) { Thread.Sleep(10); continue; }
                    string frame = buffer.Substring(start + 7, end - start - 7);
                    buffer = buffer.Substring(end + 3);
                    int separator = frame.IndexOf("~value=", StringComparison.Ordinal);
                    int key;
                    if (separator < 0 || !int.TryParse(frame.Substring(0, separator), out key)) continue;
                    string value = frame.Substring(separator + 7);
                    recentFrames.Enqueue("key=" + key + ", value=" + value);
                    if (recentFrames.Count > 12) recentFrames.Dequeue();
                    if (key == expectedKey && value == expectedValue) return;
                    if (key == 1 && value == "isAlive") Send(3, "Command Nothing");
                    if (key == 8) Send(8, value == "End" ? "Confirm" : "Data");
                    if (key == 100) throw new InvalidOperationException("Return smoke device error: " + value);
                }
                throw new TimeoutException("Return smoke did not receive key " + expectedKey + " value " + expectedValue +
                    "; recent frames: " + string.Join(" | ", recentFrames));
            }
            public void Dispose() { client.Close(); }
        }
    }
}
