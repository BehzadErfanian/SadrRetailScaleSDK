using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using SadrScaleSDK;
using System.Net;
using System.Net.Sockets;
using System.Threading;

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
                    VerifyPublicLifecycle();
                    VerifyAutomaticEnrollment();
                    var assembly = typeof(SadrScaleManager).Assembly;
                    if (assembly.GetReferencedAssemblies().Any(r => r.Name == "SadrScales.Runtime" || r.Name == "SadrSQLConnection" || r.Name == "SadrLabelScale"))
                        throw new InvalidOperationException("Unexpected application or scale driver dependency.");
                    File.WriteAllText(args[1], "PASS: Designer initialization, Persian product grid, 140 hotkey mappings, virtual sales filter, connection target selection, protected public API, listener lifecycle, offline rejection, duplicate connect, cancellation, isolated callbacks and opt-in automatic enrollment. " + assembly.FullName);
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
    }
}
