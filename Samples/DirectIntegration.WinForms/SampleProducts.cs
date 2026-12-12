using System.Collections.Generic;
using SibeSadr;

namespace SadrRetailScaleSDK.Direct
{
    // Reusable, deterministic test data. Prices are raw values passed to PLU.Price.
    // Nothing is sent until a developer chooses an explicit send operation.
    internal static class SampleProducts
    {
        internal static List<PLU> Create()
        {
            return new List<PLU>
            {
                new PLU { ID = 1, Barcode = "1001", VirtualCode = "1001", Name = "سیب قرمز", Price = 85000, Plu_Type = PLUType.Weight },
                new PLU { ID = 2, Barcode = "1002", VirtualCode = "1002", Name = "پرتقال", Price = 120000, Plu_Type = PLUType.Weight },
                new PLU { ID = 3, Barcode = "1003", VirtualCode = "1003", Name = "خیار", Price = 65000, Plu_Type = PLUType.Weight },
                new PLU { ID = 4, Barcode = "1004", VirtualCode = "1004", Name = "آب معدنی", Price = 18000, Plu_Type = PLUType.Quantity },
                new PLU { ID = 5, Barcode = "1005", VirtualCode = "1005", Name = "شیر پاکتی", Price = 45000, Plu_Type = PLUType.Quantity },
                new PLU { ID = 6, Barcode = "1006", VirtualCode = "1006", Name = "ماست", Price = 70000, Plu_Type = PLUType.Quantity }
            };
        }
    }
}
