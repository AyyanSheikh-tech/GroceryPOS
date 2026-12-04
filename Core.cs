using System;
using System.IO;

namespace GroceryPOS
{
    /// <summary>Message meant for the user (shown as-is, in a friendly box).</summary>
    public class AppException : Exception
    {
        public AppException(string message) : base(message) { }
    }

    public static class Log
    {
        public static void Write(Exception ex)
        {
            try
            {
                string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "error.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine + ex + Environment.NewLine + Environment.NewLine);
            }
            catch { }
        }
    }

    public class AppUser
    {
        public int Id;
        public string Username;
        public string FullName;
        public string Role;
        public bool IsAdmin { get { return Role == "Admin"; } }
    }

    public static class Session
    {
        public static AppUser User;
    }

    public class CartLine
    {
        public int ProductId;
        public string Name;
        public string Unit;
        public decimal Qty;
        public decimal Price;
        public decimal Cost;
        public decimal Stock;
        public decimal Total { get { return Math.Round(Qty * Price, 2); } }

        public static bool AllowsDecimal(string unit)
        {
            return unit == "kg" || unit == "gram" || unit == "litre";
        }
    }
}
