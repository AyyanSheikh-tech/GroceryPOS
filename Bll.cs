using System;
using System.Collections.Generic;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using GroceryPOS.DAL;

namespace GroceryPOS.BLL
{
    public class CheckoutResult
    {
        public int SaleId;
        public decimal Total, Change, Credit;
    }

    public class ReceiptData
    {
        public DataRow Sale;
        public DataTable Items;
    }

    public class DaySummary
    {
        public int Bills;
        public decimal Sales, Discount, Credit, Profit;
    }

    public static class AuthBll
    {
        public static string Hash(string s)
        {
            using (var sha = SHA256.Create())
            {
                byte[] b = sha.ComputeHash(Encoding.UTF8.GetBytes(s));
                var sb = new StringBuilder();
                foreach (byte x in b) sb.Append(x.ToString("x2"));
                return sb.ToString();
            }
        }

        public static void Login(string username, string password)
        {
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
                throw new AppException("Please enter your username and password.");
            DataRow r = UserDal.FindByLogin(username.Trim(), Hash(password));
            if (r == null)
                throw new AppException("Wrong username or password. Please try again.");
            Session.User = new AppUser
            {
                Id = Convert.ToInt32(r["UserId"]),
                Username = Convert.ToString(r["Username"]),
                FullName = Convert.ToString(r["FullName"]),
                Role = Convert.ToString(r["RoleName"])
            };
        }
    }

    public static class ProductBll
    {
        public static DataTable GetAll(string search, bool lowOnly) { return ProductDal.GetAll(search, lowOnly); }
        public static DataTable Categories() { return ProductDal.Categories(); }

        public static void Save(int id, string name, string barcode, string category, string unit,
                                decimal cost, decimal price, decimal stock, decimal reorder)
        {
            name = (name ?? "").Trim();
            category = (category ?? "").Trim();
            if (name.Length == 0) throw new AppException("Please enter the product name.");
            if (category.Length == 0) throw new AppException("Please choose or type a category.");
            if (string.IsNullOrEmpty(unit)) throw new AppException("Please choose a unit (kg, pcs, ...).");
            if (price <= 0) throw new AppException("Sale price must be greater than zero.");
            if (cost < 0 || stock < 0 || reorder < 0) throw new AppException("Cost, stock and reorder level cannot be negative.");
            if (!CartLine.AllowsDecimal(unit) && (stock != Math.Floor(stock) || reorder != Math.Floor(reorder)))
                throw new AppException("Stock for \"" + unit + "\" items must be a whole number.");
            string bc = string.IsNullOrWhiteSpace(barcode) ? null : barcode.Trim();
            int cat = ProductDal.EnsureCategory(category);
            if (id == 0) ProductDal.Insert(name, bc, cat, unit, cost, price, stock, reorder);
            else ProductDal.Update(id, name, bc, cat, unit, cost, price, stock, reorder);
        }

        public static void Delete(int id) { ProductDal.Delete(id); }

        public static void AddStock(int id, decimal qty, decimal cost, int? supplierId)
        {
            if (qty <= 0) throw new AppException("Please enter how much stock you are adding (more than zero).");
            if (cost < 0) throw new AppException("Cost price cannot be negative.");
            ProductDal.AddStock(id, qty, cost, supplierId, Session.User.Id);
        }
    }

    public static class SupplierBll
    {
        public static DataTable GetAll(string search) { return SupplierDal.GetAll(search); }

        public static void Save(int id, string name, string phone)
        {
            name = (name ?? "").Trim();
            phone = (phone ?? "").Trim();
            if (name.Length == 0) throw new AppException("Please enter the supplier name.");
            string ph = phone.Length == 0 ? null : phone;
            if (id == 0) SupplierDal.Insert(name, ph); else SupplierDal.Update(id, name, ph);
        }

        public static void Delete(int id) { SupplierDal.Delete(id); }
    }

    public static class MaintenanceBll
    {
        public static void Backup(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new AppException("Please choose where to save the backup.");
            MaintenanceDal.Backup(path);
        }

        public static void Restore(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !System.IO.File.Exists(path)) throw new AppException("Please choose a backup file.");
            MaintenanceDal.Restore(path);
        }
    }

    public static class PurchaseBll
    {
        public static DataTable List(DateTime from, DateTime to) { return PurchaseDal.List(from, to); }
    }

    public static class CustomerBll
    {
        public static DataTable GetAll(string search) { return CustomerDal.GetAll(search); }
        public static decimal Balance(int id) { return CustomerDal.Balance(id); }
        public static DataTable Ledger(int id) { return CustomerDal.Ledger(id); }

        public static void Save(int id, string name, string phone)
        {
            name = (name ?? "").Trim();
            phone = (phone ?? "").Trim();
            if (name.Length == 0) throw new AppException("Please enter the customer name.");
            string ph = phone.Length == 0 ? null : phone;
            if (id == 0) CustomerDal.Insert(name, ph); else CustomerDal.Update(id, name, ph);
        }

        public static void Delete(int id)
        {
            decimal bal = CustomerDal.Balance(id);
            if (bal > 0) throw new AppException("This customer still owes Rs " + bal.ToString("N2") + ". Please receive the payment first.");
            CustomerDal.Delete(id);
        }

        public static void ReceivePayment(int id, decimal amount)
        {
            if (amount <= 0) throw new AppException("Please enter the amount received (more than zero).");
            decimal bal = CustomerDal.Balance(id);
            if (amount > bal) throw new AppException("This customer only owes Rs " + bal.ToString("N2") + ". The amount is too high.");
            CustomerDal.ReceivePayment(id, amount, Session.User.Id);
        }
    }

    public static class SaleBll
    {
        public static ReceiptData GetReceipt(int saleId)
        {
            DataRow s = ReceiptDal.Sale(saleId);
            if (s == null) throw new AppException("This bill was not found.");
            return new ReceiptData { Sale = s, Items = ReceiptDal.Items(saleId) };
        }

        public static CheckoutResult Checkout(List<CartLine> lines, int? customerId, decimal discount, decimal paid)
        {
            if (lines == null || lines.Count == 0) throw new AppException("The bill is empty. Please add at least one item.");
            decimal subtotal = 0;
            foreach (CartLine l in lines)
            {
                if (l.Qty <= 0) throw new AppException("Quantity of \"" + l.Name + "\" must be more than zero.");
                subtotal += l.Total;
            }
            if (discount < 0 || discount > subtotal) throw new AppException("Discount cannot be more than the bill amount.");
            if (paid < 0) throw new AppException("Amount received cannot be negative.");
            decimal total = subtotal - discount;
            decimal credit = total > paid ? total - paid : 0;
            if (credit > 0 && customerId == null)
                throw new AppException("The bill is not fully paid. Please choose a customer so the remaining amount is saved as udhaar.");
            decimal kept = Math.Min(paid, total);
            int id = SaleDal.Create(Session.User.Id, customerId, lines, subtotal, discount, total, kept, credit);
            return new CheckoutResult { SaleId = id, Total = total, Change = paid > total ? paid - total : 0, Credit = credit };
        }
    }

    public static class ReportBll
    {
        public static DaySummary Summary(DateTime from, DateTime to)
        {
            DataRow r = ReportDal.Summary(from, to);
            decimal disc = Convert.ToDecimal(r["Discount"]);
            return new DaySummary
            {
                Bills = Convert.ToInt32(r["Bills"]),
                Sales = Convert.ToDecimal(r["Sales"]),
                Discount = disc,
                Credit = Convert.ToDecimal(r["Credit"]),
                Profit = Convert.ToDecimal(r["Margin"]) - disc
            };
        }

        public static DataTable Sales(DateTime from, DateTime to) { return ReportDal.Sales(from, to); }
        public static int LowStockCount() { return ReportDal.LowStockCount(); }
        public static decimal TotalUdhaar() { return ReportDal.TotalUdhaar(); }
    }
}
