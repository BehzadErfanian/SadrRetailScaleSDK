using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using SibeSadr;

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
                    }
                    using (var server = new SibeSadr_Server { Port = 0 })
                    {
                        if (server.SalesMode != SalesReceiveMode.ApplicationManaged) throw new InvalidOperationException("Runtime default changed.");
                        server.SalesMode = SalesReceiveMode.AutomaticAck;
                        server.CompleteInvoiceReceived += (device, invoice) => { };
                        server.Open();
                        if (!server.IsOpen) throw new InvalidOperationException("Listener did not start.");
                        server.Close();
                        server.SalesMode = SalesReceiveMode.NoAck;
                    }
                    var assembly = typeof(SibeSadr_Server).Assembly;
                    if (assembly.GetReferencedAssemblies().Any(r => r.Name == "SadrScales.Runtime" || r.Name == "SadrSQLConnection" || r.Name == "SadrLabelScale"))
                        throw new InvalidOperationException("Unexpected application or scale driver dependency.");
                    File.WriteAllText(args[1], "PASS: Designer initialization, protected public API, listener lifecycle. " + assembly.FullName);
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
    }
}
