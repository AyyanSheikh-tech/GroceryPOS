using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Windows.Forms;
using GroceryPOS.BLL;

namespace GroceryPOS.UI
{
    /// <summary>Builds a plain-text receipt and shows it in a print preview (Print button inside).</summary>
    public static class Receipt
    {
        const int W = 40;

        public static void Show(int saleId)
        {
            ReceiptData data = SaleBll.GetReceipt(saleId);
            List<string> lines = Build(data);
            try
            {
                int i = 0;
                using (var doc = new PrintDocument())
                {
                    doc.DocumentName = "Receipt " + saleId;
                    doc.DefaultPageSettings.Margins = new Margins(30, 30, 30, 30);
                    doc.BeginPrint += (s, e) => { i = 0; };
                    doc.PrintPage += (s, e) =>
                    {
                        using (var f = new Font("Courier New", 8f))
                        {
                            float lh = f.GetHeight(e.Graphics) + 1;
                            float y = e.MarginBounds.Top;
                            while (i < lines.Count)
                            {
                                if (y + lh > e.MarginBounds.Bottom) { e.HasMorePages = true; return; }
                                e.Graphics.DrawString(lines[i], f, Brushes.Black, e.MarginBounds.Left, y);
                                y += lh;
                                i++;
                            }
                            e.HasMorePages = false;
                        }
                    };
                    using (var dlg = new PrintPreviewDialog { Document = doc, Width = 700, Height = 850, StartPosition = FormStartPosition.CenterScreen })
                        dlg.ShowDialog();
                }
            }
            catch (InvalidPrinterException)
            {
                throw new AppException("No printer was found on this computer. Please install a printer (or \"Microsoft Print to PDF\") and try again.");
            }
        }

        static string ShopName()
        {
            try
            {
                string f = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "shop.txt");
                if (File.Exists(f))
                {
                    string n = File.ReadAllText(f).Trim();
                    if (n.Length > 0) return n;
                }
            }
            catch { }
            return "GROCERY STORE";
        }

        static string Center(string s)
        {
            if (s.Length >= W) return s.Substring(0, W);
            return new string(' ', (W - s.Length) / 2) + s;
        }

        static string Pair(string left, string right)
        {
            int pad = W - left.Length - right.Length;
            if (pad < 1)
            {
                left = left.Substring(0, Math.Max(0, W - right.Length - 1));
                pad = 1;
            }
            return left + new string(' ', pad) + right;
        }

        static string Money(object v) { return Convert.ToDecimal(v).ToString("N2"); }

        public static List<string> Build(ReceiptData d)
        {
            DataRow s = d.Sale;
            var L = new List<string>();
            L.Add(Center(ShopName()));
            L.Add(Center("Sales Receipt"));
            L.Add(new string('=', W));
            L.Add("Bill No : " + s["SaleId"]);
            L.Add("Date    : " + Convert.ToDateTime(s["SaleDate"]).ToString("dd-MMM-yyyy HH:mm"));
            L.Add("Cashier : " + s["Cashier"]);
            L.Add("Customer: " + s["Customer"]);
            L.Add(new string('-', W));
            L.Add(Pair("Item", "Amount (Rs)"));
            L.Add(new string('-', W));
            foreach (DataRow r in d.Items.Rows)
            {
                string name = Convert.ToString(r["Name"]);
                L.Add(name.Length > W ? name.Substring(0, W) : name);
                string detail = "  " + Convert.ToDecimal(r["Qty"]).ToString("0.###") + " " + r["Unit"] + " x " + Money(r["UnitPrice"]);
                L.Add(Pair(detail, Money(r["LineTotal"])));
            }
            L.Add(new string('-', W));
            L.Add(Pair("Subtotal", Money(s["Subtotal"])));
            if (Convert.ToDecimal(s["Discount"]) > 0) L.Add(Pair("Discount", "-" + Money(s["Discount"])));
            L.Add(Pair("TOTAL", Money(s["Total"])));
            L.Add(Pair("Paid", Money(s["Paid"])));
            if (Convert.ToDecimal(s["Credit"]) > 0) L.Add(Pair("Added to udhaar", Money(s["Credit"])));
            L.Add(new string('=', W));
            L.Add(Center("Thank you for shopping with us!"));
            return L;
        }
    }
}
