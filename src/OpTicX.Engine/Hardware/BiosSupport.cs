using System;

namespace OpTicX.Engine.Hardware
{
    /// <summary>Where each maker publishes its BIOS updates. Only the front door of the maker's own support site: links to one model's page change too often. Nothing about the PC goes in the address.</summary>
    public static class BiosSupport
    {
        // First match wins. The name is the start of what the board reports: "ASUSTeK COMPUTER INC.", "Micro-Star International Co., Ltd."…
        static readonly string[,] Sites =
        {
            { "ASUS", "https://www.asus.com/support/" },
            { "ASRock", "https://www.asrock.com/support/index.asp" },
            { "Gigabyte", "https://www.gigabyte.com/Support" },
            { "Micro-Star", "https://www.msi.com/support" },
            { "MSI", "https://www.msi.com/support" },
            { "BIOSTAR", "https://www.biostar.com.tw/" },
            { "EVGA", "https://www.evga.com/support/download/" },
            { "NZXT", "https://nzxt.com/support" },
            { "Dell", "https://www.dell.com/support/home" },
            { "Alienware", "https://www.dell.com/support/home" },
            { "HP", "https://support.hp.com/drivers" },
            { "Hewlett", "https://support.hp.com/drivers" },
            { "LENOVO", "https://support.lenovo.com/" },
            { "Acer", "https://www.acer.com/support" },
            { "Microsoft", "https://support.microsoft.com/surface" },
        };

        /// <summary>Null = a maker OpTicX does not know: better no button than a guess.</summary>
        public static string Url(string boardMaker)
        {
            var m = boardMaker?.Trim() ?? "";
            for (var i = 0; i < Sites.GetLength(0); i++)
                if (m.StartsWith(Sites[i, 0], StringComparison.OrdinalIgnoreCase)) return Sites[i, 1];
            return null;
        }
    }
}
