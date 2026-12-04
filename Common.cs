using System;
using System.Drawing;
using System.Windows.Forms;

namespace GroceryPOS.UI
{
    public static class Theme
    {
        public static readonly Color Primary = Color.FromArgb(22, 163, 74);
        public static readonly Color Sidebar = Color.FromArgb(17, 24, 39);
        public static readonly Color SidebarHover = Color.FromArgb(55, 65, 81);
        public static readonly Color Bg = Color.FromArgb(243, 244, 246);
        public static readonly Color Text = Color.FromArgb(17, 24, 39);
        public static readonly Color Muted = Color.FromArgb(107, 114, 128);
        public static readonly Color Danger = Color.FromArgb(220, 38, 38);
        public static readonly Color Warn = Color.FromArgb(217, 119, 6);
        public static readonly Font Base = new Font("Segoe UI", 10.5f);
        public static readonly Font Bold = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        public static readonly Font Title = new Font("Segoe UI", 18f, FontStyle.Bold);
    }

    public static class Msg
    {
        const string T = "Grocery POS";
        public static void Info(string m) { MessageBox.Show(m, T, MessageBoxButtons.OK, MessageBoxIcon.Information); }
        public static void Warn(string m) { MessageBox.Show(m, T, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        public static void Error(string m) { MessageBox.Show(m, T, MessageBoxButtons.OK, MessageBoxIcon.Error); }
        public static bool Confirm(string m) { return MessageBox.Show(m, T, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes; }
    }

    /// <summary>DataGridView that lets us handle the Enter key ourselves (instead of moving to the next row).</summary>
    public class EnterGrid : DataGridView
    {
        public event EventHandler EnterPressed;

        void Raise() { var h = EnterPressed; if (h != null) h(this, EventArgs.Empty); }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            if ((keyData & Keys.KeyCode) == Keys.Enter) { Raise(); return true; }
            return base.ProcessDialogKey(keyData);
        }

        protected override bool ProcessDataGridViewKey(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter) { Raise(); return true; }
            return base.ProcessDataGridViewKey(e);
        }
    }

    public static class Ui
    {
        /// <summary>Runs an action; shows friendly messages instead of crashing.</summary>
        public static void Try(Action a)
        {
            try { a(); }
            catch (AppException ex) { Msg.Warn(ex.Message); }
            catch (Exception ex)
            {
                Log.Write(ex);
                Msg.Error("Something went wrong. Please try again.\nIf the problem continues, please contact the support person.");
            }
        }

        public static string Rs(decimal v) { return "Rs " + v.ToString("N2"); }

        public static Button Btn(string text, Color back, int w = 120, int h = 38)
        {
            var b = new Button
            {
                Text = text, BackColor = back, ForeColor = Color.White, FlatStyle = FlatStyle.Flat,
                Width = w, Height = h, MinimumSize = new Size(w, h), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowOnly,
                Padding = new Padding(10, 0, 10, 0), Font = Theme.Bold, Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 8, 0), UseVisualStyleBackColor = false
            };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        public static Label Lbl(string text)
        {
            return new Label { Text = text, AutoSize = true, ForeColor = Theme.Text, Font = Theme.Base };
        }

        public static Label Title(string text)
        {
            return new Label { Text = text, Font = Theme.Title, Dock = DockStyle.Top, Height = 54, ForeColor = Theme.Text };
        }

        public static NumericUpDown Money()
        {
            return new NumericUpDown { DecimalPlaces = 2, Minimum = 0, Maximum = 100000000, ThousandsSeparator = false };
        }

        public static NumericUpDown Qty()
        {
            return new NumericUpDown { DecimalPlaces = 3, Minimum = 0, Maximum = 100000000, ThousandsSeparator = false };
        }

        /// <summary>Reads what is typed in a NumericUpDown (even if the user did not press Tab).</summary>
        public static decimal Num(NumericUpDown n)
        {
            decimal v;
            if (decimal.TryParse(n.Text, out v))
            {
                if (v < n.Minimum) v = n.Minimum;
                if (v > n.Maximum) v = n.Maximum;
                return Math.Round(v, n.DecimalPlaces);
            }
            return n.Value;
        }

        public static void StyleGrid(DataGridView g)
        {
            g.ReadOnly = true;
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.AllowUserToResizeRows = false;
            g.RowHeadersVisible = false;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.MultiSelect = false;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            g.BackgroundColor = Color.White;
            g.BorderStyle = BorderStyle.None;
            g.GridColor = Color.FromArgb(229, 231, 235);
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.ColumnHeadersHeight = 38;
            g.ColumnHeadersDefaultCellStyle.BackColor = Theme.Sidebar;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Sidebar;
            g.ColumnHeadersDefaultCellStyle.Font = Theme.Bold;
            g.DefaultCellStyle.Font = Theme.Base;
            g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(187, 247, 208);
            g.DefaultCellStyle.SelectionForeColor = Theme.Text;
            g.RowTemplate.Height = 34;
            g.DataError += (s, e) => { e.ThrowException = false; };
        }

        public static void Hide(DataGridView g, params string[] cols)
        {
            foreach (string c in cols) if (g.Columns.Contains(c)) g.Columns[c].Visible = false;
        }

        public static void Head(DataGridView g, string col, string text)
        {
            if (g.Columns.Contains(col)) g.Columns[col].HeaderText = text;
        }

        public static void Fmt(DataGridView g, string fmt, params string[] cols)
        {
            foreach (string c in cols)
                if (g.Columns.Contains(c))
                {
                    g.Columns[c].DefaultCellStyle.Format = fmt;
                    g.Columns[c].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                    g.Columns[c].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
                }
        }

        public static Panel StatCard(string title, Color accent, out Label value)
        {
            var p = new Panel { Width = 230, Height = 96, BackColor = Color.White, Margin = new Padding(0, 0, 14, 14) };
            var bar = new Panel { Dock = DockStyle.Left, Width = 6, BackColor = accent };
            value = new Label { Text = "-", Font = new Font("Segoe UI", 17f, FontStyle.Bold), ForeColor = Theme.Text, Left = 18, Top = 12, AutoSize = true };
            var t = new Label { Text = title, ForeColor = Theme.Muted, Left = 18, Top = 58, AutoSize = true };
            p.Controls.Add(value);
            p.Controls.Add(t);
            p.Controls.Add(bar);
            return p;
        }
    }

    /// <summary>Base class for small pop-up forms with label/field rows and Save/Cancel.</summary>
    public abstract class FormDialog : Form
    {
        protected readonly TableLayoutPanel Grid = new TableLayoutPanel();
        readonly int _w;
        int _rows;

        protected FormDialog(string title, int width, string okText = "Save")
        {
            _w = width;
            Text = title;
            Font = Theme.Base;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;

            Grid.Dock = DockStyle.Fill;
            Grid.ColumnCount = 2;
            Grid.Padding = new Padding(20, 16, 20, 0);
            Grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
            Grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            var bar = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom, Height = 62, FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(14, 10, 14, 0), BackColor = Theme.Bg
            };
            var ok = Ui.Btn(okText, Theme.Primary, 110);
            var cancel = Ui.Btn("Cancel", Theme.Muted, 110);
            cancel.DialogResult = DialogResult.Cancel;
            ok.Click += (s, e) => Ui.Try(() => { if (Save()) DialogResult = DialogResult.OK; });
            bar.Controls.Add(ok);
            bar.Controls.Add(cancel);

            Controls.Add(Grid);
            Controls.Add(bar);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        protected void AddRow(string label, Control c)
        {
            Grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            var l = Ui.Lbl(label);
            l.Anchor = AnchorStyles.Left;
            c.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            Grid.Controls.Add(l, 0, _rows);
            Grid.Controls.Add(c, 1, _rows);
            _rows++;
            Grid.RowCount = _rows;
            ClientSize = new Size(_w, _rows * 46 + 16 + 62 + 10);
        }

        protected abstract bool Save();
    }
}
