using Anvil.TestHarness.Common.Output;
using Anvil.TestHarness.Slot;
using Anvil.TestHarness.Slot.Output;
using Anvil.TestHarness.Slot.Stats;
using OfficeOpenXml;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Plugin
{
    public class Output : AnvilExcelOutput
    {
        public override ITestDataWriter<AnvilEventState> CreateTestDataWriter()
        {
            return new TestDataWriter();
        }

        public override void ExtendWorkbook(ExcelPackage xl, AnvilStatsSummary data)
        {
            var summary = data as StatsSummary;
            if (summary != null)
            {
                CaptureExceptions(() => CreateCustomStats(xl, summary));
            }
        }

        public void CreateCustomStats(ExcelPackage xl, StatsSummary data)
        {
            var ws = CreateWorksheet(xl, "GameStats");
            var start = new ExcelCellAddress("A1");
            var iter = new ExcelCursor(start) { DefaultDirection = XLDir.Right };


            AutoFitColumns(ws, iter.GetTotalAddressRange());
        }

        private static decimal SafeDiv(decimal l, decimal r)
        {
            if (l == 0 || r == 0)
                return 0;

            return l / r;
        }

        private void FormatAsSmallPercentage(ExcelWorksheet ws, ExcelCursor iter)
        {
            ws.Cells[iter.GetCurrent()].Style.Numberformat.Format = "#0.000%";
        }

        private void FormatAsBold(ExcelWorksheet ws, ExcelCursor iter, bool markAsBold = true)
        {
            ws.Cells[iter.GetCurrent()].Style.Font.Bold = markAsBold;
        }

    }
}
