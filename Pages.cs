using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using GroceryPOS.BLL;

namespace GroceryPOS.UI
{
    // ---------------------------------------------------------------- Dashboard
    public class DashboardPage : UserControl
    {
        public DashboardPage()
        {
            DaySummary s = ReportBll.Summary(DateTime.Today, DateTime.Today);
            Label vSales, vProfit, vLow, vUdhaar;
            var cards = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 118 };
            cards.Controls.Add(Ui.StatCard("Today's sales (" + s.Bills + " bills)", Theme.Primary, out vSales));
            cards.Controls.Add(Ui.StatCard("Today's profit", Color.FromArgb(37, 99, 235), out vProfit));
            cards.Controls.Add(Ui.StatCard("Items low in stock", Theme.Warn, out vLow));
            cards.Controls.Add(Ui.StatCard("Udhaar to collect", Theme.Danger, out vUdhaar));
            vSales.Text = Ui.Rs(s.Sales);
            vProfit.Text = Ui.Rs(s.Profit);
            vLow.Text = ReportBll.LowStockCount().ToString();
            vUdhaar.Text = Ui.Rs(ReportBll.TotalUdhaar());

            var lowTitle = new Label { Text = "Items that need restocking", Font = Theme.Bold, Dock = DockStyle.Top, Height = 36, TextAlign = ContentAlignment.BottomLeft };
            var grid = new DataGridView { Dock = DockStyle.Fill };
            Ui.StyleGrid(grid);
            grid.DataBindingComplete += (a, b) =>
            {
                Ui.Hide(grid, "ProductId", "Barcode", "CostPrice");
                Ui.Head(grid, "SalePrice", "Sale Price");
                Ui.Head(grid, "StockQty", "In Stock");
                Ui.Head(grid, "ReorderLevel", "Reorder At");
                Ui.Fmt(grid, "N2", "SalePrice");
                Ui.Fmt(grid, "0.###", "StockQty", "ReorderLevel");
            };
            grid.DataSource = ProductBll.GetAll("", true);

            Controls.Add(grid);
            Controls.Add(lowTitle);
            Controls.Add(cards);
            Controls.Add(Ui.Title("Dashboard"));
        }
    }

    // ---------------------------------------------------------------- Products
    public class ProductsPage : UserControl
    {
        readonly DataGridView grid = new DataGridView();
        readonly TextBox txtSearch = new TextBox { Width = 240 };
        readonly CheckBox chkLow = new CheckBox { Text = "Low stock only", AutoSize = true, Margin = new Padding(12, 8, 16, 0) };

        public ProductsPage()
        {
            Ui.StyleGrid(grid);
            grid.Dock = DockStyle.Fill;
            grid.DataBindingComplete += (s, e) => FormatGrid();
            grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) Ui.Try(Edit); };

            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 52, Padding = new Padding(0, 6, 0, 0) };
            var lbl = Ui.Lbl("Search:"); lbl.Margin = new Padding(0, 8, 6, 0);
            var bAdd = Ui.Btn("+ Add Product", Theme.Primary, 130);
            var bEdit = Ui.Btn("Edit", Theme.Sidebar, 80);
            var bStock = Ui.Btn("Add Stock", Theme.Warn, 110);
            var bDel = Ui.Btn("Delete", Theme.Danger, 90);
            bAdd.Click += (s, e) => Ui.Try(AddNew);
            bEdit.Click += (s, e) => Ui.Try(Edit);
            bStock.Click += (s, e) => Ui.Try(AddStock);
            bDel.Click += (s, e) => Ui.Try(Delete);
            txtSearch.TextChanged += (s, e) => Ui.Try(Reload);
            chkLow.CheckedChanged += (s, e) => Ui.Try(Reload);
            bar.Controls.AddRange(new Control[] { lbl, txtSearch, chkLow, bAdd, bEdit, bStock, bDel });

            Controls.Add(grid);
            Controls.Add(bar);
            Controls.Add(Ui.Title("Products"));
            Ui.Try(Reload);
        }

        void Reload() { grid.DataSource = ProductBll.GetAll(txtSearch.Text.Trim(), chkLow.Checked); }

        void FormatGrid()
        {
            Ui.Hide(grid, "ProductId");
            Ui.Head(grid, "CostPrice", "Cost Price");
            Ui.Head(grid, "SalePrice", "Sale Price");
            Ui.Head(grid, "StockQty", "In Stock");
            Ui.Head(grid, "ReorderLevel", "Reorder At");
            Ui.Fmt(grid, "N2", "CostPrice", "SalePrice");
            Ui.Fmt(grid, "0.###", "StockQty", "ReorderLevel");
            foreach (DataGridViewRow r in grid.Rows)
            {
                decimal st = Convert.ToDecimal(r.Cells["StockQty"].Value);
                decimal ro = Convert.ToDecimal(r.Cells["ReorderLevel"].Value);
                if (st <= ro) r.DefaultCellStyle.BackColor = Color.FromArgb(254, 226, 226);
            }
        }

        DataRow Selected()
        {
            var drv = grid.CurrentRow == null ? null : grid.CurrentRow.DataBoundItem as DataRowView;
            if (drv == null) throw new AppException("Please select a product from the list first.");
            return drv.Row;
        }

        void AddNew() { using (var d = new ProductDialog(null)) if (d.ShowDialog(this) == DialogResult.OK) Reload(); }
        void Edit() { using (var d = new ProductDialog(Selected())) if (d.ShowDialog(this) == DialogResult.OK) Reload(); }
        void AddStock() { using (var d = new StockDialog(Selected())) if (d.ShowDialog(this) == DialogResult.OK) Reload(); }

        void Delete()
        {
            DataRow r = Selected();
            if (!Msg.Confirm("Delete \"" + r["Name"] + "\"?\nOld bills will not be affected.")) return;
            ProductBll.Delete(Convert.ToInt32(r["ProductId"]));
            Reload();
        }
    }

    public class ProductDialog : FormDialog
    {
        readonly int _id;
        readonly TextBox txtName = new TextBox();
        readonly TextBox txtBarcode = new TextBox();
        readonly ComboBox cmbCat = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown };
        readonly ComboBox cmbUnit = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        readonly NumericUpDown numCost = Ui.Money();
        readonly NumericUpDown numPrice = Ui.Money();
        readonly NumericUpDown numStock = Ui.Qty();
        readonly NumericUpDown numReorder = Ui.Qty();

        public ProductDialog(DataRow row) : base(row == null ? "Add Product" : "Edit Product", 470)
        {
            _id = row == null ? 0 : Convert.ToInt32(row["ProductId"]);
            foreach (DataRow c in ProductBll.Categories().Rows) cmbCat.Items.Add(Convert.ToString(c["Name"]));
            cmbUnit.Items.AddRange(new object[] { "kg", "gram", "litre", "pcs", "dozen", "pack", "box" });
            cmbUnit.SelectedIndex = 3;

            AddRow("Product name *", txtName);
            AddRow("Barcode (optional)", txtBarcode);
            AddRow("Category *", cmbCat);
            AddRow("Unit *", cmbUnit);
            AddRow("Cost price (Rs)", numCost);
            AddRow("Sale price (Rs) *", numPrice);
            AddRow("Stock in hand", numStock);
            AddRow("Reorder level", numReorder);

            if (row != null)
            {
                txtName.Text = Convert.ToString(row["Name"]);
                txtBarcode.Text = Convert.ToString(row["Barcode"]);
                cmbCat.Text = Convert.ToString(row["Category"]);
                cmbUnit.SelectedItem = Convert.ToString(row["Unit"]);
                numCost.Value = Convert.ToDecimal(row["CostPrice"]);
                numPrice.Value = Convert.ToDecimal(row["SalePrice"]);
                numStock.Value = Convert.ToDecimal(row["StockQty"]);
                numReorder.Value = Convert.ToDecimal(row["ReorderLevel"]);
            }
        }

        protected override bool Save()
        {
            ProductBll.Save(_id, txtName.Text, txtBarcode.Text, cmbCat.Text, Convert.ToString(cmbUnit.SelectedItem),
                Ui.Num(numCost), Ui.Num(numPrice), Ui.Num(numStock), Ui.Num(numReorder));
            return true;
        }
    }

    public class StockDialog : FormDialog
    {
        readonly int _id;
        readonly NumericUpDown numQty = Ui.Qty();
        readonly NumericUpDown numCost = Ui.Money();
        readonly ComboBox cmbSupplier = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };

        public StockDialog(DataRow row) : base("Add Stock", 450, "Add")
        {
            _id = Convert.ToInt32(row["ProductId"]);
            string unit = Convert.ToString(row["Unit"]);
            numQty.DecimalPlaces = CartLine.AllowsDecimal(unit) ? 3 : 0;
            numCost.Value = Convert.ToDecimal(row["CostPrice"]);
            var name = Ui.Lbl(Convert.ToString(row["Name"]) + "  (now: " + Convert.ToDecimal(row["StockQty"]).ToString("0.###") + " " + unit + ")");
            name.Font = Theme.Bold;
            AddRow("Product", name);
            AddRow("Quantity added (" + unit + ")", numQty);
            AddRow("Cost price (Rs)", numCost);
            AddRow("Supplier (optional)", cmbSupplier);
            DataTable sup = SupplierBll.GetAll("");
            DataRow none = sup.NewRow();
            none["SupplierId"] = 0;
            none["Name"] = "(not selected)";
            sup.Rows.InsertAt(none, 0);
            cmbSupplier.DataSource = sup;
            cmbSupplier.DisplayMember = "Name";
            cmbSupplier.ValueMember = "SupplierId";
        }

        protected override bool Save()
        {
            int? supId = null;
            var drv = cmbSupplier.SelectedItem as DataRowView;
            if (drv != null && Convert.ToInt32(drv["SupplierId"]) > 0) supId = Convert.ToInt32(drv["SupplierId"]);
            ProductBll.AddStock(_id, Ui.Num(numQty), Ui.Num(numCost), supId);
            return true;
        }
    }

    // ---------------------------------------------------------------- Customers
    public class CustomersPage : UserControl
    {
        readonly DataGridView grid = new DataGridView();
        readonly TextBox txtSearch = new TextBox { Width = 240 };

        public CustomersPage()
        {
            Ui.StyleGrid(grid);
            grid.Dock = DockStyle.Fill;
            grid.DataBindingComplete += (s, e) => FormatGrid();

            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 52, Padding = new Padding(0, 6, 0, 0) };
            var lbl = Ui.Lbl("Search:"); lbl.Margin = new Padding(0, 8, 6, 0);
            txtSearch.Margin = new Padding(3, 3, 16, 3);
            var bAdd = Ui.Btn("+ Add Customer", Theme.Primary, 140);
            var bEdit = Ui.Btn("Edit", Theme.Sidebar, 80);
            var bPay = Ui.Btn("Receive Payment", Theme.Warn, 150);
            var bLedger = Ui.Btn("Ledger", Color.FromArgb(37, 99, 235), 90);
            var bDel = Ui.Btn("Delete", Theme.Danger, 90);
            bDel.Visible = Session.User.IsAdmin;
            bAdd.Click += (s, e) => Ui.Try(AddNew);
            bEdit.Click += (s, e) => Ui.Try(Edit);
            bPay.Click += (s, e) => Ui.Try(Pay);
            bLedger.Click += (s, e) => Ui.Try(Ledger);
            bDel.Click += (s, e) => Ui.Try(Delete);
            txtSearch.TextChanged += (s, e) => Ui.Try(Reload);
            bar.Controls.AddRange(new Control[] { lbl, txtSearch, bAdd, bEdit, bPay, bLedger, bDel });

            Controls.Add(grid);
            Controls.Add(bar);
            Controls.Add(Ui.Title("Customers / Udhaar"));
            Ui.Try(Reload);
        }

        void Reload() { grid.DataSource = CustomerBll.GetAll(txtSearch.Text.Trim()); }

        void FormatGrid()
        {
            Ui.Hide(grid, "CustomerId");
            Ui.Head(grid, "Balance", "Udhaar Balance (Rs)");
            Ui.Fmt(grid, "N2", "Balance");
            foreach (DataGridViewRow r in grid.Rows)
                if (Convert.ToDecimal(r.Cells["Balance"].Value) > 0) r.DefaultCellStyle.BackColor = Color.FromArgb(254, 243, 199);
        }

        DataRow Selected()
        {
            var drv = grid.CurrentRow == null ? null : grid.CurrentRow.DataBoundItem as DataRowView;
            if (drv == null) throw new AppException("Please select a customer from the list first.");
            return drv.Row;
        }

        void AddNew() { using (var d = new CustomerDialog(null)) if (d.ShowDialog(this) == DialogResult.OK) Reload(); }
        void Edit() { using (var d = new CustomerDialog(Selected())) if (d.ShowDialog(this) == DialogResult.OK) Reload(); }
        void Pay() { using (var d = new PaymentDialog(Selected())) if (d.ShowDialog(this) == DialogResult.OK) Reload(); }

        void Ledger()
        {
            DataRow r = Selected();
            using (var f = new LedgerForm(Convert.ToInt32(r["CustomerId"]), Convert.ToString(r["Name"]))) f.ShowDialog(this);
        }

        void Delete()
        {
            DataRow r = Selected();
            if (!Msg.Confirm("Delete customer \"" + r["Name"] + "\"?")) return;
            CustomerBll.Delete(Convert.ToInt32(r["CustomerId"]));
            Reload();
        }
    }

    public class CustomerDialog : FormDialog
    {
        readonly int _id;
        readonly TextBox txtName = new TextBox();
        readonly TextBox txtPhone = new TextBox();

        public CustomerDialog(DataRow row) : base(row == null ? "Add Customer" : "Edit Customer", 440)
        {
            _id = row == null ? 0 : Convert.ToInt32(row["CustomerId"]);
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
            CustomerBll.Save(_id, txtName.Text, txtPhone.Text);
            return true;
        }
    }

    public class PaymentDialog : FormDialog
    {
        readonly int _id;
        readonly NumericUpDown numAmount = Ui.Money();

        public PaymentDialog(DataRow row) : base("Receive Payment", 440, "Receive")
        {
            _id = Convert.ToInt32(row["CustomerId"]);
            decimal bal = Convert.ToDecimal(row["Balance"]);
            var name = Ui.Lbl(Convert.ToString(row["Name"])); name.Font = Theme.Bold;
            var owes = Ui.Lbl(Ui.Rs(bal)); owes.ForeColor = Theme.Danger; owes.Font = Theme.Bold;
            AddRow("Customer", name);
            AddRow("Owes now", owes);
            AddRow("Amount received (Rs)", numAmount);
            numAmount.Value = bal;
        }

        protected override bool Save()
        {
            CustomerBll.ReceivePayment(_id, Ui.Num(numAmount));
            Msg.Info("Payment saved.");
            return true;
        }
    }

    public class LedgerForm : Form
    {
        public LedgerForm(int id, string name)
        {
            Text = "Udhaar ledger - " + name;
            Font = Theme.Base;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(760, 480);
            BackColor = Color.White;
            var g = new DataGridView { Dock = DockStyle.Fill };
            Ui.StyleGrid(g);
            g.DataBindingComplete += (s, e) =>
            {
                if (g.Columns.Contains("Date")) g.Columns["Date"].DefaultCellStyle.Format = "dd-MMM-yyyy  HH:mm";
                Ui.Fmt(g, "N2", "Added", "Received");
            };
            g.DataSource = CustomerBll.Ledger(id);
            var lbl = new Label
            {
                Text = "Balance owed: " + Ui.Rs(CustomerBll.Balance(id)), Dock = DockStyle.Top, Height = 46,
                Font = Theme.Bold, Padding = new Padding(12, 14, 0, 0)
            };
            Controls.Add(g);
            Controls.Add(lbl);
        }
    }
}
