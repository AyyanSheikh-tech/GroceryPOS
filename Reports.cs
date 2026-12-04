using System;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using GroceryPOS.BLL;

namespace GroceryPOS.UI
{
    public class ReportsPage : UserControl
    {
        readonly DateTimePicker dtFrom = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 170 };
        readonly DateTimePicker dtTo = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 170 };
        readonly DataGridView grid = new DataGridView();
        Label vBills, vSales, vProfit, vDisc, vCredit;

        public ReportsPage()
        {
            Ui.StyleGrid(grid);
            grid.Dock = DockStyle.Fill;
            grid.DataBindingComplete += (s, e) =>
            {
                if (grid.Columns.Contains("Date")) grid.Columns["Date"].DefaultCellStyle.Format = "dd-MMM-yyyy  HH:mm";
                Ui.Fmt(grid, "N2", "Subtotal", "Discount", "Total", "Paid", "Credit");
            };

            var cards = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 118 };
            cards.Controls.Add(Ui.StatCard("Bills", Theme.Sidebar, out vBills));
            cards.Controls.Add(Ui.StatCard("Total sales", Theme.Primary, out vSales));
            cards.Controls.Add(Ui.StatCard("Profit (after discount)", Color.FromArgb(37, 99, 235), out vProfit));
            cards.Controls.Add(Ui.StatCard("Discounts given", Theme.Warn, out vDisc));
            cards.Controls.Add(Ui.StatCard("Udhaar given", Theme.Danger, out vCredit));

            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 52, Padding = new Padding(0, 6, 0, 0) };
            var l1 = Ui.Lbl("From:"); l1.Margin = new Padding(0, 8, 6, 0);
            var l2 = Ui.Lbl("To:"); l2.Margin = new Padding(12, 8, 6, 0);
            var bShow = Ui.Btn("Show", Theme.Primary, 90);
            var bToday = Ui.Btn("Today", Theme.Sidebar, 90);
            var bMonth = Ui.Btn("This month", Theme.Sidebar, 130);
            var bExport = Ui.Btn("Export CSV", Color.FromArgb(37, 99, 235), 140);
            var bPrint = Ui.Btn("Print Receipt", Theme.Warn, 150);
            bPrint.Click += (s, e) => Ui.Try(PrintSelected);
            dtFrom.Margin = new Padding(3, 3, 3, 3);
            dtTo.Margin = new Padding(3, 3, 16, 3);
            bShow.Click += (s, e) => Ui.Try(Run);
            bToday.Click += (s, e) => { dtFrom.Value = DateTime.Today; dtTo.Value = DateTime.Today; Ui.Try(Run); };
            bMonth.Click += (s, e) =>
            {
                dtFrom.Value = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
                dtTo.Value = DateTime.Today;
                Ui.Try(Run);
            };
            bExport.Click += (s, e) => Ui.Try(Export);
            bar.Controls.AddRange(new Control[] { l1, dtFrom, l2, dtTo, bShow, bToday, bMonth, bExport, bPrint });

            Controls.Add(grid);
            Controls.Add(cards);
            Controls.Add(bar);
            Controls.Add(Ui.Title("Reports"));
            Ui.Try(Run);
        }

        void Run()
        {
            if (dtFrom.Value.Date > dtTo.Value.Date)
                throw new AppException("The \"From\" date cannot be after the \"To\" date.");
            DaySummary s = ReportBll.Summary(dtFrom.Value, dtTo.Value);
            vBills.Text = s.Bills.ToString();
            vSales.Text = Ui.Rs(s.Sales);
            vProfit.Text = Ui.Rs(s.Profit);
            vDisc.Text = Ui.Rs(s.Discount);
            vCredit.Text = Ui.Rs(s.Credit);
            grid.DataSource = ReportBll.Sales(dtFrom.Value, dtTo.Value);
        }

        void PrintSelected()
        {
            var drv = grid.CurrentRow == null ? null : grid.CurrentRow.DataBoundItem as DataRowView;
            if (drv == null) throw new AppException("Please select a bill from the list first.");
            Receipt.Show(Convert.ToInt32(drv["Bill No"]));
        }

        static string Q(string s) { return "\"" + (s ?? "").Replace("\"", "\"\"") + "\""; }

        void Export()
        {
            var dt = grid.DataSource as DataTable;
            if (dt == null || dt.Rows.Count == 0) throw new AppException("There is nothing to export for these dates.");
            using (var sfd = new SaveFileDialog { Filter = "CSV file (*.csv)|*.csv", FileName = "sales_" + DateTime.Now.ToString("yyyyMMdd") + ".csv" })
            {
                if (sfd.ShowDialog() != DialogResult.OK) return;
                var sb = new StringBuilder();
                sb.AppendLine(string.Join(",", dt.Columns.Cast<DataColumn>().Select(c => Q(c.ColumnName))));
                foreach (DataRow r in dt.Rows)
                    sb.AppendLine(string.Join(",", r.ItemArray.Select(v => Q(Convert.ToString(v)))));
                File.WriteAllText(sfd.FileName, sb.ToString(), new UTF8Encoding(true));
                Msg.Info("Saved:\n" + sfd.FileName);
            }
        }
    }
}
