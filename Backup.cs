using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using GroceryPOS.BLL;

namespace GroceryPOS.UI
{
    public class BackupPage : UserControl
    {
        public BackupPage()
        {
            var info = new Label
            {
                Dock = DockStyle.Top, Height = 120, ForeColor = Theme.Text,
                Text = "Backup saves a copy of ALL shop data (products, bills, customers, udhaar) into one .bak file.\r\n" +
                       "Keep the file safe, for example on a USB drive. Take a backup at the end of every day.\r\n\r\n" +
                       "Restore brings the data back from a .bak file. It REPLACES everything currently in the program."
            };
            var bBackup = Ui.Btn("Backup now", Theme.Primary, 200, 52);
            var bRestore = Ui.Btn("Restore from file", Theme.Danger, 220, 52);
            bBackup.Click += (s, e) => Ui.Try(DoBackup);
            bRestore.Click += (s, e) => Ui.Try(DoRestore);
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 70, Padding = new Padding(0, 6, 0, 0) };
            bar.Controls.AddRange(new Control[] { bBackup, bRestore });

            Controls.Add(bar);
            Controls.Add(info);
            Controls.Add(Ui.Title("Backup / Restore"));
        }

        static string DefaultFolder()
        {
            string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "GroceryPOS_Backups");
            try { Directory.CreateDirectory(d); } catch { }
            return d;
        }

        void DoBackup()
        {
            using (var sfd = new SaveFileDialog
            {
                Filter = "Backup file (*.bak)|*.bak", InitialDirectory = DefaultFolder(),
                FileName = "GroceryPOS_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".bak"
            })
            {
                if (sfd.ShowDialog() != DialogResult.OK) return;
                Cursor = Cursors.WaitCursor;
                try { MaintenanceBll.Backup(sfd.FileName); }
                finally { Cursor = Cursors.Default; }
                Msg.Info("Backup saved:\n" + sfd.FileName);
            }
        }

        void DoRestore()
        {
            using (var ofd = new OpenFileDialog { Filter = "Backup file (*.bak)|*.bak", InitialDirectory = DefaultFolder() })
            {
                if (ofd.ShowDialog() != DialogResult.OK) return;
                if (!Msg.Confirm("This will REPLACE all current data with the data in this backup:\n" + ofd.FileName + "\n\nDo you want to continue?")) return;
                Cursor = Cursors.WaitCursor;
                try { MaintenanceBll.Restore(ofd.FileName); }
                finally { Cursor = Cursors.Default; }
                Msg.Info("Restore finished. The program will now close. Please open it again.");
                Application.Exit();
            }
        }
    }
}
