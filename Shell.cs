using System;
using System.Drawing;
using System.Windows.Forms;
using GroceryPOS.BLL;

namespace GroceryPOS.UI
{
    public class LoginForm : Form
    {
        readonly TextBox txtUser = new TextBox();
        readonly TextBox txtPass = new TextBox();

        public LoginForm()
        {
            Text = "Grocery POS - Sign in";
            Font = Theme.Base;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            ClientSize = new Size(420, 380);
            BackColor = Theme.Sidebar;

            var card = new Panel { BackColor = Color.White, Left = 30, Top = 30, Width = 360, Height = 320 };
            var title = new Label { Text = "Grocery POS", Font = Theme.Title, ForeColor = Theme.Primary, AutoSize = true, Left = 24, Top = 24 };
            var sub = new Label { Text = "Sign in to continue", ForeColor = Theme.Muted, AutoSize = true, Left = 26, Top = 70 };
            var l1 = Ui.Lbl("Username"); l1.Left = 26; l1.Top = 112;
            txtUser.Left = 26; txtUser.Top = 138; txtUser.Width = 308; txtUser.Font = new Font("Segoe UI", 12f);
            var l2 = Ui.Lbl("Password"); l2.Left = 26; l2.Top = 182;
            txtPass.Left = 26; txtPass.Top = 208; txtPass.Width = 308; txtPass.Font = new Font("Segoe UI", 12f);
            txtPass.UseSystemPasswordChar = true;
            var btn = Ui.Btn("Sign in", Theme.Primary, 308, 46);
            btn.Left = 26; btn.Top = 256;
            btn.Click += (s, e) => DoLogin();
            card.Controls.AddRange(new Control[] { title, sub, l1, txtUser, l2, txtPass, btn });
            Controls.Add(card);
            AcceptButton = btn;
        }

        void DoLogin()
        {
            Ui.Try(() =>
            {
                try
                {
                    AuthBll.Login(txtUser.Text, txtPass.Text);
                    DialogResult = DialogResult.OK;
                }
                catch (AppException)
                {
                    txtPass.Clear();
                    txtPass.Focus();
                    throw;
                }
            });
        }
    }

    public class MainForm : Form
    {
        public bool LoggedOut;
        readonly Panel content = new Panel { Dock = DockStyle.Fill, Padding = new Padding(18) };
        Button active;

        public MainForm()
        {
            Text = "Grocery POS";
            Font = Theme.Base;
            BackColor = Theme.Bg;
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(1100, 700);
            WindowState = FormWindowState.Maximized;

            var side = new Panel { Dock = DockStyle.Left, Width = 290, BackColor = Theme.Sidebar };
            var nav = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Sidebar };

            Button first = null;
            if (Session.User.IsAdmin) first = AddNav(nav, "Dashboard", () => new DashboardPage());
            Button pos = AddNav(nav, "New Sale", () => new PosPage());
            if (first == null) first = pos;
            if (Session.User.IsAdmin) AddNav(nav, "Products", () => new ProductsPage());
            if (Session.User.IsAdmin) AddNav(nav, "Suppliers", () => new SuppliersPage());
            if (Session.User.IsAdmin) AddNav(nav, "Purchases", () => new PurchasesPage());
            AddNav(nav, "Customers / Udhaar", () => new CustomersPage());
            if (Session.User.IsAdmin) AddNav(nav, "Reports", () => new ReportsPage());
            if (Session.User.IsAdmin) AddNav(nav, "Backup / Restore", () => new BackupPage());

            var who = new Label
            {
                Text = Session.User.FullName + "  (" + Session.User.Role + ")", ForeColor = Color.FromArgb(156, 163, 175),
                Dock = DockStyle.Bottom, Height = 40, TextAlign = ContentAlignment.MiddleCenter
            };
            var logout = new Button
            {
                Text = "Log out", Dock = DockStyle.Bottom, Height = 46, FlatStyle = FlatStyle.Flat, ForeColor = Color.White,
                BackColor = Theme.Danger, Font = Theme.Bold, Cursor = Cursors.Hand, UseVisualStyleBackColor = false
            };
            logout.FlatAppearance.BorderSize = 0;
            logout.Click += (s, e) =>
            {
                if (Msg.Confirm("Do you want to log out?")) { LoggedOut = true; Close(); }
            };
            var brand = new Label
            {
                Text = "Grocery POS", ForeColor = Color.White, Font = new Font("Segoe UI", 15f, FontStyle.Bold), Dock = DockStyle.Top, Height = 70, TextAlign = ContentAlignment.MiddleCenter
            };

            side.Controls.Add(nav);
            side.Controls.Add(who);
            side.Controls.Add(logout);
            side.Controls.Add(brand);
            Controls.Add(content);
            Controls.Add(side);

            Shown += (s, e) => first.PerformClick();
        }

        Button AddNav(FlowLayoutPanel nav, string text, Func<Control> page)
        {
            var b = new Button
            {
                Text = "   " + text, TextAlign = ContentAlignment.MiddleLeft, Width = 290, Height = 50, FlatStyle = FlatStyle.Flat,
                ForeColor = Color.White, BackColor = Theme.Sidebar, Font = Theme.Bold, Margin = new Padding(0), Cursor = Cursors.Hand,
                UseVisualStyleBackColor = false
            };
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = Theme.SidebarHover;
            b.Click += (s, e) => Ui.Try(() => Open(b, page));
            nav.Controls.Add(b);
            return b;
        }

        void Open(Button b, Func<Control> page)
        {
            Control p = page();
            p.Dock = DockStyle.Fill;
            while (content.Controls.Count > 0)
            {
                Control old = content.Controls[0];
                content.Controls.Remove(old);
                old.Dispose();
            }
            content.Controls.Add(p);
            if (active != null) active.BackColor = Theme.Sidebar;
            active = b;
            b.BackColor = Theme.Primary;
        }
    }
}
