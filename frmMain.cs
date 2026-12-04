using System;
using System.Drawing;
using System.Windows.Forms;

// ===== FILE: 06_frmMain.cs =====
// Main window of the app: sidebar menu, header (user + date) and the area where each module form is shown.
// Admin sees all buttons; Staff does not see Administration and Payroll. Database use: only a connection test on load.

namespace OtegoEMS
{
    /// <summary>Main window: sidebar navigation + header + the child form shown in the content area.</summary>
    public partial class frmMain : Form
    {
        // ---- Fields ----
        private Form _currentChild = null;
        private NavButton _activeButton = null;

        /// <summary>True kung nag-Logout (babalik sa login). False kung Exit (isasara ang app).</summary>
        public bool LoggedOut { get; private set; }

        // ---------- Mga control (ginagawa ng code, hindi ng Designer) ----------
        private Panel pnlContent, pnlSidebar;
        private CardPanel pnlHeader;
        private Label lblTitle, lblUser, lblLogo;
        private NavButton btnNavHome, btnNavEmployees, btnNavDepartments, btnNavPositions,
                          btnNavAttendance, btnNavPayroll, btnNavAdmin, btnNavReports, btnLogout, btnExit;

        // =====================================================================
        //  CONSTRUCTOR AND BUILD UI
        // =====================================================================
        // Runs when the window is created: builds the UI by code, then hooks the Load event.
        // Called by: Program.cs / login flow.
        public frmMain()
        {
            InitializeComponent();
            BuildUi();
            Load += frmMain_Load;
        }

        // Creates one sidebar button (docked Top or Bottom, height 48). Called by: BuildUi.
        private static NavButton MakeNav(string name, string text, NavIcon icon, DockStyle dock)
        {
            return new NavButton { Name = name, Text = text, Icon = icon, Dock = dock, Height = 48 };
        }

        // Builds header, sidebar and nav buttons.
        // Role visibility: Administration and Payroll buttons are Admin only; others are for Admin and Staff.
        private void BuildUi()
        {
            Text = "Otego Company - Employee Management System";
            Font = new Font("Segoe UI", 10f);
            ClientSize = new Size(1280, 760);
            MinimumSize = new Size(1100, 720);
            StartPosition = FormStartPosition.CenterScreen;

            // ---- Content area ----
            // Gitna (Fill) ang unang idadagdag
            pnlContent = new Panel { Name = "pnlContent", Dock = DockStyle.Fill };

            // ---- Header (title + signed-in user) ----
            // Header
            pnlHeader = new CardPanel { Name = "pnlHeader", Dock = DockStyle.Fill };
            lblTitle = new Label
            {
                Name = "lblTitle",
                Text = "Dashboard",
                UseMnemonic = false,
                AutoSize = true,
                Location = new Point(20, 14)
            };
            lblUser = new Label
            {
                Name = "lblUser",
                AutoSize = false,
                Dock = DockStyle.Right,
                Width = 460,
                TextAlign = ContentAlignment.MiddleRight,
                Padding = new Padding(0, 0, 16, 0)
            };
            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblUser);

            // ---- Sidebar
            // ---- Sidebar buttons (Dashboard, Employees, Departments, Positions, Attendance, Admin, Payroll, Reports, Log out, Exit) ----
            pnlSidebar = new Panel { Name = "pnlSidebar", Dock = DockStyle.Left, Width = 240 };

            btnNavHome = MakeNav("btnNavHome", "Dashboard", NavIcon.Dashboard, DockStyle.Top);
            btnNavEmployees = MakeNav("btnNavEmployees", "Employees", NavIcon.Employees, DockStyle.Top);
            btnNavDepartments = MakeNav("btnNavDepartments", "Departments", NavIcon.Departments, DockStyle.Top);
            btnNavPositions = MakeNav("btnNavPositions", "Positions & Sections", NavIcon.Positions, DockStyle.Top);
            btnNavAttendance = MakeNav("btnNavAttendance", "Attendance and Leave", NavIcon.Attendance, DockStyle.Top);
            btnNavAdmin = MakeNav("btnNavAdmin", "Administration", NavIcon.Admin, DockStyle.Top);
            btnNavAdmin.Visible = Session.IsAdmin;        // user accounts, backup: Admin only
            btnNavPayroll = MakeNav("btnNavPayroll", "Payroll", NavIcon.Payroll, DockStyle.Top);
            btnNavPayroll.Visible = Session.IsAdmin;      // payroll is for the Admin only
            btnNavReports = MakeNav("btnNavReports", "Summary Reports", NavIcon.Reports, DockStyle.Top);
            btnLogout = MakeNav("btnLogout", "Log out", NavIcon.Logout, DockStyle.Bottom);
            btnExit = MakeNav("btnExit", "Exit", NavIcon.Exit, DockStyle.Bottom);
            btnExit.Danger = true;                        // Exit turns soft red on hover

            // ---- Brand area ----
            // Brand area (logo badge + name)
            Panel brand = new Panel { Name = "pnlBrand", Dock = DockStyle.Top, Height = 90, BackColor = Theme.Navy, Tag = "keep" };
            LogoBadge badge = new LogoBadge { Location = new Point(20, 24), Size = new Size(42, 42) };
            Label lblName = new Label
            {
                Name = "lblLogo",
                Text = "OTEGO CO.",
                AutoSize = true,
                ForeColor = Color.White,
                Font = Theme.Heading(14f),
                Location = new Point(72, 24),
                Tag = "caption"
            };
            Label lblSub = new Label
            {
                Text = "Employee Management",
                AutoSize = true,
                ForeColor = Theme.NavyText,
                Font = Theme.Body(8.5f),
                Location = new Point(74, 50),
                Tag = "caption"
            };
            lblLogo = lblName;
            // Thin line at the bottom of the brand area to separate it from the menu
            brand.Paint += (sn, pe) =>
            {
                using (Pen pen = new Pen(Theme.NavyHover, 1f))
                    pe.Graphics.DrawLine(pen, 20, brand.Height - 2, brand.Width - 20, brand.Height - 2);
            };
            brand.Controls.Add(badge);
            brand.Controls.Add(lblName);
            brand.Controls.Add(lblSub);

            // ---- MENU caption ----
            // Small "MENU" caption above the buttons
            Label lblMenu = new Label
            {
                Text = "MENU",
                Dock = DockStyle.Top,
                Height = 34,
                ForeColor = Theme.NavyText,
                Font = Theme.Body(8.5f),
                TextAlign = ContentAlignment.BottomLeft,
                Padding = new Padding(26, 0, 0, 6),
                Tag = "caption"
            };

            // ---- User card (bottom) and divider ----
            // Signed-in user card + divider (bottom area)
            Panel userCard = new Panel { Name = "pnlUserCard", Dock = DockStyle.Bottom, Height = 68, BackColor = Theme.Navy, Tag = "keep" };
            userCard.Paint += UserCard_Paint;
            // Only the Admin can change passwords (Staff passwords are reset by the Admin in Administration)
            if (Session.IsAdmin)
            {
                userCard.Cursor = Cursors.Hand;
                new ToolTip().SetToolTip(userCard, "Click to change your password");
                userCard.Click += (s, e) =>
                {
                    using (frmChangePassword dlg = new frmChangePassword())
                        dlg.ShowDialog(this);
                };
            }
            Panel divider = new Panel { Name = "pnlDivider", Dock = DockStyle.Bottom, Height = 12, BackColor = Theme.Navy, Tag = "keep" };
            divider.Paint += (sn, pe) =>
            {
                using (Pen pen = new Pen(Theme.NavyHover, 1f))
                    pe.Graphics.DrawLine(pen, 20, 6, divider.Width - 20, 6);
            };

            // ---- Add controls to the sidebar (display order is decided by the order here) ----
            // Top: the last one added sits at the very top.  Bottom: the first one added sits highest.
            pnlSidebar.Controls.Add(userCard);
            pnlSidebar.Controls.Add(divider);
            pnlSidebar.Controls.Add(btnLogout);
            pnlSidebar.Controls.Add(btnExit);
            pnlSidebar.Controls.Add(btnNavAdmin);
            pnlSidebar.Controls.Add(btnNavReports);
            pnlSidebar.Controls.Add(btnNavPayroll);
            pnlSidebar.Controls.Add(btnNavAttendance);
            pnlSidebar.Controls.Add(btnNavPositions);
            pnlSidebar.Controls.Add(btnNavDepartments);
            pnlSidebar.Controls.Add(btnNavEmployees);
            pnlSidebar.Controls.Add(btnNavHome);
            pnlSidebar.Controls.Add(lblMenu);
            pnlSidebar.Controls.Add(brand);

            // ---- Add to form and wire the button events ----
            // Fill muna, saka Top, saka Left
            Controls.Add(pnlContent);
            // The header is a rounded card sitting on the gray page background
            Panel headerWrap = new Panel
            {
                Name = "pnlHeaderWrap",
                Dock = DockStyle.Top,
                Height = 82,
                Padding = new Padding(16, 16, 16, 0),
                Tag = "bg"
            };
            headerWrap.Controls.Add(pnlHeader);
            Controls.Add(headerWrap);
            Controls.Add(pnlSidebar);

            btnNavHome.Click += btnNavHome_Click;
            btnNavEmployees.Click += btnNavEmployees_Click;
            btnNavDepartments.Click += btnNavDepartments_Click;
            btnNavPositions.Click += btnNavPositions_Click;
            btnNavAttendance.Click += btnNavAttendance_Click;
            btnNavPayroll.Click += btnNavPayroll_Click;
            btnNavAdmin.Click += btnNavAdmin_Click;
            btnNavReports.Click += btnNavReports_Click;
            btnLogout.Click += btnLogout_Click;
            btnExit.Click += btnExit_Click;
        }

        // =====================================================================
        //  LOAD DATA
        // =====================================================================
        // Form load: applies theme, shows user name/role/date in the header, checks DB connection, opens the Dashboard.
        // Calls: Theme.Apply, StyleSidebar, DatabaseHelper.TestConnection, ShowHome.
        private void frmMain_Load(object sender, EventArgs e)
        {
            Theme.Apply(this);
            StyleSidebar();

            pnlHeader.BackColor = Theme.Surface;
            pnlContent.BackColor = Theme.Background;
            lblTitle.ForeColor = Theme.Navy;
            lblTitle.Font = Theme.Heading(17f);
            lblUser.ForeColor = Theme.Muted;
            lblUser.TextAlign = ContentAlignment.MiddleRight;
            lblUser.Text = Session.FullName + "  (" + (Session.IsAdmin ? "Admin" : "Staff") + ")   |   " +
                           DateTime.Now.ToString("ddd, MMM d yyyy");

            string error;
            if (!DatabaseHelper.TestConnection(out error))
            {
                MessageBox.Show("Cannot connect to the database.\n\n" + error +
                                "\n\nCheck the connection string in App.config.",
                                "Connection Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            ShowHome();
        }

        // =====================================================================
        //  SIDEBAR PAINTING
        // =====================================================================
        // Sets the sidebar background color. Called by: frmMain_Load.
        // ---------- Sidebar styling ----------
        private void StyleSidebar()
        {
            pnlSidebar.BackColor = Theme.Navy;
        }

        // Called by: userCard.Paint. Draws avatar circle, name and role of the signed-in user (from Session).
        // Signed-in user card (avatar circle + name + role)
        private void UserCard_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            string name = Session.FullName ?? "";
            string initial = name.Length > 0 ? name.Substring(0, 1).ToUpper() : "?";
            string role = Session.IsAdmin ? "Administrator" : "Staff";

            Rectangle avatar = new Rectangle(20, 14, 40, 40);
            using (SolidBrush b = new SolidBrush(Theme.Primary))
                g.FillEllipse(b, avatar);
            TextRenderer.DrawText(g, initial, Theme.Heading(13f), avatar, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            // Small green "online" dot at the bottom-right of the avatar (navy ring around it)
            Rectangle dot = new Rectangle(avatar.Right - 11, avatar.Bottom - 11, 12, 12);
            using (SolidBrush ring = new SolidBrush(Theme.Navy))
                g.FillEllipse(ring, dot.X - 2, dot.Y - 2, dot.Width + 4, dot.Height + 4);
            using (SolidBrush green = new SolidBrush(Color.FromArgb(34, 197, 94)))
                g.FillEllipse(green, dot);

            Rectangle nameRect = new Rectangle(70, 14, ((Control)sender).Width - 80, 22);
            Rectangle roleRect = new Rectangle(70, 34, ((Control)sender).Width - 80, 20);
            TextRenderer.DrawText(g, name, Theme.Heading(10f), nameRect, Color.White,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, role, Theme.Body(8.5f), roleRect, Theme.NavyText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        // Marks the clicked nav button as active (highlight) and updates the header title. Called by: every nav click.
        private void SetActive(NavButton b, string title)
        {
            if (_activeButton != null) _activeButton.Active = false;
            _activeButton = b;
            _activeButton.Active = true;
            lblTitle.Text = title;
        }

        // =====================================================================
        //  NAVIGATION
        // =====================================================================
        // Closes the current child form and shows the new one inside pnlContent. Called by: all nav handlers.
        // ---------- Pag-open ng child form sa loob ng pnlContent ----------
        private void OpenChild(Form child)
        {
            if (_currentChild != null)
            {
                _currentChild.Close();
                _currentChild.Dispose();
                _currentChild = null;
            }

            _currentChild = child;
            child.TopLevel = false;
            child.FormBorderStyle = FormBorderStyle.None;
            child.Dock = DockStyle.Fill;
            pnlContent.Controls.Add(child);
            child.BringToFront();
            child.Show();
        }

        // ---------- Nav button handlers: each calls SetActive(button, title) then OpenChild(new form) ----------
        // ---------- Button events ----------
        // Dashboard button. Calls: ShowHome.
        private void btnNavHome_Click(object sender, EventArgs e)
        {
            ShowHome();
        }

        // Opens the Dashboard (frmDashboard). Called by: btnNavHome_Click, frmMain_Load.
        private void ShowHome()
        {
            SetActive(btnNavHome, "Dashboard");
            OpenChild(new frmDashboard());
        }

        // Employees button -> frmEmployee.
        private void btnNavEmployees_Click(object sender, EventArgs e)
        {
            SetActive(btnNavEmployees, "Employees");
            OpenChild(new frmEmployee());
        }

        // Departments button -> frmDepartment.
        private void btnNavDepartments_Click(object sender, EventArgs e)
        {
            SetActive(btnNavDepartments, "Departments");
            OpenChild(new frmDepartment());
        }

        // Positions & Sections button -> frmPosition.
        private void btnNavPositions_Click(object sender, EventArgs e)
        {
            SetActive(btnNavPositions, "Positions & Sections");
            OpenChild(new frmPosition());
        }

        // Attendance and Leave button -> frmAttendance.
        private void btnNavAttendance_Click(object sender, EventArgs e)
        {
            SetActive(btnNavAttendance, "Attendance and Leave");
            OpenChild(new frmAttendance());
        }

        // Administration button -> frmAdmin. Admin only (double-checks Session.IsAdmin).
        private void btnNavAdmin_Click(object sender, EventArgs e)
        {
            if (!Session.IsAdmin) return;
            SetActive(btnNavAdmin, "Administration");
            OpenChild(new frmAdmin());
        }

        // Payroll button -> frmPayroll. Admin only (double-checks Session.IsAdmin).
        private void btnNavPayroll_Click(object sender, EventArgs e)
        {
            if (!Session.IsAdmin) return;
            SetActive(btnNavPayroll, "Payroll");
            OpenChild(new frmPayroll());
        }

        // Summary Reports button -> frmReports.
        private void btnNavReports_Click(object sender, EventArgs e)
        {
            SetActive(btnNavReports, "Summary Reports");
            OpenChild(new frmReports());
        }

        // =====================================================================
        //  LOGOUT AND EXIT
        // =====================================================================
        // Asks to confirm, clears the Session and closes the window with LoggedOut = true (back to login).
        private void btnLogout_Click(object sender, EventArgs e)
        {
            if (!UiMessage.Confirm("Are you sure you want to log out?", "Log out", false)) return;
            Session.Clear();
            LoggedOut = true;
            Close();
        }

        // Asks to confirm, then closes the window with LoggedOut = false (the app ends).
        private void btnExit_Click(object sender, EventArgs e)
        {
            if (UiMessage.Confirm("Are you sure you want to exit the system?", "Exit", true))
            {
                LoggedOut = false;
                Close();
            }
        }
    }
}