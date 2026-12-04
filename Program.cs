using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using GroceryPOS.DAL;
using GroceryPOS.UI;

namespace GroceryPOS
{
    static class Program
    {
        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main()
        {
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => Handle(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Handle(e.ExceptionObject as Exception);

            try
            {
                DbSetup.EnsureCreated();
            }
            catch (Exception ex)
            {
                Log.Write(ex);
                var ae = ex as AppException;
                Msg.Error((ae != null ? ae.Message : "The program could not start.") + "\n\nThe program will now close.");
                return;
            }

            while (true)
            {
                Session.User = null;
                using (var login = new LoginForm())
                {
                    if (login.ShowDialog() != DialogResult.OK) break;
                }
                var main = new MainForm();
                Application.Run(main);
                if (!main.LoggedOut) break;
            }
        }

        static void Handle(Exception ex)
        {
            if (ex != null) Log.Write(ex);
            var ae = ex as AppException;
            Msg.Error(ae != null ? ae.Message : "Something went wrong. Please try again.\nIf the problem continues, please contact the support person.");
        }
    }
}
