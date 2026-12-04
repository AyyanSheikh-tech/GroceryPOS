using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using GroceryPOS.BLL;

namespace GroceryPOS.UI
{
    // ---------------------------------------------------------------- Suppliers
    public class SuppliersPage : UserControl
    {
        readonly DataGridView grid = new DataGridView();
        readonly TextBox txtSearch = new TextBox { Width = 240 };

        public SuppliersPage()
        {
            Ui.StyleGrid(grid);
            grid.Dock = DockStyle.Fill;
            grid.DataBindingComplete += (s, e) => Ui.Hide(grid, "SupplierId");
            grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) Ui.Try(Edit); };

            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 52, Padding = new Padding(0, 6, 0, 0) };
            var lbl = Ui.Lbl("Search:"); lbl.Margin = new Padding(0, 8, 6, 0);
            txtSearch.Margin = new Padding(3, 3, 16, 3);
            var bAdd = Ui.Btn("+ Add Supplier", Theme.Primary, 140);
            var bEdit = Ui.Btn("Edit", Theme.Sidebar, 80);
            var bDel = Ui.Btn("Delete", Theme.Danger, 90);
            bAdd.Click += (s, e) => Ui.Try(AddNew);
            bEdit.Click += (s, e) => Ui.Try(Edit);
            bDel.Click += (s, e) => Ui.Try(Delete);
            txtSearch.TextChanged += (s, e) => Ui.Try(Reload);
            bar.Controls.AddRange(new Control[] { lbl, txtSearch, bAdd, bEdit, bDel });

            Controls.Add(grid);
            Controls.Add(bar);
            Controls.Add(Ui.Title("Suppliers"));
            Ui.Try(Reload);
        }

        void Reload() { grid.DataSource = SupplierBll.GetAll(txtSearch.Text.Trim()); }

        DataRow Selected()
        {
            var drv = grid.CurrentRow == null ? null : grid.CurrentRow.DataBoundItem as DataRowView;
            if (drv == null) throw new AppException("Please select a supplier from the list first.");
            return drv.Row;
        }

        void AddNew() { using (var d = new SupplierDialog(null)) if (d.ShowDialog(this) == DialogResult.OK) Reload(); }
        void Edit() { using (var d = new SupplierDialog(Selected())) if (d.ShowDialog(this) == DialogResult.OK) Reload(); }

        void Delete()
        {
            DataRow r = Selected();
            if (!Msg.Confirm("Delete supplier \"" + r["Name"] + "\"?\nOld purchase records will not be affected.")) return;
            SupplierBll.Delete(Convert.ToInt32(r["SupplierId"]));
            Reload();
        }
    }

    public class SupplierDialog : FormDialog
    {
        readonly int _id;
        readonly TextBox txtName = new TextBox();
        readonly TextBox txtPhone = new TextBox();

        public SupplierDialog(DataRow row) : base(row == null ? "Add Supplier" : "Edit Supplier", 440)
        {
            _id = row == null ? 0 : Convert.ToInt32(row["SupplierId"]);
            AddRow("Name *", txtName);
            AddRow("Phone (optional)", txtPhone);
            if (row != null)
            {
                txtName.Text = Convert.ToString(row["Name"]);
                txtPhone.Text = Convert.ToString(row["Phone"]);
            }
        }

        protected override bool Save()
        {
            SupplierBll.Save(_id, txtName.Text, txtPhone.Text);
            return true;
        }
    }

    // ---------------------------------------------------------------- Purchases
    public class PurchasesPage : UserControl
    {
        readonly DateTimePicker dtFrom = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 170 };
        readonly DateTimePicker dtTo = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 170 };
        readonly DataGridView grid = new DataGridView();
        readonly Label lblTotal = new Label { Dock = DockStyle.Bottom, Height = 44, TextAlign = ContentAlignment.MiddleRight, Font = Theme.Bold };

        public PurchasesPage()
        {
            Ui.StyleGrid(grid);
            grid.Dock = DockStyle.Fill;
            grid.DataBindingComplete += (s, e) =>
            {
                if (grid.Columns.Contains("Date")) grid.Columns["Date"].DefaultCellStyle.Format = "dd-MMM-yyyy  HH:mm";
                Ui.Fmt(grid, "0.###", "Qty");
                Ui.Fmt(grid, "N2", "Cost Price", "Total");
            };

            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 52, Padding = new Padding(0, 6, 0, 0) };
            var l1 = Ui.Lbl("From:"); l1.Margin = new Padding(0, 8, 6, 0);
            var l2 = Ui.Lbl("To:"); l2.Margin = new Padding(12, 8, 6, 0);
            dtFrom.Value = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            dtFrom.Margin = new Padding(3, 3, 3, 3);
            dtTo.Margin = new Padding(3, 3, 16, 3);
            var bShow = Ui.Btn("Show", Theme.Primary, 90);
            var bMonth = Ui.Btn("This month", Theme.Sidebar, 130);
            bShow.Click += (s, e) => Ui.Try(Run);
            bMonth.Click += (s, e) =>
            {
                dtFrom.Value = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
                dtTo.Value = DateTime.Today;
                Ui.Try(Run);
            };
            bar.Controls.AddRange(new Control[] { l1, dtFrom, l2, dtTo, bShow, bMonth });

            Controls.Add(grid);
            Controls.Add(lblTotal);
            Controls.Add(bar);
            Controls.Add(Ui.Title("Purchases (incoming stock)"));
            Ui.Try(Run);
        }

        void Run()
        {
            if (dtFrom.Value.Date > dtTo.Value.Date)
                throw new AppException("The \"From\" date cannot be after the \"To\" date.");
            DataTable dt = PurchaseBll.List(dtFrom.Value, dtTo.Value);
            grid.DataSource = dt;
            decimal total = 0;
            foreach (DataRow r in dt.Rows) total += Convert.ToDecimal(r["Total"]);
            lblTotal.Text = "Total purchased in this period: " + Ui.Rs(total) + "     (add stock from the Products page)";
        }
    }
}
