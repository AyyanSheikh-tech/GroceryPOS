using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.IO;

namespace GroceryPOS.DAL
{
    public static class Db
    {
        private static string _cs;

        public static string ConnStr
        {
            get
            {
                if (_cs == null)
                {
                    string f = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "connection.txt");
                    _cs = File.Exists(f) ? File.ReadAllText(f).Trim()
                        : @"Server=(localdb)\ProjectModels;Database=GroceryPOS;Integrated Security=True;Connect Timeout=30;";
                }
                return _cs;
            }
        }

        public static SqlParameter P(string name, object value)
        {
            return new SqlParameter(name, value ?? DBNull.Value);
        }

        public static SqlConnection Open(string cs = null)
        {
            var c = new SqlConnection(cs ?? ConnStr);
            try { c.Open(); return c; }
            catch (SqlException ex) { c.Dispose(); throw Friendly(ex); }
        }

        public static SqlCommand Cmd(SqlConnection c, SqlTransaction tx, string sql, params SqlParameter[] p)
        {
            var cmd = new SqlCommand(sql, c, tx);
            if (p != null && p.Length > 0) cmd.Parameters.AddRange(p);
            return cmd;
        }

        public static DataTable Query(string sql, params SqlParameter[] p)
        {
            try
            {
                using (var c = Open())
                using (var cmd = Cmd(c, null, sql, p))
                using (var da = new SqlDataAdapter(cmd))
                {
                    var dt = new DataTable();
                    da.Fill(dt);
                    return dt;
                }
            }
            catch (SqlException ex) { throw Friendly(ex); }
        }

        public static int Exec(string sql, params SqlParameter[] p)
        {
            try
            {
                using (var c = Open())
                using (var cmd = Cmd(c, null, sql, p))
                    return cmd.ExecuteNonQuery();
            }
            catch (SqlException ex) { throw Friendly(ex); }
        }

        public static object Scalar(string sql, params SqlParameter[] p)
        {
            try
            {
                using (var c = Open())
                using (var cmd = Cmd(c, null, sql, p))
                    return cmd.ExecuteScalar();
            }
            catch (SqlException ex) { throw Friendly(ex); }
        }

        public static T InTransaction<T>(Func<SqlConnection, SqlTransaction, T> work)
        {
            using (var c = Open())
            using (var tx = c.BeginTransaction())
            {
                try
                {
                    T r = work(c, tx);
                    tx.Commit();
                    return r;
                }
                catch (SqlException ex) { SafeRollback(tx); throw Friendly(ex); }
                catch { SafeRollback(tx); throw; }
            }
        }

        static void SafeRollback(SqlTransaction tx) { try { tx.Rollback(); } catch { } }

        public static Exception Friendly(SqlException ex)
        {
            Log.Write(ex);
            switch (ex.Number)
            {
                case 2627:
                case 2601:
                    return new AppException("This record already exists. Please use a different value.");
                case 547:
                    return new AppException("This record is used somewhere else, so it cannot be changed or deleted.");
                case 3201:
                    return new AppException("The backup file could not be opened or saved. Please choose another folder, for example Documents.");
                case 3241:
                case 3242:
                case 3243:
                    return new AppException("This file is not a valid backup of this program.");
                case 4060:
                    return new AppException("The database was not found. Please restart the program to set it up again.");
                case 18456:
                    return new AppException("The database did not accept the login. Please contact the support person.");
                case 53:
                case 2:
                case 40:
                case 26:
                case 233:
                case 1326:
                case -1:
                case -2:
                    return new AppException("Cannot connect to the database. Please make sure SQL Server is running and try again.");
                default:
                    return new AppException("A database problem occurred. Please try again.");
            }
        }
    }

    /// <summary>Creates the database + tables + starter data on first run (safe to run again).</summary>
    public static class DbSetup
    {
        public static void EnsureCreated()
        {
            var b = new SqlConnectionStringBuilder(Db.ConnStr);
            string name = b.InitialCatalog;
            if (string.IsNullOrEmpty(name)) name = "GroceryPOS";
            b.InitialCatalog = "master";
            try
            {
                using (var c = Db.Open(b.ConnectionString))
                using (var cmd = new SqlCommand("IF DB_ID(@n) IS NULL EXEC('CREATE DATABASE [' + @n + ']')", c))
                {
                    cmd.Parameters.Add(Db.P("@n", name));
                    cmd.ExecuteNonQuery();
                }
                Db.Exec(Schema);
            }
            catch (SqlException ex) { throw Db.Friendly(ex); }
        }

        const string Schema = @"
IF OBJECT_ID('dbo.Users','U') IS NULL
CREATE TABLE dbo.Users(UserId int IDENTITY(1,1) PRIMARY KEY, Username nvarchar(50) NOT NULL UNIQUE, PasswordHash varchar(64) NOT NULL, FullName nvarchar(100) NOT NULL, RoleName varchar(20) NOT NULL, IsActive bit NOT NULL DEFAULT 1);
IF OBJECT_ID('dbo.Categories','U') IS NULL
CREATE TABLE dbo.Categories(CategoryId int IDENTITY(1,1) PRIMARY KEY, Name nvarchar(60) NOT NULL UNIQUE);
IF OBJECT_ID('dbo.Products','U') IS NULL
CREATE TABLE dbo.Products(ProductId int IDENTITY(1,1) PRIMARY KEY, Name nvarchar(100) NOT NULL, Barcode nvarchar(50) NULL, CategoryId int NOT NULL REFERENCES dbo.Categories(CategoryId), Unit varchar(20) NOT NULL, CostPrice decimal(12,2) NOT NULL, SalePrice decimal(12,2) NOT NULL, StockQty decimal(12,3) NOT NULL DEFAULT 0, ReorderLevel decimal(12,3) NOT NULL DEFAULT 0, IsActive bit NOT NULL DEFAULT 1);
IF OBJECT_ID('dbo.Customers','U') IS NULL
CREATE TABLE dbo.Customers(CustomerId int IDENTITY(1,1) PRIMARY KEY, Name nvarchar(100) NOT NULL, Phone nvarchar(20) NULL, Balance decimal(12,2) NOT NULL DEFAULT 0, IsActive bit NOT NULL DEFAULT 1);
IF OBJECT_ID('dbo.Sales','U') IS NULL
CREATE TABLE dbo.Sales(SaleId int IDENTITY(1,1) PRIMARY KEY, SaleDate datetime NOT NULL DEFAULT GETDATE(), UserId int NOT NULL REFERENCES dbo.Users(UserId), CustomerId int NULL REFERENCES dbo.Customers(CustomerId), Subtotal decimal(12,2) NOT NULL, Discount decimal(12,2) NOT NULL DEFAULT 0, Total decimal(12,2) NOT NULL, Paid decimal(12,2) NOT NULL, Credit decimal(12,2) NOT NULL DEFAULT 0);
IF OBJECT_ID('dbo.SaleItems','U') IS NULL
CREATE TABLE dbo.SaleItems(SaleItemId int IDENTITY(1,1) PRIMARY KEY, SaleId int NOT NULL REFERENCES dbo.Sales(SaleId), ProductId int NOT NULL REFERENCES dbo.Products(ProductId), Qty decimal(12,3) NOT NULL, UnitPrice decimal(12,2) NOT NULL, CostPrice decimal(12,2) NOT NULL, LineTotal decimal(12,2) NOT NULL);
IF OBJECT_ID('dbo.CreditPayments','U') IS NULL
CREATE TABLE dbo.CreditPayments(PaymentId int IDENTITY(1,1) PRIMARY KEY, CustomerId int NOT NULL REFERENCES dbo.Customers(CustomerId), Amount decimal(12,2) NOT NULL, PaidAt datetime NOT NULL DEFAULT GETDATE(), UserId int NOT NULL REFERENCES dbo.Users(UserId));
IF OBJECT_ID('dbo.Purchases','U') IS NULL AND OBJECT_ID('dbo.StockIn','U') IS NOT NULL EXEC sp_rename 'dbo.StockIn','Purchases';
IF OBJECT_ID('dbo.Suppliers','U') IS NULL
CREATE TABLE dbo.Suppliers(SupplierId int IDENTITY(1,1) PRIMARY KEY, Name nvarchar(100) NOT NULL UNIQUE, Phone nvarchar(20) NULL, IsActive bit NOT NULL DEFAULT 1);
IF OBJECT_ID('dbo.Purchases','U') IS NULL
CREATE TABLE dbo.Purchases(PurchaseId int IDENTITY(1,1) PRIMARY KEY, ProductId int NOT NULL REFERENCES dbo.Products(ProductId), Qty decimal(12,3) NOT NULL, CostPrice decimal(12,2) NOT NULL, SupplierId int NULL REFERENCES dbo.Suppliers(SupplierId), Supplier nvarchar(100) NULL, AddedAt datetime NOT NULL DEFAULT GETDATE(), UserId int NOT NULL REFERENCES dbo.Users(UserId));
IF COL_LENGTH('dbo.Purchases','SupplierId') IS NULL
EXEC('ALTER TABLE dbo.Purchases ADD SupplierId int NULL REFERENCES dbo.Suppliers(SupplierId)');

IF NOT EXISTS (SELECT 1 FROM dbo.Users)
INSERT INTO dbo.Users(Username, PasswordHash, FullName, RoleName) VALUES
 ('admin', '240be518fabd2724ddb6f04eeb1da5967448d7e831c08c8fa822809f74c720a9', 'Store Admin', 'Admin'),
 ('cashier', 'b4c94003c562bb0d89535eca77f07284fe560fd48a7cc1ed99f0a56263d616ba', 'Cashier', 'Cashier');
IF NOT EXISTS (SELECT 1 FROM dbo.Categories)
INSERT INTO dbo.Categories(Name) VALUES ('Grains & Flour'), ('Cooking'), ('Dairy & Eggs'), ('Beverages'), ('Snacks');
IF NOT EXISTS (SELECT 1 FROM dbo.Products)
INSERT INTO dbo.Products(Name, CategoryId, Unit, CostPrice, SalePrice, StockQty, ReorderLevel)
SELECT v.n, c.CategoryId, v.u, v.cp, v.sp, v.st, v.rl
FROM (VALUES
 ('Rice (Basmati)', 'Grains & Flour', 'kg', 250, 280, 50, 10),
 ('Wheat Flour', 'Grains & Flour', 'kg', 120, 140, 80, 20),
 ('Sugar', 'Grains & Flour', 'kg', 130, 150, 40, 10),
 ('Cooking Oil', 'Cooking', 'litre', 480, 520, 30, 8),
 ('Salt', 'Cooking', 'pack', 45, 60, 25, 5),
 ('Eggs', 'Dairy & Eggs', 'dozen', 320, 360, 15, 4),
 ('Milk', 'Dairy & Eggs', 'litre', 190, 220, 20, 6),
 ('Tea', 'Beverages', 'pack', 150, 180, 3, 5),
 ('Biscuits', 'Snacks', 'pack', 40, 50, 60, 10)
) v(n, cat, u, cp, sp, st, rl)
JOIN dbo.Categories c ON c.Name = v.cat;
";
    }

    public static class UserDal
    {
        public static DataRow FindByLogin(string username, string hash)
        {
            var dt = Db.Query("SELECT UserId, Username, FullName, RoleName FROM dbo.Users WHERE Username=@u AND PasswordHash=@h AND IsActive=1",
                Db.P("@u", username), Db.P("@h", hash));
            return dt.Rows.Count == 0 ? null : dt.Rows[0];
        }
    }

    public static class ProductDal
    {
        public static DataTable GetAll(string search, bool lowOnly)
        {
            return Db.Query(@"SELECT p.ProductId, p.Name, p.Barcode, c.Name AS Category, p.Unit, p.CostPrice, p.SalePrice, p.StockQty, p.ReorderLevel
FROM dbo.Products p JOIN dbo.Categories c ON c.CategoryId = p.CategoryId
WHERE p.IsActive = 1 AND (@s = '' OR p.Name LIKE '%' + @s + '%' OR p.Barcode = @s) AND (@low = 0 OR p.StockQty <= p.ReorderLevel)
ORDER BY p.Name", Db.P("@s", search ?? ""), Db.P("@low", lowOnly ? 1 : 0));
        }

        public static DataTable Categories()
        {
            return Db.Query("SELECT CategoryId, Name FROM dbo.Categories ORDER BY Name");
        }

        public static int EnsureCategory(string name)
        {
            return Convert.ToInt32(Db.Scalar(
                "IF NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE Name=@n) INSERT INTO dbo.Categories(Name) VALUES(@n); SELECT CategoryId FROM dbo.Categories WHERE Name=@n;",
                Db.P("@n", name)));
        }

        public static void Insert(string name, string barcode, int catId, string unit, decimal cost, decimal price, decimal stock, decimal reorder)
        {
            Db.Exec("INSERT INTO dbo.Products(Name,Barcode,CategoryId,Unit,CostPrice,SalePrice,StockQty,ReorderLevel) VALUES(@n,@b,@c,@u,@cp,@sp,@st,@ro)",
                Db.P("@n", name), Db.P("@b", barcode), Db.P("@c", catId), Db.P("@u", unit), Db.P("@cp", cost), Db.P("@sp", price), Db.P("@st", stock), Db.P("@ro", reorder));
        }

        public static void Update(int id, string name, string barcode, int catId, string unit, decimal cost, decimal price, decimal stock, decimal reorder)
        {
            Db.Exec("UPDATE dbo.Products SET Name=@n,Barcode=@b,CategoryId=@c,Unit=@u,CostPrice=@cp,SalePrice=@sp,StockQty=@st,ReorderLevel=@ro WHERE ProductId=@i",
                Db.P("@i", id), Db.P("@n", name), Db.P("@b", barcode), Db.P("@c", catId), Db.P("@u", unit), Db.P("@cp", cost), Db.P("@sp", price), Db.P("@st", stock), Db.P("@ro", reorder));
        }

        public static void Delete(int id)
        {
            Db.Exec("UPDATE dbo.Products SET IsActive=0 WHERE ProductId=@i", Db.P("@i", id));
        }

        public static void AddStock(int id, decimal qty, decimal cost, int? supplierId, int userId)
        {
            Db.Exec(@"SET XACT_ABORT ON; BEGIN TRAN;
INSERT INTO dbo.Purchases(ProductId,Qty,CostPrice,SupplierId,UserId) VALUES(@i,@q,@c,@s,@u);
UPDATE dbo.Products SET StockQty = StockQty + @q, CostPrice = @c WHERE ProductId=@i;
COMMIT;", Db.P("@i", id), Db.P("@q", qty), Db.P("@c", cost), Db.P("@s", supplierId), Db.P("@u", userId));
        }
    }

    public static class SupplierDal
    {
        public static DataTable GetAll(string search)
        {
            return Db.Query(@"SELECT SupplierId, Name, Phone FROM dbo.Suppliers
WHERE IsActive=1 AND (@s='' OR Name LIKE '%'+@s+'%' OR Phone LIKE '%'+@s+'%') ORDER BY Name", Db.P("@s", search ?? ""));
        }

        public static void Insert(string name, string phone)
        {
            Db.Exec("INSERT INTO dbo.Suppliers(Name,Phone) VALUES(@n,@p)", Db.P("@n", name), Db.P("@p", phone));
        }

        public static void Update(int id, string name, string phone)
        {
            Db.Exec("UPDATE dbo.Suppliers SET Name=@n, Phone=@p WHERE SupplierId=@i", Db.P("@i", id), Db.P("@n", name), Db.P("@p", phone));
        }

        public static void Delete(int id)
        {
            Db.Exec("UPDATE dbo.Suppliers SET IsActive=0 WHERE SupplierId=@i", Db.P("@i", id));
        }
    }

    public static class PurchaseDal
    {
        public static DataTable List(DateTime from, DateTime to)
        {
            return Db.Query(@"SELECT p.AddedAt AS [Date], pr.Name AS Product, p.Qty, p.CostPrice AS [Cost Price], CAST(ROUND(p.Qty * p.CostPrice, 2) AS decimal(14,2)) AS Total,
 COALESCE(s.Name, p.Supplier, '-') AS Supplier, u.FullName AS [Added By]
FROM dbo.Purchases p JOIN dbo.Products pr ON pr.ProductId = p.ProductId
LEFT JOIN dbo.Suppliers s ON s.SupplierId = p.SupplierId JOIN dbo.Users u ON u.UserId = p.UserId
WHERE p.AddedAt >= @f AND p.AddedAt < @t ORDER BY p.AddedAt DESC", Db.P("@f", from.Date), Db.P("@t", to.Date.AddDays(1)));
        }
    }

    public static class CustomerDal
    {
        public static DataTable GetAll(string search)
        {
            return Db.Query(@"SELECT CustomerId, Name, Phone, Balance FROM dbo.Customers
WHERE IsActive=1 AND (@s='' OR Name LIKE '%'+@s+'%' OR Phone LIKE '%'+@s+'%') ORDER BY Name", Db.P("@s", search ?? ""));
        }

        public static void Insert(string name, string phone)
        {
            Db.Exec("INSERT INTO dbo.Customers(Name,Phone) VALUES(@n,@p)", Db.P("@n", name), Db.P("@p", phone));
        }

        public static void Update(int id, string name, string phone)
        {
            Db.Exec("UPDATE dbo.Customers SET Name=@n, Phone=@p WHERE CustomerId=@i", Db.P("@i", id), Db.P("@n", name), Db.P("@p", phone));
        }

        public static void Delete(int id)
        {
            Db.Exec("UPDATE dbo.Customers SET IsActive=0 WHERE CustomerId=@i", Db.P("@i", id));
        }

        public static decimal Balance(int id)
        {
            object o = Db.Scalar("SELECT Balance FROM dbo.Customers WHERE CustomerId=@i", Db.P("@i", id));
            return o == null ? 0m : Convert.ToDecimal(o);
        }

        public static void ReceivePayment(int id, decimal amount, int userId)
        {
            Db.Exec(@"SET XACT_ABORT ON; BEGIN TRAN;
INSERT INTO dbo.CreditPayments(CustomerId,Amount,UserId) VALUES(@i,@a,@u);
UPDATE dbo.Customers SET Balance = Balance - @a WHERE CustomerId=@i;
COMMIT;", Db.P("@i", id), Db.P("@a", amount), Db.P("@u", userId));
        }

        public static DataTable Ledger(int id)
        {
            return Db.Query(@"SELECT SaleDate AS [Date], 'Udhaar - Bill #' + CAST(SaleId AS varchar(20)) AS Details, Credit AS Added, CAST(0 AS decimal(12,2)) AS Received
FROM dbo.Sales WHERE CustomerId=@c AND Credit>0
UNION ALL
SELECT PaidAt, 'Payment received', CAST(0 AS decimal(12,2)), Amount FROM dbo.CreditPayments WHERE CustomerId=@c
ORDER BY [Date] DESC", Db.P("@c", id));
        }
    }

    public static class SaleDal
    {
        public static int Create(int userId, int? customerId, List<CartLine> lines, decimal subtotal, decimal discount, decimal total, decimal paid, decimal credit)
        {
            return Db.InTransaction<int>((con, tx) =>
            {
                foreach (var l in lines)
                {
                    int n;
                    using (var cmd = Db.Cmd(con, tx, "UPDATE dbo.Products SET StockQty = StockQty - @q WHERE ProductId=@i AND StockQty >= @q",
                        Db.P("@q", l.Qty), Db.P("@i", l.ProductId)))
                        n = cmd.ExecuteNonQuery();
                    if (n == 0)
                        throw new AppException("Not enough stock for \"" + l.Name + "\". Please reduce the quantity.");
                }

                int saleId;
                using (var cmd = Db.Cmd(con, tx,
                    "INSERT INTO dbo.Sales(UserId,CustomerId,Subtotal,Discount,Total,Paid,Credit) VALUES(@u,@c,@s,@d,@t,@p,@cr); SELECT CAST(SCOPE_IDENTITY() AS int);",
                    Db.P("@u", userId), Db.P("@c", customerId), Db.P("@s", subtotal), Db.P("@d", discount), Db.P("@t", total), Db.P("@p", paid), Db.P("@cr", credit)))
                    saleId = (int)cmd.ExecuteScalar();

                foreach (var l in lines)
                {
                    using (var cmd = Db.Cmd(con, tx,
                        "INSERT INTO dbo.SaleItems(SaleId,ProductId,Qty,UnitPrice,CostPrice,LineTotal) VALUES(@s,@p,@q,@up,@cp,@lt)",
                        Db.P("@s", saleId), Db.P("@p", l.ProductId), Db.P("@q", l.Qty), Db.P("@up", l.Price), Db.P("@cp", l.Cost), Db.P("@lt", l.Total)))
                        cmd.ExecuteNonQuery();
                }

                if (credit > 0)
                {
                    using (var cmd = Db.Cmd(con, tx, "UPDATE dbo.Customers SET Balance = Balance + @cr WHERE CustomerId=@c",
                        Db.P("@cr", credit), Db.P("@c", customerId)))
                        cmd.ExecuteNonQuery();
                }
                return saleId;
            });
        }
    }

    public static class MaintenanceDal
    {
        static string DbName()
        {
            string n = new SqlConnectionStringBuilder(Db.ConnStr).InitialCatalog;
            return string.IsNullOrEmpty(n) ? "GroceryPOS" : n;
        }

        static string Q(string n) { return "[" + n.Replace("]", "]]") + "]"; }

        public static void Backup(string path)
        {
            try
            {
                using (var c = Db.Open())
                using (var cmd = Db.Cmd(c, null, "BACKUP DATABASE " + Q(DbName()) + " TO DISK = @p WITH INIT, FORMAT", Db.P("@p", path)))
                {
                    cmd.CommandTimeout = 300;
                    cmd.ExecuteNonQuery();
                }
            }
            catch (SqlException ex) { throw Db.Friendly(ex); }
        }

        public static void Restore(string path)
        {
            var b = new SqlConnectionStringBuilder(Db.ConnStr);
            string n = DbName();
            b.InitialCatalog = "master";
            SqlConnection.ClearAllPools();
            try
            {
                using (var c = Db.Open(b.ConnectionString))
                {
                    Run(c, "ALTER DATABASE " + Q(n) + " SET SINGLE_USER WITH ROLLBACK IMMEDIATE");
                    try
                    {
                        using (var cmd = new SqlCommand("RESTORE DATABASE " + Q(n) + " FROM DISK = @p WITH REPLACE", c))
                        {
                            cmd.CommandTimeout = 300;
                            cmd.Parameters.Add(Db.P("@p", path));
                            cmd.ExecuteNonQuery();
                        }
                    }
                    finally
                    {
                        try { Run(c, "ALTER DATABASE " + Q(n) + " SET MULTI_USER"); } catch { }
                    }
                }
            }
            catch (SqlException ex) { throw Db.Friendly(ex); }
            finally { SqlConnection.ClearAllPools(); }
        }

        static void Run(SqlConnection c, string sql)
        {
            using (var cmd = new SqlCommand(sql, c)) { cmd.CommandTimeout = 120; cmd.ExecuteNonQuery(); }
        }
    }

    public static class ReceiptDal
    {
        public static DataRow Sale(int saleId)
        {
            var dt = Db.Query(@"SELECT s.SaleId, s.SaleDate, ISNULL(c.Name, 'Walk-in') AS Customer, u.FullName AS Cashier, s.Subtotal, s.Discount, s.Total, s.Paid, s.Credit
FROM dbo.Sales s LEFT JOIN dbo.Customers c ON c.CustomerId = s.CustomerId JOIN dbo.Users u ON u.UserId = s.UserId WHERE s.SaleId = @i", Db.P("@i", saleId));
            return dt.Rows.Count == 0 ? null : dt.Rows[0];
        }

        public static DataTable Items(int saleId)
        {
            return Db.Query(@"SELECT p.Name, p.Unit, si.Qty, si.UnitPrice, si.LineTotal
FROM dbo.SaleItems si JOIN dbo.Products p ON p.ProductId = si.ProductId WHERE si.SaleId = @i ORDER BY si.SaleItemId", Db.P("@i", saleId));
        }
    }

    public static class ReportDal
    {
        public static DataRow Summary(DateTime from, DateTime to)
        {
            var dt = Db.Query(@"SELECT COUNT(*) AS Bills, ISNULL(SUM(Total),0) AS Sales, ISNULL(SUM(Discount),0) AS Discount, ISNULL(SUM(Credit),0) AS Credit,
 ISNULL((SELECT SUM(si.LineTotal - si.Qty * si.CostPrice) FROM dbo.SaleItems si JOIN dbo.Sales s2 ON s2.SaleId = si.SaleId
         WHERE s2.SaleDate >= @f AND s2.SaleDate < @t), 0) AS Margin
FROM dbo.Sales WHERE SaleDate >= @f AND SaleDate < @t", Db.P("@f", from.Date), Db.P("@t", to.Date.AddDays(1)));
            return dt.Rows[0];
        }

        public static DataTable Sales(DateTime from, DateTime to)
        {
            return Db.Query(@"SELECT s.SaleId AS [Bill No], s.SaleDate AS [Date], ISNULL(c.Name, 'Walk-in') AS Customer, u.FullName AS Cashier,
 s.Subtotal, s.Discount, s.Total, s.Paid, s.Credit
FROM dbo.Sales s LEFT JOIN dbo.Customers c ON c.CustomerId = s.CustomerId JOIN dbo.Users u ON u.UserId = s.UserId
WHERE s.SaleDate >= @f AND s.SaleDate < @t ORDER BY s.SaleId DESC", Db.P("@f", from.Date), Db.P("@t", to.Date.AddDays(1)));
        }

        public static int LowStockCount()
        {
            return Convert.ToInt32(Db.Scalar("SELECT COUNT(*) FROM dbo.Products WHERE IsActive=1 AND StockQty <= ReorderLevel"));
        }

        public static decimal TotalUdhaar()
        {
            return Convert.ToDecimal(Db.Scalar("SELECT ISNULL(SUM(Balance),0) FROM dbo.Customers WHERE IsActive=1"));
        }
    }
}
