using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using SibeSadr;
using SadrCommunicationDiagnostics;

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
                    using (var server = new SibeSadr_Server { Port = 0 })
                    {
                        if (server.SalesMode != SalesReceiveMode.ApplicationManaged) throw new InvalidOperationException("Runtime default changed.");
                        if (server.ConnectionMode != PlusConnectionMode.Automatic) throw new InvalidOperationException("Runtime connection default changed.");
                        if (server.NetworkProfile != ScaleNetworkProfile.Standard) throw new InvalidOperationException("Runtime network profile default changed.");
                        server.ErrorLogEnabled = false;
                        server.ErrorLogCompactMode = true;
                        if (server.ErrorLogEnabled || !server.ErrorLogCompactMode)
                            throw new InvalidOperationException("Diagnostic policy selection failed.");
                        server.NetworkProfile = ScaleNetworkProfile.HighDensity;
                        if (server.NetworkProfile != ScaleNetworkProfile.HighDensity) throw new InvalidOperationException("Network profile selection failed.");
                        server.ConnectionMode = PlusConnectionMode.Manual;
                        server.TransportAccepted += device => { };
                        server.SalesMode = SalesReceiveMode.AutomaticAck;
                        server.CompleteInvoiceReceived += (device, invoice) => { };
                        server.Open();
                        if (!server.IsOpen) throw new InvalidOperationException("Listener did not start.");
                        server.Close();
                        server.SalesMode = SalesReceiveMode.NoAck;
                        server.ConnectionMode = PlusConnectionMode.Automatic;
                        server.NetworkProfile = ScaleNetworkProfile.Standard;
                    }
                    var assembly = typeof(SibeSadr_Server).Assembly;
                    if (assembly.GetReferencedAssemblies().Any(r => r.Name == "SadrScales.Runtime" || r.Name == "SadrSQLConnection" || r.Name == "SadrLabelScale"))
                        throw new InvalidOperationException("Unexpected application or scale driver dependency.");
                    File.WriteAllText(args[1], "PASS: Designer initialization, Persian product grid, 140 hotkey mappings, protected public API, listener lifecycle. " + assembly.FullName);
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
            try { Application.Run(new TesterForm()); }
            finally { CommunicationDiagnostics.Shutdown(); }
            return 0;
        }
    }
}
