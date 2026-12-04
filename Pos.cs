using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using GroceryPOS.BLL;

namespace GroceryPOS.UI
{
    public class QtyDialog : FormDialog
    {
        readonly NumericUpDown num = Ui.Qty();
        readonly decimal _stock;
        public decimal Qty;

        public QtyDialog(string name, string unit, decimal stock) : base("How much?", 420, "Add to bill")
        {
            _stock = stock;
            bool dec = CartLine.AllowsDecimal(unit);
            num.DecimalPlaces = dec ? 3 : 0;
            num.Minimum = dec ? 0.001m : 1m;
            num.Maximum = stock;
            num.Value = 1m <= stock ? 1m : stock;
            var item = Ui.Lbl(name); item.Font = Theme.Bold;
            AddRow("Item", item);
            AddRow("Quantity (" + unit + ")", num);
            AddRow("In stock", Ui.Lbl(stock.ToString("0.###") + " " + unit));
            Shown += (s, e) => { num.Focus(); num.Select(0, num.Text.Length); };
        }

        protected override bool Save()
        {
            Qty = Ui.Num(num);
            if (Qty <= 0) throw new AppException("Please enter a quantity greater than zero.");
            if (Qty > _stock) throw new AppException("Only " + _stock.ToString("0.###") + " is available in stock.");
            return true;
        }
    }

    public class PosPage : UserControl
    {
        readonly List<CartLine> cart = new List<CartLine>();
        readonly TextBox txtSearch = new TextBox { Dock = DockStyle.Top };
        readonly EnterGrid gridP = new EnterGrid();
        readonly DataGridView gridC = new DataGridView();
        readonly NumericUpDown numDisc = Ui.Money();
        readonly NumericUpDown numPaid = Ui.Money();
        readonly ComboBox cmbCust = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        readonly Label lblSub = new Label { AutoSize = false, Height = 28, TextAlign = ContentAlignment.MiddleRight, Font = Theme.Bold };
        readonly Label lblTotal = new Label { AutoSize = false, Height = 44, TextAlign = ContentAlignment.MiddleRight, Font = new Font("Segoe UI", 20f, FontStyle.Bold), ForeColor = Theme.Primary };
        readonly Label lblInfo = new Label { AutoSize = false, Height = 26, TextAlign = ContentAlignment.MiddleRight, Font = Theme.Bold };
        bool _busy;

        public PosPage()
        {
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.Controls.Add(BuildLeft(), 0, 0);
            root.Controls.Add(BuildRight(), 1, 0);
            Controls.Add(root);
            Ui.Try(() => { LoadProducts(); LoadCustomers(); });
            RefreshCart();
        }

        // ---- left side: product search + list
        Control BuildLeft()
        {
            var card = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(14), Margin = new Padding(0, 0, 10, 0) };
            Ui.StyleGrid(gridP);
            gridP.Dock = DockStyle.Fill;
            gridP.DataBindingComplete += (s, e) =>
            {
                Ui.Hide(gridP, "ProductId", "Barcode", "Category", "CostPrice", "ReorderLevel");
                Ui.Head(gridP, "SalePrice", "Price (Rs)");
                Ui.Head(gridP, "StockQty", "In Stock");
                Ui.Fmt(gridP, "N2", "SalePrice");
                Ui.Fmt(gridP, "0.###", "StockQty");
            };
            gridP.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) Ui.Try(AddFromGrid); };
            gridP.EnterPressed += (s, e) => Ui.Try(AddFromGrid);

            txtSearch.Font = new Font("Segoe UI", 13f);
            txtSearch.TextChanged += (s, e) => Ui.Try(LoadProducts);
            txtSearch.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                Ui.Try(() =>
                {
                    if (gridP.Rows.Count == 1)
                    {
                        gridP.CurrentCell = gridP.Rows[0].Cells[gridP.Columns["Name"].Index];
                        AddFromGrid();
                    }
                    else if (gridP.Rows.Count > 1) gridP.Focus();
                });
            };

            var hint = new Label { Text = "Search by name or scan barcode, press Enter. Double-click an item to add it.", Dock = DockStyle.Top, Height = 28, ForeColor = Theme.Muted };
            var spacer = new Panel { Dock = DockStyle.Top, Height = 8 };
            card.Controls.Add(gridP);
            card.Controls.Add(spacer);
            card.Controls.Add(txtSearch);
            card.Controls.Add(hint);
            return card;
        }

        // ---- right side: bill
        Control BuildRight()
        {
            var card = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(14) };

            Ui.StyleGrid(gridC);
            gridC.Dock = DockStyle.Fill;
            gridC.ReadOnly = false;
            gridC.Columns.Add("Item", "Item");
            gridC.Columns.Add("Qty", "Qty (edit)");
            gridC.Columns.Add("Unit", "Unit");
            gridC.Columns.Add("Price", "Price");
            gridC.Columns.Add("Total", "Total");
            foreach (DataGridViewColumn c in gridC.Columns)
            {
                c.SortMode = DataGridViewColumnSortMode.NotSortable;
                c.ReadOnly = c.Name != "Qty";
                if (c.Name == "Qty" || c.Name == "Price" || c.Name == "Total") { c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter; c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter; }
            }
            gridC.Columns["Item"].FillWeight = 160;
            gridC.Columns["Qty"].DefaultCellStyle.BackColor = Color.FromArgb(254, 249, 195);
            gridC.CellEndEdit += (s, e) => OnQtyEdited(e.RowIndex);
            gridC.KeyDown += (s, e) => { if (e.KeyCode == Keys.Delete && !gridC.IsCurrentCellInEditMode) RemoveSelected(); };

            var title = new Label { Text = "Current bill", Font = Theme.Bold, Dock = DockStyle.Top, Height = 30 };

            var bottom = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 306, ColumnCount = 2, Padding = new Padding(0, 8, 0, 0) };
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            int r = 0;
            Action<string, Control, int> add = (label, c, h) =>
            {
                bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, h));
                var l = Ui.Lbl(label);
                l.Anchor = AnchorStyles.Left;
                c.Anchor = AnchorStyles.Left | AnchorStyles.Right;
                bottom.Controls.Add(l, 0, r);
                bottom.Controls.Add(c, 1, r);
                r++;
            };
            add("Subtotal", lblSub, 34);
            add("Discount (Rs)", numDisc, 40);
            add("TOTAL", lblTotal, 52);
            add("Customer", cmbCust, 40);
            add("Amount received", numPaid, 40);
            add("", lblInfo, 32);

            var btnRow = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 6, 0, 0) };
            var bPay = Ui.Btn("Complete Sale", Theme.Primary, 170, 46);
            var bRemove = Ui.Btn("Remove item", Theme.Warn, 120, 46);
            var bClear = Ui.Btn("Clear", Theme.Muted, 80, 46);
            bPay.Click += (s, e) => Ui.Try(Checkout);
            bRemove.Click += (s, e) => RemoveSelected();
            bClear.Click += (s, e) => ClearBill();
            btnRow.Controls.AddRange(new Control[] { bPay, bRemove, bClear });
            bottom.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
            bottom.Controls.Add(btnRow, 0, r);
            bottom.SetColumnSpan(btnRow, 2);

            numDisc.ValueChanged += (s, e) => { if (!_busy) UpdateTotals(); };
            numPaid.ValueChanged += (s, e) => { if (!_busy) ShowInfo(); };

            card.Controls.Add(gridC);
            card.Controls.Add(title);
            card.Controls.Add(bottom);
            return card;
        }

        void LoadProducts()
        {
            gridP.DataSource = ProductBll.GetAll(txtSearch.Text.Trim(), false);
        }

        void LoadCustomers()
        {
            DataTable dt = CustomerBll.GetAll("");
            DataRow dr = dt.NewRow();
            dr["CustomerId"] = 0;
            dr["Name"] = "Walk-in customer (no udhaar)";
            dt.Rows.InsertAt(dr, 0);
            cmbCust.DisplayMember = "Name";
            cmbCust.ValueMember = "CustomerId";
            cmbCust.DataSource = dt;
            cmbCust.SelectedIndex = 0;
        }

        void AddFromGrid()
        {
            var drv = gridP.CurrentRow == null ? null : gridP.CurrentRow.DataBoundItem as DataRowView;
            if (drv == null) return;
            DataRow r = drv.Row;
            int id = Convert.ToInt32(r["ProductId"]);
            string name = Convert.ToString(r["Name"]);
            string unit = Convert.ToString(r["Unit"]);
            decimal stock = Convert.ToDecimal(r["StockQty"]);
            if (stock <= 0) throw new AppException("\"" + name + "\" is out of stock.");

            decimal qty;
            using (var d = new QtyDialog(name, unit, stock))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                qty = d.Qty;
            }

            CartLine line = cart.Find(x => x.ProductId == id);
            decimal newQty = (line == null ? 0m : line.Qty) + qty;
            if (newQty > stock)
                throw new AppException("Only " + stock.ToString("0.###") + " " + unit + " of \"" + name + "\" is in stock.");
            if (line == null)
                cart.Add(new CartLine
                {
                    ProductId = id, Name = name, Unit = unit, Qty = qty, Stock = stock,
                    Price = Convert.ToDecimal(r["SalePrice"]), Cost = Convert.ToDecimal(r["CostPrice"])
                });
            else line.Qty = newQty;

            RefreshCart();
            txtSearch.SelectAll();
            txtSearch.Focus();
        }

        void OnQtyEdited(int row)
        {
            if (row < 0 || row >= cart.Count) return;
            CartLine line = cart[row];
            decimal q;
            string txt = Convert.ToString(gridC.Rows[row].Cells["Qty"].Value);
            if (!decimal.TryParse(txt, out q) || q <= 0)
                Msg.Warn("Please type a valid quantity (more than zero).");
            else if (q > line.Stock)
                Msg.Warn("Only " + line.Stock.ToString("0.###") + " " + line.Unit + " of \"" + line.Name + "\" is in stock.");
            else if (!CartLine.AllowsDecimal(line.Unit) && q != Math.Floor(q))
                Msg.Warn("\"" + line.Name + "\" can only be sold in whole numbers.");
            else
                line.Qty = q;
            BeginInvoke(new Action(RefreshCart));
        }

        void RemoveSelected()
        {
            if (gridC.CurrentRow == null) return;
            int i = gridC.CurrentRow.Index;
            if (i < 0 || i >= cart.Count) return;
            cart.RemoveAt(i);
            RefreshCart();
        }

        void ClearBill()
        {
            if (cart.Count > 0 && !Msg.Confirm("Clear the whole bill?")) return;
            cart.Clear();
            numDisc.Value = 0;
            RefreshCart();
        }

        void RefreshCart()
        {
            gridC.Rows.Clear();
            foreach (CartLine l in cart)
                gridC.Rows.Add(l.Name, l.Qty.ToString("0.###"), l.Unit, l.Price.ToString("N2"), l.Total.ToString("N2"));
            UpdateTotals();
        }

        void UpdateTotals()
        {
            bool prev = _busy;
            _busy = true;
            try
            {
                decimal sub = cart.Sum(x => x.Total);
                decimal disc = Ui.Num(numDisc);
                if (disc > sub) { disc = sub; numDisc.Value = sub; }
                decimal total = sub - disc;
                lblSub.Text = Ui.Rs(sub);
                lblTotal.Text = Ui.Rs(total);
                numPaid.Value = Math.Min(Math.Round(total, 2), numPaid.Maximum);
                ShowInfo();
            }
            finally { _busy = prev; }
        }

        void ShowInfo()
        {
            if (cart.Count == 0) { lblInfo.Text = ""; return; }
            decimal total = cart.Sum(x => x.Total) - Ui.Num(numDisc);
            decimal paid = Ui.Num(numPaid);
            if (paid >= total)
            {
                lblInfo.ForeColor = Theme.Primary;
                lblInfo.Text = "Change to return: " + Ui.Rs(paid - total);
            }
            else
            {
                lblInfo.ForeColor = Theme.Danger;
                lblInfo.Text = "Udhaar (remaining): " + Ui.Rs(total - paid);
            }
        }

        void Checkout()
        {
            int? custId = null;
            var drv = cmbCust.SelectedItem as DataRowView;
            if (drv != null)
            {
                int id = Convert.ToInt32(drv["CustomerId"]);
                if (id > 0) custId = id;
            }

            CheckoutResult res = SaleBll.Checkout(cart, custId, Ui.Num(numDisc), Ui.Num(numPaid));

            string msg = "Sale completed!\n\nBill no: " + res.SaleId + "\nTotal: " + Ui.Rs(res.Total);
            if (res.Change > 0) msg += "\nChange to return: " + Ui.Rs(res.Change);
            if (res.Credit > 0) msg += "\nAdded to udhaar: " + Ui.Rs(res.Credit);
            bool printIt = Msg.Confirm(msg + "\n\nDo you want to print the receipt?");

            cart.Clear();
            numDisc.Value = 0;
            RefreshCart();
            LoadProducts();
            LoadCustomers();
            txtSearch.Clear();
            txtSearch.Focus();
            if (printIt) Ui.Try(() => Receipt.Show(res.SaleId));
        }
    }
}
